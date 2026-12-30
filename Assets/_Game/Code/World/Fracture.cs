using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Разбивка прямоугольного листа картона на куски (ячейки Вороного). Около места удара куски мельче.
    /// Трещины — это границы тех же кусков: стена потом разваливается ровно по нарисованным линиям.</summary>
    public sealed class Fracture
    {
        public sealed class Shard
        {
            public Vector2 center;
            /// <summary>Рваный контур против часовой стрелки.</summary>
            public Vector2[] outline;
            /// <summary>Касается левого или правого края проёма: может остаться висеть рваным краем.</summary>
            public bool side;
            public float distance;
        }

        /// <summary>Отрезок трещины. near — расстояние ближнего конца от удара.</summary>
        public struct Crack
        {
            public Vector2 a, b;
            public float near, far;
        }

        public readonly List<Shard> shards = new();
        public readonly List<Crack> cracks = new();
        readonly Rect _rect;
        readonly int _seed;
        const float Same = 0.0008f;

        public Fracture(Rect rect, Vector2 impact, int seed)
        {
            _rect = rect;
            _seed = seed;
            var rnd = new System.Random(seed);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rnd.NextDouble());
            var sites = new List<Vector2>();
            // Кольца вокруг удара: чем дальше, тем крупнее куски.
            void Ring(int n, float radius)
            {
                float a0 = R(0, Mathf.PI * 2);
                for (int i = 0; i < n; i++)
                {
                    float a = a0 + (i + R(-0.3f, 0.3f)) * Mathf.PI * 2 / n, r = radius * R(0.8f, 1.2f);
                    Add(sites, impact + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, 0.16f);
                }
            }
            // В самой точке удара куска нет: ближние куски сходятся к ней углами, трещины идут лучами.
            Ring(6, 0.34f);
            Ring(8, 0.95f);
            Ring(8, 1.9f);
            for (int tries = 0; tries < 220; tries++)
                Add(sites, new Vector2(R(rect.xMin, rect.xMax), R(rect.yMin, rect.yMax)), 1.15f);

            var seen = new HashSet<(int, int, int, int)>();
            foreach (var s in sites)
            {
                var poly = Cell(s, sites);
                if (poly.Count < 3) continue;
                var outline = new List<Vector2>();
                bool side = false;
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    if ((a - b).sqrMagnitude < Same * Same) continue;
                    bool left = OnLine(a.x, b.x, rect.xMin), right = OnLine(a.x, b.x, rect.xMax);
                    bool border = left || right || OnLine(a.y, b.y, rect.yMin) || OnLine(a.y, b.y, rect.yMax);
                    side |= left || right;
                    outline.Add(a);
                    if (border) continue;
                    var mid = Jagged(a, b);
                    outline.AddRange(mid);
                    if (!seen.Add(Key(a, b))) continue;
                    var p = a;
                    foreach (var q in mid) { AddCrack(p, q, impact); p = q; }
                    AddCrack(p, b, impact);
                }
                if (outline.Count < 3) continue;
                Vector2 c = Vector2.zero;
                foreach (var p in poly) c += p;
                c /= poly.Count;
                shards.Add(new Shard { center = c, outline = outline.ToArray(), side = side, distance = Vector2.Distance(c, impact) });
            }
            int main = cracks.Count;
            for (int i = 0; i < main / 5; i++)
            {
                // Тупиковые веточки отходят от больших трещин.
                float a = R(0, Mathf.PI * 2);
                Vector2 p = cracks[rnd.Next(main)].b;
                int n = 2 + rnd.Next(4);
                for (int k = 0; k < n; k++)
                {
                    a += R(-0.7f, 0.7f);
                    Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R(0.05f, 0.14f);
                    if (!rect.Contains(q)) break;
                    AddCrack(p, q, impact);
                    p = q;
                }
            }
            cracks.Sort((x, y) => x.near.CompareTo(y.near));
        }

        void AddCrack(Vector2 a, Vector2 b, Vector2 impact)
        {
            float da = Vector2.Distance(a, impact), db = Vector2.Distance(b, impact);
            if (da > db) { (a, b) = (b, a); (da, db) = (db, da); }
            cracks.Add(new Crack { a = a, b = b, near = da, far = db });
        }

        void Add(List<Vector2> list, Vector2 p, float minGap)
        {
            p.x = Mathf.Clamp(p.x, _rect.xMin + 0.06f, _rect.xMax - 0.06f);
            p.y = Mathf.Clamp(p.y, _rect.yMin + 0.06f, _rect.yMax - 0.06f);
            foreach (var q in list) if ((p - q).sqrMagnitude < minGap * minGap) return;
            list.Add(p);
        }

        /// <summary>Прямоугольник, обрезанный серединными перпендикулярами до всех остальных точек.</summary>
        List<Vector2> Cell(Vector2 s, List<Vector2> sites)
        {
            var poly = new List<Vector2>
            {
                new(_rect.xMin, _rect.yMin), new(_rect.xMax, _rect.yMin), new(_rect.xMax, _rect.yMax), new(_rect.xMin, _rect.yMax),
            };
            var next = new List<Vector2>();
            foreach (var o in sites)
            {
                Vector2 n = o - s;
                if (n.sqrMagnitude < 1e-8f) continue;
                float limit = Vector2.Dot(n, (o + s) * 0.5f);
                next.Clear();
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    float da = Vector2.Dot(n, a) - limit, db = Vector2.Dot(n, b) - limit;
                    if (da <= 0) next.Add(a);
                    if ((da < 0 && db > 0) || (da > 0 && db < 0)) next.Add(a + (b - a) * (da / (da - db)));
                }
                (poly, next) = (next, poly);
                if (poly.Count < 3) break;
            }
            return new List<Vector2>(poly);
        }

        static bool OnLine(float a, float b, float at) => Mathf.Abs(a - at) < Same && Mathf.Abs(b - at) < Same;

        static (int, int) Snap(Vector2 p) => (Mathf.RoundToInt(p.x * 200f), Mathf.RoundToInt(p.y * 200f));

        static (int, int, int, int) Key(Vector2 a, Vector2 b)
        {
            var (ax, ay) = Snap(a);
            var (bx, by) = Snap(b);
            return ax < bx || (ax == bx && ay <= by) ? (ax, ay, bx, by) : (bx, by, ax, ay);
        }

        /// <summary>Рваная линия между углами. Оба соседа получают одни и те же точки, поэтому щелей нет.</summary>
        List<Vector2> Jagged(Vector2 a, Vector2 b)
        {
            var key = Key(a, b);
            bool flip = Snap(a) != (key.Item1, key.Item2);
            Vector2 p = flip ? b : a, q = flip ? a : b;
            var rnd = new System.Random(unchecked(_seed * 31 + key.Item1 * 73856093 ^ key.Item2 * 19349663 ^ key.Item3 * 83492791 ^ key.Item4 * 2971215));
            float len = Vector2.Distance(p, q);
            int n = Mathf.Clamp(Mathf.FloorToInt(len / 0.085f), 0, 16);
            Vector2 side = Vector2.Perpendicular(q - p) / Mathf.Max(len, 1e-4f);
            var list = new List<Vector2>(n);
            for (int i = 1; i <= n; i++)
            {
                float t = (i + ((float)rnd.NextDouble() - 0.5f) * 0.5f) / (n + 1);
                list.Add(Vector2.Lerp(p, q, t) + side * (((float)rnd.NextDouble() - 0.5f) * 0.085f));
            }
            if (flip) list.Reverse();
            return list;
        }

        // ---------------- меши ----------------

        /// <summary>Кусок картона толщиной depth: 0 — рисунок спереди, 1 — изнанка и рваный торец. Начало координат — pivot.</summary>
        public static Mesh Slab(IList<Vector2> outline, Vector2 pivot, float depth, System.Func<Vector2, Vector2> uv, string name)
        {
            int n = outline.Count;
            Vector2 c = Vector2.zero;
            foreach (var p in outline) c += p;
            c /= n;
            var v = new List<Vector3>(n * 6 + 2);
            var u = new List<Vector2>(n * 6 + 2);
            var front = new List<int>(n * 3);
            var back = new List<int>(n * 9);
            // Лист стоит в плоскости XY, лицом к +Z (во двор). Смотрящему спереди X растёт влево.
            void Face(float z, bool isFront, List<int> tris)
            {
                int start = v.Count;
                v.Add(new Vector3(c.x - pivot.x, c.y - pivot.y, z));
                u.Add(isFront ? uv(c) : c);
                foreach (var p in outline)
                {
                    v.Add(new Vector3(p.x - pivot.x, p.y - pivot.y, z));
                    u.Add(isFront ? uv(p) : p);
                }
                for (int i = 0; i < n; i++)
                {
                    int a = start + 1 + i, b = start + 1 + (i + 1) % n;
                    tris.Add(start);
                    tris.Add(isFront ? a : b);
                    tris.Add(isFront ? b : a);
                }
            }
            Face(0f, true, front);
            Face(-depth, false, back);
            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = outline[i] - pivot, b = outline[(i + 1) % n] - pivot;
                int s = v.Count;
                float next = run + Vector2.Distance(a, b);
                v.Add(new Vector3(a.x, a.y, 0)); v.Add(new Vector3(b.x, b.y, 0));
                v.Add(new Vector3(b.x, b.y, -depth)); v.Add(new Vector3(a.x, a.y, -depth));
                u.Add(new Vector2(run, 0)); u.Add(new Vector2(next, 0)); u.Add(new Vector2(next, depth)); u.Add(new Vector2(run, depth));
                run = next;
                back.Add(s); back.Add(s + 2); back.Add(s + 1);
                back.Add(s); back.Add(s + 3); back.Add(s + 2);
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.SetVertices(v);
            m.SetUVs(0, u);
            m.subMeshCount = 2;
            m.SetTriangles(front, 0);
            m.SetTriangles(back, 1);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}

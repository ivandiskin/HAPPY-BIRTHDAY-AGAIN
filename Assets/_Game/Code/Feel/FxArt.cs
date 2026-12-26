using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Картинки, сетки и материалы для частиц Fx. Всё рисуется кодом один раз и удаляется вместе с Fx.</summary>
    public sealed class FxArt
    {
        readonly List<Object> _made = new List<Object>();
        readonly Shader _shader;
        public readonly Material flash, starFist, starBat, streak, ring, puff, drop, candy, twinkle, paper, fringe, ribbon;
        public readonly Mesh paperMesh, fringeMesh, ribbonMesh;
        public bool Ok => _shader != null;

        public FxArt()
        {
            _shader = Resources.Load<Shader>("HBA/Fx/FxParticle");
            if (_shader == null) { Debug.LogWarning("[HBA] нет шейдера HBA/Fx/FxParticle, эффекты ударов упрощены"); return; }

            // Порядок (последнее число): облачко — кольцо — вспышка — штрихи — звезда — бумага.
            puff = Mat("Puff", Puff(64), false, 0f, 0.1f, 0);
            drop = Mat("Blood drop", Disc(32), false, 0.5f, 0.01f, 1);
            ring = Mat("Ring", Ring(128), false, 0f, 0.15f, 1);
            flash = Mat("Flash", Disc(64), true, 0f, 0.2f, 2);
            streak = Mat("Streak", Diamond(32), false, 0f, 0.15f, 3);
            starFist = Mat("StarFist", Star(128, 5, 0.46f, 11), false, 0f, 0.2f, 4);
            starBat = Mat("StarBat", Star(128, 6, 0.40f, 5), false, 0f, 0.2f, 4);
            twinkle = Mat("Twinkle", Twinkle(32), true, 0f, 0.05f, 5);
            candy = Mat("Candy", Candy(16), false, 0f, 0.02f, 5);
            paper = Mat("Paper", Paper(16), false, 1f, 0f, 6);
            fringe = Mat("Fringe", Fringe(16, 32), false, 1f, 0f, 6);
            ribbon = Mat("Ribbon", Stripes(4, 32), false, 1f, 0f, 6);

            paperMesh = Strip("Paper", 2, t => new Vector3(0, t - 0.5f, Mathf.Abs(t - 0.5f) * 0.45f), 1f);
            fringeMesh = Strip("Fringe", 5, t => new Vector3(0, t - 0.5f, Mathf.Sin(t * Mathf.PI * 1.3f) * 0.22f), 1f);
            // Серпантин: 3 витка вдоль Y.
            ribbonMesh = Helix("Ribbon", 36, 3f, 0.13f, 0.11f);
        }

        public void Dispose()
        {
            foreach (var o in _made) if (o) Object.Destroy(o);
            _made.Clear();
        }

        T Keep<T>(T o, string name) where T : Object
        {
            o.name = "Fx " + name;
            o.hideFlags = HideFlags.DontSave;
            _made.Add(o);
            return o;
        }

        Material Mat(string name, Texture2D tex, bool additive, float shade, float pull, int order)
        {
            var m = Keep(new Material(_shader), name);
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_Shade", shade);
            m.SetFloat("_Pull", pull);
            m.renderQueue = 3000 + order;
            return m;
        }

        // ---------------- текстуры ----------------

        /// <summary>Рисует картинку функцией от координат −1..1.</summary>
        Texture2D Draw(string name, int w, int h, FilterMode filter, System.Func<float, float, Color> f)
        {
            var t = Keep(new Texture2D(w, h, TextureFormat.RGBA32, false), name);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = filter;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h * 2f - 1f);
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        static Color White(float a) => new Color(1, 1, 1, Mathf.Clamp01(a));
        static float Step(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        static float Len(float x, float y) => Mathf.Sqrt(x * x + y * y);

        Texture2D Disc(int n) => Draw("Disc", n, n, FilterMode.Bilinear, (x, y) => { float a = 1f - Step(0f, 0.97f, Len(x, y)); return White(a * a); });

        Texture2D Ring(int n) => Draw("Ring", n, n, FilterMode.Bilinear, (x, y) =>
        {
            float r = Len(x, y);
            return White(Step(0.78f, 0.88f, r) * (1f - Step(0.92f, 0.98f, r)));
        });

        /// <summary>Ромб: вытянутый в любую сторону, он даёт штрих с острыми концами.</summary>
        Texture2D Diamond(int n) => Draw("Diamond", n, n, FilterMode.Bilinear, (x, y) => White((0.94f - Mathf.Abs(x) - Mathf.Abs(y)) * 7f));

        Texture2D Twinkle(int n) => Draw("Twinkle", n, n, FilterMode.Bilinear, (x, y) =>
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            float cross = 1f - Mathf.Sqrt(ax) - Mathf.Sqrt(ay);
            return White(cross * 3f + (1f - Len(x, y) * 2.6f) * 0.6f);
        });

        Texture2D Puff(int n) => Draw("Puff", n, n, FilterMode.Bilinear, (x, y) =>
        {
            float edge = 0.8f + 0.1f * Mathf.Sin(Mathf.Atan2(y, x) * 6f);
            float shade = Mathf.Lerp(0.84f, 1f, Step(-0.7f, 0.3f, y));
            return new Color(shade, shade, shade, 1f - Step(edge - 0.32f, edge, Len(x, y)));
        });

        Texture2D Candy(int n) => Draw("Candy", n, n, FilterMode.Point, (x, y) =>
        {
            float shade = Len(x + 0.35f, y - 0.4f) < 0.28f ? 1f : Mathf.Lerp(0.55f, 0.85f, Step(-0.8f, 0.4f, y - x * 0.3f));
            return new Color(shade, shade, shade, Len(x, y) < 0.95f ? 1f : 0f);
        });

        /// <summary>Комиксный «бац»: белая середина, жёлтое тело, оранжевый край, лучи разной длины.</summary>
        Texture2D Star(int n, int points, float inner, int seed)
        {
            var rnd = new System.Random(seed);
            var tip = new float[points];
            for (int i = 0; i < points; i++) tip[i] = 0.78f + 0.2f * (float)rnd.NextDouble();
            float beta = Mathf.PI / points;
            Color core = new Color(1f, 0.98f, 0.88f), body = new Color(1f, 0.84f, 0.24f), rim = new Color(1f, 0.42f, 0.2f);
            return Draw("Star", n, n, FilterMode.Bilinear, (x, y) =>
            {
                float r = Len(x, y), a = Mathf.Repeat(Mathf.Atan2(y, x), Mathf.PI * 2f) / (beta * 2f);
                int k = Mathf.RoundToInt(a);
                float t = Mathf.Abs(a - k) * beta * 2f, R = tip[k % points];
                float edge = R * inner * Mathf.Sin(beta) / (inner * Mathf.Sin(beta - t) + R * Mathf.Sin(t));
                float q = r / edge;
                Color c = q < 0.5f ? core : q < 0.8f ? body : rim;
                c.a = Mathf.Clamp01((edge - r) * n * 0.35f);
                return c;
            });
        }

        /// <summary>Рваный клочок: края выгрызены на 0–2 пикселя.</summary>
        Texture2D Paper(int n)
        {
            var rnd = new System.Random(7);
            var bite = new int[n * 4];
            for (int i = 0; i < bite.Length; i++) bite[i] = rnd.Next(0, 3);
            return Draw("Paper", n, n, FilterMode.Point, (x, y) =>
            {
                int px = Mathf.FloorToInt((x + 1f) * 0.5f * n), py = Mathf.FloorToInt((y + 1f) * 0.5f * n);
                bool on = px >= bite[py] && n - 1 - px >= bite[n + py] && py >= bite[2 * n + px] && n - 1 - py >= bite[3 * n + px];
                float s = py % 5 == 0 ? 0.88f : 1f;
                return new Color(s, s, s, on ? 1f : 0f);
            });
        }

        /// <summary>Полоса гофробумаги: сверху целая, вбок нарезана бахромой.</summary>
        Texture2D Fringe(int w, int h)
        {
            var rnd = new System.Random(3);
            var cut = new float[h];
            for (int i = 0; i < h; i++) cut[i] = i % 4 == 3 ? -0.25f : i % 4 == 0 ? 0.55f + 0.4f * (float)rnd.NextDouble() : cut[i - 1];
            return Draw("Fringe", w, h, FilterMode.Point, (x, y) =>
            {
                int py = Mathf.FloorToInt((y + 1f) * 0.5f * h);
                float s = x < -0.4f ? 0.82f : py % 4 == 1 ? 0.92f : 1f;
                return new Color(s, s, s, x < cut[py] ? 1f : 0f);
            });
        }

        Texture2D Stripes(int w, int h) => Draw("Stripes", w, h, FilterMode.Point, (x, y) =>
        {
            float s = Mathf.FloorToInt((y + 1f) * 8f) % 2 == 0 ? 1f : 0.8f;
            return new Color(s, s, s, 1f);
        });

        // ---------------- сетки ----------------

        Mesh Strip(string name, int seg, System.Func<float, Vector3> spine, float width)
        {
            var v = new Vector3[(seg + 1) * 2];
            for (int i = 0; i <= seg; i++)
            {
                Vector3 p = spine((float)i / seg);
                v[i * 2] = p + Vector3.left * width * 0.5f;
                v[i * 2 + 1] = p + Vector3.right * width * 0.5f;
            }
            return Ribbon(name, seg, v);
        }

        Mesh Helix(string name, int seg, float turns, float radius, float width)
        {
            var v = new Vector3[(seg + 1) * 2];
            for (int i = 0; i <= seg; i++)
            {
                float t = (float)i / seg, a = t * turns * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a) * radius, t - 0.5f, Mathf.Sin(a) * radius);
                v[i * 2] = p + Vector3.down * width * 0.5f;
                v[i * 2 + 1] = p + Vector3.up * width * 0.5f;
            }
            return Ribbon(name, seg, v);
        }

        Mesh Ribbon(string name, int seg, Vector3[] v)
        {
            var uv = new Vector2[v.Length];
            var tri = new int[seg * 6];
            for (int i = 0; i < v.Length; i++) uv[i] = new Vector2(i % 2, (float)(i / 2) / seg);
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, k = i * 6;
                tri[k] = a; tri[k + 1] = a + 2; tri[k + 2] = a + 1;
                tri[k + 3] = a + 1; tri[k + 4] = a + 2; tri[k + 5] = a + 3;
            }
            var m = Keep(new Mesh(), name);
            m.vertices = v;
            m.uv = uv;
            m.triangles = tri;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}

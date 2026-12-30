using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Делит меш предмета на несвязанные детали (доски, ножки, тарелки), чтобы он разлетался на настоящие части.
    /// Мелочь приклеивается к ближайшей крупной детали. Результат запоминается на меш.</summary>
    public static class MeshPieces
    {
        public sealed class Piece
        {
            public Mesh mesh;
            public int[] materials;
            public Vector3 center;
        }

        static readonly Dictionary<Mesh, List<Piece>> Cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        public static List<Piece> Split(Mesh mesh, int max)
        {
            if (Cache.TryGetValue(mesh, out var ready)) return ready;
            var result = new List<Piece>();
            Cache[mesh] = result;
            if (!mesh.isReadable) return result;
            var v = mesh.vertices;
            var normals = mesh.normals;
            var uv = mesh.uv;
            // Жёсткие рёбра удваивают вершины: сшиваем по положению.
            var parent = new int[v.Length];
            var byPos = new Dictionary<Vector3Int, int>(v.Length);
            Vector3 size = mesh.bounds.size;
            float grid = Mathf.Max(1e-7f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)) / 20000f);
            for (int i = 0; i < v.Length; i++)
            {
                parent[i] = i;
                var key = Vector3Int.RoundToInt(v[i] / grid);
                if (byPos.TryGetValue(key, out int same)) parent[i] = same;
                else byPos[key] = i;
            }
            int Root(int i)
            {
                while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; }
                return i;
            }
            int subs = mesh.subMeshCount;
            var tris = new int[subs][];
            for (int s = 0; s < subs; s++)
            {
                tris[s] = mesh.GetTriangles(s);
                for (int t = 0; t < tris[s].Length; t += 3)
                {
                    int a = Root(tris[s][t]);
                    parent[Root(tris[s][t + 1])] = a;
                    parent[Root(tris[s][t + 2])] = Root(a);
                }
            }
            var bounds = new Dictionary<int, Bounds>();
            for (int i = 0; i < v.Length; i++)
            {
                int r = Root(i);
                if (!bounds.TryGetValue(r, out var b)) b = new Bounds(v[i], Vector3.zero);
                b.Encapsulate(v[i]);
                bounds[r] = b;
            }
            var islands = new List<int>(bounds.Keys);
            islands.Sort((x, y) => bounds[y].size.sqrMagnitude.CompareTo(bounds[x].size.sqrMagnitude));
            int keep = Mathf.Min(max, islands.Count);
            var owner = new Dictionary<int, int>();
            for (int i = 0; i < islands.Count; i++)
            {
                if (i < keep) { owner[islands[i]] = i; continue; }
                int best = 0;
                float bestSq = float.MaxValue;
                Vector3 c = bounds[islands[i]].center;
                for (int k = 0; k < keep; k++)
                {
                    float d = bounds[islands[k]].SqrDistance(c) + (bounds[islands[k]].center - c).sqrMagnitude * 0.1f;
                    if (d < bestSq) { bestSq = d; best = k; }
                }
                owner[islands[i]] = best;
            }
            var lists = new List<int>[keep, subs];
            for (int s = 0; s < subs; s++)
                for (int t = 0; t < tris[s].Length; t += 3)
                {
                    int o = owner[Root(tris[s][t])];
                    var l = lists[o, s] ??= new List<int>();
                    l.Add(tris[s][t]); l.Add(tris[s][t + 1]); l.Add(tris[s][t + 2]);
                }
            for (int k = 0; k < keep; k++)
            {
                Vector3 center = bounds[islands[k]].center;
                var map = new Dictionary<int, int>();
                var nv = new List<Vector3>();
                var nn = new List<Vector3>();
                var nu = new List<Vector2>();
                var subTris = new List<List<int>>();
                var mats = new List<int>();
                for (int s = 0; s < subs; s++)
                {
                    if (lists[k, s] == null) continue;
                    var outTris = new List<int>(lists[k, s].Count);
                    foreach (int i in lists[k, s])
                    {
                        if (!map.TryGetValue(i, out int j))
                        {
                            map[i] = j = nv.Count;
                            nv.Add(v[i] - center);
                            nn.Add(normals.Length > i ? normals[i] : Vector3.up);
                            nu.Add(uv.Length > i ? uv[i] : Vector2.zero);
                        }
                        outTris.Add(j);
                    }
                    subTris.Add(outTris);
                    mats.Add(s);
                }
                if (nv.Count < 3) continue;
                var m = new Mesh { name = mesh.name + "_piece" + k, hideFlags = HideFlags.DontSave };
                if (nv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(nv);
                m.SetNormals(nn);
                m.SetUVs(0, nu);
                m.subMeshCount = subTris.Count;
                for (int s = 0; s < subTris.Count; s++) m.SetTriangles(subTris[s], s);
                m.RecalculateBounds();
                result.Add(new Piece { mesh = m, materials = mats.ToArray(), center = center });
            }
            return result;
        }
    }
}

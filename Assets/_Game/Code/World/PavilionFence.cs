using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HBA
{
    /// <summary>Decorative timber pickets on the inside of the painted yard panels.
    /// One mesh and one shared atlas per wall; no colliders, so the play space is unchanged.</summary>
    public sealed class PavilionFence : MonoBehaviour
    {
        const string ChildName = "GardenPickets";
        const int TileSize = 64, AtlasW = TileSize * 4, AtlasH = TileSize * 2;
        static Material _wood;
        static Texture2D _atlas;
        readonly List<Mesh> _meshes = new();

        // Explicit whitelist excludes ceiling, arch rainbow/legs, house, scenery and turf.
        static readonly HashSet<string> Panels = new(StringComparer.Ordinal)
        {
            "Wall_Left", "Wall_Back", "Wall_Right", "Wall_RightWide", "Wall_BackExt", "Wall_FrontExt",
            "Wall_Front", "Wall_FrontArchL", "Wall_FrontArchR",
            "Glade_L", "Glade_R", "Glade_Back", "Glade_FrontL", "Glade_FrontR"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            _wood = null;
            _atlas = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Install();

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install();

        static void Install()
        {
            foreach (var pavilion in FindObjectsByType<Pavilion>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!pavilion || !pavilion.gameObject.scene.isLoaded || pavilion.GetComponent<PavilionFence>()) continue;
                var fence = pavilion.gameObject.AddComponent<PavilionFence>();
                fence.Build();
            }
        }

        void Build()
        {
            Material material = TimberMaterial();
            if (!material) return;
            foreach (var panel in GetComponentsInChildren<MeshFilter>(true))
            {
                if (!Panels.Contains(panel.name) || !panel.sharedMesh || panel.transform.Find(ChildName)) continue;
                Vector3 start, end, inward;
                var rendererBounds = panel.GetComponent<Renderer>();
                if (!rendererBounds) continue;
                // At runtime Unity combines active static wall meshes. Use that individual
                // renderer's bounds and outward collider offset instead of combined vertices.
                if (rendererBounds.isPartOfStaticBatch)
                {
                    var b = rendererBounds.bounds;
                    var col = panel.GetComponent<BoxCollider>();
                    if (!col) continue;
                    Vector3 dir = Vector3.ProjectOnPlane(b.center - col.bounds.center, Vector3.up);
                    if (dir.sqrMagnitude < .0001f) continue;
                    inward = panel.transform.InverseTransformDirection(dir.normalized);
                    var left = b.center; var rightEdge = b.center;
                    left.y = rightEdge.y = b.min.y;
                    if (b.size.x >= b.size.z) { left.x = b.min.x; rightEdge.x = b.max.x; }
                    else { left.z = b.min.z; rightEdge.z = b.max.z; }
                    start = panel.transform.InverseTransformPoint(left);
                    end = panel.transform.InverseTransformPoint(rightEdge);
                }
                else
                {
                    var source = panel.sharedMesh;
                    var vertices = source.vertices;
                    var normals = source.normals;
                    if (vertices.Length != 4 || normals.Length != 4 ||
                        Mathf.Abs(vertices[0].y) > .08f || Mathf.Abs(vertices[1].y) > .08f) continue;
                    start = vertices[0]; end = vertices[1]; inward = normals[0].normalized;
                }
                if (Mathf.Abs(inward.y) > .05f) continue;
                Vector3 right = (end - start).normalized;
                if (Vector3.Dot(Vector3.Cross(right, Vector3.up), inward) < 0f)
                {
                    (start, end) = (end, start);
                    right = -right;
                }
                float length = Vector3.Distance(start, end);
                if (length < .5f) continue;
                float margin0 = .20f, margin1 = .20f;
                // The extension begins where the original wall ended, rather than at a corner.
                if (panel.name == "Wall_BackExt" || panel.name == "Wall_FrontExt")
                {
                    if (Mathf.Abs(start.x - 6f) < .05f) margin0 = .03f;
                    if (Mathf.Abs(end.x - 6f) < .05f) margin1 = .03f;
                }
                // No pickets on the actual rainbow legs; leave a clean termination by the portal.
                var builder = new FenceMesh(start, right, inward);
                builder.Build(length, margin0, margin1, Seed(panel.name));
                var mesh = builder.Finish(panel.name + "_TimberFence");
                if (!mesh) continue;
                _meshes.Add(mesh);

                var child = new GameObject(ChildName);
                child.transform.SetParent(panel.transform, false);
                child.layer = panel.gameObject.layer;
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = WorldStyle.Resolve(material);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        void OnDestroy()
        {
            foreach (var mesh in _meshes) if (mesh) Destroy(mesh);
        }

        static int Seed(string name)
        {
            unchecked
            {
                int result = 37;
                foreach (char c in name) result = result * 31 + c;
                return result;
            }
        }

        static Material TimberMaterial()
        {
            if (_wood) return _wood;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (!shader) return null;
            _atlas = MakeAtlas();
            _wood = new Material(shader) { name = "GardenPickets timber", hideFlags = HideFlags.DontSave };
            _wood.SetTexture("_BaseMap", _atlas);
            _wood.SetColor("_BaseColor", Color.white);
            if (_wood.HasProperty("_Smoothness")) _wood.SetFloat("_Smoothness", .07f);
            if (_wood.HasProperty("_Metallic")) _wood.SetFloat("_Metallic", 0f);
            return _wood;
        }

        static Texture2D MakeAtlas()
        {
            // Warm honey/oak boards, darker crossrail and chamfer, dark bronze nail and leaf green.
            Color32[] palette =
            {
                new(205,149,94,255), new(218,166,107,255), new(190,132,80,255), new(211,155,98,255),
                new(161,103,59,255), new(231,179,119,255), new(94,69,50,255), new(105,147,52,255)
            };
            var pixels = new Color32[AtlasW * AtlasH];
            for (int tile = 0; tile < palette.Length; tile++)
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                float u = Mathf.Clamp01((x - 4f) / (TileSize - 9f));
                float v = Mathf.Clamp01((y - 4f) / (TileSize - 9f));
                Color color = palette[tile];
                if (tile < 4)
                {
                    // Hand-painted rather than photo grain: long, softened irregular vertical marks.
                    float sway = .15f * Mathf.Sin(v * 7f + tile * 1.6f);
                    float grain = Mathf.PerlinNoise(u * 12f + sway + tile * 21.4f, v * 1.75f + 6f);
                    float grain2 = Mathf.PerlinNoise(u * 5f + tile * 15.6f, v * .8f + 15f);
                    float light = .88f + .14f * grain + .095f * grain2;
                    // One restrained small whorl on selected planks.
                    if (tile == 1 || tile == 3)
                    {
                        float dx = (u - (tile == 1 ? .35f : .66f)) * 2.4f;
                        float dy = (v - (tile == 1 ? .62f : .37f)) * 5.4f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float ring = Mathf.Exp(-r * r * 8f) * (.5f + .5f * Mathf.Cos(r * 31f));
                        light -= ring * .085f;
                    }
                    color *= light;
                    color.a = 1f;
                }
                pixels[(tile / 4 * TileSize + y) * AtlasW + tile % 4 * TileSize + x] = color;
            }
            var atlas = new Texture2D(AtlasW, AtlasH, TextureFormat.RGBA32, true, false)
            {
                name = "GardenPickets handpainted atlas",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            return atlas;
        }

        sealed class FenceMesh
        {
            readonly Vector3 _origin, _right, _inward;
            readonly List<Vector3> _v = new();
            readonly List<Vector2> _uv = new();
            readonly List<int> _tri = new();

            public FenceMesh(Vector3 origin, Vector3 right, Vector3 inward)
            { _origin = origin; _right = right; _inward = inward; }

            Vector3 P(float x, float y, float z) => new(x, y, z);
            int Add(Vector3 p, int tile, Vector2 uv)
            {
                _v.Add(_origin + _right * p.x + Vector3.up * p.y + _inward * p.z);
                _uv.Add(new Vector2((tile % 4 * TileSize + 4.5f + uv.x * (TileSize - 9f)) / AtlasW,
                    (tile / 4 * TileSize + 4.5f + uv.y * (TileSize - 9f)) / AtlasH));
                return _v.Count - 1;
            }

            void Poly(Vector3[] p, int tile, Func<Vector3, Vector2> uv = null)
            {
                int first = _v.Count;
                foreach (var point in p) Add(point, tile, uv == null ? new Vector2(.5f, .5f) : uv(point));
                for (int i = 1; i < p.Length - 1; i++)
                {
                    _tri.Add(first); _tri.Add(first + i); _tri.Add(first + i + 1);
                }
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int tile) =>
                Poly(new[] { a, b, c, d }, tile);

            void Box(float x0, float x1, float y0, float y1, float z0, float z1, int tile)
            {
                Vector3 a = P(x0,y0,z0), b = P(x1,y0,z0), c = P(x1,y1,z0), d = P(x0,y1,z0);
                Vector3 e = P(x0,y0,z1), f = P(x1,y0,z1), g = P(x1,y1,z1), h = P(x0,y1,z1);
                Quad(e,f,g,h,tile); Quad(b,a,d,c,tile);
                Quad(a,b,f,e,tile); Quad(d,h,g,c,tile);
                Quad(a,e,h,d,tile); Quad(f,b,c,g,tile);
            }

            void Board(float x, float w, float height, bool post, int tile)
            {
                float x0 = x - w * .5f, x1 = x + w * .5f;
                float z0 = .13f, z1 = post ? .255f : .225f, bevel = .014f;
                float bottom = .035f, shoulder = height - (post ? .14f : .11f);
                Vector3[] outer =
                {
                    P(x0,bottom,z1-bevel), P(x1,bottom,z1-bevel),
                    P(x1,shoulder,z1-bevel), P(x,height,z1-bevel), P(x0,shoulder,z1-bevel)
                };
                Vector3[] front =
                {
                    P(x0+bevel,bottom+bevel,z1), P(x1-bevel,bottom+bevel,z1),
                    P(x1-bevel,shoulder-.004f,z1), P(x,height-.018f,z1), P(x0+bevel,shoulder-.004f,z1)
                };
                Vector3[] back = new Vector3[5];
                for (int i = 0; i < 5; i++) back[i] = P(outer[i].x, outer[i].y, z0);
                Poly(front, tile, p => new Vector2(Mathf.InverseLerp(x0,x1,p.x), Mathf.InverseLerp(bottom,height,p.y)));
                for (int i = 0; i < 5; i++)
                {
                    int j = (i + 1) % 5;
                    Quad(back[i], back[j], outer[j], outer[i], 4);
                    // Brighter bevel at top and left; face edges read cleanly under flat lighting.
                    Quad(outer[i], outer[j], front[j], front[i], i == 2 || i == 3 || i == 4 ? 5 : 4);
                }
                Array.Reverse(back);
                Poly(back, 4);
                Nail(x, .26f, z1 + .002f);
                Nail(x, .58f, z1 + .002f);
            }

            void Nail(float x, float y, float z)
            {
                const float r = .012f;
                Poly(new[] { P(x-r,y,z), P(x,y-r,z), P(x+r,y,z), P(x,y+r,z) }, 6);
            }

            void Grass(float x, System.Random random)
            {
                // Tiny stylized green tufts, no separate objects or physics.
                for (int i = 0; i < 4; i++)
                {
                    float cx = x + Range(random,-.07f,.07f);
                    float z = Range(random,.255f,.31f);
                    float h = Range(random,.09f,.18f);
                    Vector3 a = P(cx-.013f,.005f,z), b = P(cx+.013f,.005f,z);
                    Vector3 tip = P(cx+Range(random,-.06f,.06f),h,z+.035f);
                    Poly(new[] { a,b,tip }, 7);
                    Poly(new[] { b,a,tip }, 7);
                }
            }

            static float Range(System.Random random,float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());

            public void Build(float length, float margin0, float margin1, int seed)
            {
                float from = margin0, to = length-margin1;
                float span = to-from;
                int count = Mathf.Max(1, Mathf.RoundToInt(span/.29f));
                float pitch = span / count;
                var random = new System.Random(seed);
                // Rails stay behind pickets and do not intersect the wall.
                Box(from,to,.21f,.31f,.068f,.145f,4);
                Box(from,to,.53f,.63f,.068f,.145f,4);
                for (int i = 0; i < count; i++)
                {
                    bool post = i % 7 == 0 || i == count-1;
                    float x = from + (i + .5f)*pitch + Range(random,-.004f,.004f);
                    float width = pitch * (post ? .91f : Range(random,.81f,.87f));
                    float height = post ? .97f : Range(random,.81f,.89f);
                    Board(x,width,height,post,random.Next(4));
                    if (i % 11 == 5) Grass(x + .05f,random);
                }
            }

            public Mesh Finish(string name)
            {
                if (_v.Count == 0) return null;
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                if (_v.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_v); mesh.SetUVs(0,_uv); mesh.SetTriangles(_tri,0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}

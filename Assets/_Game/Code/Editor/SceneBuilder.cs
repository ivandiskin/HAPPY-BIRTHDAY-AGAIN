using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static HBA.EditorTools.BuildKit;

namespace HBA.EditorTools
{
    /// <summary>Собирает сцену Main: двор-павильон по концепт-доку (вкладка «Двор и визуальный стиль»).
    /// Начало координат у ног игрока, вперёд по взгляду — +Z, вправо — +X.
    /// Дверь дома за спиной в 1,5 м, круглый торт слева (−2,4; 3), мама (−1; 4), лама (0,5; 3), ствол дерева (2; 3).
    /// Меню: HBA → Собрать всё. Сцена пересоздаётся, ручные правки в ней пропадут.</summary>
    public static partial class SceneBuilder
    {
        public const string ScenePath = Root + "/Scenes/Main.unity";
        const string Tex = Root + "/Art/Textures";
        const string GenMeshes = Root + "/Art/Gen";

        // павильон
        const float H = 5f;            // высота потолка
        const float XL = -6f, XR = 6f, XWide = 10f, ZB = -6.6f, ZF = 5.5f;
        const float ArchHalf = 1.25f, ArchLeg = 1.7f, ArchBand = 0.13f;
        const float GladeX = 3.6f, GladeZ = 10.2f;

        static readonly Vector3 Spawn = Vector3.zero;
        static readonly Vector3 DoorPos = new(0, 0, -1.5f);
        static readonly Vector3 CakePos = new(-2.4f, 0, 3f);
        static readonly Vector3 MomPos = new(-1f, 0, 4f);
        static readonly Vector3 TreePos = new(2f, 0, 3f);
        static readonly Vector3 Tree2Pos = new(8.4f, 0, 1.6f);
        static readonly Vector3 BigHook = new(0, 4.3f, 8.2f);

        [MenuItem("HBA/Собрать всё")]
        public static void BuildAllMenu()
        {
            if (!EditorUtility.DisplayDialog("Собрать всё", "Сцена Main и префабы будут пересозданы из кода. Ручные правки в сцене пропадут. Данные (баланс, желания) не трогаются.", "Собрать", "Отмена")) return;
            BuildAll();
        }

        [MenuItem("HBA/Открыть сцену Main")]
        public static void OpenMain() => EditorSceneManager.OpenScene(ScenePath);

        public static void BuildAllBatch()
        {
            BuildAll();
            EditorApplication.Exit(0);
        }

        public static void BuildAll()
        {
            SetupTextures();
            AssetsBuilder.BuildAll();
            EchoFeature.Install();
            BuildScene();
        }

        // ---------------- материалы ----------------

        static readonly Dictionary<Material, Material> _restyled = new();

        static void SetupTextures()
        {
            void Imp(string file, bool normal, TextureWrapMode u, TextureWrapMode v, bool alpha = false)
            {
                var ti = AssetImporter.GetAtPath($"{Tex}/{file}") as TextureImporter;
                if (ti == null) return;
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.wrapModeU = u;
                ti.wrapModeV = v;
                ti.anisoLevel = 8;
                ti.mipmapEnabled = true;
                ti.alphaIsTransparency = alpha;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            Imp("Mural_Wall.png", false, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            Imp("Mural_Ceiling.png", false, TextureWrapMode.Repeat, TextureWrapMode.Repeat);
            Imp("Turf_Albedo.png", false, TextureWrapMode.Repeat, TextureWrapMode.Repeat);
            Imp("Turf_Normal.png", true, TextureWrapMode.Repeat, TextureWrapMode.Repeat);
            Imp("Mural_Tree.png", false, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);
        }

        static Material TexMat(string name, string albedo, Vector2 tiling, float smooth, string normal = null, bool cutout = false, Color? tint = null)
        {
            var m = Mat(name, tint ?? Color.white, smooth);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/{albedo}");
            if (t)
            {
                m.SetTexture("_BaseMap", t);
                m.mainTexture = t;
            }
            m.SetTextureScale("_BaseMap", tiling);
            m.mainTextureScale = tiling;
            if (normal != null)
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/{normal}");
                if (n)
                {
                    m.SetTexture("_BumpMap", n);
                    m.SetFloat("_BumpScale", 0.8f);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            m.SetFloat("_EnvironmentReflections", 0);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>FBX приходит со своими материалами: делаем из них свои URP/Lit — матовая краска,
        /// глянец только на глазури, стекле и ручках (визуальный стиль из дока).</summary>
        static void Restyle(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    if (src.name.StartsWith("Gen_")) continue;
                    if (!_restyled.TryGetValue(src, out var m))
                    {
                        Color c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.HasProperty("_Color") ? src.color : Color.white;
                        c.a = 1;
                        string n = src.name;
                        float smooth = n.Contains("Glaze") || n.Contains("Glass") || n.Contains("Knob") || n.Contains("EyeWhite") || n.Contains("Teeth") ? 0.75f
                            : n.Contains("Whip") || n.Contains("Lips") || n.Contains("Candle") || n.Contains("Plate") ? 0.45f
                            : n.Contains("Cake") ? 0.3f : 0.12f;
                        m = Mat("Gen_" + n.Replace(" ", "_").Replace("(Instance)", ""), c, smooth);
                        m.SetFloat("_EnvironmentReflections", smooth > 0.4f ? 1 : 0);
                        _restyled[src] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        static GameObject Model(string name, Transform parent, Vector3 pos, float yaw = 0, float scale = 1)
        {
            var go = PlaceModel(name, parent, pos, new Vector3(0, yaw, 0), scale);
            StripColliders(go);
            Restyle(go);
            return go;
        }

        static bool Has(string model) => BuildKit.Model(model) != null;

        // ---------------- меши стен ----------------

        /// <summary>Панель стены: от a до b по полу, высота y0..y1, лицом к inward. UV: u — метры вдоль стены / 10, v — высота / H.</summary>
        static GameObject Panel(string name, Transform parent, Vector3 a, Vector3 b, float y0, float y1, Vector3 inward, Material mat, float u0 = 0, bool collider = true)
        {
            var mesh = new Mesh { name = name };
            float len = Vector3.Distance(a, b);
            var v = new[] { a + Vector3.up * y0, b + Vector3.up * y0, b + Vector3.up * y1, a + Vector3.up * y1 };
            var uv = new[] { new Vector2(u0, y0 / H), new Vector2(u0 + len / 10f, y0 / H), new Vector2(u0 + len / 10f, y1 / H), new Vector2(u0, y1 / H) };
            Vector3 n = Vector3.Cross(b - a, Vector3.up).normalized;
            int[] tris = Vector3.Dot(n, inward) > 0 ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = MeshObject(name, parent, mesh, mat);
            if (collider)
            {
                var c = go.AddComponent<BoxCollider>();
                var center = (a + b) / 2f + Vector3.up * (y0 + y1) / 2f - inward.normalized * 0.15f;
                c.center = center;
                Vector3 along = (b - a).normalized;
                c.size = new Vector3(Mathf.Abs(along.x) * len + 0.3f * Mathf.Abs(inward.x) + 0.01f, y1 - y0, Mathf.Abs(along.z) * len + 0.3f * Mathf.Abs(inward.z) + 0.01f);
            }
            return go;
        }

        static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            EnsureFolder(GenMeshes);
            string path = $"{GenMeshes}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = Empty(name, parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        /// <summary>Горизонтальная плоскость (пол/потолок).</summary>
        static GameObject Flat(string name, Transform parent, float x0, float x1, float z0, float z1, float y, bool up, Material mat, float tile)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1) };
            mesh.uv = new[] { new Vector2(x0 / tile, z0 / tile), new Vector2(x1 / tile, z0 / tile), new Vector2(x1 / tile, z1 / tile), new Vector2(x0 / tile, z1 / tile) };
            mesh.triangles = up ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return MeshObject(name, parent, mesh, mat);
        }

        /// <summary>Заполнение стены над аркой: от внешней дуги до потолка.</summary>
        static GameObject ArchFill(string name, Transform parent, float z, float r, float yc, Material mat, float u0)
        {
            var mesh = new Mesh { name = name };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            int seg = 24;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * i / seg;
                float x = Mathf.Cos(a) * r, y = yc + Mathf.Sin(a) * r;
                verts.Add(new Vector3(x, y, z));
                verts.Add(new Vector3(x, H, z));
                uvs.Add(new Vector2(u0 + (x - XL) / 10f, y / H));
                uvs.Add(new Vector2(u0 + (x - XL) / 10f, 1));
            }
            for (int i = 0; i < seg; i++)
            {
                int k = i * 2;
                // нормаль смотрит в -Z (во двор)
                tris.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            // проверка направления нормали
            if (mesh.normals[0].z > 0) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateTangents();
            return MeshObject(name, parent, mesh, mat);
        }

        /// <summary>Мягкая радужная арка: полосы-полукольца с «ножками», как поролоновая арка в детской комнате.</summary>
        static GameObject RainbowArch(Transform parent, float z, Color[] colors)
        {
            var root = Empty("RainbowArch", parent);
            for (int b = 0; b < colors.Length; b++)
            {
                float r0 = ArchHalf + b * ArchBand, r1 = r0 + ArchBand;
                var mesh = new Mesh { name = "ArchBand" + b };
                var verts = new List<Vector3>();
                var tris = new List<int>();
                int seg = 28;
                const float depth = 0.36f;
                // профиль: прямоугольник (r0..r1) × (z-depth/2..z+depth/2), вытянутый по дуге и вниз ножками
                var path = new List<(Vector3 c, Vector3 outward)>();
                path.Add((new Vector3(ArchHalf + b * ArchBand + ArchBand / 2f, 0, 0) - new Vector3((r0 + r1) / 2f, 0, 0) + new Vector3((r0 + r1) / 2f, 0, 0), Vector3.right));
                for (int i = 0; i <= seg; i++)
                {
                    float a = Mathf.PI * i / seg;
                    path.Add((new Vector3(Mathf.Cos(a) * (r0 + r1) / 2f, ArchLeg + Mathf.Sin(a) * (r0 + r1) / 2f, 0), new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0)));
                }
                path.Add((new Vector3(-(r0 + r1) / 2f, 0, 0), Vector3.left));
                float hw = ArchBand / 2f * 0.96f;
                for (int i = 0; i < path.Count; i++)
                {
                    var (c, o) = path[i];
                    c.z = z;
                    // 4 угла сечения: скруглённость имитируем фаской
                    verts.Add(c - o * hw + Vector3.back * depth / 2f);
                    verts.Add(c + o * hw + Vector3.back * depth / 2f);
                    verts.Add(c + o * hw + Vector3.forward * depth / 2f);
                    verts.Add(c - o * hw + Vector3.forward * depth / 2f);
                }
                for (int i = 0; i < path.Count - 1; i++)
                {
                    int k = i * 4, n = k + 4;
                    for (int s = 0; s < 4; s++)
                    {
                        int a0 = k + s, a1 = k + (s + 1) % 4, b0 = n + s, b1 = n + (s + 1) % 4;
                        tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                    }
                }
                mesh.SetVertices(verts);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                // если нормали смотрят внутрь — разворачиваем
                if (Vector3.Dot(mesh.normals[1], verts[1] - (path[0].c + new Vector3(0, 0, z))) < 0) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
                mesh.RecalculateBounds();
                var mat = Mat("Arch" + b, colors[b], 0.35f);
                var go = MeshObject("ArchBand" + b, root.transform, mesh, mat);
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            }
            return root;
        }

        // ---------------- сцена ----------------

        public static void BuildScene()
        {
            _restyled.Clear();
            var kit = AssetDatabase.LoadAssetAtPath<WorldKit>(AssetsBuilder.Data + "/WorldKit.asset");
            // ссылки в ките могут указывать на старые копии после переимпорта — перечитываем префабы с диска
            T Pref<T>(string n) where T : Component => AssetDatabase.LoadAssetAtPath<GameObject>($"{AssetsBuilder.Prefabs}/{n}.prefab")?.GetComponent<T>();
            kit.llama = Pref<Pinata>("Pinata_Llama");
            kit.bigPinata = Pref<Pinata>("Pinata_Llama_Big");
            kit.candies = new[] { "Candy_Wrapped", "Candy_Lollipop", "Candy_Round", "Candy_Stick" }.Select(Pref<Candy>).Where(c => c).ToArray();
            EditorUtility.SetDirty(kit);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;

            var env = Empty("Pavilion", null).transform;
            var pav = env.gameObject.AddComponent<Pavilion>();
            var atmo = BuildPavilion(env, pav, kit, out var bigHook);

            var sys = Empty("Systems", null).transform;
            var game = sys.gameObject.AddComponent<Game>();
            sys.gameObject.AddComponent<Sfx>();
            sys.gameObject.AddComponent<HitStop>();
            BuildFx(sys);
            var echo = sys.gameObject.AddComponent<EchoMask>();
            var pool = Empty("Candy", sys).AddComponent<CandyPool>();
            pool.prefabs = kit.candies;

            var player = BuildPlayer(kit, out var fists, out var cam);
            var spawn = Empty("Spawn", null, Spawn);
            var house = BuildHouse(kit, out var mirrorSpot, out var bedSpot, out var sitSpot, out var sideCamSpot);
            var cake = BuildCake(kit);
            var mom = BuildMom(kit);
            var momDay = Empty("MomDaySpot", null, MomPos, new Vector3(0, 180 - 15, 0));
            var spots = BuildSpots(kit, env, bigHook);
            var stalker = BuildNightLlama(kit);
            var bedtime = BuildBedtime(sitSpot, sideCamSpot, mom, cam);
            BuildMirror(mirrorSpot);

            atmo.cam = cam;
            atmo.nightVolume = BuildVolumes(sys);

            game.balance = AssetDatabase.LoadAssetAtPath<Balance>(AssetsBuilder.Data + "/Balance.asset");
            game.kit = kit;
            game.sfx = AssetDatabase.LoadAssetAtPath<AudioBank>(AssetsBuilder.Data + "/AudioBank.asset");
            game.wishes = AssetsBuilder.LoadWishes();
            game.player = player;
            game.spawn = spawn.transform;
            game.fists = fists;
            game.candy = pool;
            game.spots = spots;
            game.cake = cake;
            game.mom = mom;
            game.momDaySpot = momDay.transform;
            game.house = house;
            game.stalker = stalker;
            game.pavilion = pav;
            game.atmosphere = atmo;
            game.echo = echo;
            game.bedtime = bedtime;

            BuildHorror(sys, env, game, player, cam, pool, atmo, kit);

            atmo.Set(0);
            pav.Apply();

            EnsureFolder(Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[HBA] сцена собрана: " + ScenePath);
        }

        // ---------------- павильон ----------------

        static Atmosphere BuildPavilion(Transform env, Pavilion pav, WorldKit kit, out Transform bigHook)
        {
            var wall = TexMat("Mural", "Mural_Wall.png", Vector2.one, 0.06f);
            var ceil = TexMat("Ceiling", "Mural_Ceiling.png", Vector2.one, 0.04f);
            var turf = TexMat("Turf", "Turf_Albedo.png", Vector2.one, 0.08f, "Turf_Normal.png");
            var trim = Mat("Skirting", new Color(0.24f, 0.55f, 0.27f), 0.2f);

            // пол: один большой газон, видимую часть ограничивают стены
            var floor = Flat("Turf", env, XL - 0.5f, XWide + 0.5f, ZB - 0.5f, GladeZ + 0.5f, 0, true, turf, 1.8f);
            var fc = floor.AddComponent<BoxCollider>();
            fc.center = new Vector3((XL + XWide) / 2f, -0.1f, (ZB + GladeZ) / 2f);
            fc.size = new Vector3(XWide - XL + 1, 0.2f, GladeZ - ZB + 1);
            floor.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var small = new List<GameObject>();
            var wide = new List<GameObject>();
            var noArch = new List<GameObject>();
            var arch = new List<GameObject>();

            // стены: левая, задняя (за домом), правая (две версии), дальняя (две версии)
            Panel("Wall_Left", env, new Vector3(XL, 0, ZB), new Vector3(XL, 0, ZF), 0, H, Vector3.right, wall, 0.3f);
            Panel("Wall_Back", env, new Vector3(XR, 0, ZB), new Vector3(XL, 0, ZB), 0, H, Vector3.forward, wall, 0.75f);
            small.Add(Panel("Wall_Right", env, new Vector3(XR, 0, ZF), new Vector3(XR, 0, ZB), 0, H, Vector3.left, wall, 0.55f));
            wide.Add(Panel("Wall_RightWide", env, new Vector3(XWide, 0, ZF), new Vector3(XWide, 0, ZB), 0, H, Vector3.left, wall, 0.55f));
            wide.Add(Panel("Wall_BackExt", env, new Vector3(XWide, 0, ZB), new Vector3(XR, 0, ZB), 0, H, Vector3.forward, wall, 0.35f));
            wide.Add(Panel("Wall_FrontExt", env, new Vector3(XR, 0, ZF), new Vector3(XWide, 0, ZF), 0, H, Vector3.back, wall, 0.2f + 1.2f));
            noArch.Add(Panel("Wall_Front", env, new Vector3(XL, 0, ZF), new Vector3(XR, 0, ZF), 0, H, Vector3.back, wall, 0.2f));
            // дальняя стена с аркой: две части по бокам и заполнение над дугой
            float outer = ArchHalf + ArchBand * 6;
            var fa = Empty("Wall_FrontArch", env);
            Panel("Wall_FrontArchL", fa.transform, new Vector3(XL, 0, ZF), new Vector3(-outer, 0, ZF), 0, H, Vector3.back, wall, 0.2f);
            Panel("Wall_FrontArchR", fa.transform, new Vector3(outer, 0, ZF), new Vector3(XR, 0, ZF), 0, H, Vector3.back, wall, 0.2f + (outer - XL) / 10f);
            Panel("Wall_FrontArchLegL", fa.transform, new Vector3(-outer, 0, ZF), new Vector3(-ArchHalf, 0, ZF), 0, ArchLeg, Vector3.back, wall, 0.2f + (-outer - XL) / 10f);
            Panel("Wall_FrontArchLegR", fa.transform, new Vector3(ArchHalf, 0, ZF), new Vector3(outer, 0, ZF), 0, ArchLeg, Vector3.back, wall, 0.2f + (ArchHalf - XL) / 10f);
            ArchFill("Wall_FrontArchTop", fa.transform, ZF, outer, ArchLeg, wall, 0.2f);
            RainbowArch(fa.transform, ZF, kit.fringe.Reverse().ToArray());
            arch.Add(fa);
            // поляна за аркой
            var glade = Empty("Glade", env);
            Panel("Glade_L", glade.transform, new Vector3(-GladeX, 0, ZF), new Vector3(-GladeX, 0, GladeZ), 0, H, Vector3.right, wall, 0.1f);
            Panel("Glade_R", glade.transform, new Vector3(GladeX, 0, GladeZ), new Vector3(GladeX, 0, ZF), 0, H, Vector3.left, wall, 0.6f);
            Panel("Glade_Back", glade.transform, new Vector3(-GladeX, 0, GladeZ), new Vector3(GladeX, 0, GladeZ), 0, H, Vector3.back, wall, 0.4f);
            Panel("Glade_FrontL", glade.transform, new Vector3(-GladeX, 0, ZF + 0.01f), new Vector3(-outer, 0, ZF + 0.01f), 0, H, Vector3.forward, wall, 0.1f, false);
            Panel("Glade_FrontR", glade.transform, new Vector3(outer, 0, ZF + 0.01f), new Vector3(GladeX, 0, ZF + 0.01f), 0, H, Vector3.forward, wall, 0.1f, false);
            Flat("Glade_Ceiling", glade.transform, -GladeX, GladeX, ZF, GladeZ, H, false, ceil, 4f);
            var hookGo = Empty("BigHook", glade.transform, BigHook);
            bigHook = hookGo.transform;
            NewLight("GladeLight", glade.transform, LightType.Point, new Vector3(0, 4.2f, 8f), new Color(1f, 0.95f, 0.85f), 4f, 9f);
            arch.Add(glade);

            // потолок (над всем двором, включая расширение)
            // потолок одной группой (в финале его снимают целиком) и с люком над двором:
            // крышка люка на месте, пока глаз не начнёт заглядывать (Unraveling)
            _ceilingAll = Empty("CeilingAll", env);
            var ca = _ceilingAll.transform;
            Flat("Ceiling", ca, XL, XR, ZB, HoleZ0, H, false, ceil, 4f);
            Flat("CeilingN", ca, XL, XR, HoleZ1, ZF, H, false, ceil, 4f);
            Flat("CeilingW", ca, XL, HoleX0, HoleZ0, HoleZ1, H, false, ceil, 4f);
            Flat("CeilingE", ca, HoleX1, XR, HoleZ0, HoleZ1, H, false, ceil, 4f);
            _ceilingCover = Flat("CeilingHoleCover", ca, HoleX0, HoleX1, HoleZ0, HoleZ1, H, false, ceil, 4f);
            wide.Add(Flat("CeilingExt", env, XR, XWide, ZB, ZF, H, false, ceil, 4f));
            // плинтус по низу стен — «где стена встречается с полом»
            foreach (var (a, b) in new[] { (new Vector3(XL, 0, ZB), new Vector3(XL, 0, ZF)), (new Vector3(XL, 0, ZB), new Vector3(XR, 0, ZB)) })
                Prim(PrimitiveType.Cube, env, (a + b) / 2f + Vector3.up * 0.04f, new Vector3(Mathf.Max(0.06f, Mathf.Abs(b.x - a.x)), 0.08f, Mathf.Max(0.06f, Mathf.Abs(b.z - a.z))), trim, default, false, "Skirting");

            // шов в газоне, где раньше была правая стена
            wide.Add(Prim(PrimitiveType.Cube, env, new Vector3(XR, 0.004f, (ZB + ZF) / 2f), new Vector3(0.035f, 0.008f, ZF - ZB), Mat("Seam", new Color(0.2f, 0.4f, 0.2f)), default, false, "TurfSeam"));
            // нарисованное дерево на правой стене (пока двор маленький)
            var treeMat = TexMat("MuralTree", "Mural_Tree.png", Vector2.one, 0.05f, null, true);
            var painted = Prim(PrimitiveType.Quad, env, new Vector3(XR - 0.02f, 1.9f, Tree2Pos.z), new Vector3(3.8f, 3.8f, 1), treeMat, new Vector3(0, 90, 0), false, "PaintedTree");
            painted.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            small.Add(painted);

            // светильники в потолке (как на рефе: квадратный плафон)
            var atmo = env.gameObject.AddComponent<Atmosphere>();
            var on = Mat("PanelOn", new Color(1f, 0.98f, 0.92f), 0.2f, new Color(3f, 2.9f, 2.6f));
            var off = Mat("PanelOff", new Color(0.35f, 0.38f, 0.5f), 0.2f);
            var panels = new List<Renderer>();
            var lights = new List<Light>();
            void PanelLight(Vector3 p, Transform parent, List<GameObject> group)
            {
                var g = Prim(PrimitiveType.Cube, parent, new Vector3(p.x, H - 0.02f, p.z), new Vector3(1.1f, 0.04f, 1.1f), on, default, false, "CeilingPanel");
                panels.Add(g.GetComponent<Renderer>());
                var l = NewLight("PanelLight", g.transform.parent, LightType.Point, new Vector3(p.x, H - 0.6f, p.z), new Color(1f, 0.96f, 0.9f), 3f, 9f);
                lights.Add(l);
                group?.Add(g);
                group?.Add(l.gameObject);
            }
            PanelLight(new Vector3(-2.5f, 0, 2.5f), env, null);
            PanelLight(new Vector3(2.5f, 0, 2.5f), env, null);
            PanelLight(new Vector3(0f, 0, -4.2f), env, null);
            PanelLight(new Vector3(8f, 0, 1f), env, wide);
            var top = NewLight("TopLight", env, LightType.Directional, Vector3.zero, new Color(1f, 0.97f, 0.9f), 1.25f, 0, new Vector3(68, 25, 0), true);
            top.shadowStrength = 0.6f;
            atmo.top = top;
            atmo.panelLights = lights.ToArray();
            atmo.panels = panels.ToArray();
            atmo.panelOn = on;
            atmo.panelOff = off;

            // объёмное дерево со второй ламой (после расширения)
            var tree2 = TreeObj(env, Tree2Pos, "Tree2");
            wide.Add(tree2);

            pav.smallYardOnly = small.ToArray();
            pav.wideYardOnly = wide.ToArray();
            pav.noArchOnly = noArch.ToArray();
            pav.archOnly = arch.ToArray();
            return atmo;
        }

        /// <summary>Дерево: ствол, ветка влево (к ламе). Модель повёрнута на 180°, чтобы ветка смотрела в −X.</summary>
        static GameObject TreeObj(Transform parent, Vector3 pos, string name)
        {
            GameObject t;
            if (Has("Tree")) { t = Model("Tree", parent, pos, 180); t.name = name; }
            else
            {
                t = Empty(name, parent, pos);
                var bark = Mat("Bark", new Color(0.6f, 0.36f, 0.2f));
                var leaf = Mat("Leaf", new Color(0.24f, 0.78f, 0.3f));
                Prim(PrimitiveType.Cylinder, t.transform, new Vector3(0, 1.6f, 0), new Vector3(0.45f, 1.6f, 0.45f), bark);
                Prim(PrimitiveType.Cylinder, t.transform, new Vector3(-0.75f, 2.45f, 0), new Vector3(0.2f, 0.75f, 0.2f), bark, new Vector3(0, 0, 90));
                Prim(PrimitiveType.Sphere, t.transform, new Vector3(0, 3.6f, 0), new Vector3(3f, 2.2f, 3f), leaf);
                Empty("HangPoint", t.transform, new Vector3(-1.5f, 2.35f, 0));
            }
            var col = t.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 1.5f, 0);
            col.radius = 0.3f;
            col.height = 3f;
            return t;
        }

        // ---------------- игрок ----------------

        static PlayerMotor BuildPlayer(WorldKit kit, out Fists fists, out Camera cam)
        {
            var root = new GameObject("Player");
            root.transform.position = Spawn;
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0, 0.875f, 0);
            cc.stepOffset = 0.3f;
            var motor = root.AddComponent<PlayerMotor>();
            motor.standHeight = 1.6f;
            motor.interactDistance = 2.4f;
            var head = Empty("Head", root.transform, new Vector3(0, 1.6f, 0)).transform;
            var shake = Empty("ShakePivot", head).AddComponent<CameraShake>();
            var camGo = Empty("Camera", shake.transform);
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 60f;
            cam.fieldOfView = 72f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.cullingMask = ~(1 << Mirror.ReflectionLayer);
            camGo.AddComponent<AudioListener>();
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality = AntialiasingQuality.High;
            motor.head = head;
            motor.cam = cam;

            fists = root.AddComponent<Fists>();
            fists.cam = camGo.transform;
            if (PsxFistViewBuilder.TryAttach(fists, camGo.transform)) return motor;
            var s1 = new List<GameObject>();
            var s2 = new List<GameObject>();
            var s3 = new List<GameObject>();
            if (Has("Hands"))
            {
                var hands = Model("Hands", camGo.transform, Vector3.zero);
                fists.left = FindDeep(hands.transform, "Arm_L");
                fists.right = FindDeep(hands.transform, "Arm_R");
                foreach (var side in new[] { "L", "R" })
                {
                    s1.Add(FindDeep(hands.transform, "Fringe1_" + side)?.gameObject);
                    s2.Add(FindDeep(hands.transform, "Fringe2_" + side)?.gameObject);
                    s3.Add(FindDeep(hands.transform, "Fringe3_" + side)?.gameObject);
                }
                fists.left.SetParent(camGo.transform, false);
                fists.right.SetParent(camGo.transform, false);
                Object.DestroyImmediate(hands);
            }
            else
            {
                fists.left = PrimArm(camGo.transform, "Arm_L");
                fists.right = PrimArm(camGo.transform, "Arm_R");
            }
            fists.stage1 = s1.Where(g => g).ToArray();
            fists.stage2 = s2.Where(g => g).ToArray();
            fists.stage3 = s3.Where(g => g).ToArray();
            foreach (var arm in new[] { fists.left, fists.right })
            {
                SetLayer(arm.gameObject, Mirror.FirstPersonLayer);
                foreach (var r in arm.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return motor;
        }

        static Transform PrimArm(Transform cam, string name)
        {
            var skin = Mat("Skin", new Color(0.97f, 0.8f, 0.68f), 0.3f);
            var arm = Empty(name, cam).transform;
            Prim(PrimitiveType.Capsule, arm, new Vector3(0, 0, 0.16f), new Vector3(0.07f, 0.15f, 0.07f), skin, new Vector3(90, 0, 0));
            Prim(PrimitiveType.Sphere, arm, new Vector3(0, 0, 0.34f), new Vector3(0.09f, 0.08f, 0.1f), skin);
            return arm;
        }

        // ---------------- дом ----------------

        static House BuildHouse(WorldKit kit, out Transform mirrorSpot, out Transform bedSpot, out Transform sitSpot, out Transform sideCamSpot)
        {
            GameObject h;
            if (Has("House")) h = Model("House", null, DoorPos);
            else
            {
                h = Empty("House", null, DoorPos);
                var w = Mat("HouseWall", new Color(0.96f, 0.88f, 0.74f));
                var shell = Empty("Shell", h.transform);
                Prim(PrimitiveType.Cube, shell.transform, new Vector3(-1.85f, 1.3f, -2.3f), new Vector3(1.5f, 2.6f, 0.2f), w, default, false);
                Prim(PrimitiveType.Cube, shell.transform, new Vector3(1.85f, 1.3f, -2.3f), new Vector3(1.5f, 2.6f, 0.2f), w, default, false);
                Prim(PrimitiveType.Cube, shell.transform, new Vector3(0, 2.4f, -2.3f), new Vector3(2.2f, 0.4f, 0.2f), w, default, false);
                var door = Empty("Door", h.transform, new Vector3(-0.52f, 0, 0));
                Prim(PrimitiveType.Cube, door.transform, new Vector3(0.52f, 1.07f, 0), new Vector3(1.04f, 2.14f, 0.06f), Mat("DoorWood", new Color(0.55f, 0.35f, 0.22f)));
            }
            h.name = "House";
            var house = h.AddComponent<House>();
            var shellT = FindDeep(h.transform, "Shell");
            if (shellT)
                foreach (var mf in shellT.GetComponentsInChildren<MeshFilter>())
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            house.door = FindDeep(h.transform, "Door");
            if (house.door)
            {
                var b = LocalBounds(house.door, house.door);
                var bc = house.door.gameObject.AddComponent<BoxCollider>();
                bc.center = b.center;
                bc.size = Vector3.Max(b.size, new Vector3(0.05f, 0.05f, 0.08f));
                house.doorBlocker = bc;
            }
            Transform Spot(string n, Vector3 fallback, float yaw)
            {
                var t = FindDeep(h.transform, n);
                return t ? t : Empty(n, h.transform, fallback, new Vector3(0, yaw, 0)).transform;
            }
            mirrorSpot = Spot("MirrorSpot", new Vector3(-2.1f, 0, -2.6f), 90);
            bedSpot = Spot("BedSpot", new Vector3(1.4f, 0, -3f), 0);
            sitSpot = Spot("SitSpot", new Vector3(0.9f, 0, -3f), -90);
            sideCamSpot = Spot("SideCamSpot", new Vector3(-0.6f, 1.3f, -1.2f), 150);
            house.momSpot = Spot("MomSpot", new Vector3(-0.3f, 0, -3.4f), 0);
            house.momLookAt = Empty("MomLookAt", h.transform, new Vector3(0, 0, -0.3f)).transform; // смотрит на дверь
            var ceilingLight = Spot("CeilingLightPoint", new Vector3(0, 2.3f, -2.5f), 0);
            var doorLight = Spot("DoorLightPoint", new Vector3(0, 2.2f, -0.4f), 0);

            // интерьер: объём комнаты по оболочке
            var hb = LocalBounds(h.transform, shellT ? shellT : h.transform);
            var interior = Empty("Interior", h.transform);
            interior.layer = 2;
            var ib = interior.AddComponent<BoxCollider>();
            ib.isTrigger = true;
            ib.center = new Vector3(hb.center.x, 1.2f, hb.center.z);
            ib.size = new Vector3(Mathf.Max(1, hb.size.x - 0.5f), 2.4f, Mathf.Max(1, hb.size.z - 0.5f));
            house.interior = ib;

            // свет: тёплая лампа в комнате и полоса света из двери на траву
            var warm = new Color(1f, 0.72f, 0.42f);
            var room = NewLight("RoomLight", ceilingLight, LightType.Point, Vector3.zero, warm, 2.2f, 6f, default, true);
            var spill = NewLight("DoorSpill", doorLight, LightType.Spot, Vector3.zero, warm, 6f, 9f);
            spill.transform.rotation = Quaternion.Euler(32, 0, 0);
            spill.spotAngle = 70;
            spill.innerSpotAngle = 35;
            spill.shadows = LightShadows.Soft;
            house.nightLights = new[] { room, spill };

            // кровать и кровать-интерактив
            GameObject bed = Has("Bed") ? Model("Bed", bedSpot, Vector3.zero) : Prim(PrimitiveType.Cube, bedSpot, new Vector3(0, 0.25f, 0), new Vector3(1f, 0.5f, 2f), Mat("Blanket", new Color(0.7f, 0.8f, 1f)));
            bed.name = "Bed";
            var bbox = LocalBounds(bed.transform, bed.transform);
            var bcol = bed.AddComponent<BoxCollider>();
            bcol.center = bbox.center;
            bcol.size = bbox.size;
            bed.AddComponent<BedSpot>();

            // зеркало
            GameObject mirror = Has("Mirror") ? Model("Mirror", mirrorSpot, Vector3.zero) : Empty("Mirror", mirrorSpot);
            mirror.name = "MirrorModel";
            var mb = LocalBounds(mirror.transform, mirror.transform);
            if (mb.size.sqrMagnitude > 0.01f)
            {
                var mc = mirror.AddComponent<BoxCollider>();
                mc.center = mb.center;
                mc.size = mb.size;
            }
            return house;
        }

        static void BuildMirror(Transform spot)
        {
            var model = FindDeep(spot, "MirrorModel");
            var glassT = model ? FindDeep(model, "Glass") : null;
            Vector3 center;
            Vector2 size = new(0.8f, 1.6f);
            if (glassT)
            {
                var b = LocalBounds(spot, glassT);
                center = spot.TransformPoint(b.center);
                size = new Vector2(Mathf.Max(b.size.x, b.size.z), b.size.y);
                glassT.gameObject.SetActive(false);
            }
            else center = spot.position + Vector3.up * 1.1f;
            var mm = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "MirrorGlass" };
            EnsureFolder(GenMats);
            AssetDatabase.DeleteAsset(GenMats + "/MirrorGlass.mat");
            AssetDatabase.CreateAsset(mm, GenMats + "/MirrorGlass.mat");
            mm.SetColor("_BaseColor", new Color(0.8f, 0.86f, 0.92f));
            // Quad виден со стороны -Z: его forward — в стену (против взгляда зеркала)
            var quad = Prim(PrimitiveType.Quad, spot, Vector3.zero, new Vector3(size.x, size.y, 1), mm, default, false, "GlassRT");
            quad.transform.position = center + spot.forward * 0.012f;
            quad.transform.rotation = Quaternion.LookRotation(-spot.forward, Vector3.up);
            quad.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var camGo = Empty("MirrorCam", spot);
            var mcam = camGo.AddComponent<Camera>();
            mcam.cullingMask = ~(1 << Mirror.FirstPersonLayer);
            mcam.clearFlags = CameraClearFlags.SolidColor;
            mcam.backgroundColor = new Color(0.05f, 0.05f, 0.08f);
            mcam.enabled = false;
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = false;
            urp.renderShadows = false;
            var mirror = spot.gameObject.AddComponent<Mirror>();
            mirror.glass = quad.transform;
            mirror.mirrorCam = mcam;
            mirror.glassSize = size;

            if (Has("Hero_Mirror"))
            {
                var fig = Model("Hero_Mirror", null, Vector3.zero);
                fig.name = "MirrorFigure";
                SetLayer(fig, Mirror.ReflectionLayer);
                fig.SetActive(false);
                mirror.reflection = fig.transform;
            }
        }

        // ---------------- торт, мама ----------------

        static BigCake BuildCake(WorldKit kit)
        {
            var root = Empty("BigCake", null, CakePos, new Vector3(0, 180, 0));
            var cake = root.AddComponent<BigCake>();
            Transform model = Has("BigCake") ? Model("BigCake", root.transform, Vector3.zero).transform : Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.45f, 0), new Vector3(1.5f, 0.45f, 1.5f), Mat("CakeBody", new Color(1f, 0.7f, 0.8f))).transform;
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.6f, 0);
            col.radius = 0.76f;
            col.height = 2.2f;
            var flameMat = kit.flame ? kit.flame : Mat("Flame", new Color(1f, 0.8f, 0.3f), 0.5f, new Color(4f, 2.4f, 0.6f));
            for (int i = 1; i <= 12; i++)
            {
                var slot = FindDeep(model, $"CandleSlot_{i:00}");
                if (!slot) slot = Empty($"CandleSlot_{i:00}", model, new Vector3(Mathf.Cos(i * 0.52f) * 0.31f, 0.88f, Mathf.Sin(i * 0.52f) * 0.31f)).transform;
                var c = new BigCake.Candle();
                GameObject candle = Has("BigCandle") ? Model("BigCandle", slot, Vector3.zero) : Prim(PrimitiveType.Cylinder, slot, new Vector3(0, 0.22f, 0), new Vector3(0.06f, 0.22f, 0.06f), Mat("Wax", Color.white));
                candle.transform.localRotation = Quaternion.identity;
                c.root = candle.transform;
                c.wax = FindDeep(candle.transform, "Wax") ?? candle.transform;
                var wick = FindDeep(candle.transform, "Wick");
                if (wick) wick.SetParent(c.wax, true);
                var fe = FindDeep(candle.transform, "Flame");
                c.height = fe ? fe.localPosition.y : 0.45f;
                var flame = Prim(PrimitiveType.Sphere, candle.transform, new Vector3(0, c.height + 0.02f, 0), new Vector3(0.045f, 0.08f, 0.045f), flameMat, default, false, "FlameFx");
                flame.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                c.flame = flame.transform;
                cake.candles.Add(c);
            }
            var glow = NewLight("CakeGlow", root.transform, LightType.Point, new Vector3(0, 1.5f, 0), new Color(1f, 0.75f, 0.4f), 1f, 3.5f);
            cake.glow = glow;
            cake.glowPerCandle = 0.45f;
            // красный шар — появляется вместе с первой купленной свечой
            var tie = FindDeep(model, "BalloonTie");
            if (Has("Balloon"))
            {
                var balloon = Model("Balloon", tie ? tie : root.transform, Vector3.zero, 0, 1.7f);
                balloon.name = "RedBalloon";
                var red = Mat("BalloonRed", new Color(0.93f, 0.12f, 0.16f), 0.75f);
                var body = FindDeep(balloon.transform, "BalloonBody");
                if (body) foreach (var r in body.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => red).ToArray();
                cake.balloon = balloon;
            }
            return cake;
        }

        static Mom BuildMom(WorldKit kit)
        {
            GameObject m;
            if (Has("Mom")) m = Model("Mom", null, MomPos, 165);
            else
            {
                m = Empty("Mom", null, MomPos, new Vector3(0, 165, 0));
                var dress = Mat("Dress", new Color(0.73f, 0.65f, 0.91f));
                Prim(PrimitiveType.Capsule, m.transform, new Vector3(0, 0.85f, 0), new Vector3(0.6f, 0.85f, 0.5f), dress);
                var head = Empty("Head", m.transform, new Vector3(0, 1.5f, 0));
                Prim(PrimitiveType.Sphere, head.transform, new Vector3(0, 0.18f, 0), Vector3.one * 0.34f, Mat("Skin", new Color(0.97f, 0.8f, 0.68f), 0.3f));
                Empty("Arm_L", m.transform, new Vector3(-0.22f, 1.45f, 0));
                Empty("Arm_R", m.transform, new Vector3(0.22f, 1.45f, 0));
                Empty("CakeHold", m.transform, new Vector3(0, 1.15f, 0.32f));
            }
            m.name = "Mom";
            var mom = m.AddComponent<Mom>();
            mom.head = FindDeep(m.transform, "Head");
            mom.armL = FindDeep(m.transform, "Arm_L");
            mom.armR = FindDeep(m.transform, "Arm_R");
            var col = m.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.9f, 0);
            col.radius = 0.32f;
            col.height = 1.85f;
            var hold = FindDeep(m.transform, "CakeHold") ?? m.transform;
            GameObject sc = Has("SmallCake") ? Model("SmallCake", hold, Vector3.zero) : Prim(PrimitiveType.Cylinder, hold, new Vector3(0, 0.06f, 0), new Vector3(0.28f, 0.06f, 0.28f), Mat("SmallCake", new Color(1f, 0.5f, 0.7f), 0.6f));
            sc.name = "SmallCake";
            mom.smallCake = sc;
            var fe = FindDeep(sc.transform, "Flame");
            var flameMat = kit.flame ? kit.flame : Mat("Flame", new Color(1f, 0.8f, 0.3f), 0.5f, new Color(4f, 2.4f, 0.6f));
            var flame = Prim(PrimitiveType.Sphere, fe ? fe : sc.transform, fe ? new Vector3(0, 0.015f, 0) : new Vector3(0, 0.25f, 0), new Vector3(0.03f, 0.055f, 0.03f), flameMat, default, false, "FlameFx");
            flame.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            NewLight("CandleLight", flame.transform, LightType.Point, Vector3.zero, new Color(1f, 0.7f, 0.35f), 0.8f, 2.5f);
            mom.smallCakeFlame = flame.transform;
            sc.SetActive(false);
            return mom;
        }

        // ---------------- пиньяты ----------------

        static PinataSpots BuildSpots(WorldKit kit, Transform env, Transform bigHook)
        {
            var go = Empty("PinataSpots", null);
            var spots = go.AddComponent<PinataSpots>();
            var tree = TreeObj(env, TreePos, "Tree");
            var hook1 = FindDeep(tree.transform, "HangPoint");
            var hook2 = FindDeep(env.Find("Tree2"), "HangPoint");
            Pinata Inst(Pinata prefab, string name)
            {
                var p = ((GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject)).GetComponent<Pinata>();
                p.name = name;
                p.transform.SetParent(go.transform, false);
                Restyle(p.gameObject);
                return p;
            }
            spots.spots.Add(new PinataSpots.Spot { name = "Ветка", hook = hook1, pinata = Inst(kit.llama, "Llama_Branch"), always = true, centerHeight = 1.3f });
            spots.spots.Add(new PinataSpots.Spot { name = "Второе дерево", hook = hook2, pinata = Inst(kit.llama, "Llama_Tree2"), always = false, unlock = WishKind.YardRight, centerHeight = 1.3f });
            spots.spots.Add(new PinataSpots.Spot { name = "Поляна", hook = bigHook, pinata = Inst(kit.bigPinata, "Llama_Big"), always = false, unlock = WishKind.Arch, centerHeight = 1.5f, big = true });
            spots.nightStart = Empty("NightStart", go.transform, new Vector3(0.5f, 0, 3.2f)).transform;
            return spots;
        }

        static NightLlama BuildNightLlama(WorldKit kit)
        {
            var root = Empty("NightLlama", null);
            var nl = root.AddComponent<NightLlama>();
            var body = Has("Pinata_Llama") ? Model("Pinata_Llama", root.transform, Vector3.zero) : Empty("Body", root.transform);
            foreach (var n in new[] { "Dmg1", "Dmg2", "Dmg3", "Pieces" })
            {
                var t = FindDeep(body.transform, n);
                if (t) Object.DestroyImmediate(t.gameObject);
            }
            nl.body = body.transform;
            var ropeGo = Empty("Rope", root.transform);
            var lr = ropeGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.widthMultiplier = 0.02f;
            lr.sharedMaterial = kit.rope;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            nl.rope = lr;
            var spot = NewLight("Spot", root.transform, LightType.Spot, Vector3.zero, new Color(0.95f, 0.97f, 1f), 30f, 9f);
            spot.spotAngle = 30;
            spot.innerSpotAngle = 12;
            spot.shadows = LightShadows.Soft;
            nl.spot = spot;
            // белый пучок: прозрачный конус от потолка до пола
            var cone = new Mesh { name = "Beam" };
            var cv = new List<Vector3> { Vector3.zero };
            var ct = new List<int>();
            const int segs = 24;
            for (int i = 0; i <= segs; i++) { float a = Mathf.PI * 2 * i / segs; cv.Add(new Vector3(Mathf.Cos(a), -1f, Mathf.Sin(a))); }
            for (int i = 1; i <= segs; i++) ct.AddRange(new[] { 0, i, i + 1, 0, i + 1, i });
            cone.SetVertices(cv);
            cone.SetTriangles(ct, 0);
            cone.RecalculateBounds();
            var beamMat = Glow("Beam", new Color(0.85f, 0.9f, 1f, 0.07f), true);
            var beam = MeshObject("NightBeam", root.transform, cone, beamMat);
            beam.isStatic = false;
            beam.transform.localScale = new Vector3(0.75f, H, 0.75f);
            beam.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            nl.beam = beam.transform;
            nl.ceiling = H;
            nl.anchorHeight = H + 1f;
            nl.ropeLength = 3.9f;
            root.SetActive(false);
            return nl;
        }

        // ---------------- сцена у кровати ----------------

        static Bedtime BuildBedtime(Transform sitSpot, Transform camSpot, Mom mom, Camera playerCam)
        {
            var go = Empty("Bedtime", null);
            var bt = go.AddComponent<Bedtime>();
            GameObject hero;
            if (Has("Hero_Sit")) hero = Model("Hero_Sit", null, sitSpot.position, sitSpot.eulerAngles.y);
            else
            {
                hero = Empty("Hero_Sit", null, sitSpot.position, new Vector3(0, sitSpot.eulerAngles.y, 0));
                Prim(PrimitiveType.Capsule, hero.transform, new Vector3(0, 0.9f, 0), new Vector3(0.45f, 0.5f, 0.35f), Mat("Shirt", new Color(0.75f, 0.88f, 0.96f)));
            }
            hero.transform.SetParent(go.transform, true);
            bt.hero = hero.transform;
            bt.fringeA = new[] { FindDeep(hero.transform, "FringeA")?.gameObject }.Where(g => g).ToArray();
            bt.fringeB = new[] { FindDeep(hero.transform, "FringeB")?.gameObject }.Where(g => g).ToArray();
            bt.fringeC = new[] { FindDeep(hero.transform, "FringeC")?.gameObject }.Where(g => g).ToArray();
            bt.heroHead = Empty("HeroHead", hero.transform, new Vector3(0, 1.26f, 0)).transform;
            var camGo = Empty("SideCam", go.transform);
            camGo.transform.SetPositionAndRotation(camSpot.position, camSpot.rotation);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = ~((1 << Mirror.ReflectionLayer) | (1 << Mirror.FirstPersonLayer));
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;
            bt.sideCam = cam;
            bt.playerCam = playerCam;
            bt.flame = mom.smallCakeFlame;
            return bt;
        }

        // ---------------- эффекты, пост ----------------

        static Fx BuildFx(Transform sys)
        {
            var fx = sys.gameObject.AddComponent<Fx>();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Particle.mat");
            fx.scraps = Particles(sys, "Scraps", mat, 1.1f, 0.035f, 0.07f, 1f, new Color(1f, 0.31f, 0.64f), new Color(0.25f, 0.72f, 0.94f), false);
            fx.confetti = Particles(sys, "Confetti", mat, 2.2f, 0.03f, 0.05f, 0.45f, new Color(1f, 0.82f, 0.25f), new Color(0.61f, 0.36f, 0.9f), false);
            fx.smoke = Particles(sys, "Smoke", mat, 1.6f, 0.06f, 0.16f, -0.06f, new Color(0.75f, 0.75f, 0.78f, 0.5f), new Color(0.6f, 0.6f, 0.65f, 0.35f), true);
            fx.sparks = Particles(sys, "Sparks", mat, 0.7f, 0.025f, 0.05f, 0.2f, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.6f, 0.25f), false);
            return fx;
        }

        static ParticleSystem Particles(Transform parent, string name, Material mat, float life, float sizeMin, float sizeMax, float gravity, Color a, Color b, bool grow)
        {
            var go = Empty(name, parent);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var em = ps.emission;
            em.rateOverTime = 0;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.05f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.drag = 1.5f;
            if (grow)
            {
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 1.6f));
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        /// <summary>День — «искусственно мультяшно мило»: сочные цвета, мягкое свечение. Ночь — синяя тень, виньетка, зерно.</summary>
        static Volume BuildVolumes(Transform sys)
        {
            EnsureFolder(Root + "/Settings");
            AssetDatabase.DeleteAsset(Root + "/Settings/DayProfile.asset");
            AssetDatabase.DeleteAsset(Root + "/Settings/NightProfile.asset");
            var day = LoadOrCreate<VolumeProfile>(Root + "/Settings/DayProfile.asset");
            Setup<Tonemapping>(day, t => { t.mode.Override(TonemappingMode.Neutral); });
            Setup<Bloom>(day, b => { b.intensity.Override(0.55f); b.threshold.Override(1.0f); b.scatter.Override(0.75f); });
            Setup<ColorAdjustments>(day, c => { c.saturation.Override(22f); c.contrast.Override(8f); c.postExposure.Override(0.15f); });
            Setup<Vignette>(day, v => { v.intensity.Override(0.2f); v.smoothness.Override(0.5f); });
            Setup<ShadowsMidtonesHighlights>(day, s => { s.shadows.Override(new Vector4(0.95f, 0.9f, 1.1f, 0)); });
            var night = LoadOrCreate<VolumeProfile>(Root + "/Settings/NightProfile.asset");
            Setup<ColorAdjustments>(night, c =>
            {
                c.saturation.Override(-10f);
                c.postExposure.Override(-0.1f);
                c.colorFilter.Override(new Color(0.8f, 0.85f, 1f));
                c.contrast.Override(14f);
            });
            Setup<Vignette>(night, v => { v.intensity.Override(0.45f); v.smoothness.Override(0.55f); v.color.Override(new Color(0.01f, 0f, 0.04f)); });
            Setup<FilmGrain>(night, f => { f.intensity.Override(0.3f); f.type.Override(FilmGrainLookup.Medium3); });
            EditorUtility.SetDirty(day);
            EditorUtility.SetDirty(night);

            var dv = Empty("DayVolume", sys).AddComponent<Volume>();
            dv.isGlobal = true;
            dv.sharedProfile = day;
            dv.priority = 0;
            var nv = Empty("NightVolume", sys).AddComponent<Volume>();
            nv.isGlobal = true;
            nv.sharedProfile = night;
            nv.priority = 1;
            nv.weight = 0;
            return nv;
        }

        static void Setup<T>(VolumeProfile p, System.Action<T> set) where T : VolumeComponent
        {
            if (!p.TryGet<T>(out var c))
            {
                c = p.Add<T>(true);
                AssetDatabase.AddObjectToAsset(c, p);
            }
            c.active = true;
            set(c);
            EditorUtility.SetDirty(c);
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static HBA.EditorTools.BuildKit;

namespace HBA.EditorTools
{
    /// <summary>Дворы за картонными стенами: барбекю, детская площадка, комната с небом. Плюс содержимое сарая.
    /// Доставляет их в готовую сцену Main. Прежние объекты не удаляет: старое расширение и поляна просто выключены.</summary>
    public static partial class SceneBuilder
    {
        // Двор с барбекю, площадка и небо идут цепочкой вправо и вперёд от главного двора.
        const float BX0 = 6.3f, BX1 = 16.3f;
        const float PX0 = 5.3f, PX1 = 17.3f, PZ0 = 5.8f, PZ1 = 17.3f;
        const float AxisX = 11.3f, SX0 = 0.3f, SX1 = 22.3f, SZ0 = 17.6f, SZ1 = 47f, SH = 16f;
        const float OpenH = 3.6f;

        [MenuItem("HBA/Поставить дворы за стенами (пересобрать только их)")]
        public static void InstallYardsMenu()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            InstallYards();
        }

        public static void InstallYards()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.isDirty) throw new System.InvalidOperationException("Сначала сохраните или отмените правки в открытой сцене");
            // Всегда с диска: после смены ветки в редакторе может висеть сцена прошлой ветки, и сохранение затёрло бы нынешнюю.
            AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
            scene = EditorSceneManager.OpenScene(ScenePath);
            var game = Object.FindFirstObjectByType<Game>();
            if (!game) throw new System.InvalidOperationException("В сцене Main нет объекта Game");
            _restyled.Clear();
            _balloon = 0;
            KeepExisting = true;
            try
            {
                ImportYardAssets();
                AddYards(game);
                AddShedStory(game);
                foreach (var o in new Object[] { game, game.pavilion, game.spots, game.atmosphere }) EditorUtility.SetDirty(o);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("Сцена Main не сохранилась");
            }
            finally { KeepExisting = false; }
            Debug.Log("[HBA] дворы за стенами на месте");
        }

        static readonly string[] PaintedToys = { "Mascot_Bunny", "Mascot_Bear", "Mascot_Cat", "StoryChair" };

        /// <summary>Рисованные текстуры игрушек и стула; в сарае лежит та же бита, что потом в руке.</summary>
        public static void PaintStory(Transform story)
        {
            foreach (var n in PaintedToys)
            {
                var m = TexMat(n + "Paint", n + "Paint.png", Vector2.one, 0f);
                var toy = FindDeep(story, n);
                if (!toy) throw new System.InvalidOperationException("В сарае нет " + n);
                foreach (var r in toy.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterials = new[] { m }; EditorUtility.SetDirty(r); }
            }
            const string res = "Assets/_Game/Resources/HBA/";
            var wood = Mat("WoodenBatPaint", Color.white, 0f);
            wood.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(res + "WoodenBatWood.png"));
            EditorUtility.SetDirty(wood);
            var bat = FindDeep(story, "BatPickup");
            for (int i = bat.childCount - 1; i >= 0; i--) Object.DestroyImmediate(bat.GetChild(i).gameObject);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(res + "WoodenBat.fbx"), bat);
            go.transform.localScale *= 1.25f;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = new[] { wood };
            StripColliders(go);
        }

        static readonly string[] BreakableModels = { "Grill", "PicnicTable", "Parasol", "LawnChair", "PartyFood", "Cooler", "Seesaw", "SpringRider", "GiftBox", "Balloon" };

        static void ImportYardAssets()
        {
            foreach (var n in new[] { "Mural_WallBBQ", "Mural_WallPlay", "Mural_WallSky", "Mural_CeilingBBQ", "Mural_CeilingPlay", "Cardboard" })
            {
                var ti = AssetImporter.GetAtPath($"{Tex}/{n}.png") as TextureImporter;
                if (ti == null) throw new System.InvalidOperationException("Нет текстуры " + n);
                bool wall = n.StartsWith("Mural_Wall");
                if (ti.wrapModeV == TextureWrapMode.Clamp == wall && ti.anisoLevel == 8) continue;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = wall ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.anisoLevel = 8;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            // Ломаемые предметы делятся на детали во время игры: их меши должны читаться в сборке.
            foreach (var n in BreakableModels)
            {
                var mi = AssetImporter.GetAtPath($"{Models}/{n}.fbx") as ModelImporter;
                if (mi && !mi.isReadable) { mi.isReadable = true; mi.SaveAndReimport(); }
            }
        }

        static Material BothSides(Material m) { m.SetFloat("_Cull", 0); EditorUtility.SetDirty(m); return m; }

        /// <summary>Стена с прямоугольным проёмом. from и to — метры от a.</summary>
        static void WallWithHole(string name, Transform parent, Vector3 a, Vector3 b, Vector3 inward, Material mat, float u0, float from, float to, float top)
        {
            Vector3 d = (b - a).normalized;
            float len = Vector3.Distance(a, b);
            if (from > 0.01f) Panel(name + "_A", parent, a, a + d * from, 0, H, inward, mat, u0);
            if (to < len - 0.01f) Panel(name + "_B", parent, a + d * to, b, 0, H, inward, mat, u0 + to / 10f);
            Panel(name + "_Top", parent, a + d * from, a + d * to, top, H, inward, mat, u0 + from / 10f);
        }

        /// <summary>Ломаемый лист в проёме и картонные откосы толщины стены.</summary>
        static BreakableWall Hole(string name, Transform parent, Vector3 a, Vector3 b, Vector3 inward, Material mural, float u0, float from, float to, float gap, bool signAtStart)
        {
            Vector3 d = (b - a).normalized;
            Vector3 c = a + d * (from + to) / 2f;
            var go = Empty(name, parent);
            go.transform.localPosition = c;
            go.transform.localRotation = Quaternion.LookRotation(inward);
            var w = go.AddComponent<BreakableWall>();
            w.width = to - from;
            w.height = OpenH;
            w.mural = mural;
            w.cardboard = CardboardMat();
            w.crackDark = Mat("CrackDark", new Color(0.13f, 0.065f, 0.06f), 0f);
            w.crackPaper = Mat("CrackPaper", new Color(0.93f, 0.80f, 0.62f), 0f);
            w.wood = Mat("LathWood", new Color(0.80f, 0.58f, 0.36f), 0.1f);
            w.uvOrigin = new Vector2(u0 + (from + to) / 20f, 0);
            w.uvPerMeter = 0.1f * Mathf.Sign(Vector3.Dot(go.transform.right, d));
            w.uvPerHeight = 1f / H;

            var card = CardboardMat();
            float half = w.width / 2f, t = 0.05f;
            Prim(PrimitiveType.Cube, go.transform, new Vector3(-half - t / 2f, OpenH / 2f, -gap / 2f), new Vector3(t, OpenH, gap - 0.02f), card, name: "Jamb");
            Prim(PrimitiveType.Cube, go.transform, new Vector3(half + t / 2f, OpenH / 2f, -gap / 2f), new Vector3(t, OpenH, gap - 0.02f), card, name: "Jamb");
            Prim(PrimitiveType.Cube, go.transform, new Vector3(0, OpenH + t / 2f, -gap / 2f), new Vector3(w.width + t * 2f, t, gap - 0.02f), card, name: "Jamb");

            // Рисунок с требованием рядом с листом.
            float side = Vector3.Dot(go.transform.right, d) > 0 == signAtStart ? -1f : 1f;
            var holder = Empty("SignHolder", go.transform, new Vector3(side * (half + 0.75f), 1.75f, 0.03f), new Vector3(0, 180, 0));
            w.signMaterial = Mat("WallSign", Color.white, 0f);
            var quad = Prim(PrimitiveType.Quad, holder.transform, Vector3.zero, Vector3.one, w.signMaterial, name: "Sign");
            w.sign = quad.GetComponent<Renderer>();
            return w;
        }

        static void Need(BreakableWall w, int id, WishKind need, int level, WishKind opens, int perStage, int reward, string hint, params GameObject[] behind)
        {
            w.id = id;
            w.need = need;
            w.needLevel = level;
            w.opens = opens;
            w.hitsPerStage = perStage;
            w.reward = reward;
            w.weakHint = hint;
            w.behind = behind;
            float h = 0.46f;
            w.sign.transform.localScale = new Vector3(h * (level * 140 + 40) / 160f, h, 1);
        }

        static Material CardboardMat() => BothSides(TexMat("Cardboard", "Cardboard.png", new Vector2(1.6f, 1.6f), 0f));

        static Vector3 V(float x, float y, float z) => new(x, y, z);

        static void AddYards(Game game)
        {
            var pav = game.pavilion;
            var env = pav.transform;
            var old = env.Find("Yards");
            var tree2 = FindDeep(env, "Tree2");
            if (old)
            {
                if (tree2 && tree2.IsChildOf(old)) tree2.SetParent(env, true);
                Object.DestroyImmediate(old.gameObject);
            }
            // Прежние расширения больше не включаются.
            var retired = new List<GameObject>();
            foreach (var arr in new[] { pav.wideYardOnly, pav.archOnly }) if (arr != null) retired.AddRange(arr.Where(o => o && o.transform != tree2));
            foreach (var o in retired) o.SetActive(false);
            pav.smallYardOnly = pav.wideYardOnly = pav.noArchOnly = pav.archOnly = new GameObject[0];
            env.Find("Wall_Front").gameObject.SetActive(true);

            var root = Empty("Yards", env).transform;
            var bbq = Empty("Yard_BBQ", root).transform;
            var play = Empty("Yard_Play", root).transform;
            var sky = Empty("Yard_Sky", root).transform;

            var mural = AssetDatabase.LoadAssetAtPath<Material>($"{GenMats}/Mural.mat");
            var muralB = BothSides(TexMat("MuralBBQ", "Mural_WallBBQ.png", Vector2.one, 0f));
            var muralP = BothSides(TexMat("MuralPlay", "Mural_WallPlay.png", Vector2.one, 0f));
            var muralS = BothSides(TexMat("MuralSky", "Mural_WallSky.png", Vector2.one, 0f));
            var ceilB = BothSides(TexMat("CeilingBBQ", "Mural_CeilingBBQ.png", Vector2.one, 0f));
            var ceilP = BothSides(TexMat("CeilingPlay", "Mural_CeilingPlay.png", Vector2.one, 0f));
            var turf = env.Find("Turf").GetComponent<Renderer>().sharedMaterial;
            const float tile = 1.8f;

            // ---------- главный двор: в правой стене теперь лист картона ----------
            var wall = env.Find("Wall_Right");
            var m = wall.GetComponent<MeshFilter>().sharedMesh;
            Vector3 a = env.InverseTransformPoint(wall.TransformPoint(m.vertices[0])), b = env.InverseTransformPoint(wall.TransformPoint(m.vertices[1]));
            // Дворы размечены для стены x = 6 и фасада z = 5.5; настоящий двор мог быть подвинут руками.
            Vector3 shift = V(a.x - 6f, 0, a.z - ZF);
            bbq.localPosition = play.localPosition = sky.localPosition = shift;
            float turfEdge = env.InverseTransformPoint(env.Find("Turf").GetComponent<Renderer>().bounds.max).x - shift.x;
            float u0 = m.uv[0].x;
            wall.gameObject.SetActive(false);
            float o0 = 5.5f - 3.7f, o1 = 5.5f + 0.9f; // z 3.7 .. −0.9
            WallWithHole("TY_MainRight", root, a, b, Vector3.left, mural, u0, o0, o1, OpenH);
            var w0 = Hole("CardboardWall_1", root, a, b, Vector3.left, mural, u0, o0, o1, 0.3f, false);

            // ---------- двор с барбекю ----------
            WallWithHole("TY_BBQ_Left", bbq, V(BX0, 0, ZF), V(BX0, 0, ZB), Vector3.right, muralB, 0.1f, o0, o1, OpenH);
            Panel("TY_BBQ_Right", bbq, V(BX1, 0, ZF), V(BX1, 0, ZB), 0, H, Vector3.left, muralB, 1.0f);
            Panel("TY_BBQ_Back", bbq, V(BX0, 0, ZB), V(BX1, 0, ZB), 0, H, Vector3.forward, muralB, 0.45f);
            Vector3 fa = V(BX0, 0, ZF), fb = V(BX1, 0, ZF);
            float f0 = AxisX - 2.1f - BX0, f1 = AxisX + 2.1f - BX0;
            WallWithHole("TY_BBQ_Front", bbq, fa, fb, Vector3.back, muralB, 0f, f0, f1, OpenH);
            var w1 = Hole("CardboardWall_2", bbq, fa, fb, Vector3.back, muralB, 0f, f0, f1, 0.3f, true);
            Flat("TY_BBQ_Ceiling", bbq, BX0, BX1, ZB, ZF, H, false, ceilB, 4f);
            Ground("TY_BBQ_Turf", bbq, turfEdge, 17.6f, -7.1f, 10.7f, turf, tile);

            // ---------- площадка ----------
            float g0 = AxisX - 2.1f - PX0, g1 = AxisX + 2.1f - PX0;
            WallWithHole("TY_Play_Back", play, V(PX0, 0, PZ0), V(PX1, 0, PZ0), Vector3.forward, muralP, 0.2f, g0, g1, OpenH);
            Panel("TY_Play_Left", play, V(PX0, 0, PZ0), V(PX0, 0, PZ1), 0, H, Vector3.right, muralP, 0.35f);
            Panel("TY_Play_Right", play, V(PX1, 0, PZ0), V(PX1, 0, PZ1), 0, H, Vector3.left, muralP, 0.7f);
            Vector3 pa = V(PX0, 0, PZ1), pb = V(PX1, 0, PZ1);
            float s0 = AxisX - 1.8f - PX0, s1 = AxisX + 1.8f - PX0;
            WallWithHole("TY_Play_Front", play, pa, pb, Vector3.back, muralP, 0.05f, s0, s1, OpenH);
            var w2 = Hole("CardboardWall_3", play, pa, pb, Vector3.back, muralP, 0.05f, s0, s1, 0.3f, true);
            Flat("TY_Play_Ceiling", play, PX0, PX1, PZ0, PZ1, H, false, ceilP, 4f);
            Ground("TY_Play_Turf", play, 4.6f, 17.6f, 10.7f, 17.61f, turf, tile);

            // ---------- небо ----------
            SkyWalls(sky, muralS);
            Ground("TY_Sky_Path", sky, AxisX - 0.95f, AxisX + 0.95f, 17.61f, 27.2f, turf, tile, 0.012f);

            Need(w0, 0, WishKind.Strength, 2, WishKind.YardRight, 3, 14, "Стена только дрогнула. Нужны кулаки покрепче.", bbq.gameObject);
            Need(w1, 1, WishKind.Bat, 1, WishKind.Arch, 3, 24, "Кулаками не взять. Нужно что-то потяжелее.", play.gameObject);
            Need(w2, 2, WishKind.Bat, 3, WishKind.Candle, 4, 40, "Почти. Бите не хватает веса.", sky.gameObject);
            pav.walls = new[] { w0, w1, w2 };

            var lights = game.atmosphere.panelLights.Where(l => l && l.transform.parent == env).ToList();
            var panels = game.atmosphere.panels.Where(r => r && r.transform.parent == env).ToList();
            void Lamp(Transform p, float x, float z, bool plate, float y = H)
            {
                if (plate) panels.Add(Prim(PrimitiveType.Cube, p, V(x, y - 0.02f, z), V(1.1f, 0.04f, 1.1f), game.atmosphere.panelOn, name: "CeilingPanel").GetComponent<Renderer>());
                lights.Add(NewLight("PanelLight", p, LightType.Point, V(x, y - 0.6f, z), new Color(1f, 0.96f, 0.88f), game.atmosphere.panelIntensity, plate ? 9f : 20f));
            }
            Lamp(bbq, 11.3f, 2.4f, true);
            Lamp(bbq, 11.3f, -3.6f, true);
            Lamp(play, 8.4f, 11.5f, true);
            Lamp(play, 14.2f, 11.5f, true);
            Lamp(sky, AxisX, 26f, false, 9f);
            Lamp(sky, AxisX, 38f, false, 9f);
            game.atmosphere.panelLights = lights.ToArray();
            game.atmosphere.panels = panels.ToArray();

            var props = new List<Breakable>();
            FurnishBBQ(bbq, props, tree2);
            FurnishPlay(play, props);
            FurnishSky(sky);
            pav.props = props.ToArray();

            // ---------- пиньяты ----------
            var hook = Empty("BigHook2", play, V(AxisX, H - 0.05f, 12.6f), new Vector3(0, 0, 0)).transform;
            foreach (var s in game.spots.spots)
                if (s.big) s.hook = hook;

            // До первой стены новых дворов не видно и не слышно.
            foreach (var y in new[] { bbq, play, sky }) y.gameObject.SetActive(false);
        }

        static void Ground(string name, Transform parent, float x0, float x1, float z0, float z1, Material mat, float tile, float y = 0f)
        {
            var go = Flat(name, parent, x0, x1, z0, z1, y, true, mat, tile);
            var c = go.AddComponent<BoxCollider>();
            c.center = new Vector3((x0 + x1) / 2f, y - 0.1f, (z0 + z1) / 2f);
            c.size = new Vector3(x1 - x0, 0.2f, z1 - z0);
        }

        /// <summary>Бесшовная комната: стены, пол и потолок одного неба, без углов на стыках цвета.</summary>
        static void SkyWalls(Transform parent, Material mat)
        {
            float w = 36f;
            void Side(string n, Vector3 a, Vector3 b, Vector3 inward, float u, float y0 = 0f, float cut0 = 0, float cut1 = 0)
            {
                var go = Panel(n, parent, a, b, y0, SH, inward, mat, 0);
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                float len = Vector3.Distance(a, b);
                mesh.uv = new[] { new Vector2(u, y0 / SH), new Vector2(u + len / w, y0 / SH), new Vector2(u + len / w, 1), new Vector2(u, 1) };
                EditorUtility.SetDirty(mesh);
            }
            Side("TY_Sky_L", V(SX0, 0, SZ0), V(SX0, 0, SZ1), Vector3.right, 0.1f);
            Side("TY_Sky_F", V(SX0, 0, SZ1), V(SX1, 0, SZ1), Vector3.back, 0.1f + (SZ1 - SZ0) / w);
            Side("TY_Sky_R", V(SX1, 0, SZ1), V(SX1, 0, SZ0), Vector3.left, 0.1f + (SZ1 - SZ0 + SX1 - SX0) / w);
            Side("TY_Sky_B0", V(SX0, 0, SZ0), V(AxisX - 1.8f, 0, SZ0), Vector3.forward, 0.4f);
            Side("TY_Sky_B1", V(AxisX + 1.8f, 0, SZ0), V(SX1, 0, SZ0), Vector3.forward, 0.8f);
            Side("TY_Sky_B2", V(AxisX - 1.8f, 0, SZ0), V(AxisX + 1.8f, 0, SZ0), Vector3.forward, 0.6f, OpenH);
            foreach (bool floor in new[] { true, false })
            {
                var go = Flat(floor ? "TY_Sky_Floor" : "TY_Sky_Ceiling", parent, SX0, SX1, SZ0, SZ1, floor ? 0f : SH, floor, mat, 1f);
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                mesh.uv = Enumerable.Repeat(new Vector2(0.03f, floor ? 0.004f : 0.998f), 4).ToArray();
                EditorUtility.SetDirty(mesh);
                if (!floor) continue;
                var c = go.AddComponent<BoxCollider>();
                c.center = V((SX0 + SX1) / 2f, -0.1f, (SZ0 + SZ1) / 2f);
                c.size = V(SX1 - SX0, 0.2f, SZ1 - SZ0);
            }
        }

        // ---------------- предметы ----------------

        static BoxCollider BoundsBox(GameObject go, Transform of = null, float shrink = 1f)
        {
            var b = LocalBounds(go.transform, of ? of : go.transform);
            var c = go.AddComponent<BoxCollider>();
            c.center = b.center;
            c.size = b.size * shrink;
            return c;
        }

        static void MeshCols(GameObject go)
        {
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
                if (!f.GetComponent<Collider>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        }

        static Breakable Toy(List<Breakable> list, string model, Transform parent, Vector3 pos, float yaw, int hits, int candy, bool hard = true, float scale = 1f)
        {
            var go = Model(model, parent, pos, yaw, scale);
            go.name = model;
            BoundsBox(go);
            var b = go.AddComponent<Breakable>();
            b.hits = hits;
            b.candy = candy;
            b.hard = hard;
            list.Add(b);
            return b;
        }

        static void FurnishBBQ(Transform p, List<Breakable> list, Transform tree2)
        {
            Vector3 table = V(12.6f, 0, 0.9f);
            var t = Toy(list, "PicnicTable", p, table, 78, 6, 10);
            var par = Toy(list, "Parasol", p, table, 20, 3, 4);
            // Удары и шаги должны встречать стойку зонта, а не весь купол.
            var pc = par.GetComponent<BoxCollider>();
            pc.center = V(0, 1.25f, 0);
            pc.size = V(0.12f, 2.5f, 0.12f);
            var food = Toy(list, "PartyFood", p, table + V(0.18f, 0.755f, -0.45f), 70, 1, 4, false);
            t.carries = new[] { par, food };

            var grill = Toy(list, "Grill", p, V(14.9f, 0, 2.9f), 235, 4, 6);
            FindDeep(grill.transform, "Lid").localRotation *= Quaternion.Euler(-68f, 0, 0);
            var smoke = Empty("Smoke", grill.transform, V(0, 0.95f, 0)).AddComponent<GrillSmoke>();
            smoke.body = grill.GetComponentInChildren<Renderer>();
            Toy(list, "LawnChair", p, V(9.6f, 0, -1.6f), 55, 2, 3);
            Toy(list, "LawnChair", p, V(10.8f, 0, -2.7f), 20, 2, 3);
            Toy(list, "LawnChair", p, V(14.6f, 0, -1.3f), -80, 2, 3);
            Toy(list, "Cooler", p, V(9.3f, 0, 3.6f), 140, 3, 5);
            Toy(list, "GiftBox", p, V(8.2f, 0, -4.6f), 15, 1, 3, false, 2.2f);
            Toy(list, "GiftBox", p, V(8.9f, 0, -5.1f), 50, 1, 3, false, 1.6f);
            Toy(list, "GiftBox", p, V(7.6f, 0, -5.3f), -20, 1, 4, false, 2.8f);

            Balloons(list, p, V(8.9f, 0, -4.4f), 3);
            Balloons(list, p, V(15.7f, 0, 0.6f), 2);

            if (tree2)
            {
                tree2.SetParent(p, true);
                tree2.localPosition = V(14.3f, 0, -4.3f);
                tree2.gameObject.SetActive(true);
            }

            // Дуделка на столе, со стороны входа.
            var horn = Empty("PartyHorn", p, table + V(-0.42f, 0.80f, 0.15f), new Vector3(0, -60, 0));
            var hm = Model("ToyHorn", horn.transform, Vector3.zero, 0, 1.25f);
            var ph = horn.AddComponent<PartyHorn>();
            ph.model = hm;
            var hc = horn.AddComponent<SphereCollider>();
            hc.radius = 0.24f;
            hc.isTrigger = false;
        }

        static int _balloon;
        static readonly Color[] BalloonColors = { new(1f, 0.30f, 0.32f), new(1f, 0.78f, 0.16f), new(0.20f, 0.66f, 1f), new(0.72f, 0.40f, 1f), new(0.30f, 0.84f, 0.42f) };
        static bool IsRed(Color c) => c.r > 0.5f && c.g < 0.45f * c.r && c.b < 0.6f * c.r;

        static void Balloons(List<Breakable> list, Transform p, Vector3 at, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var b = Toy(list, "Balloon", p, at + V(0.34f * (i - 1), 0, 0.22f * (i % 2)), i * 70f, 1, 1, false, 1.55f + 0.22f * (i % 2));
                b.pops = true;
                // Красный пластик модели — в свой цвет, остальное (узел, лента) как есть.
                var paint = Mat("BalloonPaint" + _balloon % BalloonColors.Length, BalloonColors[_balloon % BalloonColors.Length], 0.55f);
                _balloon++;
                foreach (var r in b.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = r.sharedMaterials.Select(q => q && q.HasProperty("_BaseColor") && IsRed(q.GetColor("_BaseColor")) ? paint : q).ToArray();
            }
        }

        static void FurnishPlay(Transform p, List<Breakable> list)
        {
            var swing = Model("SwingSet", p, V(7.5f, 0, 12.4f), 90);
            foreach (float x in new[] { -1.15f, 1.15f })
            {
                var c = swing.AddComponent<BoxCollider>();
                c.center = V(x, 1.1f, 0);
                c.size = V(0.14f, 2.2f, 1.2f);
            }
            foreach (var n in new[] { "Seat_L", "Seat_R" })
            {
                var seat = FindDeep(swing.transform, n).gameObject;
                BoundsBox(seat);
                var s = seat.AddComponent<Springy>();
                s.stiffness = 4.6f;
                s.damping = 0.22f;
                s.maxAngle = 62f;
                s.idleDay = n == "Seat_L" ? 0.8f : 7f;
                s.idleNight = n == "Seat_L" ? 2f : 17f;
                s.push = 110f;
            }

            var slide = Model("Slide", p, V(15.4f, 0, 13.4f), 205);
            MeshCols(slide);
            var saw = Model("Seesaw", p, V(8.2f, 0, 8.4f), 25);
            BoundsBox(saw, saw.transform, 0.55f);
            var plank = FindDeep(saw.transform, "Plank").gameObject;
            BoundsBox(plank);
            plank.transform.localRotation *= Quaternion.Euler(0, 0, 14f);
            var sp = plank.AddComponent<Springy>();
            sp.axis = Vector3.forward;
            sp.maxAngle = 11f; sp.stiffness = 14f; sp.damping = 1.6f; sp.idleDay = 0.8f; sp.idleNight = 5f; sp.push = 45f;

            MeshCols(Model("Sandbox", p, V(14.8f, 0, 8.3f), 8));
            foreach (var (pos, yaw) in new[] { (V(9.7f, 0, 10.6f), 145f), (V(13.1f, 0, 10.9f), 215f) })
            {
                var r = Model("SpringRider", p, pos, yaw);
                var body = FindDeep(r.transform, "Body").gameObject;
                BoundsBox(body);
                var s = body.AddComponent<Springy>();
                s.maxAngle = 20f; s.stiffness = 60f; s.damping = 2.2f; s.idleDay = 0.8f; s.idleNight = 3.5f; s.push = 120f; s.creaks = false;
            }
            MeshCols(Model("PlayHouse", p, V(6.9f, 0, 15.7f), 135));
            Balloons(list, p, V(6.4f, 0, 7.0f), 3);
            Toy(list, "GiftBox", p, V(16.4f, 0, 6.7f), 30, 1, 4, false, 2.6f);
            Toy(list, "GiftBox", p, V(15.8f, 0, 16.4f), 10, 1, 4, false, 2.2f);
            Toy(list, "LawnChair", p, V(16.4f, 0, 10.2f), -100, 2, 3);
        }

        static void FurnishSky(Transform p)
        {
            Vector3 foot = V(AxisX, 0, 27f);
            var stairs = Model("SkyStairs", p, foot, 180);
            var b = LocalBounds(p, stairs.transform);
            float run = b.size.z, rise = b.size.y;
            // Подъём — ровный пандус под ступенями, наверху площадка.
            var ramp = Empty("Ramp", p, foot + V(0, rise / 2f, run / 2f), new Vector3(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0, 0));
            var rc = ramp.AddComponent<BoxCollider>();
            rc.size = V(1.1f, 0.12f, Mathf.Sqrt(run * run + rise * rise));
            rc.center = V(0, 0.02f, 0);
            float top = rise, z = foot.z + run;
            var white = Mat("SkyStep", new Color(0.97f, 0.96f, 0.94f), 0.1f);
            Prim(PrimitiveType.Cube, p, V(AxisX, top - 0.08f, z + 0.65f), V(1.5f, 0.16f, 1.4f), white, collider: true, name: "Landing");
            var door = Model("SkyDoor", p, V(AxisX, top, z + 1.05f), 180, 1.05f);
            Empty("Stop", p, V(AxisX, top + 1f, z + 1.4f)).AddComponent<BoxCollider>().size = V(1.6f, 2.4f, 0.1f);

            var fig = Model("TallFigure", p, V(17.2f, 0, 43f), 180, 1.15f);
            var tf = fig.AddComponent<TallFigure>();
            tf.body = FindDeep(fig.transform, "Body");
            tf.armL = FindDeep(fig.transform, "Arm_L");
            tf.armR = FindDeep(fig.transform, "Arm_R");
            tf.hat = FindDeep(fig.transform, "Hat");
            var room = p.gameObject.AddComponent<SkyRoom>();
            room.leaf = FindDeep(door.transform, "Leaf");
            room.doorPoint = Empty("DoorPoint", p, V(AxisX, top, z + 1.05f)).transform;
            room.figure = tf;
            room.figureSpot = Empty("FigureSpot", p, V(17.2f, 0, 43f)).transform;
            fig.SetActive(false);
        }

        // ---------------- сарай ----------------

        static void AddShedStory(Game game)
        {
            var shed = game.gameObject.scene.GetRootGameObjects().FirstOrDefault(x => x.name == "GardenShed");
            if (!shed) throw new System.InvalidOperationException("В сцене нет GardenShed");
            foreach (var n in new[] { "ShedStory", "ShedLock" })
            {
                var o = shed.transform.Find(n);
                if (o) Object.DestroyImmediate(o.gameObject);
            }
            var doorT = FindDeep(shed.transform, "Door");
            var panel = doorT.GetComponentInChildren<Renderer>(true).bounds;
            Vector3 f = Vector3.ProjectOnPlane(panel.center - shed.transform.position, Vector3.up).normalized;
            Vector3 r = Vector3.Cross(Vector3.up, f);
            // Дальний от петли край двери.
            Vector3 along = Vector3.ProjectOnPlane(panel.center - doorT.position, Vector3.up);
            along = Vector3.Project(along, r).normalized;

            var lockRoot = Empty("ShedLock", shed.transform).transform;
            // Числа сняты с сарая в масштабе 0.826.
            float k = shed.transform.lossyScale.y / 0.826332f;
            lockRoot.SetPositionAndRotation(doorT.position + (along * 0.74f + f * 0.075f + Vector3.up * 0.60f) * k, Quaternion.LookRotation(f));
            var pad = Model("Padlock", lockRoot, Vector3.zero, 0, 1.15f);

            var story = Empty("ShedStory", shed.transform).transform;
            story.SetPositionAndRotation(shed.transform.position, Quaternion.LookRotation(f));
            const float s = 0.74f;
            Model("Mascot_Bunny", story, V(0.02f, 0.03f, -0.28f), 0, s);
            Model("StoryChair", story, V(0.02f, 0.03f, -0.28f), 0, s);
            Model("Mascot_Bear", story, V(-0.42f, 0.03f, 0.28f), 62, s);
            Model("Mascot_Cat", story, V(0.56f, 0.03f, -0.42f), -38, s);
            var bulb = Model("BareBulb", story, V(-0.26f, 2.02f, 0.08f), 0, 0.92f);
            var light = NewLight("BulbLight", FindDeep(bulb.transform, "LightPoint") ?? bulb.transform, LightType.Point, Vector3.zero, new Color(1f, 0.80f, 0.50f), 2.3f, 3.2f);

            var bat = Empty("BatPickup", story, V(0.50f, 0.06f, 0.42f), new Vector3(-14, 30, 12));
            var bc = bat.AddComponent<BoxCollider>();
            bc.center = V(0, 0.42f, 0);
            bc.size = V(0.3f, 0.95f, 0.3f);
            bat.AddComponent<BatPickup>();
            PaintStory(story);
            story.gameObject.SetActive(false);

            var secret = doorT.GetComponent<ShedSecret>();
            if (!secret) secret = doorT.gameObject.AddComponent<ShedSecret>();
            secret.padlock = pad.transform;
            secret.shackle = FindDeep(pad.transform, "Shackle");
            secret.tableau = story.gameObject;
            secret.bulb = light;
            secret.bulbPivot = bulb.transform;
            secret.bulbGlass = bulb.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.sharedMaterials.Any(q => q && q.name.Contains("BulbGlow")));
            EditorUtility.SetDirty(secret);
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static HBA.EditorTools.BuildUtil;

namespace HBA.EditorTools
{
    /// <summary>Создаёт материалы, данные (ScriptableObject), стиль и префабы.
    /// Если в Art/Models есть FBX от Blender — берёт его, иначе ставит заглушку из примитивов.</summary>
    public static class AssetsBuilder
    {
        public static readonly string[] PinataIds = { "Star", "Donkey", "Fish", "Cactus", "CakeMonster" };
        static readonly string[] PinataNames = { "Звёздочка", "Ослик", "Толстая рыба", "Кактус в сомбреро", "Торт. С лицом" };
        static readonly float[] PinataHp = { 6, 40, 200, 900, 4000 };
        static readonly int[] PinataCandy = { 8, 20, 50, 130, 240 };

        public static StyleKit Style;
        public static GameBalance Balance;
        public static Dictionary<string, Material> Mats = new();

        public static void BuildAll()
        {
            BuildMaterials();
            BuildStyle();
            ConfigureModels();
            BuildBalance();
            AssetDatabase.SaveAssets();
        }

        // ---------------- материалы ----------------

        static void BuildMaterials()
        {
            string p = Root + "/Art/Materials/";
            var pal = new Dictionary<string, Color>
            {
                ["M_Main"] = new Color32(0xE8, 0x46, 0x5B, 255),
                ["M_Yellow"] = new Color32(0xF2, 0xB3, 0x3D, 255),
                ["M_Teal"] = new Color32(0x3E, 0x8E, 0x86, 255),
                ["M_Cream"] = new Color32(0xF1, 0xE4, 0xC8, 255),
                ["M_Kraft"] = new Color32(0xC8, 0xA0, 0x6A, 255),
                ["M_Cardboard"] = new Color32(0x9C, 0x74, 0x48, 255),
                ["M_Ink"] = new Color32(0x2B, 0x24, 0x20, 255),
                ["M_Wall"] = new Color32(0xE6, 0xD6, 0xB8, 255),
                ["M_Floor"] = new Color32(0x8E, 0x6A, 0x46, 255),
            };
            foreach (var kv in pal) Mats[kv.Key] = Mat(p + kv.Key + ".mat", kv.Value);

            // огонёк свечи и лампочки — без освещения, чуть ярче единицы, чтобы слегка цеплял bloom
            var flame = Mat(p + "M_Flame.mat", new Color(1.6f, 1.05f, 0.45f), "Universal Render Pipeline/Unlit");
            Mats["M_Flame"] = flame;
            Mats["M_Rope"] = Mat(p + "M_Rope.mat", new Color32(0xD9, 0xC7, 0xA0, 255), "Universal Render Pipeline/Unlit");

            var particles = AssetDatabase.LoadAssetAtPath<Material>(p + "M_Particle.mat");
            if (particles == null)
            {
                particles = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(particles, p + "M_Particle.mat");
            }
            particles.SetColor("_BaseColor", Color.white);
            Mats["M_Particle"] = particles;
        }

        // ---------------- стиль ----------------

        static AudioClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{n}.wav");
        static AudioClip[] Clips(params string[] n) => n.Select(Clip).Where(c => c).ToArray();

        static void BuildStyle()
        {
            Style = LoadOrCreate<StyleKit>(Root + "/Data/StyleKit.asset");
            Style.font = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/HandFont_placeholder.ttf");
            Style.matMain = Mats["M_Main"]; Style.matYellow = Mats["M_Yellow"]; Style.matTeal = Mats["M_Teal"];
            Style.matCream = Mats["M_Cream"]; Style.matKraft = Mats["M_Kraft"]; Style.matCardboard = Mats["M_Cardboard"];
            Style.matInk = Mats["M_Ink"]; Style.matWall = Mats["M_Wall"]; Style.matFloor = Mats["M_Floor"];
            Style.hit = Clips("hit_1", "hit_2", "hit_3", "hit_4");
            Style.hitHeavy = Clips("hit_heavy_1", "hit_heavy_2");
            Style.miss = Clips("miss_1", "miss_2", "miss_3");
            Style.thud = Clips("thud_1", "thud_2");
            Style.crunch = Clips("crunch_1", "crunch_2", "crunch_3");
            Style.breakBurst = Clip("break_burst");
            Style.candyPickup = Clips("candy_1", "candy_2", "candy_3");
            Style.buy = Clip("buy");
            Style.tableReady = Clip("table_ready");
            Style.creak = Clip("creak");
            Style.horn = Clip("horn");
            Style.balloonPop = Clip("balloon_pop");
            Style.candleLight = Clip("candle_light");
            Style.blow = Clip("blow");
            Style.squeak = Clip("squeak");
            Style.pickup = Clip("pickup");
            Style.nudge = Clip("nudge");
            Style.lampClank = Clip("lamp_clank");
            Style.roomTone = Clip("room_tone");
            Style.ApplyPalette();
            EditorUtility.SetDirty(Style);
        }

        // ---------------- модели ----------------

        /// <summary>Настройки импорта FBX: без камер/света/анимации, материалы — общие из палитры (по имени).</summary>
        static void ConfigureModels()
        {
            EnsureFolder(Models);
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                imp.importCameras = false;
                imp.importLights = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importAnimation = false;
                imp.isReadable = false;
                imp.globalScale = 1f;
                imp.useFileScale = true;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                foreach (var kv in Mats)
                {
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
                    // Blender иногда дописывает .001 к имени
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key + ".001"), kv.Value);
                }
                imp.SaveAndReimport();
            }
        }

        // ---------------- баланс ----------------

        static void BuildBalance()
        {
            string d = Root + "/Data/";
            Balance = LoadOrCreate<GameBalance>(d + "GameBalance.asset");

            var pinatas = new PinataData[PinataIds.Length];
            for (int i = 0; i < PinataIds.Length; i++)
            {
                var pd = LoadOrCreate<PinataData>($"{d}Pinatas/Pinata_{i + 1}_{PinataIds[i]}.asset");
                pd.displayName = PinataNames[i];
                pd.maxHealth = PinataHp[i];
                pd.candyReward = PinataCandy[i];
                pd.isFinale = i == PinataIds.Length - 1;
                pd.prefab = BuildPinataPrefab(PinataIds[i]);
                EditorUtility.SetDirty(pd);
                pinatas[i] = pd;
            }
            Balance.pinatas = pinatas;

            Balance.bat = Upgrade(d + "Upgrades/Upgrade_Bat.asset", UpgradeKind.Bat, 1, 10, 10, 1.6f, 1.45f, new[]
            {
                "Палка, но с изолентой", "Палка с изолентой и верой",
                "Бейсбольная бита. Взял у соседа", "Бита. Сосед пока не знает", "Бита с наклейкой «не трогать»",
                "Резиновая курица. Не спрашивай", "Курица. Тяжелее, чем кажется", "Курица в ярости", "Курица. Легенда района"
            });
            Balance.filling = Upgrade(d + "Upgrades/Upgrade_Filling.asset", UpgradeKind.Filling, 0, 6, 15, 1.8f, 1.3f, new[]
            {
                "Подсыпать конфет", "Ещё горсть", "Конфеты из бабушкиной вазочки",
                "Конфеты из НЗ", "Новогодние, которые прятали", "Все конфеты в доме"
            });
            Balance.guest = Upgrade(d + "Upgrades/Upgrade_Guest.asset", UpgradeKind.Guest, 0, 6, 40, 1.8f, 0.5f, new[]
            {
                "Позвать Гошу", "Гоша, быстрее", "Гоша, ты можешь лучше",
                "Гоша выпил газировки", "Гоша разошёлся", "Гоша, остановись"
            });
            EditorUtility.SetDirty(Balance);
        }

        static UpgradeData Upgrade(string path, UpgradeKind kind, int start, int max, int cost, float growth, float value, string[] names)
        {
            var u = LoadOrCreate<UpgradeData>(path);
            u.kind = kind; u.startLevel = start; u.maxLevel = max; u.firstCost = cost; u.costGrowth = growth; u.valuePerLevel = value;
            u.levelNames = names;
            EditorUtility.SetDirty(u);
            return u;
        }

        // ---------------- пиньяты ----------------

        static Pinata BuildPinataPrefab(string id)
        {
            string path = $"{Root}/Prefabs/Pinatas/Pinata_{id}.prefab";
            EnsureFolder(Root + "/Prefabs/Pinatas");

            var root = new GameObject("Pinata_" + id);
            var visualGo = Empty("Visual", root.transform);
            var vis = visualGo.AddComponent<PinataVisual>();

            var model = Model("Pinata_" + id);
            Transform src = model ? PlaceModel(model, visualGo.transform).transform : BuildPinataFallback(id, visualGo.transform);

            var whole = FindDeep(src, "Whole");
            vis.whole = whole ? whole.gameObject : null;
            vis.damageStages = new[] { "Dmg1", "Dmg2", "Dmg3" }.Select(n => FindDeep(src, n)).Where(t => t).Select(t => t.gameObject).ToArray();
            foreach (var s in vis.damageStages) s.SetActive(false);
            var piecesRoot = FindDeep(src, "Pieces");
            var pieces = new List<Rigidbody>();
            if (piecesRoot)
            {
                foreach (Transform piece in piecesRoot)
                {
                    if (!piece.GetComponent<Collider>())
                    {
                        var mf = piece.GetComponentInChildren<MeshFilter>();
                        var box = piece.gameObject.AddComponent<BoxCollider>();
                        if (mf && mf.transform == piece && mf.sharedMesh) { box.center = mf.sharedMesh.bounds.center; box.size = Vector3.Max(mf.sharedMesh.bounds.size, Vector3.one * 0.02f); }
                    }
                    var rb = piece.GetComponent<Rigidbody>();
                    if (rb == null) rb = piece.gameObject.AddComponent<Rigidbody>();
                    rb.mass = 0.15f;
                    rb.isKinematic = true;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    SetLayerRecursive(piece.gameObject, 2); // куски не ловят луч биты и подсказок
                    piece.gameObject.SetActive(false);
                    pieces.Add(rb);
                }
            }
            vis.pieces = pieces.ToArray();
            var cp = FindDeep(src, "CandyPoint");
            if (!cp)
            {
                var b0 = LocalBounds(visualGo.transform, whole ? whole : src);
                cp = Empty("CandyPoint", visualGo.transform, b0.center).transform;
            }
            vis.candyPoint = cp;

            // коллайдер для биты — по границам целой модели
            var b = LocalBounds(root.transform, whole ? whole : src);
            var col = root.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = b.size * 0.92f;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;

            var p = root.AddComponent<Pinata>();
            p.visual = vis;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Pinata>();
        }

        /// <summary>Серая (цветная) заглушка из примитивов. Точка опоры — верх, всё висит ниже нуля.</summary>
        static Transform BuildPinataFallback(string id, Transform parent)
        {
            Material main = Mats["M_Main"], yel = Mats["M_Yellow"], teal = Mats["M_Teal"], cream = Mats["M_Cream"], ink = Mats["M_Ink"], card = Mats["M_Cardboard"];
            var root = Empty("Fallback_" + id, parent).transform;
            var whole = Empty("Whole", root).transform;
            const PrimitiveType S = PrimitiveType.Sphere, C = PrimitiveType.Cube, Cy = PrimitiveType.Cylinder, Ca = PrimitiveType.Capsule;
            float top; // где верх фигуры
            switch (id)
            {
                case "Star":
                    Prim(Cy, whole, new Vector3(0, -0.28f, 0), new Vector3(0.24f, 0.05f, 0.24f), main, new Vector3(90, 0, 0));
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Prim(C, whole, new Vector3(Mathf.Sin(a) * 0.17f, -0.28f + Mathf.Cos(a) * 0.17f, 0), new Vector3(0.09f, 0.16f, 0.08f), i % 2 == 0 ? yel : main, new Vector3(0, 0, -i * 72f + Random.Range(-6f, 6f)));
                    }
                    top = -0.05f;
                    break;
                case "Donkey":
                    Prim(Ca, whole, new Vector3(0, -0.5f, 0), new Vector3(0.28f, 0.33f, 0.28f), main, new Vector3(90, 0, 0));
                    Prim(C, whole, new Vector3(0, -0.36f, 0.3f), new Vector3(0.12f, 0.28f, 0.12f), yel, new Vector3(-25, 0, 0));
                    Prim(C, whole, new Vector3(0, -0.24f, 0.4f), new Vector3(0.15f, 0.14f, 0.24f), main);
                    Prim(C, whole, new Vector3(0.05f, -0.12f, 0.36f), new Vector3(0.04f, 0.14f, 0.03f), teal, new Vector3(-10, 0, -15));
                    Prim(C, whole, new Vector3(-0.05f, -0.12f, 0.34f), new Vector3(0.04f, 0.16f, 0.03f), teal, new Vector3(5, 0, 20));
                    for (int i = 0; i < 4; i++) Prim(Cy, whole, new Vector3(i % 2 == 0 ? 0.09f : -0.09f, -0.75f, i < 2 ? 0.17f : -0.17f), new Vector3(0.07f, 0.12f, 0.07f), i % 2 == 0 ? teal : yel);
                    Prim(C, whole, new Vector3(0, -0.45f, -0.35f), new Vector3(0.04f, 0.04f, 0.18f), cream, new Vector3(30, 0, 0));
                    top = -0.17f;
                    break;
                case "Fish":
                    Prim(S, whole, new Vector3(0, -0.5f, 0), new Vector3(0.62f, 0.62f, 0.82f), main);
                    Prim(C, whole, new Vector3(0, -0.5f, -0.5f), new Vector3(0.05f, 0.4f, 0.25f), yel, new Vector3(0, 0, 8));
                    Prim(S, whole, new Vector3(0, -0.53f, 0.42f), new Vector3(0.2f, 0.14f, 0.12f), yel);
                    Prim(S, whole, new Vector3(0.2f, -0.38f, 0.3f), new Vector3(0.1f, 0.1f, 0.1f), cream);
                    Prim(S, whole, new Vector3(-0.19f, -0.36f, 0.31f), new Vector3(0.08f, 0.08f, 0.08f), cream);
                    Prim(C, whole, new Vector3(0, -0.2f, 0), new Vector3(0.03f, 0.18f, 0.3f), teal);
                    top = -0.19f;
                    break;
                case "Cactus":
                    Prim(Ca, whole, new Vector3(0, -0.62f, 0), new Vector3(0.3f, 0.36f, 0.3f), teal);
                    Prim(Ca, whole, new Vector3(0.24f, -0.55f, 0), new Vector3(0.12f, 0.16f, 0.12f), teal, new Vector3(0, 0, -20));
                    Prim(Ca, whole, new Vector3(-0.22f, -0.68f, 0), new Vector3(0.11f, 0.14f, 0.11f), teal, new Vector3(0, 0, 25));
                    Prim(Cy, whole, new Vector3(0, -0.3f, 0), new Vector3(0.75f, 0.015f, 0.75f), yel, new Vector3(4, 0, -3));
                    Prim(Cy, whole, new Vector3(0, -0.22f, 0), new Vector3(0.24f, 0.08f, 0.24f), main, new Vector3(4, 0, -3));
                    Prim(S, whole, new Vector3(0.07f, -0.45f, 0.14f), new Vector3(0.05f, 0.05f, 0.05f), ink);
                    Prim(S, whole, new Vector3(-0.07f, -0.46f, 0.14f), new Vector3(0.05f, 0.05f, 0.05f), ink);
                    top = -0.14f;
                    break;
                default: // CakeMonster
                    Prim(Cy, whole, new Vector3(0, -1.15f, 0), new Vector3(1.4f, 0.22f, 1.4f), cream);
                    Prim(Cy, whole, new Vector3(0, -0.8f, 0), new Vector3(1.0f, 0.2f, 1.0f), main);
                    Prim(Cy, whole, new Vector3(0, -0.5f, 0), new Vector3(0.6f, 0.15f, 0.6f), yel);
                    Prim(S, whole, new Vector3(0.22f, -0.78f, 0.45f), new Vector3(0.18f, 0.18f, 0.1f), cream);
                    Prim(S, whole, new Vector3(-0.2f, -0.8f, 0.46f), new Vector3(0.14f, 0.14f, 0.1f), cream);
                    Prim(S, whole, new Vector3(0.22f, -0.78f, 0.5f), new Vector3(0.07f, 0.07f, 0.05f), ink);
                    Prim(S, whole, new Vector3(-0.2f, -0.8f, 0.5f), new Vector3(0.06f, 0.06f, 0.05f), ink);
                    Prim(C, whole, new Vector3(0, -1.1f, 0.68f), new Vector3(0.5f, 0.08f, 0.04f), ink, new Vector3(0, 0, -6));
                    top = -0.35f;
                    break;
            }
            // петля для верёвки
            Prim(Cy, whole, new Vector3(0, top * 0.5f, 0), new Vector3(0.02f, Mathf.Abs(top) * 0.5f, 0.02f), ink);

            var b = LocalBounds(root, whole);
            Empty("CandyPoint", root, b.center);

            // стадии повреждений: вмятины, дыры с конфетами, отвисший кусок
            var rng = new System.Random(id.GetHashCode());
            float R() => (float)rng.NextDouble();
            Vector3 OnSurface()
            {
                var d = new Vector3(R() * 2 - 1, R() * 1.4f - 0.7f, R() * 0.8f + 0.2f).normalized;
                return b.center + Vector3.Scale(d, b.extents * 0.95f);
            }
            var d1 = Empty("Dmg1", root).transform;
            for (int i = 0; i < 4; i++) Prim(S, d1, OnSurface(), Vector3.one * b.size.magnitude * 0.12f, card);
            var d2 = Empty("Dmg2", root).transform;
            for (int i = 0; i < 3; i++)
            {
                var pnt = OnSurface();
                Prim(S, d2, pnt, Vector3.one * b.size.magnitude * 0.1f, ink);
                Prim(S, d2, pnt + (pnt - b.center).normalized * 0.03f, Vector3.one * 0.05f, i % 2 == 0 ? yel : teal);
            }
            var d3 = Empty("Dmg3", root).transform;
            Prim(C, d3, b.center + new Vector3(b.extents.x * 0.9f, -b.extents.y * 0.6f, 0), new Vector3(0.06f, b.size.y * 0.4f, 0.12f), yel, new Vector3(0, 0, 35));

            // куски: кубики внутри границ
            var pieces = Empty("Pieces", root).transform;
            int n = 10;
            for (int i = 0; i < n; i++)
            {
                var pos = b.center + Vector3.Scale(new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f), b.size * 0.8f);
                var piece = Prim(C, pieces, pos, Vector3.Scale(b.size, new Vector3(0.3f, 0.3f, 0.3f)) * (0.6f + R() * 0.5f), i % 3 == 0 ? card : (i % 3 == 1 ? main : yel), new Vector3(R() * 360, R() * 360, R() * 360), false, $"Piece_{i + 1:00}");
                piece.AddComponent<BoxCollider>();
            }
            return root;
        }

        // ---------------- конфеты ----------------

        public static Candy[] BuildCandyPrefabs()
        {
            EnsureFolder(Root + "/Prefabs/Candy");
            string[] ids = { "Candy_Wrapped", "Candy_Lollipop", "Candy_Round", "Candy_Stick" };
            string[] matsFallback = { "M_Main", "M_Yellow", "M_Teal", "M_Cream" };
            var result = new Candy[ids.Length];
            var bouncy = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(Root + "/Art/Materials/PM_Candy.asset");
            if (bouncy == null)
            {
                bouncy = new PhysicsMaterial("Candy") { bounciness = 0.45f, dynamicFriction = 0.5f, staticFriction = 0.6f, bounceCombine = PhysicsMaterialCombine.Maximum };
                AssetDatabase.CreateAsset(bouncy, Root + "/Art/Materials/PM_Candy.asset");
            }
            for (int i = 0; i < ids.Length; i++)
            {
                var root = new GameObject(ids[i]);
                var visual = Empty("Visual", root.transform);
                var model = Model(ids[i]);
                if (model) PlaceModel(model, visual.transform);
                else if (i == 1)
                {
                    Prim(PrimitiveType.Sphere, visual.transform, new Vector3(0, 0.02f, 0), new Vector3(0.05f, 0.05f, 0.015f), Mats["M_Main"]);
                    Prim(PrimitiveType.Cylinder, visual.transform, new Vector3(0, -0.02f, 0), new Vector3(0.006f, 0.03f, 0.006f), Mats["M_Cream"]);
                }
                else Prim(i == 3 ? PrimitiveType.Capsule : PrimitiveType.Sphere, visual.transform, Vector3.zero, i == 3 ? new Vector3(0.02f, 0.035f, 0.02f) : new Vector3(0.055f, 0.04f, 0.04f), Mats[matsFallback[i]], new Vector3(0, 0, i * 30));
                var col = root.AddComponent<SphereCollider>();
                col.radius = 0.03f;
                col.sharedMaterial = bouncy;
                var rb = root.AddComponent<Rigidbody>();
                rb.mass = 0.02f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; // чтобы не проваливались
                rb.linearDamping = 0.2f;
                rb.angularDamping = 0.5f;
                root.AddComponent<Candy>();
                SetLayerRecursive(root, 2);
                result[i] = PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Prefabs/Candy/{ids[i]}.prefab").GetComponent<Candy>();
                Object.DestroyImmediate(root);
            }
            return result;
        }

        // ---------------- биты ----------------

        /// <summary>Вид биты для руки. Точка опоры — рукоять, бита вдоль +Y.</summary>
        public static GameObject BatVisual(int tier, Transform parent)
        {
            string[] ids = { "Bat_Stick", "Bat_Baseball", "Bat_Chicken" };
            var holder = Empty(ids[tier], parent);
            var model = Model(ids[tier]);
            if (model) { PlaceModel(model, holder.transform); return holder; }
            switch (tier)
            {
                case 0:
                    Prim(PrimitiveType.Cylinder, holder.transform, new Vector3(0, 0.33f, 0), new Vector3(0.035f, 0.38f, 0.035f), Mats["M_Kraft"], new Vector3(0, 0, 3));
                    Prim(PrimitiveType.Cylinder, holder.transform, new Vector3(0, 0.05f, 0), new Vector3(0.042f, 0.06f, 0.042f), Mats["M_Yellow"]);
                    Prim(PrimitiveType.Cylinder, holder.transform, new Vector3(0.012f, 0.5f, 0), new Vector3(0.04f, 0.03f, 0.04f), Mats["M_Yellow"], new Vector3(0, 0, 10));
                    break;
                case 1:
                    Prim(PrimitiveType.Cylinder, holder.transform, new Vector3(0, 0.2f, 0), new Vector3(0.035f, 0.2f, 0.035f), Mats["M_Kraft"]);
                    Prim(PrimitiveType.Capsule, holder.transform, new Vector3(0, 0.55f, 0), new Vector3(0.07f, 0.22f, 0.07f), Mats["M_Kraft"]);
                    Prim(PrimitiveType.Cylinder, holder.transform, new Vector3(0, 0.06f, 0), new Vector3(0.045f, 0.07f, 0.045f), Mats["M_Ink"]);
                    break;
                default:
                    Prim(PrimitiveType.Cylinder, holder.transform, new Vector3(0, 0.08f, 0), new Vector3(0.025f, 0.1f, 0.025f), Mats["M_Yellow"]);
                    Prim(PrimitiveType.Capsule, holder.transform, new Vector3(0, 0.35f, 0), new Vector3(0.12f, 0.2f, 0.1f), Mats["M_Yellow"]);
                    Prim(PrimitiveType.Sphere, holder.transform, new Vector3(0, 0.6f, 0.02f), new Vector3(0.09f, 0.09f, 0.09f), Mats["M_Yellow"]);
                    Prim(PrimitiveType.Cube, holder.transform, new Vector3(0, 0.6f, 0.08f), new Vector3(0.03f, 0.02f, 0.05f), Mats["M_Main"]);
                    break;
            }
            return holder;
        }
    }
}

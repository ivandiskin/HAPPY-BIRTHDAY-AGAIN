using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static HBA.EditorTools.BuildKit;

namespace HBA.EditorTools
{
    /// <summary>Префабы пиньят и конфет из FBX, данные (баланс, желания, звуки, набор мира).
    /// Существующие ассеты данных НЕ перезаписываются: правки в инспекторе сохраняются.</summary>
    public static class AssetsBuilder
    {
        public const string Prefabs = Root + "/Prefabs";
        public const string Data = Root + "/Data";

        public static void BuildAll()
        {
            var llama = BuildPinata("Pinata_Llama", 1f, "Pinata_Llama", 1f);
            var big = BuildPinata("Pinata_Llama", 4f, "Pinata_Llama_Big", 1.9f);
            var candies = new[] { "Candy_Wrapped", "Candy_Lollipop", "Candy_Round", "Candy_Stick" }.Select(BuildCandy).ToArray();

            var kit = LoadOrCreate<WorldKit>($"{Data}/WorldKit.asset");
            kit.rope = Mat("Rope", new Color(0.85f, 0.75f, 0.55f));
            kit.flame = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Flame.mat");
            kit.smoke = Glow("Smoke", new Color(0.8f, 0.8f, 0.85f, 0.4f), false);
            kit.ink = Mat("Ink", new Color(0.09f, 0.07f, 0.09f));
            kit.llama = llama;
            kit.bigPinata = big;
            kit.candies = candies;
            EditorUtility.SetDirty(kit);

            var bal = LoadOrCreate<Balance>($"{Data}/Balance.asset");
            EditorUtility.SetDirty(bal);
            BuildAudio();
            BuildWishes();
            AssetDatabase.SaveAssets();
        }

        static Pinata BuildPinata(string model, float weight, string prefabName, float scale)
        {
            EnsureFolder(Prefabs);
            var root = new GameObject(prefabName);
            var p = root.AddComponent<Pinata>();
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var vis = PlaceModel(model, root.transform, Vector3.zero, Vector3.zero, scale);
            vis.name = "Visual";
            StripColliders(vis);
            p.visual = vis.transform;
            p.whole = FindDeep(vis.transform, "Whole")?.gameObject;
            p.damageStages = new[] { "Dmg1", "Dmg2", "Dmg3" }.Select(n => FindDeep(vis.transform, n)).Where(t => t).Select(t => t.gameObject).ToArray();
            p.candyPoint = FindDeep(vis.transform, "CandyPoint");
            var pieces = new List<Rigidbody>();
            var piecesRoot = FindDeep(vis.transform, "Pieces");
            if (piecesRoot)
                foreach (Transform t in piecesRoot)
                {
                    var prb = t.gameObject.AddComponent<Rigidbody>();
                    prb.isKinematic = true;
                    prb.mass = 0.12f;
                    prb.linearDamping = 0.4f;
                    var mf = t.GetComponent<MeshFilter>();
                    var bc = t.gameObject.AddComponent<BoxCollider>();
                    if (mf && mf.sharedMesh)
                    {
                        bc.center = mf.sharedMesh.bounds.center;
                        bc.size = Vector3.Max(mf.sharedMesh.bounds.size, Vector3.one * 0.03f);
                    }
                    SetLayer(t.gameObject, 2);
                    pieces.Add(prb);
                }
            p.pieces = pieces.ToArray();
            p.weight = weight;

            var b = LocalBounds(root.transform, p.whole ? p.whole.transform : vis.transform);
            var box = root.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size * 0.95f;

            var ropeGo = new GameObject("Rope");
            ropeGo.transform.SetParent(root.transform, false);
            var lr = ropeGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.widthMultiplier = 0.018f;
            lr.sharedMaterial = Mat("Rope", new Color(0.85f, 0.75f, 0.55f));
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.rope = lr;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{prefabName}.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Pinata>();
        }

        static Candy BuildCandy(string model)
        {
            var root = new GameObject(model);
            var vis = PlaceModel(model, root.transform, Vector3.zero, Vector3.zero, 2.2f);
            StripColliders(vis);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.05f;
            rb.linearDamping = 0.3f;
            rb.angularDamping = 0.5f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var col = root.AddComponent<SphereCollider>();
            var b = LocalBounds(root.transform, vis.transform);
            col.center = b.center;
            col.radius = Mathf.Max(0.04f, b.extents.magnitude * 0.6f);
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(Root + "/Art/Materials/PM_Candy.asset");
            if (pm) col.sharedMaterial = pm;
            root.AddComponent<Candy>();
            SetLayer(root, 2);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{model}.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Candy>();
        }

        static AudioClip[] Clips(params string[] names) =>
            names.Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{n}.wav")).Where(c => c).ToArray();

        /// <summary>Подхватить новые WAV из Audio: настройки импорта + все слоты банка заново. Остальную сборку не трогает.</summary>
        [MenuItem("HBA/Обновить звуки")]
        public static void RefreshAudio()
        {
            AssetDatabase.Refresh();
            ImportAudio();
            BuildAudio(true);
            AssetDatabase.SaveAssets();
            Debug.Log("[HBA] Звуки обновлены");
        }

        /// <summary>Без force заполняет только пустые слоты: настроенное руками сохраняется.
        /// С force берёт файлы заново, но слот без файлов не обнуляет.</summary>
        static void BuildAudio(bool force = false)
        {
            var a = LoadOrCreate<AudioBank>($"{Data}/AudioBank.asset");
            void Set(ref AudioClip[] slot, params string[] names)
            {
                if (!force && slot != null && slot.Any(c => c)) return;
                var clips = Clips(names);
                if (clips.Length > 0) slot = clips;
                else Debug.LogWarning($"[HBA] Нет звуков: {string.Join(", ", names)}");
            }
            void SetOne(ref AudioClip slot, string name)
            {
                if (!force && slot) return;
                var clip = Clips(name).FirstOrDefault();
                if (clip) slot = clip;
                else Debug.LogWarning($"[HBA] Нет звука: {name}");
            }
            Set(ref a.hit, "hit_1", "hit_2", "hit_3", "hit_4");
            Set(ref a.hitHeavy, "hit_heavy_1", "hit_heavy_2", "hit_heavy_3");
            Set(ref a.miss, "miss_1", "miss_2", "miss_3");
            Set(ref a.crunch, "crunch_1", "crunch_2", "crunch_3");
            Set(ref a.breakBurst, "break_burst");
            Set(ref a.candy, "candy_1", "candy_2", "candy_3");
            Set(ref a.pickup, "pickup");
            Set(ref a.creak, "creak");
            Set(ref a.blow, "blow");
            Set(ref a.candleLight, "candle_light");
            Set(ref a.thud, "thud_1", "thud_2");
            Set(ref a.squeak, "squeak");
            Set(ref a.buy, "buy");
            Set(ref a.nudge, "nudge");
            Set(ref a.pop, "balloon_pop");
            Set(ref a.horn, "horn");
            // удары: слои
            Set(ref a.swingFist, "swing_fist_1", "swing_fist_2", "swing_fist_3");
            Set(ref a.swingBat, "swing_bat_1", "swing_bat_2", "swing_bat_3");
            Set(ref a.hitBat, "hit_bat_1", "hit_bat_2", "hit_bat_3", "hit_bat_4");
            Set(ref a.thump, "thump_1", "thump_2", "thump_3");
            Set(ref a.rattle, "rattle_1", "rattle_2", "rattle_3", "rattle_4");
            Set(ref a.ropeStrain, "rope_strain_1", "rope_strain_2", "rope_strain_3");
            // разлом: слои
            Set(ref a.breakBoom, "break_boom_1", "break_boom_2");
            Set(ref a.candySpill, "candy_spill_1", "candy_spill_2");
            Set(ref a.cheer, "cheer_1", "cheer_2");
            // мир и интерфейс
            Set(ref a.stepGrass, "step_grass_1", "step_grass_2", "step_grass_3", "step_grass_4", "step_grass_5");
            Set(ref a.stepWood, "step_wood_1", "step_wood_2", "step_wood_3", "step_wood_4");
            Set(ref a.uiHover, "ui_hover_1");
            Set(ref a.uiClick, "ui_click_1", "ui_click_2");
            Set(ref a.candleOut, "candle_out_1", "candle_out_2");
            Set(ref a.tick, "tick_1", "tick_2");
            SetOne(ref a.nightTone, "room_tone");
            SetOne(ref a.dayTone, "day_ambience");
            if (force || !a.musicBox) a.musicBox = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/music_box.mp3");
            EditorUtility.SetDirty(a);
        }

        /// <summary>Эффекты распакованы в памяти и загружены заранее (удар без задержки), длинные фоны лежат сжатыми.</summary>
        static void ImportAudio()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root + "/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not AudioImporter imp) continue;
                string file = System.IO.Path.GetFileNameWithoutExtension(path);
                bool bed = file == "day_ambience" || file == "room_tone";
                bool small = new System.IO.FileInfo(path).Length < 400 * 1024;
                var was = imp.defaultSampleSettings;
                var now = was;
                now.loadType = bed ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                now.compressionFormat = bed ? AudioCompressionFormat.Vorbis : small ? AudioCompressionFormat.PCM : AudioCompressionFormat.ADPCM;
                now.quality = bed ? 0.6f : 1f;
                now.preloadAudioData = true;
                if (now.loadType == was.loadType && now.compressionFormat == was.compressionFormat
                    && Mathf.Approximately(now.quality, was.quality) && now.preloadAudioData == was.preloadAudioData) continue;
                imp.defaultSampleSettings = now;
                imp.SaveAndReimport();
            }
        }

        public static WishData[] LoadWishes() =>
            AssetDatabase.FindAssets("t:WishData", new[] { Data + "/Wishes" })
                .Select(g => AssetDatabase.LoadAssetAtPath<WishData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => w && w.kind != WishKind.LastWish)
                .OrderBy(w => w.treePos.x).ThenBy(w => w.treePos.y).ToArray();

        public static void EnsureWishes()
        {
            BuildWishes();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Переписать все навыки значениями отсюда (ручные правки в ассетах пропадут) и раздать их открытой сцене.</summary>
        [MenuItem("HBA/Обновить дерево навыков")]
        public static void RefreshWishes()
        {
            BuildWishes(true);
            AssetDatabase.SaveAssets();
            var game = UnityEngine.Object.FindFirstObjectByType<Game>();
            if (!game || EditorApplication.isPlaying) return;
            game.wishes = LoadWishes();
            EditorUtility.SetDirty(game);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
        }

        static void BuildWishes(bool force = false)
        {
            WishData W(string file, WishKind k, WishBranch branch, float x, float tier, int cost, float growth, int max,
                string title, string desc, WishData req = null, int reqLevel = 1)
            {
                string path = $"{Data}/Wishes/{file}.asset";
                bool fresh = AssetDatabase.LoadAssetAtPath<WishData>(path) == null;
                var w = LoadOrCreate<WishData>(path);
                if (force || fresh || (string.IsNullOrWhiteSpace(w.title) && string.IsNullOrWhiteSpace(w.description)))
                {
                    w.kind = k; w.branch = branch; w.title = title; w.description = desc; w.baseCost = cost; w.costGrowth = growth;
                    w.maxLevel = max; w.treePos = new Vector2(x, tier); w.requires = req; w.requiresLevel = reqLevel;
                    EditorUtility.SetDirty(w);
                }
                return w;
            }
            // Цены подобраны по доходу: в первую ночь хватает на один навык, дальше один-три за ночь.
            const WishBranch H = WishBranch.Hands, C = WishBranch.Candy, T = WishBranch.Time, Y = WishBranch.Yard;
            var strength = W("02_Strength", WishKind.Strength, H, -3f, 0, 10, 2.2f, 3, "Кулаки покрепче",
                "Кулаки становятся сильнее. Каждый уровень — на один удар меньше.");
            W("16_Bat", WishKind.Bat, H, -3f, 3, 55, 1.8f, 3, "Новый подарок",
                "Деревянная бита. Разбивай пиньяты за несколько мощных ударов.", strength, 3);
            var speed = W("08_Speed", WishKind.Speed, H, -3.5f, 1, 28, 1.6f, 3, "Быстрые руки",
                "Бьёшь чаще. Серия без промахов разгоняет ещё сильнее.", strength);
            W("09_Heavy", WishKind.Heavy, H, -3.5f, 2, 80, 1.8f, 2, "Тяжёлая рука",
                "Каждый четвёртый удар серии бьёт гораздо больнее. Не промахивайся!", speed);
            W("10_Counter", WishKind.Counter, H, -2.5f, 1, 35, 1.7f, 2, "Навстречу",
                "Подлови ламу, когда она летит на тебя: такой удар сильнее.", strength);

            var reward = W("04_Reward", WishKind.Reward, C, -1f, 0, 14, 1.75f, 6, "Конфет побольше",
                "Из каждой пиньяты сыплется на пятую часть больше конфет.");
            W("03_Reach", WishKind.Reach, C, -1.5f, 1, 18, 1.6f, 4, "Длинные руки",
                "Можно брать конфеты клавишей E издалека. На последнем уровне — со всего двора.", reward);
            var gold = W("11_GoldWrap", WishKind.GoldWrap, C, -0.5f, 1, 40, 1.7f, 3, "Золотая обёртка",
                "Иногда из ламы выпадает лишняя золотая конфета. Она стоит пяти обычных.", reward);
            W("06_SleepMask", WishKind.SleepMask, C, -0.5f, 2, 180, 1f, 1, "Маска сна",
                "Надень и не смотри [Q]. Всё станет чёрным — только шаги и удары на миг рисуют мир. Конфет вдвое больше.", gold);

            var candle = W("01_Candle", WishKind.Candle, T, 1f, 0, 14, 1.8f, 8, "Ещё одна свеча",
                "С завтрашнего утра на большом торте на одну свечу больше — день длиннее.");
            var wax = W("12_Wax", WishKind.Wax, T, 1f, 1, 50, 1.8f, 3, "Толстый воск",
                "Каждая свеча на торте горит дольше.", candle);
            W("13_ExtraTime", WishKind.ExtraTime, T, 1f, 2, 110, 2f, 2, "Ещё чуть-чуть",
                "Разбитая лама возвращает свече немного времени. За день — не больше одной целой свечи.", wax);

            var wide = W("05_YardRight", WishKind.YardRight, Y, 3f, 0, 60, 1f, 1, "Двор пошире",
                "Правая стена отодвинется. Там, где была нарисована крона, вырастет настоящее дерево со второй ламой.");
            var respawn = W("14_Respawn", WishKind.Respawn, Y, 2.5f, 1, 70, 1.8f, 3, "Ламы торопятся",
                "Новая лама спускается на ветку быстрее.", wide);
            W("15_Festive", WishKind.Festive, Y, 2.5f, 2, 120, 1.7f, 3, "Праздничная лама",
                "Иногда вместо обычной ламы приходит золотая. Конфет в ней втрое больше.", respawn);
            W("07_Arch", WishKind.Arch, Y, 3.5f, 1, 220, 1f, 1, "Радужная арка",
                "В дальней стене откроется арка. За ней поляна с одной большой пиньятой. Хватит ли свечей?", wide);
            // Не навык: бесплатная точка в конце дерева. Когда она видна и доступна, решает Dread.
        }
    }
}

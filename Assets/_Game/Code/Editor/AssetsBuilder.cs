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

        static void BuildAudio()
        {
            var a = LoadOrCreate<AudioBank>($"{Data}/AudioBank.asset");
            if (a.hit != null && a.hit.Length > 0) return; // уже настроено руками
            a.hit = Clips("hit_1", "hit_2", "hit_3", "hit_4");
            a.hitHeavy = Clips("hit_heavy_1", "hit_heavy_2");
            a.miss = Clips("miss_1", "miss_2", "miss_3");
            a.crunch = Clips("crunch_1", "crunch_2", "crunch_3");
            a.breakBurst = Clips("break_burst");
            a.candy = Clips("candy_1", "candy_2", "candy_3");
            a.pickup = Clips("pickup");
            a.creak = Clips("creak");
            a.blow = Clips("blow");
            a.candleLight = Clips("candle_light");
            a.thud = Clips("thud_1", "thud_2");
            a.squeak = Clips("squeak");
            a.buy = Clips("buy");
            a.nudge = Clips("nudge");
            a.pop = Clips("balloon_pop");
            a.horn = Clips("horn");
            a.nightTone = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/room_tone.wav");
            EditorUtility.SetDirty(a);
        }

        public static WishData[] LoadWishes() =>
            AssetDatabase.FindAssets("t:WishData", new[] { Data + "/Wishes" })
                .Select(g => AssetDatabase.LoadAssetAtPath<WishData>(AssetDatabase.GUIDToAssetPath(g)))
                .OrderBy(w => w.treePos.x).ThenBy(w => w.treePos.y).ToArray();

        public static void EnsureWishes()
        {
            BuildWishes();
            AssetDatabase.SaveAssets();
        }

        static void BuildWishes()
        {
            WishData W(string file, WishKind k, string title, string desc, int cost, float growth, int max, Vector2 pos, WishData req = null)
            {
                string path = $"{Data}/Wishes/{file}.asset";
                bool fresh = AssetDatabase.LoadAssetAtPath<WishData>(path) == null;
                var w = LoadOrCreate<WishData>(path);
                if (fresh || (string.IsNullOrWhiteSpace(w.title) && string.IsNullOrWhiteSpace(w.description)))
                {
                    w.kind = k; w.title = title; w.description = desc; w.baseCost = cost; w.costGrowth = growth;
                    w.maxLevel = max; w.treePos = pos; w.requires = req; w.requiresLevel = 1;
                    EditorUtility.SetDirty(w);
                }
                return w;
            }
            // нижний ярус торта: базовые направления (цены — гипотеза v0.1 из дока)
            W("01_Candle", WishKind.Candle, "Ещё одна свеча",
                "С завтрашнего утра на большом торте на одну свечу больше. День длиннее на 20 секунд.", 35, 1.55f, 8, new Vector2(-1.5f, 0));
            W("02_Strength", WishKind.Strength, "Кулаки покрепче",
                "Ламе хватает на один удар меньше.", 25, 1.9f, 3, new Vector2(-0.5f, 0));
            W("03_Reach", WishKind.Reach, "Конфеты сами идут",
                "Конфеты притягиваются издалека. На последнем уровне — со всего двора.", 30, 1.6f, 4, new Vector2(0.5f, 0));
            var reward = W("04_Reward", WishKind.Reward, "Конфет побольше",
                "Из каждой пиньяты сыплется на пятую часть больше конфет.", 40, 1.6f, 6, new Vector2(1.5f, 0));
            // средний ярус: двор и способ игры
            var wide = W("05_YardRight", WishKind.YardRight, "Двор пошире",
                "Правая стена отодвинется. Там, где была нарисована крона, вырастет настоящее дерево со второй ламой.", 90, 1f, 1, new Vector2(-0.75f, 1));
            W("06_SleepMask", WishKind.SleepMask, "Маска сна",
                "Надень и не смотри [Q]. Всё станет чёрным — только шаги и удары на миг рисуют мир. Конфет вдвое больше.", 160, 1f, 1, new Vector2(0.75f, 1), reward);
            // верхний ярус
            W("07_Arch", WishKind.Arch, "Радужная арка",
                "В дальней стене откроется арка. За ней поляна с одной большой пиньятой. Хватит ли свечей?", 220, 1f, 1, new Vector2(0, 2), wide);
            // появляется само, когда всё уже понятно (Dread.LastWishVisible). Стоит всех конфет, сколько бы их ни было
            W("08_LastWish", WishKind.LastWish, "Последнее желание",
                "Чтобы это закончилось.", 0, 1f, 1, new Vector2(9, 9));
        }
    }
}

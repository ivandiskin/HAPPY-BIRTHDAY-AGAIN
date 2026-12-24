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
    /// <summary>Вторая половина сцены — то, что прячется в празднике: вещи из детства, гости, которые не пришли,
    /// скотч на швах стен, люк в потолке с глазом, высокий в колпаке, и огромная тёмная детская вокруг двора,
    /// которая видна только в финале (двор — это обувная коробка на полу).
    /// Модели из Blender: TallFigure, Polaroid, Drawing, MusicBox, GiantEye, ChildCurled, ShoeBox, RealDoor, Tooth, Plaster, Moth.</summary>
    public static partial class SceneBuilder
    {
        // люк в потолке над двором (между игроком и деревом)
        const float HoleX0 = -0.7f, HoleX1 = 0.7f, HoleZ0 = 1.3f, HoleZ1 = 2.7f;

        [MenuItem("HBA/Добавить недостающее для сюжета")]
        public static void InstallHorrorMenu()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            InstallHorror();
        }

        public static void InstallHorrorBatch()
        {
            try { InstallHorror(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Доставить в готовую сцену Main всё, что нужно распаду и финалу. Только добавляет недостающее:
        /// ни один существующий объект не двигается и не пересоздаётся, повторный запуск ничего не меняет.</summary>
        public static void InstallHorror()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
            var game = Object.FindFirstObjectByType<Game>();
            if (!game) throw new System.InvalidOperationException("В сцене Main нет объекта Game");

            _restyled.Clear();
            KeepExisting = true;
            try
            {
                EchoFeature.Install();
                AssetsBuilder.EnsureWishes();
                game.wishes = AssetsBuilder.LoadWishes();
                AddHorror(game);
                foreach (var o in new Object[] { game, game.unraveling, game.finale, game.candy }) EditorUtility.SetDirty(o);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("Сцена Main не сохранилась");
            }
            finally { KeepExisting = false; }
            Debug.Log("[HBA] сюжетная часть сцены на месте: " + ScenePath);
        }

        static void AddHorror(Game game)
        {
            var sys = game.transform;
            var env = game.pavilion.transform;
            var atmo = game.atmosphere;
            if (!game.unraveling) game.unraveling = Empty("Unraveling", sys).AddComponent<Unraveling>();
            if (!game.finale) game.finale = Empty("Finale", sys).AddComponent<Finale>();
            var un = game.unraveling;
            var fin = game.finale;

            // Стены двора берём из самой сцены: их двигали руками.
            var ceiling = env.Find("Ceiling");
            if (!ceiling) throw new System.InvalidOperationException("Не найден Pavilion/Ceiling");
            Bounds yard = ceiling.GetComponent<Renderer>().bounds;
            float xl = yard.min.x, xr = yard.max.x, zb = yard.min.z, zf = yard.max.z, h = yard.center.y;
            Vector3 cake = game.cake.transform.position;

            var root = GameObject.Find("Horror");
            var props = (root ? root : Empty("Horror", null)).transform;

            // ---------- высокий ----------
            if (!un.figure) un.figure = BuildFigure(props);
            if (!fin.figure) fin.figure = un.figure;

            // ---------- вещи ----------
            if (un.memories == null || un.memories.Length == 0 || un.memories.Any(m => !m)) un.memories = BuildMemories(props, yard, cake).ToArray();

            // ---------- гости, которые не пришли ----------
            if (!un.guestTable) un.guestTable = BuildGuestTable(props);

            // ---------- двор склеен ----------
            if (un.tape == null || un.tape.Length == 0)
            {
                var group = Empty("Tape", props).transform;
                var tapeMat = Mat("MaskingTape", new Color(0.93f, 0.87f, 0.7f), 0.05f);
                var tape = new List<GameObject>();
                void Tape(Vector3 p, float turn, Vector3 size, bool side)
                    => tape.Add(Prim(PrimitiveType.Cube, group, p, size, tapeMat, side ? new Vector3(turn, 0, 0) : new Vector3(0, 0, turn), false, "Tape"));
                // вертикальные полоски по углам и крест-накрест на шве стены и потолка
                Tape(new Vector3(xl + 0.012f, h * 0.5f, zf - 0.05f), 0, new Vector3(0.01f, h, 0.09f), true);
                Tape(new Vector3(xr - 0.05f, h * 0.5f, zf - 0.012f), 0, new Vector3(0.09f, h, 0.01f), false);
                Tape(new Vector3(xl + 0.012f, h * 0.5f, zb + 0.05f), 0, new Vector3(0.01f, h, 0.09f), true);
                Tape(new Vector3(xl + 0.012f, h - 0.25f, 1.2f), 35, new Vector3(0.01f, 0.07f, 0.8f), true);
                Tape(new Vector3(xl + 0.012f, h - 0.25f, 1.2f), -35, new Vector3(0.01f, 0.07f, 0.8f), true);
                Tape(new Vector3(-2.2f, h - 0.2f, zf - 0.012f), 30, new Vector3(0.9f, 0.07f, 0.01f), false);
                Tape(new Vector3(2.8f, 0.25f, zf - 0.012f), -20, new Vector3(0.7f, 0.07f, 0.01f), false);
                Tape(new Vector3(xl + 0.012f, 0.3f, -2.5f), 15, new Vector3(0.01f, 0.07f, 0.9f), true);
                foreach (var t in tape) t.SetActive(false);
                un.tape = tape.ToArray();
            }

            // ---------- роспись отклеивается, под ней картон ----------
            if (un.peel == null || un.peel.Length == 0)
            {
                var group = Empty("Peel", props).transform;
                var card = Mat("Cardboard", new Color(0.72f, 0.56f, 0.39f), 0.03f);
                var cardDark = Mat("CardboardDark", new Color(0.45f, 0.34f, 0.24f), 0.03f);
                un.peel = new[]
                {
                    Prim(PrimitiveType.Cube, group, new Vector3(xl + 0.015f, 2.7f, -0.8f), new Vector3(0.01f, 1.1f, 1.5f), card, default, false, "Peel_Card"),
                    Prim(PrimitiveType.Cube, group, new Vector3(xl + 0.2f, 3.35f, -0.8f), new Vector3(0.01f, 0.5f, 1.5f), Mat("MuralBack", new Color(0.92f, 0.9f, 0.86f)), new Vector3(0, 0, -55), false, "Peel_Flap"),
                    Prim(PrimitiveType.Cube, group, new Vector3(3.0f, 3.4f, zf - 0.015f), new Vector3(1.3f, 0.9f, 0.01f), card, default, false, "Peel_Card2"),
                    Prim(PrimitiveType.Cube, group, new Vector3(3.0f, 3.4f, zf - 0.02f), new Vector3(0.9f, 0.04f, 0.01f), cardDark, new Vector3(0, 0, 4), false, "Peel_Corrugation"),
                    Prim(PrimitiveType.Cube, group, new Vector3(3.0f, 3.25f, zf - 0.02f), new Vector3(0.9f, 0.04f, 0.01f), cardDark, new Vector3(0, 0, 3), false, "Peel_Corrugation"),
                };
                foreach (var p in un.peel) p.SetActive(false);
            }

            // ---------- сдувшийся шар: у торта, со стороны игрока ----------
            if (!un.balloonDeflated && Has("BalloonDeflated"))
            {
                un.balloonDeflated = Model("BalloonDeflated", props, new Vector3(cake.x + 0.75f, 0f, cake.z - 0.55f), 40f, 1.4f);
                un.balloonDeflated.name = "BalloonDeflated";
                un.balloonDeflated.SetActive(false);
            }

            // ---------- где он стоит ----------
            if (un.glimpseSpots == null || un.glimpseSpots.Length == 0)
            {
                var spots = Empty("GlimpseSpots", props).transform;
                Vector3[] gs = { new(xl + 0.9f, 0, zf - 0.8f), new(xr - 0.8f, 0, zf - 0.8f), new(xl + 0.8f, 0, -0.4f), new(xr - 0.8f, 0, 0.6f), new(0.2f, 0, zf - 0.6f), new(xl + 0.9f, 0, 3.9f) };
                un.glimpseSpots = gs.Select((p, i) => Empty("Glimpse_" + i, spots, p).transform).ToArray();
                if (!un.watchSpot) un.watchSpot = Empty("WatchSpot", spots, new Vector3(3.3f, 0, zf - 1.2f)).transform;
            }

            // ---------- люк и глаз ----------
            if (!un.ceilingWhole) un.ceilingWhole = ceiling.gameObject;
            if (!un.ceilingHoled) un.ceilingHoled = BuildHoledCeiling(props, ceiling);
            if (!un.eye) BuildEye(un, props, h);

            // ---------- конфеты, которые не конфеты ----------
            var pool = game.candy;
            if (pool.remnants == null || pool.remnants.Length == 0 || pool.remnants.Any(r => !r))
            {
                var rem = Empty("Remnants", sys);
                pool.remnants = new[] { "Tooth", "Plaster", "Moth" }.Where(Has).Select(n =>
                {
                    var r = Model(n, rem.transform, Vector3.zero);
                    r.SetActive(false);
                    return r;
                }).ToArray();
            }

            // ---------- финал ----------
            fin.ceiling = new[] { ceiling, env.Find("CeilingExt") }.Where(t => t).Select(t => t.gameObject).Append(un.ceilingHoled).ToArray();
            if (!fin.fringeVeil) fin.fringeVeil = BuildFringeVeil(game.player.cam.transform, game.kit);
            if (!fin.room) BuildRoom(fin, props, yard);

            // Газон рассчитан на широкий двор и торчал бы из коробки: в комнате вместо него кусок точно по стенам.
            var turf = env.Find("Turf");
            fin.hideInRoom = (atmo.panels ?? new Renderer[0]).Where(r => r).Append(turf ? turf.GetComponent<Renderer>() : null).Where(r => r).ToArray();
            if (turf && !fin.room.transform.Find("BoxTurf"))
            {
                var group = CopyPlace("BoxTurf", fin.room.transform, turf);
                Vector3 a = turf.InverseTransformPoint(new Vector3(xl, 0, zb)), c = turf.InverseTransformPoint(new Vector3(xr, 0, zf));
                Flat("BoxTurf", group, a.x, c.x, a.z, c.z, turf.GetComponent<MeshFilter>().sharedMesh.bounds.center.y, true, turf.GetComponent<Renderer>().sharedMaterial, 1.8f);
            }
        }

        /// <summary>Такой же потолок, как в сцене, но с люком: четыре куска вокруг дыры. Рисунок неба совпадает с целым.</summary>
        static GameObject BuildHoledCeiling(Transform parent, Transform ceiling)
        {
            var group = CopyPlace("CeilingHoled", parent, ceiling);
            var b = ceiling.GetComponent<MeshFilter>().sharedMesh.bounds;
            var mat = ceiling.GetComponent<Renderer>().sharedMaterial;
            Vector3 a = ceiling.InverseTransformPoint(new Vector3(HoleX0, 0, HoleZ0)), c = ceiling.InverseTransformPoint(new Vector3(HoleX1, 0, HoleZ1));
            float y = b.center.y;
            Flat("CeilingHoled_L", group, b.min.x, a.x, b.min.z, b.max.z, y, false, mat, 4f);
            Flat("CeilingHoled_R", group, c.x, b.max.x, b.min.z, b.max.z, y, false, mat, 4f);
            Flat("CeilingHoled_B", group, a.x, c.x, b.min.z, a.z, y, false, mat, 4f);
            Flat("CeilingHoled_F", group, a.x, c.x, c.z, b.max.z, y, false, mat, 4f);
            group.gameObject.SetActive(false);
            return group.gameObject;
        }

        /// <summary>Пустышка с тем же положением и масштабом: куски внутри неё рисуют тот же узор, что и образец.</summary>
        static Transform CopyPlace(string name, Transform parent, Transform sample)
        {
            var t = Empty(name, parent).transform;
            t.SetPositionAndRotation(sample.position, sample.rotation);
            t.localScale = sample.lossyScale;
            return t;
        }

        // =============== высокий ===============

        static TallFigure BuildFigure(Transform parent)
        {
            GameObject go;
            if (Has("TallFigure")) go = Model("TallFigure", parent, Vector3.zero);
            else
            {
                go = Empty("TallFigure", parent);
                var ink = Mat("Silhouette", new Color(0.11f, 0.08f, 0.14f));
                var body = Empty("Body", go.transform);
                Prim(PrimitiveType.Capsule, body.transform, new Vector3(0, 1.4f, 0), new Vector3(0.6f, 1.4f, 0.4f), ink);
                Empty("Arm_L", go.transform, new Vector3(-0.3f, 2.12f, 0));
                Empty("Arm_R", go.transform, new Vector3(0.3f, 2.12f, 0));
            }
            go.name = "TallFigure";
            var f = go.AddComponent<TallFigure>();
            f.body = FindDeep(go.transform, "Body");
            f.armL = FindDeep(go.transform, "Arm_L");
            f.armR = FindDeep(go.transform, "Arm_R");
            f.hat = FindDeep(go.transform, "Hat");
            // бита — та же, что у игрока после «Кулаков покрепче»
            if (f.armR)
            {
                GameObject bat = Has("Bat_Baseball") ? Model("Bat_Baseball", f.armR, Vector3.zero)
                    : Prim(PrimitiveType.Cylinder, f.armR, Vector3.zero, new Vector3(0.07f, 0.4f, 0.07f), Mat("BatWood", new Color(0.62f, 0.42f, 0.25f)));
                bat.name = "FigureBat";
                // рукоять в кисти (конец руки ~0,85 м ниже плеча), бита свисает вдоль ноги
                var bb = LocalBounds(bat.transform, bat.transform);
                float len = Mathf.Max(bb.size.x, Mathf.Max(bb.size.y, bb.size.z));
                float k = 0.85f / Mathf.Max(0.01f, len);
                bat.transform.localScale = Vector3.one * k;
                bat.transform.localPosition = new Vector3(0, -0.82f, 0.02f);
                // самая длинная ось модели — вниз
                bat.transform.localRotation = bb.size.y >= bb.size.x && bb.size.y >= bb.size.z ? Quaternion.Euler(180, 0, 0)
                    : bb.size.z >= bb.size.x ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(0, 0, 90);
                f.bat = bat.transform;
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
            go.SetActive(false);
            return f;
        }

        // =============== вещи из детства ===============

        /// <summary>Поставить модель так, чтобы её наибольший размер был size, низ — на pos.y.</summary>
        static GameObject Fit(string model, Transform parent, Vector3 pos, float yaw, float size, string name)
        {
            var go = Model(model, parent, pos, yaw);
            go.name = name;
            var b = LocalBounds(go.transform, go.transform);
            float k = size / Mathf.Max(0.001f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            go.transform.localScale = Vector3.one * k;
            b = LocalBounds(go.transform, go.transform);
            go.transform.position += Vector3.up * (pos.y - (go.transform.position.y + b.min.y * k));
            return go;
        }

        static void InteractCollider(GameObject go, float min = 0.45f)
        {
            var b = LocalBounds(go.transform, go.transform);
            var c = go.AddComponent<BoxCollider>();
            c.isTrigger = true;
            c.center = b.center;
            float s = go.transform.lossyScale.x;
            c.size = Vector3.Max(b.size, Vector3.one * (min / Mathf.Max(0.001f, s)));
        }

        static Renderer FindRenderer(GameObject go, string child)
        {
            var t = FindDeep(go.transform, child);
            return t ? t.GetComponent<Renderer>() : null;
        }

        static Material PictureMat(string name)
        {
            // матовая бумага: картинку кладёт MemoryObject через MaterialPropertyBlock
            var m = Mat(name, Color.white, 0.05f);
            m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            EditorUtility.SetDirty(m);
            return m;
        }

        static IEnumerable<MemoryObject> BuildMemories(Transform parent, Bounds yard, Vector3 cake)
        {
            var group = Empty("Memories", parent).transform;
            var list = new List<MemoryObject>();
            foreach (var m in MakeMemories(group, yard, cake))
            {
                // позиции по стадиям — это низ вещи; переводим в положение её опорной точки
                float lift = m.transform.position.y - (m.stagePositions.Length > 0 ? m.stagePositions[0].y : 0);
                m.stagePositions = m.stagePositions.Select(p => p + Vector3.up * lift).ToArray();
                list.Add(m);
            }
            return list;
        }

        static IEnumerable<MemoryObject> MakeMemories(Transform group, Bounds yard, Vector3 cake)
        {
            float left = yard.min.x + 0.03f, front = yard.max.z - 0.03f;

            // фотография: стоит, прислонившись, и каждый день оказывается в новом месте
            if (Has("Polaroid"))
            {
                var go = Fit("Polaroid", group, new Vector3(-4.5f, 0, 1.1f), 200, 0.36f, "Memory_Photo");
                go.transform.rotation *= Quaternion.Euler(-14, 0, 0);
                var m = go.AddComponent<MemoryObject>();
                m.tiltEuler = new Vector3(-14, 0, 0);
                m.kind = MemoryKind.Photo;
                m.minStage = 1;
                m.picture = FindRenderer(go, "Image");
                if (m.picture) m.picture.sharedMaterial = PictureMat("PhotoImage");
                m.stagePositions = new[] { new Vector3(-4.5f, 0, 1.1f), new Vector3(1.1f, 0, 4.7f), new Vector3(3.9f, 0, -0.9f), new Vector3(0.5f, 0, 1.7f), new Vector3(-0.6f, 0, 1.0f) };
                m.stageYaw = new[] { 200f, 170f, 250f, 180f, 180f };
                InteractCollider(go);
                yield return m;
            }

            // детский рисунок на стене: скотчем, каждый раз ниже, к концу — на уровне глаз ребёнка
            if (Has("Drawing"))
            {
                var go = Fit("Drawing", group, new Vector3(left, 1.15f, 1.6f), 90, 0.7f, "Memory_Drawing");
                var m = go.AddComponent<MemoryObject>();
                m.kind = MemoryKind.Drawing;
                m.minStage = 2;
                m.picture = FindRenderer(go, "Paper");
                if (m.picture) m.picture.sharedMaterial = PictureMat("DrawingPaper");
                m.stagePositions = new[] { new Vector3(left, 1.15f, 1.6f), new Vector3(-3.1f, 1.2f, front), new Vector3(left, 0.55f, -2.0f), new Vector3(2.4f, 0.5f, front), new Vector3(left, 0.45f, 3.6f) };
                m.stageYaw = new[] { 90f, 180f, 90f, 180f, 90f };
                InteractCollider(go, 0.5f);
                yield return m;
            }

            // открытка у торта
            if (Has("Card"))
            {
                var go = Fit("Card", group, cake + new Vector3(0.95f, 0, -0.35f), 160, 0.38f, "Memory_Card");
                var m = go.AddComponent<MemoryObject>();
                m.kind = MemoryKind.Card;
                m.minStage = 2;
                m.stagePositions = new[] { cake + new Vector3(0.95f, 0, -0.35f), new Vector3(-3.4f, 0, 4.2f), new Vector3(-0.9f, 0, 0.9f), new Vector3(2.4f, 0, 2.2f), new Vector3(0.4f, 0, 0.8f) };
                m.stageYaw = new[] { 160f, 130f, 190f, 220f, 180f };
                InteractCollider(go);
                yield return m;
            }

            // подарок: внутри каждый раз другое
            if (Has("GiftBox"))
            {
                var go = Fit("GiftBox", group, new Vector3(-4.9f, 0, 1.7f), 25, 0.55f, "Memory_Gift");
                var m = go.AddComponent<MemoryObject>();
                m.kind = MemoryKind.Gift;
                m.minStage = 1;
                m.lid = FindDeep(go.transform, "Lid");
                m.stagePositions = new[] { new Vector3(-4.9f, 0, 1.7f), new Vector3(-4.6f, 0, -1.8f), new Vector3(4.6f, 0, 3.9f), new Vector3(-1.2f, 0, 0.9f), new Vector3(0.9f, 0, 0.7f), new Vector3(0, 0, 1.1f) };
                m.stageYaw = new[] { 25f, 70f, 210f, 150f, 180f, 180f };
                InteractCollider(go);
                yield return m;
            }

            // шкатулка — с первого дня. Сначала мелодия чистая, потом плывёт, потом играет задом наперёд
            if (Has("MusicBox"))
            {
                var go = Fit("MusicBox", group, new Vector3(2.7f, 0, 2.1f), 210, 0.42f, "Memory_MusicBox");
                var m = go.AddComponent<MemoryObject>();
                m.kind = MemoryKind.MusicBox;
                m.minStage = 0;
                m.spinner = FindDeep(go.transform, "Spinner");
                m.crank = FindDeep(go.transform, "Crank");
                m.stagePositions = new[] { new Vector3(2.7f, 0, 2.1f), new Vector3(2.7f, 0, 2.1f), new Vector3(-2.5f, 0, 3.4f), new Vector3(4.4f, 0, 0.4f), new Vector3(-4.8f, 0, 4.4f), new Vector3(0.7f, 0, 1.2f), new Vector3(0, 0, 0.9f) };
                m.stageYaw = new[] { 210f, 210f, 150f, 250f, 135f, 190f, 180f };
                InteractCollider(go);
                yield return m;
            }
        }

        static GameObject BuildGuestTable(Transform parent)
        {
            var g = Empty("GuestTable", parent, new Vector3(-4.1f, 0, -0.2f), new Vector3(0, 12, 0));
            if (Has("Table")) Model("Table", g.transform, Vector3.zero);
            else Prim(PrimitiveType.Cube, g.transform, new Vector3(0, 0.35f, 0), new Vector3(1.2f, 0.7f, 0.8f), Mat("TableWhite", Color.white));
            Vector3[] chairs = { new(0, 0, 0.75f), new(0, 0, -0.75f), new(0.95f, 0, 0), new(-0.95f, 0, 0) };
            for (int i = 0; i < chairs.Length; i++)
            {
                float yaw = Quaternion.LookRotation(-chairs[i]).eulerAngles.y;
                var chair = Has("Chair") ? Model("Chair", g.transform, chairs[i], yaw) : Prim(PrimitiveType.Cube, g.transform, chairs[i] + Vector3.up * 0.25f, new Vector3(0.4f, 0.5f, 0.4f), Mat("ChairPink", new Color(1f, 0.7f, 0.8f)));
                chair.name = "EmptyChair";
                // колпаки лежат на пустых сиденьях: гости не пришли
                if (Has("PartyHat"))
                {
                    var hat = Model("PartyHat", g.transform, chairs[i] + Vector3.up * 0.47f, yaw + 30 * i);
                    if (i % 2 == 1) hat.transform.rotation *= Quaternion.Euler(0, 0, 95);
                }
            }
            var col = g.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.45f, 0);
            col.size = new Vector3(2.2f, 0.9f, 1.9f);
            g.SetActive(false);
            return g;
        }

        // =============== глаз ===============

        static void BuildEye(Unraveling un, Transform env, float h)
        {
            var eyeRoot = Empty("CeilingEye", env, new Vector3((HoleX0 + HoleX1) / 2f, h + 0.62f, (HoleZ0 + HoleZ1) / 2f));
            // темнота над люком: без неё сквозь дыру видно небо-фон
            var dark = Mat("AboveCeiling", new Color(0.04f, 0.02f, 0.05f), 0f);
            Prim(PrimitiveType.Cube, eyeRoot.transform, new Vector3(0, 0.75f, 0), new Vector3(1.7f, 0.05f, 1.7f), dark, default, false, "ShroudTop");
            foreach (var (p, s) in new[] { (new Vector3(0.84f, 0.1f, 0), new Vector3(0.05f, 1.4f, 1.7f)), (new Vector3(-0.84f, 0.1f, 0), new Vector3(0.05f, 1.4f, 1.7f)), (new Vector3(0, 0.1f, 0.84f), new Vector3(1.7f, 1.4f, 0.05f)), (new Vector3(0, 0.1f, -0.84f), new Vector3(1.7f, 1.4f, 0.05f)) })
                Prim(PrimitiveType.Cube, eyeRoot.transform, p, s, dark, default, false, "Shroud");
            if (Has("GiantEye"))
            {
                // модель смотрит вдоль +Z; повернуть вниз, во двор
                var eye = Model("GiantEye", eyeRoot.transform, Vector3.zero);
                eye.transform.localRotation = Quaternion.Euler(90, 0, 0);
                eye.transform.localScale = Vector3.one * 1.15f;
                un.eyeBall = FindDeep(eye.transform, "Ball");
                un.eyeLidUp = FindDeep(eye.transform, "LidUp");
                un.eyeLidDown = FindDeep(eye.transform, "LidDown");
                foreach (var r in eye.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            // слабый тёплый свет из-за люка, чтобы мокрый белок блестел
            NewLight("EyeGlint", eyeRoot.transform, LightType.Point, new Vector3(0, -0.9f, 0.3f), new Color(1f, 0.85f, 0.8f), 0.6f, 2.2f);
            un.eye = eyeRoot.transform;
            eyeRoot.SetActive(false);
        }

        // =============== бахрома перед глазами (внутри пиньяты) ===============

        static GameObject BuildFringeVeil(Transform cam, WorldKit kit)
        {
            var veil = Empty("FringeVeil", cam);
            Color[] cols = kit && kit.fringe != null && kit.fringe.Length > 0 ? kit.fringe
                : new[] { new Color(1f, .31f, .64f), new Color(1f, .54f, .17f), new Color(1f, .82f, .25f), new Color(.37f, .82f, .42f), new Color(.25f, .72f, .94f), new Color(.61f, .36f, .9f) };
            var mats = cols.Select((c, i) => Mat("Veil" + i, c, 0.1f)).ToArray();
            var rnd = new System.Random(5);
            // сверху висит бахрома, по краям — полосы бумаги, как стенки картонного тела
            for (int i = 0; i < 26; i++)
            {
                float x = -0.26f + i * 0.52f / 25f + (float)(rnd.NextDouble() - 0.5) * 0.01f;
                float len = 0.07f + (float)rnd.NextDouble() * 0.06f;
                Prim(PrimitiveType.Cube, veil.transform, new Vector3(x, 0.16f - len * 0.5f, 0.26f), new Vector3(0.012f, len, 0.002f), mats[i % mats.Length], new Vector3(0, 0, (float)(rnd.NextDouble() - 0.5) * 14f), false, "Strand");
            }
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 8; i++)
                    Prim(PrimitiveType.Cube, veil.transform, new Vector3(s * (0.27f - i * 0.004f), 0.12f - i * 0.035f, 0.26f), new Vector3(0.03f, 0.03f, 0.002f), mats[(i + (s > 0 ? 3 : 0)) % mats.Length], new Vector3(0, 0, s * 20), false, "Side");
            SetLayer(veil, Mirror.FirstPersonLayer);
            foreach (var r in veil.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            veil.SetActive(false);
            return veil;
        }

        // =============== комната вокруг коробки ===============

        static void BuildRoom(Finale fin, Transform parent, Bounds yard)
        {
            var room = Empty("RealRoom", parent);
            fin.room = room;
            float h = yard.center.y;

            // ---- коробка: её стенки — снаружи стен двора ----
            Vector3 boxMin = new(yard.min.x - 0.35f, -0.3f, yard.min.z - 0.35f), boxMax = new(yard.max.x + 0.35f, h + 0.35f, yard.max.z + 0.35f);
            Vector3 boxSize = boxMax - boxMin, boxMid = (boxMin + boxMax) * 0.5f;
            float k = 30f; // во сколько раз комната больше настоящей
            Transform lidRoot = null;
            if (Has("ShoeBox"))
            {
                var box = Model("ShoeBox", room.transform, Vector3.zero);
                box.name = "ShoeBox";
                var baseT = FindDeep(box.transform, "Base");
                var bb = LocalBounds(box.transform, baseT ? baseT : box.transform);
                var s = new Vector3(boxSize.x / Mathf.Max(0.001f, bb.size.x), boxSize.y / Mathf.Max(0.001f, bb.size.y), boxSize.z / Mathf.Max(0.001f, bb.size.z));
                box.transform.localScale = s;
                box.transform.position = boxMid - Vector3.Scale(bb.center, s);
                k = (s.x + s.z) * 0.5f;
                // крышка лежит на полу рядом, этикеткой вверх
                var lid = FindDeep(box.transform, "Lid");
                var label = FindDeep(box.transform, "Label");
                if (lid)
                {
                    lidRoot = Empty("Lid", room.transform).transform;
                    lid.SetParent(lidRoot, false);
                    if (label) label.SetParent(lidRoot, false);
                    foreach (var t in new[] { lid, label })
                        if (t) { t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; }
                    lidRoot.localScale = new Vector3(s.x, s.y, s.z) * 1.02f;
                    var lb = LocalBounds(lidRoot, lidRoot);
                    lidRoot.position = new Vector3(boxMax.x + lb.size.x * s.x * 0.62f, -0.3f - lb.min.y * s.y, boxMid.z + 3f);
                    lidRoot.rotation = Quaternion.Euler(0, 14, 0);
                    if (label) fin.boxLabel = label.GetComponent<Renderer>();
                    if (fin.boxLabel) fin.boxLabel.sharedMaterial = PictureMat("BoxLabel");
                }
            }
            fin.boxCenter = Empty("BoxCenter", room.transform, new Vector3(boxMid.x, h * 0.5f, boxMid.z)).transform;
            fin.roomScale = k;

            // ---- пол, стены ----
            float floorY = -0.3f;
            var wood = Mat("Real_RoomFloor", new Color(0.2f, 0.14f, 0.11f), 0.25f);
            var wall = Mat("Real_RoomWall", new Color(0.17f, 0.18f, 0.27f), 0.05f);
            Prim(PrimitiveType.Cube, room.transform, new Vector3(0, floorY - 0.5f, 0), new Vector3(7f * k, 1f, 7f * k), wood, default, false, "Floor");
            // щели между досками: тёмные полосы
            var seam = Mat("Real_RoomFloorSeam", new Color(0.09f, 0.06f, 0.05f));
            for (int i = -10; i <= 10; i++)
                Prim(PrimitiveType.Cube, room.transform, new Vector3(i * 0.16f * k, floorY + 0.01f, 0), new Vector3(0.006f * k, 0.02f, 7f * k), seam, default, false, "FloorSeam");
            float wallH = 2.6f * k;
            float zBack = 1.8f * k, zFront = -2.3f * k, xL = -2.5f * k, xR = 3.1f * k;
            Prim(PrimitiveType.Cube, room.transform, new Vector3((xL + xR) / 2, floorY + wallH / 2, zBack + 0.02f * k), new Vector3(xR - xL, wallH, 0.04f * k), wall, default, false, "WallDoor");
            Prim(PrimitiveType.Cube, room.transform, new Vector3((xL + xR) / 2, floorY + wallH / 2, zFront), new Vector3(xR - xL, wallH, 0.04f * k), wall, default, false, "WallBed");
            Prim(PrimitiveType.Cube, room.transform, new Vector3(xL, floorY + wallH / 2, (zBack + zFront) / 2), new Vector3(0.04f * k, wallH, zBack - zFront), wall, default, false, "WallLeft");
            Prim(PrimitiveType.Cube, room.transform, new Vector3(xR, floorY + wallH / 2, (zBack + zFront) / 2), new Vector3(0.04f * k, wallH, zBack - zFront), wall, default, false, "WallRight");
            // плинтус
            var skirt = Mat("Real_RoomSkirt", new Color(0.82f, 0.8f, 0.76f));
            Prim(PrimitiveType.Cube, room.transform, new Vector3((xL + xR) / 2, floorY + 0.04f * k, zBack - 0.01f * k), new Vector3(xR - xL, 0.08f * k, 0.02f * k), skirt, default, false, "Skirting");

            // ---- кровать за спиной ребёнка ----
            var bed = Empty("Bed", room.transform, new Vector3(-0.9f * k, floorY, -1.45f * k));
            var frame = Mat("Real_BedFrame", new Color(0.36f, 0.24f, 0.18f), 0.2f);
            var sheet = Mat("Real_BedSheet", new Color(0.62f, 0.7f, 0.88f), 0.1f);
            var blanket = Mat("Real_BedBlanket", new Color(0.86f, 0.62f, 0.78f), 0.1f);
            Prim(PrimitiveType.Cube, bed.transform, new Vector3(0, 0.3f * k, 0), new Vector3(2.0f * k, 0.12f * k, 1.0f * k), frame, default, false, "Frame");
            Prim(PrimitiveType.Cube, bed.transform, new Vector3(0, 0.45f * k, 0), new Vector3(1.96f * k, 0.18f * k, 0.96f * k), sheet, default, false, "Mattress");
            Prim(PrimitiveType.Cube, bed.transform, new Vector3(0.2f * k, 0.56f * k, 0), new Vector3(1.5f * k, 0.06f * k, 1.0f * k), blanket, default, false, "Blanket");
            Prim(PrimitiveType.Cube, bed.transform, new Vector3(0.2f * k, 0.36f * k, 0.5f * k), new Vector3(1.5f * k, 0.42f * k, 0.03f * k), blanket, new Vector3(-6, 0, 0), false, "BlanketDrop");
            Prim(PrimitiveType.Cube, bed.transform, new Vector3(-0.75f * k, 0.6f * k, 0), new Vector3(0.36f * k, 0.12f * k, 0.6f * k), Mat("Real_Pillow", new Color(0.94f, 0.93f, 0.9f)), default, false, "Pillow");
            Prim(PrimitiveType.Cube, bed.transform, new Vector3(-1.0f * k, 0.5f * k, 0), new Vector3(0.06f * k, 1.0f * k, 1.0f * k), frame, default, false, "Headboard");
            foreach (var (x, z) in new[] { (-0.95f, -0.45f), (0.95f, -0.45f), (-0.95f, 0.45f), (0.95f, 0.45f) })
                Prim(PrimitiveType.Cube, bed.transform, new Vector3(x * k, 0.12f * k, z * k), new Vector3(0.06f * k, 0.24f * k, 0.06f * k), frame, default, false, "Leg");

            // ---- ребёнок сидит у коробки, обняв колени, и смотрит в неё ----
            Vector3 childPos = new(-0.62f * k, floorY, 0.18f * k);
            if (Has("ChildCurled"))
            {
                var child = Model("ChildCurled", room.transform, childPos);
                child.name = "Child";
                child.transform.localScale = Vector3.one * k;
                Vector3 look = Vector3.ProjectOnPlane(fin.boxCenter.position - childPos, Vector3.up);
                child.transform.rotation = Quaternion.LookRotation(look);
                var cb = LocalBounds(child.transform, child.transform);
                child.transform.position += Vector3.up * (floorY - (child.transform.position.y + cb.min.y * k));
                var top = child.transform.TransformPoint(new Vector3(cb.center.x, cb.max.y - cb.size.y * 0.12f, cb.center.z + cb.size.z * 0.2f));
                fin.childHead = Empty("ChildHead", room.transform, top).transform;
            }
            else fin.childHead = Empty("ChildHead", room.transform, childPos + Vector3.up * 0.6f * k).transform;

            // ---- дверь и свет под ней ----
            Vector3 doorPos = new(0.3f * k, floorY, zBack);
            if (Has("RealDoor"))
            {
                var door = Model("RealDoor", room.transform, doorPos, 180);
                door.name = "Door";
                door.transform.localScale = Vector3.one * k;
                var db = LocalBounds(door.transform, door.transform);
                door.transform.position += Vector3.up * (floorY - (door.transform.position.y + db.min.y * k));
            }
            var warm = Mat("DoorLeak", new Color(1f, 0.8f, 0.55f), 0.2f, new Color(9f, 6f, 3f));
            var strip = Prim(PrimitiveType.Cube, room.transform, doorPos + new Vector3(0, 0.011f * k, -0.006f * k), new Vector3(0.86f * k, 0.022f * k, 0.01f * k), warm, default, false, "DoorStrip");
            strip.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            // свет из-под двери ложится на пол ступенями — без опоры на точечный свет:
            // огромный пол освещают десятки ламп двора, и URP отбрасывает лишние
            for (int i = 0; i < 3; i++)
            {
                float f = 1f - i * 0.36f;
                var spill = Mat("DoorSpill" + i, new Color(0.35f, 0.24f, 0.14f) * f, 0f, new Color(3.2f, 2f, 0.95f) * f * f);
                var sp = Prim(PrimitiveType.Cube, room.transform, doorPos + new Vector3(0, 0.0015f * k + i * 0.0004f * k, -(0.07f + i * 0.13f) * k),
                    new Vector3((0.86f + i * 0.16f) * k, 0.002f * k, 0.13f * k), spill, default, false, "DoorSpill");
                sp.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            fin.doorStrip = strip.transform;
            var leak = NewLight("DoorLeakLight", room.transform, LightType.Spot, doorPos + new Vector3(0, 0.06f * k, -0.01f * k), new Color(1f, 0.72f, 0.42f), 260f, 2.2f * k, new Vector3(24, 180, 0));
            leak.spotAngle = 150;
            leak.innerSpotAngle = 110;
            fin.doorLight = leak;
            var shadow = Mat("FeetShadow", new Color(0.02f, 0.015f, 0.02f));
            fin.feet = new[] { -0.13f, 0.12f }.Select((x, i) =>
            {
                // две полосы тени поперёк света: кто-то стоит за дверью
                var f = Empty("Foot" + i, room.transform, doorPos + new Vector3(x * k, 0.004f * k, -0.2f * k));
                var sh = Prim(PrimitiveType.Cube, f.transform, Vector3.zero, new Vector3(0.11f * k, 0.002f * k, 0.4f * k), shadow, default, false, "Shadow");
                sh.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                // и на самой полоске света
                Prim(PrimitiveType.Cube, f.transform, new Vector3(0, 0.008f * k, 0.193f * k), new Vector3(0.11f * k, 0.024f * k, 0.004f * k), shadow, default, false, "ShadowStrip");
                f.transform.localScale = new Vector3(0.01f, 1, 1);
                return f.transform;
            }).ToArray();

            // ---- окно и луна: единственный свет в комнате, кроме двери ----
            var glass = Mat("MoonWindow", new Color(0.55f, 0.65f, 0.95f), 0.1f, new Color(0.5f, 0.62f, 1.1f));
            var sash = Mat("WindowSash", new Color(0.75f, 0.76f, 0.8f), 0.2f);
            Vector3 win = new(xR - 0.025f * k, floorY + 1.45f * k, 0.35f * k);
            var pane = Prim(PrimitiveType.Cube, room.transform, win, new Vector3(0.01f * k, 1.1f * k, 0.9f * k), glass, default, false, "WindowPane");
            pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Prim(PrimitiveType.Cube, room.transform, win + Vector3.left * 0.01f * k, new Vector3(0.02f * k, 1.1f * k, 0.04f * k), sash, default, false, "SashV");
            Prim(PrimitiveType.Cube, room.transform, win + Vector3.left * 0.01f * k, new Vector3(0.02f * k, 0.04f * k, 0.9f * k), sash, default, false, "SashH");
            Prim(PrimitiveType.Cube, room.transform, win + new Vector3(-0.05f * k, -0.57f * k, 0), new Vector3(0.12f * k, 0.04f * k, 1.0f * k), sash, default, false, "Sill");
            var moon = NewLight("Moon", room.transform, LightType.Directional, win, new Color(0.62f, 0.7f, 1f), 1.15f, 0f, new Vector3(32, -112, 0));
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.85f;

            // ---- камера финала ----
            var camGo = Empty("RoomCam", room.transform.parent);
            var rc = camGo.AddComponent<Camera>();
            rc.fieldOfView = 55f;
            rc.nearClipPlane = 0.05f;
            rc.farClipPlane = 12f * k;
            rc.clearFlags = CameraClearFlags.SolidColor;
            rc.backgroundColor = Color.black;
            rc.cullingMask = ~((1 << Mirror.ReflectionLayer) | (1 << Mirror.FirstPersonLayer));
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<AudioListener>().enabled = false;
            rc.enabled = false;
            fin.roomCam = rc;

            room.SetActive(false);
        }
    }
}

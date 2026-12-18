using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static HBA.EditorTools.BuildUtil;

namespace HBA.EditorTools
{
    /// <summary>Собирает сцену Main: комната, системы, игрок, пиньята, стол улучшений, полка, торт, интерфейс.
    /// Комната: x от -3.5 до 3.5, z от -4 (дверь) до 4 (торт), потолок 2.7 м.</summary>
    public static class SceneBuilder
    {
        public const string ScenePath = Root + "/Scenes/Main.unity";

        static Dictionary<string, Material> M => AssetsBuilder.Mats;
        static StyleKit St => AssetsBuilder.Style;
        static Font F => AssetsBuilder.Style.font;
        static Color Ink => AssetsBuilder.Style.ink;

        public static void Build()
        {
            EnsureFolder(Root + "/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var env = Empty("Environment", null).transform;
            var lights = new List<Light>();
            BuildRoom(env);
            BuildLighting(env, lights);

            // ---- системы ----
            var sys = Empty("Systems", null);
            var game = sys.AddComponent<Game>();
            game.balance = AssetsBuilder.Balance;
            game.style = St;
            sys.AddComponent<HitStop>();
            sys.AddComponent<Sfx>();
            var fx = sys.AddComponent<Fx>();
            BuildParticles(sys.transform, fx);
            var music = sys.AddComponent<AudioSource>();
            music.clip = St.roomTone; music.loop = true; music.playOnAwake = true; music.volume = 0.25f; music.spatialBlend = 0;

            // ---- игрок ----
            var player = BuildPlayer(out var cam, out var bat);

            // ---- конфеты ----
            var poolGo = Empty("CandyPool", null);
            var pool = poolGo.AddComponent<CandyPool>();
            pool.prefabs = AssetsBuilder.BuildCandyPrefabs();
            pool.collector = Empty("CandyCollector", player.transform, new Vector3(0, 1.0f, 0.25f)).transform;

            // ---- пиньята ----
            var hangerGo = Empty("PinataHanger", null, new Vector3(0, 0, 0.2f));
            var hanger = hangerGo.AddComponent<PinataHanger>();
            hanger.hook = Empty("Hook", hangerGo.transform, new Vector3(0, 2.68f, 0)).transform;
            Prim(PrimitiveType.Cylinder, hanger.hook, new Vector3(0, 0.02f, 0), new Vector3(0.08f, 0.02f, 0.08f), M["M_Ink"]);
            hanger.candy = pool;
            var rope = hangerGo.AddComponent<LineRenderer>();
            rope.positionCount = 2;
            rope.startWidth = rope.endWidth = 0.012f;
            rope.sharedMaterial = M["M_Rope"];
            rope.shadowCastingMode = ShadowCastingMode.Off;
            hanger.rope = rope;

            // ---- стол с палкой ----
            var stick = BuildStickTable(lights);

            // ---- торт ----
            var cake = BuildCakeTable(out var yearCard, lights);

            // ---- стол улучшений ----
            var stands = BuildUpgradeTable();

            // ---- полка выбора пиньяты ----
            BuildShelf(hanger);

            // ---- гость ----
            var guest = BuildGuest(hanger);

            // ---- мелочи, шутки, странность ----
            var oddity = BuildProps(env, cam, lights, guest);

            // ---- интерфейс ----
            var hud = BuildUi(player, out var finale);
            finale.player = player;
            finale.hanger = hanger;
            finale.hud = hud;
            finale.yearCard = yearCard;
            finale.roomLights = lights.ToArray();
            finale.music = music;
            cake.finale = finale;

            var onb = sys.AddComponent<Onboarding>();
            onb.hud = hud;
            onb.stick = stick;
            onb.hanger = hanger;
            onb.stands = stands;

            BuildPostFx();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene> { new(ScenePath, true) };
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ================= комната =================

        static void BuildRoom(Transform env)
        {
            var room = Empty("Room", env).transform;
            Prim(PrimitiveType.Cube, room, new Vector3(0, -0.05f, 0), new Vector3(7, 0.1f, 8), M["M_Floor"], default, true, "Floor");
            Prim(PrimitiveType.Cube, room, new Vector3(0, 2.75f, 0), new Vector3(7, 0.1f, 8), M["M_Wall"], default, true, "Ceiling");
            Prim(PrimitiveType.Cube, room, new Vector3(-3.55f, 1.35f, 0), new Vector3(0.1f, 2.7f, 8), M["M_Wall"], default, true, "Wall_W");
            Prim(PrimitiveType.Cube, room, new Vector3(3.55f, 1.35f, 0), new Vector3(0.1f, 2.7f, 8), M["M_Wall"], default, true, "Wall_E");
            Prim(PrimitiveType.Cube, room, new Vector3(0, 1.35f, 4.05f), new Vector3(7.2f, 2.7f, 0.1f), M["M_Wall"], default, true, "Wall_N");
            // южная стена с дверным проёмом по центру
            Prim(PrimitiveType.Cube, room, new Vector3(-2.2f, 1.35f, -4.05f), new Vector3(2.8f, 2.7f, 0.1f), M["M_Wall"], default, true, "Wall_S_L");
            Prim(PrimitiveType.Cube, room, new Vector3(2.2f, 1.35f, -4.05f), new Vector3(2.8f, 2.7f, 0.1f), M["M_Wall"], default, true, "Wall_S_R");
            Prim(PrimitiveType.Cube, room, new Vector3(0, 2.4f, -4.05f), new Vector3(1.6f, 0.6f, 0.1f), M["M_Wall"], default, true, "Wall_S_Top");
            // приоткрытая дверь и тёмный коридор за ней
            Prim(PrimitiveType.Cube, room, new Vector3(0, 1.05f, -5.2f), new Vector3(1.6f, 2.1f, 2.2f), M["M_Ink"], default, true, "Hallway");
            var door = Empty("DoorPivot", room, new Vector3(-0.78f, 0, -4.12f), new Vector3(0, 60, 0)).transform; // открыта наружу, в коридор
            Prim(PrimitiveType.Cube, door, new Vector3(0.75f, 1.05f, 0), new Vector3(1.5f, 2.08f, 0.05f), M["M_Kraft"], default, true, "Door");
            // плинтус — чтобы стены не висели в воздухе
            foreach (var (pos, size) in new[] {
                (new Vector3(-3.48f, 0.05f, 0), new Vector3(0.04f, 0.1f, 8f)), (new Vector3(3.48f, 0.05f, 0), new Vector3(0.04f, 0.1f, 8f)),
                (new Vector3(0, 0.05f, 3.98f), new Vector3(7f, 0.1f, 0.04f)) })
                Prim(PrimitiveType.Cube, room, pos, size, M["M_Kraft"]);
            // невидимая стенка в проёме: уйти из комнаты нельзя
            var block = new GameObject("DoorBlocker", typeof(BoxCollider));
            block.transform.SetParent(room, false);
            block.transform.localPosition = new Vector3(0, 1.2f, -4.05f);
            block.GetComponent<BoxCollider>().size = new Vector3(1.6f, 2.4f, 0.2f);
        }

        static void BuildLighting(Transform env, List<Light> lights)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.46f, 0.42f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.35f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.2f, 0.17f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            var main = NewLight("Light_Ceiling", env, LightType.Point, new Vector3(0.2f, 2.2f, 0.4f), new Color(1f, 0.86f, 0.68f), 2.6f, 9f);
            main.shadows = LightShadows.Soft;
            main.shadowStrength = 0.7f;
            lights.Add(main);
            lights.Add(NewLight("Light_Fill_Cake", env, LightType.Point, new Vector3(-1.2f, 2.2f, 2.6f), new Color(1f, 0.8f, 0.6f), 1.4f, 6f));
            lights.Add(NewLight("Light_Fill_Door", env, LightType.Point, new Vector3(1.4f, 2.2f, -2.6f), new Color(1f, 0.84f, 0.7f), 1.1f, 6f));
        }

        static Light NewLight(string name, Transform parent, LightType type, Vector3 pos, Color c, float intensity, float range, Vector3 euler = default)
        {
            var go = Empty(name, parent, pos, euler);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        // ================= частицы =================

        static void BuildParticles(Transform parent, Fx fx)
        {
            var palette = new Gradient();
            palette.SetKeys(new[] {
                new GradientColorKey(St.main, 0f), new GradientColorKey(St.main, 0.3f), new GradientColorKey(St.yellow, 0.31f),
                new GradientColorKey(St.yellow, 0.6f), new GradientColorKey(St.teal, 0.61f), new GradientColorKey(St.cream, 1f) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            palette.mode = GradientMode.Fixed;

            fx.scraps = Particles("FX_Scraps", parent, palette, 1.1f, 0.025f, 0.06f, 1.2f);
            fx.confetti = Particles("FX_Confetti", parent, palette, 2.2f, 0.02f, 0.04f, 0.6f);
            var dustG = new Gradient();
            dustG.SetKeys(new[] { new GradientColorKey(St.cream, 0), new GradientColorKey(St.kraft, 1) }, new[] { new GradientAlphaKey(0.7f, 0), new GradientAlphaKey(0.7f, 1) });
            fx.dust = Particles("FX_Dust", parent, dustG, 0.9f, 0.04f, 0.09f, -0.05f);
            var sparkG = new Gradient();
            sparkG.SetKeys(new[] { new GradientColorKey(St.yellow, 0), new GradientColorKey(new Color(1f, 0.95f, 0.7f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            fx.sparks = Particles("FX_Sparks", parent, sparkG, 0.5f, 0.01f, 0.025f, 0.4f);
        }

        static ParticleSystem Particles(string name, Transform parent, Gradient colors, float life, float sizeMin, float sizeMax, float gravity)
        {
            var go = Empty(name, parent);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 800;
            var em = ps.emission; em.rateOverTime = 0;
            var shape = ps.shape; shape.enabled = false;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-6, 6); rot.y = new ParticleSystem.MinMaxCurve(-6, 6); rot.z = new ParticleSystem.MinMaxCurve(-6, 6);
            var vel = ps.limitVelocityOverLifetime; vel.enabled = true; vel.dampen = 0.08f; vel.limit = 0.6f; // бумага быстро тормозит в воздухе
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.8f, 1), new Keyframe(1, 0)));
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.quality = ParticleSystemCollisionQuality.Low;
            col.bounce = 0.1f; col.dampen = 0.6f; col.lifetimeLoss = 0; col.collidesWith = ~(1 << 2);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = M["M_Particle"];
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            r.alignment = ParticleSystemRenderSpace.World;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // ================= игрок =================

        static PlayerController BuildPlayer(out Camera cam, out BatSwing bat)
        {
            var go = new GameObject("Player");
            go.transform.position = new Vector3(-0.15f, 0, -3.05f);
            go.layer = 2;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.7f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.85f, 0);
            var head = Empty("Head", go.transform, new Vector3(0, 1.6f, 0));
            var shake = Empty("ShakePivot", head.transform);
            shake.AddComponent<CameraShake>();
            var camGo = Empty("Camera", shake.transform);
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.fieldOfView = 70;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.08f, 0.07f);
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var holder = Empty("BatHolder", camGo.transform);
            bat = holder.AddComponent<BatSwing>();
            bat.holder = holder.transform;
            bat.cam = camGo.transform;
            var tiers = new GameObject[3];
            for (int i = 0; i < 3; i++)
            {
                tiers[i] = AssetsBuilder.BatVisual(i, holder.transform);
                foreach (var r in tiers[i].GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                SetLayerRecursive(tiers[i], 2);
            }
            bat.tiers = tiers;

            var pc = go.AddComponent<PlayerController>();
            pc.head = head.transform;
            pc.cam = cam;
            pc.bat = bat;
            pc.startPitch = 32f;
            return pc;
        }

        // ================= столы =================

        static GameObject Table(Transform parent, Vector3 pos, float yaw, Vector2 size, float height = 0.75f, string name = "Table")
        {
            var t = Empty(name, parent, pos, new Vector3(0, yaw, 0));
            var model = Model("Table");
            if (model)
            {
                var m = PlaceModel(model, t.transform);
                m.transform.localScale = new Vector3(size.x / 1.2f, height / 0.75f, size.y / 0.7f);
            }
            else
            {
                Prim(PrimitiveType.Cube, t.transform, new Vector3(0, height - 0.025f, 0), new Vector3(size.x, 0.05f, size.y), M["M_Kraft"], new Vector3(0, 0, 0.6f));
                for (int i = 0; i < 4; i++)
                    Prim(PrimitiveType.Cube, t.transform, new Vector3((i % 2 == 0 ? 1 : -1) * (size.x / 2 - 0.05f), (height - 0.05f) / 2, (i < 2 ? 1 : -1) * (size.y / 2 - 0.05f)), new Vector3(0.05f, height - 0.05f, 0.05f), M["M_Cardboard"]);
            }
            var col = t.AddComponent<BoxCollider>();
            col.center = new Vector3(0, height / 2, 0);
            col.size = new Vector3(size.x, height, size.y);
            return t;
        }

        static StickPickup BuildStickTable(List<Light> lights)
        {
            var parent = Empty("StickCorner", null).transform;
            var table = Table(parent, new Vector3(-0.15f, 0, -1.95f), 3f, new Vector2(0.8f, 0.5f), 0.75f, "StickTable");
            // палка лежит на столе
            var stickGo = Empty("Stick", table.transform, new Vector3(0.05f, 0.78f, 0), new Vector3(0, 0, 0));
            var vis = AssetsBuilder.BatVisual(0, stickGo.transform);
            vis.transform.localRotation = Quaternion.Euler(0, 80, 90);
            vis.transform.localPosition = new Vector3(0.3f, 0.02f, 0);
            var pick = stickGo.AddComponent<StickPickup>();
            pick.model = vis;
            var col = stickGo.AddComponent<BoxCollider>();
            col.size = new Vector3(0.8f, 0.3f, 0.3f);
            col.isTrigger = true;
            // тёплая лампа над палкой
            var lampModel = Model("Lamp");
            var lampGo = Empty("Lamp", table.transform, new Vector3(-0.28f, 0.75f, 0.12f), new Vector3(0, 30, 0));
            if (lampModel) PlaceModel(lampModel, lampGo.transform);
            else
            {
                Prim(PrimitiveType.Cylinder, lampGo.transform, new Vector3(0, 0.01f, 0), new Vector3(0.14f, 0.01f, 0.14f), M["M_Ink"]);
                Prim(PrimitiveType.Cylinder, lampGo.transform, new Vector3(0, 0.22f, 0), new Vector3(0.015f, 0.22f, 0.015f), M["M_Ink"], new Vector3(0, 0, -12));
                Prim(PrimitiveType.Cylinder, lampGo.transform, new Vector3(0.12f, 0.44f, 0), new Vector3(0.14f, 0.06f, 0.14f), M["M_Yellow"], new Vector3(0, 0, 35));
                Prim(PrimitiveType.Sphere, lampGo.transform, new Vector3(0.14f, 0.41f, 0), new Vector3(0.05f, 0.05f, 0.05f), M["M_Flame"]);
            }
            var spot = NewLight("Light_Lamp", lampGo.transform, LightType.Spot, new Vector3(0.14f, 0.42f, 0), new Color(1f, 0.78f, 0.5f), 4.5f, 2.2f, new Vector3(80, 20, 0));
            spot.spotAngle = 75;
            pick.lamp = spot;
            var wobble = lampGo.AddComponent<WobbleProp>();
            wobble.pivot = lampGo.transform;
            wobble.flickerLight = spot;
            wobble.sound = St.lampClank;
            wobble.kick = 4f;
            var lc = lampGo.AddComponent<BoxCollider>();
            lc.center = new Vector3(0.05f, 0.25f, 0); lc.size = new Vector3(0.25f, 0.5f, 0.2f);
            lights.Add(spot);
            return pick;
        }

        static CandleCake BuildCakeTable(out Text yearCard, List<Light> lights)
        {
            var parent = Empty("CakeCorner", null).transform;
            var table = Table(parent, new Vector3(0.1f, 0, 3.35f), -2f, new Vector2(1.3f, 0.7f), 0.75f, "CakeTable");
            // скатерть-гофробумага, свисает неровно
            Prim(PrimitiveType.Cube, table.transform, new Vector3(0, 0.752f, 0), new Vector3(1.36f, 0.005f, 0.74f), M["M_Cream"], new Vector3(0, 1.5f, 0));
            Prim(PrimitiveType.Cube, table.transform, new Vector3(0, 0.62f, -0.37f), new Vector3(1.3f, 0.26f, 0.005f), M["M_Main"], new Vector3(3, 0, 1));

            var cakeRoot = Empty("Cake", table.transform, new Vector3(0, 0.755f, -0.02f), new Vector3(0, 12, 0));
            cakeRoot.transform.localScale = Vector3.one * 1.3f; // торт крупный: свечи видно от пиньяты
            var model = Model("Cake");
            Transform[] flamePts = new Transform[5];
            if (model)
            {
                var m = PlaceModel(model, cakeRoot.transform);
                for (int i = 0; i < 5; i++) flamePts[i] = FindDeep(m.transform, "Flame_" + (i + 1));
            }
            else
            {
                Prim(PrimitiveType.Cylinder, cakeRoot.transform, new Vector3(0, 0.07f, 0), new Vector3(0.36f, 0.07f, 0.36f), M["M_Cream"]);
                Prim(PrimitiveType.Cylinder, cakeRoot.transform, new Vector3(0, 0.17f, 0), new Vector3(0.26f, 0.04f, 0.26f), M["M_Main"], new Vector3(2, 0, 0));
                float[] ang = { 10, 85, 150, 215, 290 };
                Material[] cm = { M["M_Teal"], M["M_Yellow"], M["M_Main"], M["M_Teal"], M["M_Cream"] };
                for (int i = 0; i < 5; i++)
                {
                    float a = ang[i] * Mathf.Deg2Rad, r = i == 2 ? 0.0f : 0.085f + (i % 2) * 0.02f;
                    var c = Prim(PrimitiveType.Cylinder, cakeRoot.transform, new Vector3(Mathf.Sin(a) * r, 0.26f, Mathf.Cos(a) * r), new Vector3(0.016f, 0.05f, 0.016f), cm[i], new Vector3(Random.Range(-8f, 8f), 0, Random.Range(-8f, 8f)), false, "Candle_" + (i + 1));
                    flamePts[i] = Empty("Flame_" + (i + 1), c.transform, new Vector3(0, 1.25f, 0)).transform;
                }
            }

            var cake = cakeRoot.AddComponent<CandleCake>();
            cake.flames = new GameObject[5];
            cake.flameLights = new Light[5];
            for (int i = 0; i < 5; i++)
            {
                var pt = flamePts[i] ? flamePts[i] : cakeRoot.transform;
                var flame = Empty("FlameFx_" + (i + 1), null);
                flame.transform.SetParent(pt, false);
                flame.transform.localScale = Vector3.one;
                // огонёк — вытянутая капля (сфера); размер в мире ~2 см независимо от масштаба свечи
                var drop = Prim(PrimitiveType.Sphere, flame.transform, Vector3.zero, Vector3.one, M["M_Flame"]);
                var ls = drop.transform.lossyScale;
                drop.transform.localScale = new Vector3(0.022f / ls.x, 0.04f / ls.y, 0.022f / ls.z);
                drop.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var l = NewLight("FlameLight", flame.transform, LightType.Point, Vector3.zero, new Color(1f, 0.7f, 0.35f), 0.8f, 1.4f);
                l.transform.position = drop.transform.position + Vector3.up * 0.03f;
                cake.flames[i] = flame;
                cake.flameLights[i] = l;
            }
            var col = cakeRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.15f, 0); col.size = new Vector3(0.4f, 0.35f, 0.4f);
            col.isTrigger = true;
            cake.cakeLight = NewLight("Light_Cake", table.transform, LightType.Spot, new Vector3(0, 2.0f, -0.3f), new Color(1f, 0.85f, 0.65f), 2.2f, 3.5f, new Vector3(80, 0, 0));
            cake.cakeLight.spotAngle = 50;
            lights.Add(cake.cakeLight);

            // открытка-подсказка (от руки)
            var hint = Card(table.transform, new Vector3(0.42f, 0.755f, -0.12f), -18f, M["M_Cream"]);
            WorldText(hint, "Пять свечей –\nи можно\nзагадывать", new Vector3(0, 0.075f, -0.032f), new Vector3(16, 0, -2), F, Ink, 0.17f, 0.12f, 22);
            // открытка с возрастом (меняется в финале)
            var yc = Card(table.transform, new Vector3(-0.45f, 0.755f, -0.05f), 22f, M["M_Main"]);
            yearCard = WorldText(yc, "С днём\nрождения!\nТебе 33", new Vector3(0, 0.075f, -0.032f), new Vector3(16, 0, 3), F, St.cream, 0.17f, 0.12f, 22);

            // дудка на столе (шутка: E — дунуть)
            var hornGo = Empty("PartyHorn", table.transform, new Vector3(0.25f, 0.77f, 0.15f), new Vector3(0, -40, 0));
            var hornModel = Model("PartyHorn");
            var hornVis = hornModel ? PlaceModel(hornModel, hornGo.transform).transform : Prim(PrimitiveType.Cylinder, hornGo.transform, Vector3.zero, new Vector3(0.025f, 0.11f, 0.025f), M["M_Teal"], new Vector3(90, 0, 0)).transform;
            var horn = hornGo.AddComponent<PartyHorn>();
            horn.model = hornGo.transform;
            var hc = hornGo.AddComponent<BoxCollider>(); hc.size = new Vector3(0.1f, 0.08f, 0.25f); hc.isTrigger = true;
            return cake;
        }

        static Transform Card(Transform parent, Vector3 pos, float yaw, Material mat)
        {
            var root = Empty("Card", parent, pos, new Vector3(0, yaw, 0)).transform;
            var model = Model("Card");
            if (model) PlaceModel(model, root);
            else
            {
                // "домик": две половинки
                Prim(PrimitiveType.Cube, root, new Vector3(0, 0.07f, -0.025f), new Vector3(0.19f, 0.15f, 0.004f), mat, new Vector3(16, 0, 0));
                Prim(PrimitiveType.Cube, root, new Vector3(0, 0.07f, 0.025f), new Vector3(0.19f, 0.15f, 0.004f), mat, new Vector3(-16, 0, 0));
            }
            return root;
        }

        static UpgradeStand[] BuildUpgradeTable()
        {
            var parent = Empty("UpgradeCorner", null).transform;
            var table = Table(parent, new Vector3(2.95f, 0, 0.35f), -90f, new Vector2(1.7f, 0.7f), 0.8f, "UpgradeTable");
            // табличка на стене над столом
            WorldText(table.transform, "Что можно\nулучшить", new Vector3(0, 1.75f, -0.33f), new Vector3(0, 180, 4), F, Ink, 0.7f, 0.3f, 70);
            Prim(PrimitiveType.Cube, table.transform, new Vector3(0, 1.75f, -0.34f), new Vector3(0.75f, 0.34f, 0.01f), M["M_Cream"], new Vector3(0, 0, 4));

            var kinds = new[] { UpgradeKind.Bat, UpgradeKind.Filling, UpgradeKind.Guest };
            var result = new UpgradeStand[3];
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 0.56f;
                var standGo = Empty("Stand_" + kinds[i], table.transform, new Vector3(x, 0.8f, 0.02f), new Vector3(0, 180 + (i - 1) * 6f, 0));
                var stand = standGo.AddComponent<UpgradeStand>();
                stand.kind = kinds[i];
                // предмет на столе
                var item = Empty("Item", standGo.transform, new Vector3(0, 0, 0.05f)).transform;
                switch (kinds[i])
                {
                    case UpgradeKind.Bat:
                        var b = AssetsBuilder.BatVisual(1, item);
                        b.transform.localRotation = Quaternion.Euler(0, 0, 70);
                        b.transform.localPosition = new Vector3(0.25f, 0.04f, 0);
                        break;
                    case UpgradeKind.Filling:
                        var bag = Model("CandyBag");
                        if (bag) PlaceModel(bag, item);
                        else
                        {
                            Prim(PrimitiveType.Cube, item, new Vector3(0, 0.11f, 0), new Vector3(0.18f, 0.22f, 0.12f), M["M_Kraft"], new Vector3(0, 8, 2));
                            for (int k = 0; k < 4; k++) Prim(PrimitiveType.Sphere, item, new Vector3(-0.05f + k * 0.035f, 0.23f, 0), Vector3.one * 0.05f, k % 2 == 0 ? M["M_Main"] : M["M_Yellow"]);
                        }
                        break;
                    default:
                        var hat = Model("PartyHat");
                        if (hat) PlaceModel(hat, item, default, new Vector3(0, 0, 12));
                        else
                        {
                            Prim(PrimitiveType.Cylinder, item, new Vector3(0, 0.1f, 0), new Vector3(0.1f, 0.1f, 0.1f), M["M_Teal"], new Vector3(0, 0, 12));
                            Prim(PrimitiveType.Sphere, item, new Vector3(-0.025f, 0.22f, 0), Vector3.one * 0.04f, M["M_Yellow"]);
                        }
                        Card(item, new Vector3(0.12f, 0, 0.02f), -20f, M["M_Cream"]);
                        break;
                }
                stand.item = item;
                // ценник на ниточке
                var tagPivot = Empty("TagPivot", standGo.transform, new Vector3(0, 0.55f, -0.08f)).transform;
                Prim(PrimitiveType.Cube, tagPivot, new Vector3(0, -0.06f, 0), new Vector3(0.003f, 0.12f, 0.003f), M["M_Ink"]);
                Prim(PrimitiveType.Cube, tagPivot, new Vector3(0, -0.21f, 0), new Vector3(0.44f, 0.2f, 0.004f), M["M_Cream"], new Vector3(0, 0, (i - 1) * -3f));
                stand.priceTag = tagPivot;
                stand.priceText = WorldText(tagPivot, "…", new Vector3(0, -0.21f, -0.004f), new Vector3(0, 0, (i - 1) * -3f), F, Ink, 0.42f, 0.19f, 36);
                // палочка-стойка для ценника
                Prim(PrimitiveType.Cylinder, standGo.transform, new Vector3(0, 0.28f, -0.06f), new Vector3(0.01f, 0.28f, 0.01f), M["M_Kraft"]);
                stand.spot = NewLight("Light_" + kinds[i], standGo.transform, LightType.Spot, new Vector3(0, 0.9f, -0.35f), new Color(1f, 0.82f, 0.55f), 0, 2f, new Vector3(60, 0, 0));
                stand.spot.spotAngle = 45;
                var col = standGo.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 0.25f, 0); col.size = new Vector3(0.5f, 0.6f, 0.45f);
                col.isTrigger = true;
                result[i] = stand;
            }
            return result;
        }

        static void BuildShelf(PinataHanger hanger)
        {
            var parent = Empty("ShelfCorner", null).transform;
            var shelf = Empty("Shelf", parent, new Vector3(-3.25f, 0, 0.5f), new Vector3(0, -90, 0)).transform;
            var model = Model("Shelf");
            Transform[] slots = new Transform[5];
            if (model)
            {
                var m = PlaceModel(model, shelf, default, new Vector3(0, 180, 0));
                for (int i = 0; i < 5; i++) slots[i] = FindDeep(m.transform, "Slot_" + (i + 1));
            }
            else
            {
                Prim(PrimitiveType.Cube, shelf, new Vector3(0, 0.55f, 0.12f), new Vector3(1.1f, 1.1f, 0.02f), M["M_Kraft"]);
                Prim(PrimitiveType.Cube, shelf, new Vector3(-0.54f, 0.55f, 0), new Vector3(0.03f, 1.1f, 0.26f), M["M_Cardboard"]);
                Prim(PrimitiveType.Cube, shelf, new Vector3(0.54f, 0.55f, 0), new Vector3(0.03f, 1.1f, 0.26f), M["M_Cardboard"]);
                Prim(PrimitiveType.Cube, shelf, new Vector3(0, 0.45f, 0), new Vector3(1.1f, 0.03f, 0.26f), M["M_Kraft"], new Vector3(0, 0, 0.8f));
                Prim(PrimitiveType.Cube, shelf, new Vector3(0, 0.95f, 0), new Vector3(1.1f, 0.03f, 0.26f), M["M_Kraft"], new Vector3(0, 0, -0.5f));
                Prim(PrimitiveType.Cube, shelf, new Vector3(0, 0.02f, 0), new Vector3(1.1f, 0.04f, 0.26f), M["M_Cardboard"]);
            }
            var shelfCol = shelf.gameObject.AddComponent<BoxCollider>();
            shelfCol.center = new Vector3(0, 0.55f, 0.06f); shelfCol.size = new Vector3(1.1f, 1.1f, 0.14f);
            Vector3[] fallbackSlots = { new(-0.33f, 0.97f, 0), new(0.0f, 0.97f, 0), new(0.33f, 0.97f, 0), new(-0.2f, 0.47f, 0), new(0.25f, 0.47f, 0) };
            WorldText(shelf, "Кого вешаем?", new Vector3(0, 1.62f, 0.1f), new Vector3(0, 0, -3), F, Ink, 0.8f, 0.2f, 70);
            Prim(PrimitiveType.Cube, shelf, new Vector3(0, 1.62f, 0.115f), new Vector3(0.62f, 0.16f, 0.005f), M["M_Cream"], new Vector3(0, 0, -3));

            var data = AssetsBuilder.Balance.pinatas;
            for (int i = 0; i < 5; i++)
            {
                // ячейку ставим прямо в полку (без поворота модели), чтобы её перёд был локальный -Z, как у полки
                Vector3 slotPos = slots[i] ? shelf.InverseTransformPoint(slots[i].position) : fallbackSlots[i];
                var slotGo = Empty("PinataSlot_" + (i + 1), shelf, slotPos);
                var slot = slotGo.AddComponent<PinataSlot>();
                slot.index = i;
                slot.hanger = hanger;
                // фигурка: уменьшенная копия Visual пиньяты
                var fig = Empty("Figurine", slotGo.transform).transform;
                var src = data[i].prefab.visual;
                var copy = Object.Instantiate(src.gameObject, fig);
                Object.DestroyImmediate(copy.GetComponent<PinataVisual>());
                var cvis = copy.transform;
                var pieces = FindDeep(cvis, "Pieces"); if (pieces) Object.DestroyImmediate(pieces.gameObject);
                foreach (var n in new[] { "Dmg1", "Dmg2", "Dmg3" }) { var t = FindDeep(cvis, n); if (t) Object.DestroyImmediate(t.gameObject); }
                var b = LocalBounds(fig, cvis);
                float s = 0.26f / Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
                cvis.localScale = Vector3.one * s;
                cvis.localPosition = new Vector3(b.center.x * s, -b.min.y * s, b.center.z * s);
                cvis.localRotation = Quaternion.Euler(0, 180, 0); // перёд пиньяты (+Z) к игроку
                slot.figurine = fig.gameObject;
                // закрытая: бумажный пакет со знаком вопроса
                var cover = Empty("LockedBag", slotGo.transform).transform;
                Prim(PrimitiveType.Cube, cover, new Vector3(0, 0.13f, 0), new Vector3(0.2f, 0.26f, 0.16f), M["M_Kraft"], new Vector3(0, Random.Range(-10f, 10f), Random.Range(-3f, 3f)));
                WorldText(cover, "?", new Vector3(0, 0.14f, -0.082f), new Vector3(0, 0, 8), F, Ink, 0.15f, 0.2f, 140);
                slot.lockedCover = cover.gameObject;
                slot.label = WorldText(slotGo.transform, "…", new Vector3(0, -0.04f, -0.12f), new Vector3(20, 0, Random.Range(-3f, 3f)), F, Ink, 0.32f, 0.08f, 26);
                var col = slotGo.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 0.14f, 0); col.size = new Vector3(0.3f, 0.32f, 0.26f);
                col.isTrigger = true;
            }
        }

        static Guest BuildGuest(PinataHanger hanger)
        {
            var go = Empty("Guest_Gosha", null, new Vector3(1.05f, 0, 0.95f), new Vector3(0, -130, 0));
            var guest = go.AddComponent<Guest>();
            guest.hanger = hanger;
            var visual = Empty("Visual", go.transform);
            var model = Model("Guest");
            Transform head, arm;
            if (model)
            {
                var m = PlaceModel(model, visual.transform);
                head = FindDeep(m.transform, "Head");
                arm = FindDeep(m.transform, "ArmR");
            }
            else
            {
                Prim(PrimitiveType.Capsule, visual.transform, new Vector3(0, 0.5f, 0), new Vector3(0.36f, 0.45f, 0.28f), M["M_Teal"]);
                head = Empty("Head", visual.transform, new Vector3(0, 0.95f, 0)).transform;
                Prim(PrimitiveType.Sphere, head, new Vector3(0, 0.13f, 0), new Vector3(0.26f, 0.28f, 0.26f), M["M_Cream"]);
                Prim(PrimitiveType.Sphere, head, new Vector3(0.05f, 0.16f, 0.12f), Vector3.one * 0.04f, M["M_Ink"]);
                Prim(PrimitiveType.Sphere, head, new Vector3(-0.06f, 0.15f, 0.12f), Vector3.one * 0.03f, M["M_Ink"]);
                Prim(PrimitiveType.Cylinder, head, new Vector3(0.04f, 0.34f, 0), new Vector3(0.12f, 0.1f, 0.12f), M["M_Main"], new Vector3(0, 0, -22)); // колпак набок
                arm = Empty("ArmR", visual.transform, new Vector3(0.2f, 0.78f, 0)).transform;
                Prim(PrimitiveType.Capsule, arm, new Vector3(0, -0.18f, 0), new Vector3(0.08f, 0.18f, 0.08f), M["M_Teal"]);
                Prim(PrimitiveType.Cylinder, arm, new Vector3(0, -0.36f, 0.22f), new Vector3(0.012f, 0.25f, 0.012f), M["M_Kraft"], new Vector3(90, 0, 0));
            }
            guest.visual = visual;
            guest.head = head ? head : visual.transform;
            guest.armPivot = arm ? arm : visual.transform;
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.6f, 0); col.height = 1.2f; col.radius = 0.25f;
            return guest;
        }

        // ================= мелочи комнаты =================

        static Oddity BuildProps(Transform env, Camera cam, List<Light> lights, Guest guest)
        {
            var props = Empty("Props", env).transform;

            // диван, на нём подушка
            var sofa = Model("Sofa");
            var sofaGo = Empty("Sofa", props, new Vector3(-2.45f, 0, 3.15f), new Vector3(0, 168, 0));
            if (sofa) PlaceModel(sofa, sofaGo.transform);
            else
            {
                Prim(PrimitiveType.Cube, sofaGo.transform, new Vector3(0, 0.22f, 0), new Vector3(1.7f, 0.44f, 0.8f), M["M_Teal"]);
                Prim(PrimitiveType.Cube, sofaGo.transform, new Vector3(0, 0.6f, 0.32f), new Vector3(1.7f, 0.5f, 0.18f), M["M_Teal"], new Vector3(-6, 0, 0));
                Prim(PrimitiveType.Cube, sofaGo.transform, new Vector3(0.4f, 0.5f, 0.1f), new Vector3(0.36f, 0.3f, 0.12f), M["M_Yellow"], new Vector3(-20, 15, 10));
            }
            var sc = sofaGo.AddComponent<BoxCollider>(); sc.center = new Vector3(0, 0.4f, 0); sc.size = new Vector3(1.8f, 0.8f, 0.85f);
            var sw = sofaGo.AddComponent<WobbleProp>(); sw.pivot = null; sw.dust = true;

            // стул не на месте
            var chairT = Empty("Chair", props, new Vector3(1.45f, 0, 2.55f), new Vector3(0, 38, 0)).transform;
            var chair = Model("Chair");
            if (chair) PlaceModel(chair, chairT);
            else
            {
                Prim(PrimitiveType.Cube, chairT, new Vector3(0, 0.45f, 0), new Vector3(0.45f, 0.04f, 0.45f), M["M_Kraft"]);
                Prim(PrimitiveType.Cube, chairT, new Vector3(0, 0.72f, 0.21f), new Vector3(0.45f, 0.5f, 0.03f), M["M_Kraft"], new Vector3(-5, 0, 0));
                for (int i = 0; i < 4; i++) Prim(PrimitiveType.Cube, chairT, new Vector3(i % 2 == 0 ? 0.2f : -0.2f, 0.22f, i < 2 ? 0.2f : -0.2f), new Vector3(0.04f, 0.45f, 0.04f), M["M_Cardboard"]);
            }
            var chc = chairT.gameObject.AddComponent<BoxCollider>(); chc.center = new Vector3(0, 0.45f, 0); chc.size = new Vector3(0.5f, 0.9f, 0.5f);
            var chw = chairT.gameObject.AddComponent<WobbleProp>(); chw.pivot = chairT; chw.kick = 2f; chw.stiffness = 120f;

            // портрет на стене — участник тихой странности
            var frameT = Empty("PictureFrame", props, new Vector3(-1.75f, 1.7f, 3.97f), new Vector3(0, 180, 1.5f)).transform;
            var frame = Model("PictureFrame");
            Transform portraitSmile = null;
            GameObject mouthPatch = null;
            if (frame)
            {
                var f = PlaceModel(frame, frameT);
                var fb = LocalBounds(frameT, f.transform);
                mouthPatch = Empty("MouthPatch", frameT, new Vector3(fb.center.x, fb.center.y - 0.02f, fb.max.z + 0.001f)).gameObject;
                Prim(PrimitiveType.Cube, mouthPatch.transform, Vector3.zero, new Vector3(0.075f, 0.035f, 0.002f), M["M_Cream"], new Vector3(0, 0, 4));
                Prim(PrimitiveType.Cube, mouthPatch.transform, new Vector3(0, 0, 0.0015f), new Vector3(0.05f, 0.005f, 0.001f), M["M_Ink"]);
                mouthPatch.SetActive(false);
            }
            else
            {
                Prim(PrimitiveType.Cube, frameT, Vector3.zero, new Vector3(0.42f, 0.52f, 0.03f), M["M_Kraft"]);
                Prim(PrimitiveType.Cube, frameT, new Vector3(0, 0, -0.017f), new Vector3(0.34f, 0.44f, 0.005f), M["M_Cream"]);
                var face = Empty("Portrait", frameT, new Vector3(0, 0.02f, -0.022f)).transform;
                Prim(PrimitiveType.Sphere, face, Vector3.zero, new Vector3(0.18f, 0.22f, 0.005f), M["M_Yellow"]);
                Prim(PrimitiveType.Sphere, face, new Vector3(0.04f, 0.03f, -0.004f), new Vector3(0.025f, 0.025f, 0.004f), M["M_Ink"]);
                Prim(PrimitiveType.Sphere, face, new Vector3(-0.04f, 0.03f, -0.004f), new Vector3(0.025f, 0.025f, 0.004f), M["M_Ink"]);
                portraitSmile = Prim(PrimitiveType.Cube, face, new Vector3(0, -0.045f, -0.004f), new Vector3(0.08f, 0.012f, 0.004f), M["M_Main"], new Vector3(0, 0, 0)).transform;
            }
            // "улыбка" после 4-й свечи становится прямой линией: отдельный объект-подмена
            GameObject straightMouth = mouthPatch;
            if (!mouthPatch && portraitSmile)
            {
                straightMouth = Prim(PrimitiveType.Cube, portraitSmile.parent, portraitSmile.localPosition + new Vector3(0, -0.005f, -0.001f), new Vector3(0.07f, 0.006f, 0.004f), M["M_Ink"], default, false, "MouthFlat");
                straightMouth.SetActive(false);
            }

            // шарики (лопаются от удара), один сдулся и лежит на полу
            var balloons = new List<GameObject>();
            Material[] bm = { M["M_Main"], M["M_Yellow"], M["M_Teal"], M["M_Main"] };
            Vector3[] bp = { new(3.05f, 1.55f, 3.55f), new(2.7f, 1.35f, 3.7f), new(-3.0f, 1.5f, -3.5f), new(-2.6f, 1.7f, -3.65f) };
            for (int i = 0; i < bp.Length; i++) balloons.Add(Balloon(props, bp[i], bm[i]));
            var deflated = Model("BalloonDeflated");
            var dT = Empty("BalloonDeflated", props, new Vector3(-2.9f, 0.02f, -1.2f), new Vector3(0, 40, 0)).transform;
            if (deflated) PlaceModel(deflated, dT);
            else Prim(PrimitiveType.Sphere, dT, new Vector3(0, 0.05f, 0), new Vector3(0.28f, 0.1f, 0.2f), M["M_Teal"], new Vector3(0, 0, 8));
            // запасной шарик другого цвета — для странности
            var swapBalloon = Balloon(props, bp[1], M["M_Teal"]);
            swapBalloon.SetActive(false);

            // гирлянды: провисают криво
            Garland(props, new Vector3(-3.45f, 2.5f, -1.2f), new Vector3(3.45f, 2.45f, 1.9f));
            Garland(props, new Vector3(-3.45f, 2.45f, 2.8f), new Vector3(1.6f, 2.55f, 3.95f));

            // подарки у дивана
            var gift = Model("GiftBox");
            Vector3[] gp = { new(-1.35f, 0, 3.55f), new(-1.05f, 0, 3.7f) };
            for (int i = 0; i < 2; i++)
            {
                var g = Empty("Gift_" + i, props, gp[i], new Vector3(0, 20 + i * 47, 0)).transform;
                if (gift) PlaceModel(gift, g, default, default, i == 0 ? 1f : 0.7f);
                else
                {
                    float s = i == 0 ? 0.3f : 0.2f;
                    Prim(PrimitiveType.Cube, g, new Vector3(0, s / 2, 0), Vector3.one * s, i == 0 ? M["M_Yellow"] : M["M_Main"]);
                    Prim(PrimitiveType.Cube, g, new Vector3(0, s / 2, 0), new Vector3(s * 1.02f, s * 1.02f, s * 0.15f), M["M_Teal"]);
                }
            }

            // отклеившийся скотч на стене у портрета
            Prim(PrimitiveType.Cube, props, new Vector3(-1.48f, 1.98f, 3.985f), new Vector3(0.06f, 0.02f, 0.002f), M["M_Cream"], new Vector3(0, 0, 30));
            Prim(PrimitiveType.Cube, props, new Vector3(-1.46f, 1.95f, 3.97f), new Vector3(0.05f, 0.02f, 0.002f), M["M_Cream"], new Vector3(40, 0, -10));

            // ---- тихая странность ----
            var odd = env.gameObject.AddComponent<Oddity>();
            odd.cam = cam;
            odd.steps = new[]
            {
                new Oddity.Step { candles = 1, target = frameT, move = true, localPosition = frameT.localPosition, localEuler = new Vector3(0, 180, -6f) },
                new Oddity.Step { candles = 2, target = chairT, move = true, localPosition = new Vector3(0.9f, 0, 2.2f), localEuler = new Vector3(0, 190, 0) },
                new Oddity.Step { candles = 3, enable = swapBalloon, disable = balloons[1] },
                new Oddity.Step { candles = 4, enable = straightMouth, disable = portraitSmile ? portraitSmile.gameObject : null },
                new Oddity.Step { candles = 5, target = frameT, move = true, localPosition = frameT.localPosition + new Vector3(0, -0.08f, 0), localEuler = new Vector3(0, 180, -14f) },
            };
            guest.fallbackHornPoint = GameObject.Find("PartyHorn")?.transform;
            return odd;
        }

        static GameObject Balloon(Transform parent, Vector3 pos, Material mat)
        {
            var root = Empty("Balloon", parent, pos);
            var body = Empty("Body", root.transform);
            var model = Model("Balloon");
            if (model)
            {
                var m = PlaceModel(model, body.transform);
                foreach (var r in m.GetComponentsInChildren<Renderer>()) if (r.name.Contains("Body")) r.sharedMaterial = mat;
            }
            else
            {
                Prim(PrimitiveType.Sphere, body.transform, Vector3.zero, new Vector3(0.28f, 0.34f, 0.28f), mat);
                Prim(PrimitiveType.Cylinder, body.transform, new Vector3(0, -0.45f, 0), new Vector3(0.004f, 0.28f, 0.004f), M["M_Ink"]);
            }
            var b = root.AddComponent<Balloon>();
            b.body = body;
            var col = root.AddComponent<SphereCollider>(); col.radius = 0.17f;
            return root;
        }

        static void Garland(Transform parent, Vector3 a, Vector3 b)
        {
            var g = Empty("Garland", parent).transform;
            var lr = g.gameObject.AddComponent<LineRenderer>();
            int n = 16;
            lr.positionCount = n;
            lr.startWidth = lr.endWidth = 0.008f;
            lr.sharedMaterial = M["M_Rope"];
            Material[] fm = { M["M_Main"], M["M_Yellow"], M["M_Teal"], M["M_Cream"] };
            var rng = new System.Random(a.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                var p = Vector3.Lerp(a, b, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.35f;
                lr.SetPosition(i, p);
                if (i == 0 || i == n - 1) continue;
                // флажок-треугольник: тонкий кубик, повёрнутый на 45° — "ромбик", верхняя половина прячется в шнуре
                var dir = (b - a).normalized;
                var flag = Prim(PrimitiveType.Cube, g, p + Vector3.down * 0.06f, new Vector3(0.11f, 0.11f, 0.004f), fm[(i + rng.Next(2)) % fm.Length],
                    Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up)).eulerAngles + new Vector3(0, 0, 45 + (float)rng.NextDouble() * 14f - 7f));
                flag.transform.localScale = new Vector3(0.1f + (float)rng.NextDouble() * 0.03f, 0.1f, 0.004f);
            }
            lr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ================= интерфейс =================

        static Hud BuildUi(PlayerController player, out Finale finale)
        {
            var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(InputSystemUIInputModule));

            var hud = canvasGo.AddComponent<Hud>();
            hud.player = player;
            var t = canvasGo.transform;
            Color light = St.hintText;

            hud.crosshair = UiImage("Crosshair", t, new Color(1f, 0.96f, 0.88f, 0.85f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7, 7), 45);
            hud.crosshair.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.5f);

            hud.prompt = UiText("Prompt", t, "", F, 40, light, new Vector2(0.5f, 0f), new Vector2(0, 190), new Vector2(1100, 70));
            Shadowed(hud.prompt);
            hud.hint = UiText("Hint", t, "", F, 56, light, new Vector2(0.5f, 0f), new Vector2(0, 290), new Vector2(1100, 90), TextAnchor.MiddleCenter, -1.5f);
            Shadowed(hud.hint);

            // счётчик: бумажка, приклеенная скотчем в углу
            var strip = UiRect("CandyCounter", t, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -36), new Vector2(250, 92));
            strip.localRotation = Quaternion.Euler(0, 0, 2.5f);
            hud.counterGroup = strip.gameObject.AddComponent<CanvasGroup>();
            hud.counterPop = strip;
            var paper = UiImage("Paper", strip, St.uiPaper, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250, 92));
            paper.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(4, -4);
            UiImage("Tape", strip, new Color(St.yellow.r, St.yellow.g, St.yellow.b, 0.75f), new Vector2(0.5f, 1f), new Vector2(-70, -4), new Vector2(80, 26), -18);
            UiImage("Candy", strip, St.main, new Vector2(0, 0.5f), new Vector2(48, 0), new Vector2(34, 34), 45);
            UiImage("CandyL", strip, St.main, new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(14, 22), 0);
            UiImage("CandyR", strip, St.main, new Vector2(0, 0.5f), new Vector2(74, 0), new Vector2(14, 22), 0);
            hud.counter = UiText("Count", strip, "0", F, 56, Ink, new Vector2(0, 0.5f), new Vector2(165, 2), new Vector2(150, 90), TextAnchor.MiddleLeft);

            // пауза
            var pause = UiRect("Pause", t, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(pause);
            var dim = pause.gameObject.AddComponent<Image>(); dim.color = new Color(0.08f, 0.06f, 0.05f, 0.6f);
            var sheet = UiImage("Sheet", pause, St.uiPaper, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 560), 1.5f);
            sheet.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(8, -8);
            UiImage("Tape", pause, new Color(St.yellow.r, St.yellow.g, St.yellow.b, 0.8f), new Vector2(0.5f, 0.5f), new Vector2(0, 280), new Vector2(150, 34), -4);
            UiText("Title", pause, "Пауза.\nТорт подождёт", F, 58, Ink, new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(600, 160), TextAnchor.MiddleCenter, 1.5f);
            hud.pausePanel = pause.gameObject;
            hud.resumeButton = UiButton("Resume", pause, "Дальше бить", F, 44, Ink, St.main, new Vector2(0, 10), -1f, out _);
            hud.shakeButton = UiButton("Shake", pause, "Тряска камеры: да", F, 40, Ink, St.main, new Vector2(10, -80), 1f, out hud.shakeLabel);
            hud.quitButton = UiButton("Quit", pause, "Уйти с праздника", F, 40, Ink, St.main, new Vector2(-6, -170), -0.5f, out _);

            // финал
            finale = canvasGo.AddComponent<Finale>();
            var black = UiImage("Blackout", t, Color.black, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch((RectTransform)black.transform);
            finale.blackout = black;
            var end = UiRect("End", t, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(end);
            var endSheet = UiImage("Sheet", end, St.uiPaper, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(620, 520), -2f);
            endSheet.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(8, -8);
            UiImage("Tape", end, new Color(St.teal.r, St.teal.g, St.teal.b, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(-200, 240), new Vector2(120, 32), 25);
            UiText("Title", end, "Загадал?", F, 64, St.main, new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(560, 100), TextAnchor.MiddleCenter, -2f);
            finale.endStats = UiText("Stats", end, "", F, 40, Ink, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(560, 180), TextAnchor.MiddleCenter, -2f);
            finale.againButton = UiButton("Again", end, "Ещё раз", F, 56, St.main, Ink, new Vector2(0, -150), 1.5f, out _);
            finale.endPanel = end.gameObject;
            black.transform.SetAsLastSibling();
            return hud;
        }

        static void Shadowed(Text t)
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0.1f, 0.07f, 0.05f, 0.85f);
            s.effectDistance = new Vector2(2.5f, -2.5f);
        }

        // ================= пост-обработка =================

        static void BuildPostFx()
        {
            string path = Root + "/Settings/PostFx.asset";
            EnsureFolder(Root + "/Settings");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            T Get<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var c)) { c = profile.Add<T>(true); AssetDatabase.AddObjectToAsset(c, profile); }
                return c;
            }
            var tm = Get<Tonemapping>(); tm.mode.Override(TonemappingMode.Neutral);
            var bloom = Get<Bloom>(); bloom.threshold.Override(1.05f); bloom.intensity.Override(0.35f); bloom.scatter.Override(0.6f);
            var vig = Get<Vignette>(); vig.intensity.Override(0.24f); vig.smoothness.Override(0.5f); vig.color.Override(new Color(0.18f, 0.08f, 0.05f));
            var ca = Get<ColorAdjustments>(); ca.postExposure.Override(0.15f); ca.saturation.Override(6f); ca.contrast.Override(8f);
            var wb = Get<WhiteBalance>(); wb.temperature.Override(8f);
            EditorUtility.SetDirty(profile);

            var vol = new GameObject("PostFx", typeof(Volume)).GetComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static HBA.EditorTools.BuildKit;

namespace HBA.EditorTools
{
    /// <summary>Собирает сцену Main целиком: двор по рефу (маленький дом с красной крышей, деревья, пруд, фонари,
    /// фламинго, гном), детская комната-коробка, мама, ночной набор, игрок, свет и цветокор.
    /// Меню: HBA → Собрать всё. Внимание: сцена пересоздаётся, ручные правки в ней пропадут.</summary>
    public static class SceneBuilder
    {
        public const string ScenePath = Root + "/Scenes/Main.unity";

        // раскладка двора (метры)
        static readonly Vector3 YardCenter = new(0, 0, -1);
        static readonly Vector3 HousePos = new(0, 0, -10.6f);
        static readonly Vector3 BedroomPos = new(0, 0, -4.2f);
        static readonly Vector3 MomDay = new(-1.9f, 0, 2.6f);
        static readonly Vector3 FirstStand = new(2.4f, 0, 1.0f);
        static readonly Vector3 TablePos = new(-4.6f, 0, -0.2f);
        static readonly Vector3 PondPos = new(7f, 0, -2.2f);
        static readonly Vector3[] Trees = { new(-8.2f, 0, -6f), new(8.6f, 0, 5f), new(-6.8f, 0, 8f), new(3f, 0, 9.6f) };
        static readonly Vector3[] Lamps = { new(-3f, 0, -2.6f), new(4.2f, 0, -6.4f) };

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
            AssetsBuilder.BuildAll();
            EchoFeature.Install();
            BuildScene();
        }

        static Material M(string n, Color c, float s = 0.15f) => Mat(n, c, s);

        public static void BuildScene()
        {
            var kit = AssetDatabase.LoadAssetAtPath<WorldKit>(AssetsBuilder.Data + "/WorldKit.asset");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var env = Empty("Environment", null).transform;
            var lamps = new List<Light>();
            var bulbs = new List<Renderer>();
            var sun = BuildSun(env);
            BuildGround(env, out var lawn);
            var house = BuildHouse(env);
            var weird = new List<Transform>();
            foreach (var t in Trees) weird.Add(BuildTree(env, t));
            foreach (var l in Lamps) weird.Add(BuildLampPost(env, l, lamps, bulbs));
            BuildPond(env);
            weird.Add(BuildFlamingo(env, new Vector3(5.2f, 0, -0.2f), 200));
            weird.Add(BuildGnome(env, new Vector3(-2.6f, 0, 6.2f), 160));
            weird.Add(BuildWateringCan(env, new Vector3(-5.8f, 0, 1.8f)));
            BuildHole(env, new Vector3(4.2f, 0, 6.2f));
            var table = BuildTable(env, out var cakeSpot);
            weird.Add(table);

            var sys = Empty("Systems", null).transform;
            var game = sys.gameObject.AddComponent<Game>();
            sys.gameObject.AddComponent<Sfx>();
            sys.gameObject.AddComponent<HitStop>();
            var fx = BuildFx(sys);
            var echo = sys.gameObject.AddComponent<EchoMask>();
            var pool = Empty("Candy", sys).AddComponent<CandyPool>();
            pool.prefabs = kit.candies;
            var ambience = Empty("NightAmbience", sys).AddComponent<AudioSource>();
            ambience.loop = true;
            ambience.playOnAwake = false;
            ambience.spatialBlend = 0;
            ambience.volume = 0;

            var player = BuildPlayer(kit, out var bat, out var hands, out var cam);
            var cake = BuildCake(kit, cakeSpot);
            var mom = BuildMom(kit);
            var bedroom = BuildBedroom(kit);
            var night = BuildNightSet(kit);
            var stalker = BuildStalker(kit);

            var yard = Empty("Yard", null).AddComponent<Yard>();
            yard.center = Empty("Center", yard.transform, YardCenter).transform;
            yard.lawn = lawn;
            yard.house = house;
            yard.weirdProps = weird.ToArray();
            var obs = new List<Vector4>
            {
                new(HousePos.x, 0, HousePos.z, 4.2f),
                new(BedroomPos.x, 0, BedroomPos.z, 3.4f),
                new(TablePos.x, 0, TablePos.z, 1.6f),
                new(PondPos.x, 0, PondPos.z, 3f),
                new(MomDay.x, 0, MomDay.z, 1.4f),
                new(4.2f, 0, 6.2f, 1.2f),
            };
            foreach (var t in Trees) obs.Add(new Vector4(t.x, 0, t.z, 1.8f));
            foreach (var l in Lamps) obs.Add(new Vector4(l.x, 0, l.z, 0.8f));
            yard.obstacles = obs.ToArray();

            var field = Empty("PinataField", null).AddComponent<PinataField>();
            field.firstSpot = Empty("FirstSpot", field.transform, FirstStand).transform;

            var atmo = sys.gameObject.AddComponent<Atmosphere>();
            atmo.sun = sun;
            atmo.cam = cam;
            atmo.nightLamps = lamps.ToArray();
            atmo.lampBulbs = bulbs.ToArray();
            atmo.bulbOn = Mat("BulbOn", new Color(1f, 0.9f, 0.6f), 0.5f, new Color(2.5f, 2f, 1.1f));
            atmo.bulbOff = M("BulbOff", new Color(0.8f, 0.8f, 0.75f), 0.6f);
            atmo.nightVolume = BuildVolumes(sys);

            game.balance = AssetDatabase.LoadAssetAtPath<Balance>(AssetsBuilder.Data + "/Balance.asset");
            game.kit = kit;
            game.sfx = AssetDatabase.LoadAssetAtPath<AudioBank>(AssetsBuilder.Data + "/AudioBank.asset");
            game.wishes = AssetsBuilder.LoadWishes();
            game.player = player;
            game.bat = bat;
            game.hands = hands;
            game.candy = pool;
            game.field = field;
            game.cake = cake;
            game.cakeTableSpot = cakeSpot;
            game.mom = mom;
            game.bedroom = bedroom;
            game.night = night;
            game.stalker = stalker;
            game.atmosphere = atmo;
            game.yard = yard;
            game.echo = echo;
            game.nightAmbience = ambience;
            ambience.clip = game.sfx ? game.sfx.nightTone : null;

            // начальный вид в редакторе — день
            atmo.Set(0);
            RenderSettings.skybox = null;

            EnsureFolder(Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[HBA] сцена собрана: " + ScenePath);
        }

        // ---------------- свет, земля ----------------

        static Light BuildSun(Transform env)
        {
            var sun = NewLight("Sun", env, LightType.Directional, Vector3.zero, new Color(1f, 0.93f, 0.8f), 1.4f, 0, new Vector3(50, -30, 0), true);
            sun.shadowStrength = 0.75f;
            return sun;
        }

        static void BuildGround(Transform env, out Transform lawn)
        {
            var g = Prim(PrimitiveType.Cube, env, new Vector3(0, -0.1f, 0), new Vector3(160, 0.2f, 160), M("GroundOut", new Color(0.3f, 0.52f, 0.26f)), default, true, "Ground");
            g.isStatic = true;
            var l = Prim(PrimitiveType.Cylinder, env, YardCenter + new Vector3(0, 0.002f, 0), new Vector3(24, 0.002f, 24), M("Lawn", new Color(0.46f, 0.77f, 0.36f)), default, false, "Lawn");
            lawn = l.transform;
            // дорожка от комнаты к столу и к маме
            var path = M("Path", new Color(0.88f, 0.78f, 0.6f));
            for (int i = 0; i < 9; i++)
            {
                Vector3 p = Vector3.Lerp(new Vector3(0.2f, 0.01f, -1.6f), new Vector3(-3.8f, 0.01f, 1.2f), i / 8f);
                Prim(PrimitiveType.Cylinder, env, p, new Vector3(0.55f, 0.01f, 0.45f), path, new Vector3(0, i * 23, 0), false, "Stone");
            }
        }

        // ---------------- дом ----------------

        static GameObject BuildHouse(Transform env)
        {
            var h = Empty("House", env, HousePos).transform;
            var wall = M("HouseWall", new Color(0.96f, 0.88f, 0.74f));
            var brick = M("Brick", new Color(0.72f, 0.42f, 0.32f));
            var roof = M("Roof", new Color(0.86f, 0.2f, 0.18f), 0.3f);
            var wood = M("HouseWood", new Color(0.55f, 0.36f, 0.24f));
            var glass = Mat("WindowGlass", new Color(0.95f, 0.88f, 0.55f), 0.7f, new Color(0.6f, 0.5f, 0.25f));
            var body = Prim(PrimitiveType.Cube, h, new Vector3(0, 1.5f, 0), new Vector3(5.4f, 3f, 4.4f), wall, default, true, "Body");
            Prim(PrimitiveType.Cube, h, new Vector3(0, 0.3f, 0), new Vector3(5.5f, 0.6f, 4.5f), brick, default, false, "Base");
            // фронтон: повёрнутый куб, верхняя половина — треугольник
            Prim(PrimitiveType.Cube, h, new Vector3(0, 3f, 0), new Vector3(3.82f, 3.82f, 4.3f), wall, new Vector3(0, 0, 45), false, "Gable");
            Prim(PrimitiveType.Cube, h, new Vector3(-1.45f, 4.35f, 0), new Vector3(3.6f, 0.18f, 4.9f), roof, new Vector3(0, 0, 45), false, "RoofL");
            Prim(PrimitiveType.Cube, h, new Vector3(1.45f, 4.35f, 0), new Vector3(3.6f, 0.18f, 4.9f), roof, new Vector3(0, 0, -45), false, "RoofR");
            Prim(PrimitiveType.Cube, h, new Vector3(1.4f, 5.0f, -0.8f), new Vector3(0.6f, 1.4f, 0.6f), brick, default, false, "Chimney");
            // фасад +Z
            float fz = 2.21f;
            Prim(PrimitiveType.Cube, h, new Vector3(0, 1.05f, fz), new Vector3(1.1f, 2.1f, 0.08f), wood, default, false, "Door");
            Prim(PrimitiveType.Sphere, h, new Vector3(0.38f, 1.05f, fz + 0.06f), Vector3.one * 0.09f, M("Gold", new Color(0.95f, 0.75f, 0.3f), 0.7f), default, false, "Knob");
            foreach (float x in new[] { -1.75f, 1.75f })
            {
                Prim(PrimitiveType.Cube, h, new Vector3(x, 1.6f, fz), new Vector3(1.05f, 1.05f, 0.06f), glass, default, false, "Window");
                Prim(PrimitiveType.Cube, h, new Vector3(x, 1.6f, fz + 0.03f), new Vector3(1.2f, 0.08f, 0.06f), wood, default, false, "Frame");
                Prim(PrimitiveType.Cube, h, new Vector3(x, 1.6f, fz + 0.03f), new Vector3(0.08f, 1.2f, 0.06f), wood, default, false, "Frame");
            }
            // круглое окно детской под крышей
            Prim(PrimitiveType.Cylinder, h, new Vector3(0, 3.65f, fz - 0.02f), new Vector3(0.95f, 0.04f, 0.95f), wood, new Vector3(90, 0, 0), false, "RoundFrame");
            Prim(PrimitiveType.Cylinder, h, new Vector3(0, 3.65f, fz + 0.01f), new Vector3(0.8f, 0.04f, 0.8f), glass, new Vector3(90, 0, 0), false, "RoundWindow");
            // крыльцо
            Prim(PrimitiveType.Cube, h, new Vector3(0, 0.12f, fz + 0.6f), new Vector3(2f, 0.24f, 1.2f), brick, default, true, "Step");
            Prim(PrimitiveType.Cube, h, new Vector3(0, 2.4f, fz + 0.45f), new Vector3(2.2f, 0.12f, 1f), roof, new Vector3(-12, 0, 0), false, "Canopy");
            body.isStatic = true;
            return h.gameObject;
        }

        static Transform BuildTree(Transform env, Vector3 pos)
        {
            var t = Empty("Tree", env, pos).transform;
            var trunk = M("Trunk", new Color(0.46f, 0.31f, 0.2f));
            var leaves = M("Leaves", new Color(0.28f, 0.62f, 0.3f));
            var leaves2 = M("Leaves2", new Color(0.36f, 0.7f, 0.32f));
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.4f, 0), new Vector3(0.5f, 1.4f, 0.5f), trunk, default, true, "Trunk");
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 3.6f, 0), new Vector3(3.6f, 3f, 3.6f), leaves, default, false, "Crown");
            Prim(PrimitiveType.Sphere, t, new Vector3(0.9f, 3.1f, 0.5f), new Vector3(2.2f, 2f, 2.2f), leaves2, default, false, "Crown2");
            Prim(PrimitiveType.Sphere, t, new Vector3(-0.8f, 4.3f, -0.4f), new Vector3(2.2f, 1.9f, 2.2f), leaves2, default, false, "Crown3");
            return t;
        }

        static Transform BuildLampPost(Transform env, Vector3 pos, List<Light> lamps, List<Renderer> bulbs)
        {
            var t = Empty("LampPost", env, pos).transform;
            var iron = M("Iron", new Color(0.16f, 0.17f, 0.2f), 0.5f);
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.5f, 0), new Vector3(0.12f, 1.5f, 0.12f), iron, default, true, "Pole");
            Prim(PrimitiveType.Cube, t, new Vector3(0, 3.1f, 0), new Vector3(0.42f, 0.5f, 0.42f), iron, default, false, "Head");
            var bulb = Prim(PrimitiveType.Sphere, t, new Vector3(0, 3.05f, 0), Vector3.one * 0.34f, M("BulbOff", new Color(0.8f, 0.8f, 0.75f), 0.6f), default, false, "Bulb");
            bulbs.Add(bulb.GetComponent<Renderer>());
            var l = NewLight("LampLight", t, LightType.Point, new Vector3(0, 2.9f, 0), new Color(1f, 0.78f, 0.5f), 0, 9f);
            l.enabled = false;
            lamps.Add(l);
            return t;
        }

        static void BuildPond(Transform env)
        {
            var t = Empty("Pond", env, PondPos).transform;
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.01f, 0), new Vector3(4.6f, 0.02f, 3.4f), Mat("Water", new Color(0.32f, 0.62f, 0.92f), 0.9f), default, false, "Water");
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.005f, 0), new Vector3(5.2f, 0.02f, 4f), M("PondEdge", new Color(0.66f, 0.6f, 0.52f)), default, false, "Edge");
            var rock = M("Rock", new Color(0.6f, 0.6f, 0.63f), 0.2f);
            var rocks = new[] { new Vector3(-2.4f, 0.15f, -1.2f), new Vector3(2.5f, 0.2f, -0.6f), new Vector3(0.6f, 0.15f, 2f), new Vector3(-1.7f, 0.12f, 1.6f) };
            for (int i = 0; i < rocks.Length; i++)
                Prim(PrimitiveType.Sphere, t, rocks[i], new Vector3(0.7f, 0.4f, 0.55f), rock, new Vector3(0, i * 50, 0), true, "Rock");
            // невидимый бортик, чтобы не уходить в воду
            var c = t.gameObject.AddComponent<CapsuleCollider>();
            c.radius = 2.2f;
            c.height = 1f;
            c.center = new Vector3(0, 0.5f, 0);
        }

        static Transform BuildFlamingo(Transform env, Vector3 pos, float yaw)
        {
            var t = Empty("Flamingo", env, pos, new Vector3(0, yaw, 0)).transform;
            var pink = M("Flamingo", new Color(1f, 0.48f, 0.68f), 0.4f);
            var ink = M("Ink", new Color(0.09f, 0.07f, 0.09f));
            Prim(PrimitiveType.Cylinder, t, new Vector3(0.05f, 0.4f, 0), new Vector3(0.025f, 0.4f, 0.025f), ink, default, false, "Leg");
            Prim(PrimitiveType.Cylinder, t, new Vector3(-0.05f, 0.4f, 0), new Vector3(0.025f, 0.4f, 0.025f), ink, default, false, "Leg");
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.95f, 0), new Vector3(0.35f, 0.3f, 0.55f), pink, default, true, "Body");
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.25f, 0.2f), new Vector3(0.06f, 0.3f, 0.06f), pink, new Vector3(20, 0, 0), false, "Neck");
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.55f, 0.28f), Vector3.one * 0.15f, pink, default, false, "Head");
            Prim(PrimitiveType.Cube, t, new Vector3(0, 1.52f, 0.4f), new Vector3(0.05f, 0.05f, 0.14f), ink, new Vector3(30, 0, 0), false, "Beak");
            return t;
        }

        static Transform BuildGnome(Transform env, Vector3 pos, float yaw)
        {
            var t = Empty("Gnome", env, pos, new Vector3(0, yaw, 0)).transform;
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.22f, 0), new Vector3(0.32f, 0.22f, 0.32f), M("GnomeBody", new Color(0.22f, 0.4f, 0.8f)), default, true, "Body");
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.52f, 0), Vector3.one * 0.24f, M("Skin", new Color(0.98f, 0.8f, 0.68f), 0.3f), default, false, "Head");
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.44f, 0.08f), new Vector3(0.24f, 0.22f, 0.14f), M("White", new Color(0.97f, 0.97f, 0.95f), 0.4f), default, false, "Beard");
            var hat = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.74f, 0), new Vector3(0.24f, 0.16f, 0.24f), M("GnomeHat", new Color(0.86f, 0.15f, 0.15f)), default, false, "Hat");
            Prim(PrimitiveType.Sphere, hat.transform, new Vector3(0, 1.2f, 0), new Vector3(0.6f, 0.8f, 0.6f), hat.GetComponent<Renderer>().sharedMaterial, default, false, "Tip");
            return t;
        }

        static Transform BuildWateringCan(Transform env, Vector3 pos)
        {
            var t = Empty("WateringCan", env, pos, new Vector3(0, 40, 0)).transform;
            var green = M("CanGreen", new Color(0.3f, 0.7f, 0.55f), 0.5f);
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.18f, 0), new Vector3(0.3f, 0.18f, 0.3f), green, default, true, "Body");
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.3f, 0.25f), new Vector3(0.04f, 0.18f, 0.04f), green, new Vector3(55, 0, 0), false, "Spout");
            Prim(PrimitiveType.Cube, t, new Vector3(0, 0.42f, -0.05f), new Vector3(0.04f, 0.04f, 0.25f), green, default, false, "Handle");
            return t;
        }

        static void BuildHole(Transform env, Vector3 pos)
        {
            Prim(PrimitiveType.Cylinder, env, pos + Vector3.up * 0.004f, new Vector3(1.3f, 0.004f, 1.1f), M("Dirt", new Color(0.36f, 0.25f, 0.17f)), default, false, "DirtRing");
            Prim(PrimitiveType.Cylinder, env, pos + Vector3.up * 0.006f, new Vector3(0.95f, 0.004f, 0.8f), M("HoleDark", new Color(0.06f, 0.045f, 0.04f)), default, false, "Hole");
        }

        static Transform BuildTable(Transform env, out Transform cakeSpot)
        {
            var t = Empty("GardenTable", env, TablePos, new Vector3(0, 25, 0)).transform;
            PlaceModel("Table", t);
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.center = new Vector3(0, 0.38f, 0);
            c.size = new Vector3(1.2f, 0.76f, 0.7f);
            PlaceModel("Chair", t, new Vector3(0, 0, -0.75f), new Vector3(0, 0, 0));
            PlaceModel("Balloon", t, new Vector3(0.52f, 0.76f, 0.25f));
            PlaceModel("Balloon", t, new Vector3(0.45f, 0.76f, 0.3f), new Vector3(0, 70, 8));
            cakeSpot = Empty("CakeSpot", t, new Vector3(-0.1f, 0.765f, 0.05f)).transform;
            return t;
        }

        // ---------------- частицы и цветокор ----------------

        static Fx BuildFx(Transform sys)
        {
            var fx = sys.gameObject.AddComponent<Fx>();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Particle.mat");
            fx.scraps = Particles(sys, "Scraps", mat, 1.1f, 0.035f, 0.07f, 1f, new Color(0.98f, 0.45f, 0.65f), new Color(1f, 0.85f, 0.35f), false);
            fx.confetti = Particles(sys, "Confetti", mat, 2.2f, 0.03f, 0.05f, 0.45f, new Color(0.35f, 0.75f, 0.95f), new Color(1f, 0.5f, 0.7f), false);
            fx.smoke = Particles(sys, "Smoke", mat, 1.6f, 0.15f, 0.35f, -0.06f, new Color(0.75f, 0.75f, 0.78f, 0.5f), new Color(0.6f, 0.6f, 0.65f, 0.35f), true);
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

        static Volume BuildVolumes(Transform sys)
        {
            EnsureFolder(Root + "/Settings");
            var day = LoadOrCreate<VolumeProfile>(Root + "/Settings/DayProfile.asset");
            Setup<Tonemapping>(day, t => { t.mode.Override(TonemappingMode.Neutral); });
            Setup<Bloom>(day, b => { b.intensity.Override(0.35f); b.threshold.Override(1.1f); });
            Setup<ColorAdjustments>(day, c => { c.saturation.Override(14f); c.contrast.Override(6f); });
            Setup<Vignette>(day, v => { v.intensity.Override(0.18f); });
            var night = LoadOrCreate<VolumeProfile>(Root + "/Settings/NightProfile.asset");
            Setup<ColorAdjustments>(night, c =>
            {
                c.saturation.Override(-55f);
                c.postExposure.Override(-0.25f);
                c.colorFilter.Override(new Color(0.75f, 0.8f, 1f));
                c.contrast.Override(18f);
            });
            Setup<Vignette>(night, v => { v.intensity.Override(0.48f); v.smoothness.Override(0.5f); v.color.Override(new Color(0.02f, 0f, 0.05f)); });
            Setup<ChromaticAberration>(night, c => { c.intensity.Override(0.3f); });
            Setup<FilmGrain>(night, f => { f.intensity.Override(0.35f); f.type.Override(FilmGrainLookup.Medium3); });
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

        // ---------------- игрок ----------------

        static PlayerMotor BuildPlayer(WorldKit kit, out Bat bat, out Hands hands, out Camera cam)
        {
            var root = new GameObject("Player");
            root.transform.position = BedroomPos;
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f;
            var motor = root.AddComponent<PlayerMotor>();
            var head = Empty("Head", root.transform, new Vector3(0, 1.6f, 0)).transform;
            var shake = Empty("ShakePivot", head).AddComponent<CameraShake>();
            var camGo = Empty("Camera", shake.transform);
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 220f;
            cam.fieldOfView = 70f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.AddComponent<AudioListener>();
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            motor.head = head;
            motor.cam = cam;

            var holder = Empty("BatHolder", camGo.transform).transform;
            var tiers = new[] { "Bat_Stick", "Bat_Baseball", "Bat_Chicken" }.Select(n =>
            {
                var m = PlaceModel(n, holder);
                StripColliders(m);
                foreach (var r in m.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                return m;
            }).ToArray();
            bat = root.AddComponent<Bat>();
            bat.holder = holder;
            bat.tiers = tiers;
            bat.cam = camGo.transform;

            hands = root.AddComponent<Hands>();
            hands.left = BuildArm(camGo.transform, "ArmL", kit);
            hands.right = BuildArm(camGo.transform, "ArmR", kit);
            hands.batHolder = holder;
            var rope = Empty("Rope", camGo.transform, new Vector3(0, -0.43f, 0.45f));
            Prim(PrimitiveType.Cylinder, rope.transform, Vector3.zero, new Vector3(0.11f, 0.012f, 0.09f), kit.rope, new Vector3(0, 0, 90), false, "Loop1");
            Prim(PrimitiveType.Cylinder, rope.transform, new Vector3(0, 0.01f, 0.01f), new Vector3(0.1f, 0.012f, 0.085f), kit.rope, new Vector3(25, 0, 90), false, "Loop2");
            rope.SetActive(false);
            hands.rope = rope;
            return motor;
        }

        static Transform BuildArm(Transform cam, string name, WorldKit kit)
        {
            var arm = Empty(name, cam, new Vector3(0, -0.95f, 0.3f)).transform;
            Prim(PrimitiveType.Sphere, arm, Vector3.zero, new Vector3(0.085f, 0.075f, 0.1f), kit.skin, default, false, "Fist");
            Prim(PrimitiveType.Capsule, arm, new Vector3(0, 0, -0.17f), new Vector3(0.065f, 0.14f, 0.065f), kit.skin, new Vector3(90, 0, 0), false, "Forearm");
            Prim(PrimitiveType.Cylinder, arm, new Vector3(0, 0, -0.36f), new Vector3(0.1f, 0.1f, 0.1f), kit.sleeve, new Vector3(90, 0, 0), false, "Sleeve");
            foreach (var r in arm.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            return arm;
        }

        // ---------------- торт ----------------

        static CandleCake BuildCake(WorldKit kit, Transform spot)
        {
            var go = Empty("Cake", spot);
            var plate = M("Plate", new Color(0.97f, 0.97f, 0.97f), 0.6f);
            var body = M("CakeBody", new Color(1f, 0.72f, 0.8f), 0.35f);
            var cream = M("Cream", new Color(1f, 0.97f, 0.9f), 0.4f);
            Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.006f, 0), new Vector3(0.42f, 0.006f, 0.42f), plate, default, false, "Plate");
            Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.065f, 0), new Vector3(0.32f, 0.055f, 0.32f), body, default, false, "Tier");
            Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.122f, 0), new Vector3(0.33f, 0.008f, 0.33f), cream, default, false, "Frosting");
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2 / 14;
                Prim(PrimitiveType.Sphere, go.transform, new Vector3(Mathf.Cos(a) * 0.155f, 0.125f, Mathf.Sin(a) * 0.155f), Vector3.one * 0.028f, cream, default, false, "Blob");
            }
            var cake = go.AddComponent<CandleCake>();
            cake.top = Empty("Top", go.transform, new Vector3(0, 0.126f, 0)).transform;
            cake.topRadius = 0.13f;
            cake.glow = NewLight("Glow", go.transform, LightType.Point, new Vector3(0, 0.35f, 0), new Color(1f, 0.7f, 0.35f), 1.5f, 2.5f);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.12f, 0);
            col.size = new Vector3(0.45f, 0.3f, 0.45f);
            col.isTrigger = true;
            return cake;
        }

        // ---------------- мама ----------------

        static Mom BuildMom(WorldKit kit)
        {
            var root = new GameObject("Mom");
            root.transform.SetPositionAndRotation(MomDay, Quaternion.Euler(0, 180, 0));
            var mom = root.AddComponent<Mom>();
            var cap = root.AddComponent<CapsuleCollider>();
            cap.height = 2.3f;
            cap.radius = 0.35f;
            cap.center = new Vector3(0, 1.15f, 0);
            var body = Empty("Body", root.transform).transform;
            body.localScale = Vector3.one;
            var dress = M("Dress", new Color(0.56f, 0.24f, 0.46f));
            var apron = M("Apron", new Color(0.98f, 0.95f, 0.9f));
            var hair = M("Hair", new Color(0.33f, 0.19f, 0.12f));
            var mask = Mat("MomMask", new Color(1f, 0.86f, 0.22f), 0.5f, new Color(0.35f, 0.28f, 0.05f));
            var stocking = M("Stocking", new Color(0.2f, 0.18f, 0.2f));
            Prim(PrimitiveType.Cylinder, body, new Vector3(-0.1f, 0.15f, 0), new Vector3(0.09f, 0.15f, 0.09f), stocking, default, false, "LegL");
            Prim(PrimitiveType.Cylinder, body, new Vector3(0.1f, 0.15f, 0), new Vector3(0.09f, 0.15f, 0.09f), stocking, default, false, "LegR");
            Prim(PrimitiveType.Cylinder, body, new Vector3(0, 0.72f, 0), new Vector3(0.72f, 0.45f, 0.6f), dress, default, false, "Skirt");
            Prim(PrimitiveType.Cylinder, body, new Vector3(0, 1.38f, 0), new Vector3(0.46f, 0.3f, 0.32f), dress, default, false, "Torso");
            Prim(PrimitiveType.Cube, body, new Vector3(0, 0.95f, 0.27f), new Vector3(0.42f, 0.75f, 0.04f), apron, new Vector3(-6, 0, 0), false, "Apron");
            Prim(PrimitiveType.Cylinder, body, new Vector3(0, 1.75f, 0), new Vector3(0.11f, 0.08f, 0.11f), kit.skin, default, false, "Neck");
            var head = Empty("Head", body, new Vector3(0, 1.82f, 0)).transform;
            Prim(PrimitiveType.Sphere, head, new Vector3(0, 0.2f, 0), new Vector3(0.34f, 0.38f, 0.34f), kit.skin, default, false, "Skull");
            Prim(PrimitiveType.Sphere, head, new Vector3(0, 0.27f, -0.05f), new Vector3(0.38f, 0.36f, 0.36f), hair, default, false, "Hair");
            Prim(PrimitiveType.Sphere, head, new Vector3(0, 0.42f, -0.16f), Vector3.one * 0.18f, hair, default, false, "Bun");
            // маска вместо лица: жёлтый круг с огромной улыбкой
            var face = Empty("Mask", head, new Vector3(0, 0.2f, 0.17f)).transform;
            Prim(PrimitiveType.Cylinder, face, Vector3.zero, new Vector3(0.32f, 0.012f, 0.34f), mask, new Vector3(90, 0, 0), false, "Disc");
            Prim(PrimitiveType.Sphere, face, new Vector3(-0.065f, 0.05f, 0.014f), new Vector3(0.05f, 0.07f, 0.02f), kit.ink, default, false, "EyeL");
            Prim(PrimitiveType.Sphere, face, new Vector3(0.065f, 0.05f, 0.014f), new Vector3(0.05f, 0.07f, 0.02f), kit.ink, default, false, "EyeR");
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.Lerp(200f, 340f, i / 8f) * Mathf.Deg2Rad;
                Prim(PrimitiveType.Cube, face, new Vector3(Mathf.Cos(a) * 0.1f, -0.01f + Mathf.Sin(a) * 0.08f, 0.014f), new Vector3(0.03f, 0.014f, 0.01f), kit.ink, new Vector3(0, 0, a * Mathf.Rad2Deg + 90), false, "Smile");
            }
            mom.head = head;
            mom.body = body;
            mom.armL = BuildMomArm(body, new Vector3(-0.27f, 1.62f, 0), dress, kit);
            mom.armR = BuildMomArm(body, new Vector3(0.27f, 1.62f, 0), dress, kit);
            mom.cakeAnchor = Empty("CakeAnchor", root.transform, new Vector3(0, 1.18f, 0.55f)).transform;
            mom.dayPoint = Empty("MomDayPoint", null, MomDay, new Vector3(0, 180, 0)).transform;
            root.transform.localScale = Vector3.one * 1.08f;
            return mom;
        }

        static Transform BuildMomArm(Transform body, Vector3 shoulder, Material sleeve, WorldKit kit)
        {
            var a = Empty("Arm", body, shoulder).transform;
            Prim(PrimitiveType.Capsule, a, new Vector3(0, -0.3f, 0), new Vector3(0.11f, 0.3f, 0.11f), sleeve, default, false, "Sleeve");
            Prim(PrimitiveType.Sphere, a, new Vector3(0, -0.66f, 0), Vector3.one * 0.1f, kit.skin, default, false, "Hand");
            return a;
        }

        // ---------------- комната-коробка ----------------

        static Bedroom BuildBedroom(WorldKit kit)
        {
            var root = new GameObject("Bedroom");
            root.transform.position = BedroomPos;
            var room = root.AddComponent<Bedroom>();
            const float half = 2.2f, height = 2.8f;
            var wallMat = M("RoomWall", new Color(0.99f, 0.9f, 0.76f));
            var wallMat2 = M("RoomWallBlue", new Color(0.76f, 0.88f, 0.99f));
            var stripe = M("RoomStripe", new Color(1f, 0.72f, 0.78f));

            // стены: шарнир у пола, +Z шарнира смотрит наружу
            var front = Wall(root.transform, "WallFront", new Vector3(0, 0, half), 0, half * 2, height, wallMat);
            var back = Wall(root.transform, "WallBack", new Vector3(0, 0, -half), 180, half * 2, height, wallMat2);
            var left = Wall(root.transform, "WallLeft", new Vector3(-half, 0, 0), -90, half * 2, height, wallMat2);
            var right = Wall(root.transform, "WallRight", new Vector3(half, 0, 0), 90, half * 2, height, wallMat);
            foreach (var w in new[] { front, back, left, right })
                Prim(PrimitiveType.Cube, w, new Vector3(0, 1.0f, -0.11f), new Vector3(half * 2, 0.12f, 0.02f), stripe, default, false, "Stripe");
            room.walls = new[] { front, back, left, right };

            // растяжка «С днём рождения» на стене напротив кровати (передняя), видна изнутри
            var banner = Empty("Banner", front, new Vector3(0, 2.05f, -0.12f)).transform;
            var flagMats = new[] { M("FlagPink", new Color(1f, 0.55f, 0.7f)), M("FlagYellow", new Color(1f, 0.85f, 0.3f)), M("FlagBlue", new Color(0.45f, 0.75f, 1f)), M("FlagGreen", new Color(0.55f, 0.85f, 0.5f)) };
            for (int i = 0; i < 13; i++)
            {
                float x = -1.8f + i * 0.3f;
                float y = -Mathf.Sin(i / 12f * Mathf.PI) * 0.18f;
                Prim(PrimitiveType.Cube, banner, new Vector3(x, y, 0), new Vector3(0.2f, 0.2f, 0.01f), flagMats[i % 4], new Vector3(0, 0, 45), false, "Flag");
            }
            WorldText(banner, new Vector3(0, -0.45f, -0.01f), "С ДНЁМ РОЖДЕНИЯ!", 78, new Color(0.85f, 0.25f, 0.42f), new Vector2(3.4f, 0.5f));
            room.banner = banner;

            // круглое окно слева от кровати, лучи солнца
            var sunMat = Mat("WindowSun", new Color(1f, 0.96f, 0.75f), 0.5f, new Color(2.2f, 1.9f, 1.2f));
            var win = Empty("RoundWindow", left, new Vector3(0.3f, 1.75f, -0.11f)).transform;
            Prim(PrimitiveType.Cylinder, win, new Vector3(0, 0, 0.005f), new Vector3(1.0f, 0.02f, 1.0f), M("WindowFrame", new Color(0.6f, 0.42f, 0.28f)), new Vector3(90, 0, 0), false, "Frame");
            Prim(PrimitiveType.Cylinder, win, new Vector3(0, 0, -0.01f), new Vector3(0.82f, 0.02f, 0.82f), sunMat, new Vector3(90, 0, 0), false, "Glass");
            Prim(PrimitiveType.Cube, win, new Vector3(0, 0, -0.02f), new Vector3(0.82f, 0.04f, 0.01f), M("WindowFrame", new Color(0.6f, 0.42f, 0.28f)), default, false, "Bar");
            Prim(PrimitiveType.Cube, win, new Vector3(0, 0, -0.02f), new Vector3(0.04f, 0.82f, 0.01f), M("WindowFrame", new Color(0.6f, 0.42f, 0.28f)), default, false, "Bar");
            room.window = win;
            var rays = Glow("SunRays", new Color(1f, 0.93f, 0.7f, 0.11f), true);
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cube, root.transform, new Vector3(-1.2f + i * 0.12f, 1.2f, 0.3f + (i - 1) * 0.22f), new Vector3(2.4f, 0.32f - i * 0.06f, 0.3f), rays, new Vector3(0, 0, -38), false, "Ray");

            // потолок
            var ceil = Empty("Ceiling", root.transform, new Vector3(0, height, 0)).transform;
            Prim(PrimitiveType.Cube, ceil, new Vector3(0, 0.05f, 0), new Vector3(half * 2 + 0.3f, 0.1f, half * 2 + 0.3f), wallMat, default, false, "Panel");
            Prim(PrimitiveType.Cylinder, ceil, new Vector3(0, -0.02f, 0), new Vector3(0.6f, 0.02f, 0.6f), M("RoomStripe", new Color(1f, 0.72f, 0.78f)), default, false, "Rosette");
            Prim(PrimitiveType.Sphere, ceil, new Vector3(0, -0.12f, 0), Vector3.one * 0.22f, Mat("BulbOn", new Color(1f, 0.9f, 0.6f), 0.5f, new Color(2.5f, 2f, 1.1f)), default, false, "Bulb");
            room.ceiling = ceil;

            // мебель и игрушки
            var contents = Empty("Contents", root.transform).transform;
            Prim(PrimitiveType.Cube, contents, new Vector3(0, 0.02f, 0), new Vector3(half * 2, 0.04f, half * 2), M("FloorWood", new Color(0.86f, 0.66f, 0.46f)), default, false, "Floor");
            Prim(PrimitiveType.Cylinder, contents, new Vector3(0.1f, 0.045f, 0.5f), new Vector3(2.2f, 0.005f, 1.6f), M("Rug", new Color(0.96f, 0.6f, 0.7f)), default, false, "Rug");
            BuildBed(contents, new Vector3(0.35f, 0, -1.15f), 0, M("Blanket", new Color(0.42f, 0.62f, 0.96f)), out var lie);
            room.lie = Empty("Lie", root.transform, lie).transform;
            room.sit = Empty("Sit", root.transform, new Vector3(0.35f, 0, -0.3f)).transform;
            room.stand = Empty("Stand", root.transform, new Vector3(0.35f, 0, 0.75f)).transform;
            PlaceModel("Table", contents, new Vector3(1.45f, 0, 1.1f), new Vector3(0, 90, 0), 0.8f);
            PlaceModel("Chair", contents, new Vector3(0.95f, 0, 1.1f), new Vector3(0, 90, 0), 0.8f);
            PlaceModel("Lamp", contents, new Vector3(1.5f, 0.6f, 1.45f), new Vector3(0, -120, 0), 0.8f);
            PlaceModel("PartyHat", contents, new Vector3(0.7f, 0.56f, -0.6f), new Vector3(0, 30, 0));
            PlaceModel("Garland", contents, new Vector3(-1.5f, 2.55f, -2.05f), new Vector3(0, 0, 0));
            var toy = new[] { M("ToyRed", new Color(0.92f, 0.28f, 0.25f)), M("ToyYellow", new Color(1f, 0.82f, 0.25f)), M("ToyBlue", new Color(0.3f, 0.55f, 0.95f)), M("ToyGreen", new Color(0.4f, 0.78f, 0.4f)) };
            Prim(PrimitiveType.Cube, contents, new Vector3(-1.1f, 0.11f, 0.9f), Vector3.one * 0.18f, toy[0], new Vector3(0, 20, 0), false, "Block");
            Prim(PrimitiveType.Cube, contents, new Vector3(-0.92f, 0.11f, 1.05f), Vector3.one * 0.18f, toy[1], new Vector3(0, -15, 0), false, "Block");
            Prim(PrimitiveType.Cube, contents, new Vector3(-1.02f, 0.29f, 0.97f), Vector3.one * 0.18f, toy[2], new Vector3(0, 40, 0), false, "Block");
            Prim(PrimitiveType.Sphere, contents, new Vector3(-0.4f, 0.14f, 1.5f), Vector3.one * 0.28f, toy[3], default, false, "Ball");
            var bear = Empty("Teddy", contents, new Vector3(-1.6f, 0.04f, -1.7f), new Vector3(0, 40, 0)).transform;
            var fur = M("Teddy", new Color(0.72f, 0.5f, 0.32f));
            Prim(PrimitiveType.Sphere, bear, new Vector3(0, 0.18f, 0), new Vector3(0.3f, 0.34f, 0.26f), fur, default, false, "Body");
            Prim(PrimitiveType.Sphere, bear, new Vector3(0, 0.44f, 0), Vector3.one * 0.24f, fur, default, false, "Head");
            Prim(PrimitiveType.Sphere, bear, new Vector3(-0.09f, 0.55f, 0), Vector3.one * 0.09f, fur, default, false, "Ear");
            Prim(PrimitiveType.Sphere, bear, new Vector3(0.09f, 0.55f, 0), Vector3.one * 0.09f, fur, default, false, "Ear");
            Prim(PrimitiveType.Sphere, bear, new Vector3(-0.05f, 0.47f, 0.11f), Vector3.one * 0.03f, kit.ink, default, false, "Eye");
            Prim(PrimitiveType.Sphere, bear, new Vector3(0.05f, 0.47f, 0.11f), Vector3.one * 0.03f, kit.ink, default, false, "Eye");
            room.contents = contents;

            var warm = NewLight("RoomLight", root.transform, LightType.Point, new Vector3(0, 2.4f, 0), new Color(1f, 0.86f, 0.7f), 4f, 7f);
            var sunIn = NewLight("WindowLight", root.transform, LightType.Spot, new Vector3(-2.0f, 1.9f, 0.3f), new Color(1f, 0.92f, 0.72f), 6f, 6f, new Vector3(35, 90, 0), true);
            sunIn.spotAngle = 55;
            room.lights = new[] { warm, sunIn };
            StripColliders(root);
            return room;
        }

        static Transform Wall(Transform room, string name, Vector3 hinge, float yaw, float width, float height, Material m)
        {
            var pivot = Empty(name, room, hinge, new Vector3(0, yaw, 0)).transform;
            Prim(PrimitiveType.Cube, pivot, new Vector3(0, height / 2f, -0.05f), new Vector3(width, height, 0.1f), m, default, false, "Panel");
            return pivot;
        }

        static void BuildBed(Transform parent, Vector3 pos, float yaw, Material blanket, out Vector3 lieLocal)
        {
            var bed = Empty("Bed", parent, pos, new Vector3(0, yaw, 0)).transform;
            var frame = M("BedFrame", new Color(0.92f, 0.8f, 0.6f));
            Prim(PrimitiveType.Cube, bed, new Vector3(0, 0.2f, 0), new Vector3(1.1f, 0.3f, 2.1f), frame, default, false, "Frame");
            Prim(PrimitiveType.Cube, bed, new Vector3(0, 0.45f, -1.02f), new Vector3(1.15f, 0.9f, 0.08f), frame, default, false, "Headboard");
            Prim(PrimitiveType.Cube, bed, new Vector3(0, 0.42f, 0), new Vector3(1.02f, 0.16f, 2f), M("Mattress", new Color(0.97f, 0.97f, 0.97f)), default, false, "Mattress");
            Prim(PrimitiveType.Cube, bed, new Vector3(0, 0.53f, 0.25f), new Vector3(1.06f, 0.08f, 1.45f), blanket, default, false, "Blanket");
            Prim(PrimitiveType.Sphere, bed, new Vector3(0, 0.56f, -0.75f), new Vector3(0.7f, 0.14f, 0.36f), M("Pillow", new Color(1f, 1f, 1f), 0.3f), default, false, "Pillow");
            lieLocal = pos + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, -0.62f);
        }

        static void WorldText(Transform parent, Vector3 pos, string text, int fontSize, Color c, Vector2 sizeMeters)
        {
            var go = new GameObject("Text", typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            const float k = 0.004f;
            rt.sizeDelta = sizeMeters / k;
            rt.localScale = Vector3.one * k;
            var t = new GameObject("Label", typeof(RectTransform), typeof(Text));
            t.transform.SetParent(go.transform, false);
            var txt = t.GetComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.text = text;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = c;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            var trt = (RectTransform)t.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
        }

        // ---------------- ночь ----------------

        static NightSet BuildNightSet(WorldKit kit)
        {
            var root = new GameObject("NightSet");
            var set = root.AddComponent<NightSet>();
            var bedGo = Empty("NightBed", root.transform);
            BuildBed(bedGo.transform, Vector3.zero, 0, M("BlanketNight", new Color(0.36f, 0.3f, 0.56f)), out var lie);
            var bc = bedGo.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 0.35f, 0);
            bc.size = new Vector3(1.15f, 0.7f, 2.1f);
            set.bed = bedGo.AddComponent<NightBed>();
            set.lie = Empty("Lie", root.transform, lie).transform;
            set.momSpot = Empty("MomSpot", root.transform, new Vector3(1.75f, 0, 0.15f)).transform;
            // тумбочка с лампой — единственный тёплый свет ночью
            var stand = Prim(PrimitiveType.Cube, root.transform, new Vector3(-0.95f, 0.25f, -0.75f), new Vector3(0.45f, 0.5f, 0.45f), M("BedFrame", new Color(0.92f, 0.8f, 0.6f)), default, false, "Nightstand");
            var lamp = PlaceModel("Lamp", root.transform, new Vector3(-0.95f, 0.5f, -0.75f), new Vector3(0, 150, 0));
            StripColliders(lamp);
            NewLight("BedLamp", root.transform, LightType.Point, new Vector3(-0.95f, 0.95f, -0.6f), new Color(1f, 0.72f, 0.42f), 2.4f, 5f);
            // осколки разорванной пиньяты на земле
            var shards = Empty("Shards", root.transform).transform;
            var paper = new[] { AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Main.mat"), AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Yellow.mat"), AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Cardboard.mat"), AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Teal.mat") };
            var rng = new System.Random(11);
            for (int i = 0; i < 26; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2;
                float r = 0.9f + (float)rng.NextDouble() * 1.4f;
                var p = new Vector3(Mathf.Cos(a) * r, 0.015f, Mathf.Sin(a) * r * 0.8f + 0.6f);
                float s = 0.08f + (float)rng.NextDouble() * 0.18f;
                Prim(PrimitiveType.Cube, shards, p, new Vector3(s, 0.012f, s * (0.5f + (float)rng.NextDouble())), paper[i % paper.Length], new Vector3((float)rng.NextDouble() * 20, (float)rng.NextDouble() * 360, 0), false, "Shard");
            }
            set.shards = shards;
            root.SetActive(false);
            return set;
        }

        static Stalker BuildStalker(WorldKit kit)
        {
            var root = new GameObject("Stalker");
            var s = root.AddComponent<Stalker>();
            var body = Empty("Body", root.transform).transform;
            var model = PlaceModel("Pinata_Donkey", body, new Vector3(0, 0.55f, 0), Vector3.zero, 1.5f);
            StripColliders(model);
            foreach (var n in new[] { "Dmg1", "Dmg2", "Dmg3", "Pieces" })
            {
                var t = FindDeep(model.transform, n);
                if (t) Object.DestroyImmediate(t.gameObject);
            }
            var b = LocalBounds(body, model.transform);
            float front = b.max.z + 0.02f;
            var white = kit.white;
            var eyes = new List<Transform>();
            var pupils = new List<Transform>();
            var specs = new[] { (new Vector3(-0.14f, 0.1f, 0), 0.2f), (new Vector3(0.13f, 0.06f, 0), 0.14f) };
            foreach (var (off, size) in specs)
            {
                var eye = Prim(PrimitiveType.Sphere, body, new Vector3(b.center.x + off.x, b.center.y + off.y, front), Vector3.one * size, white, default, false, "Eye").transform;
                var pupil = Prim(PrimitiveType.Sphere, eye, new Vector3(0, 0, 0.32f), Vector3.one * 0.42f, kit.ink, default, false, "Pupil").transform;
                eyes.Add(eye);
                pupils.Add(pupil);
            }
            NewLight("Glow", root.transform, LightType.Point, new Vector3(0, 0, 0.6f), new Color(1f, 0.3f, 0.35f), 0.6f, 2.5f);
            s.body = body;
            s.eyes = eyes.ToArray();
            s.pupils = pupils.ToArray();
            root.SetActive(false);
            return s;
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HBA.EditorTools
{
    /// <summary>Бот-тестер. Играет только на тестовом сохранении: настоящий прогресс не читает и не пишет.
    /// Проверки идут частями, каждую можно запустить отдельно: логика и миграция сохранений, дни подряд с покупками,
    /// все стадии распада, вещи и последнее желание с финалом, меню F1 и режимы вида.
    /// Лог, итог PASS/FAIL и снимки — в Screenshots/.
    /// Batchmode: Unity -batchmode -projectPath . -executeMethod HBA.EditorTools.BotPlaytest.RunBatch [-hbaBot logic,days,stages,finale,look] (без -quit и -nographics).</summary>
    [InitializeOnLoad]
    public static class BotPlaytest
    {
        const string Key = "hba_bot";
        public const string All = "prototype-a";

        static BotPlaytest()
        {
            // Перезагрузка домена при входе в игру: сохранение выбираем до того, как проснётся сцена.
            if (Parts != "") Progress.UseTestSave();
            EditorApplication.playModeStateChanged += s =>
            {
                if (Parts == "") return;
                if (s == PlayModeStateChange.EnteredPlayMode) new GameObject("Bot").AddComponent<Bot>().parts = Parts.Split(',');
                if (s == PlayModeStateChange.EnteredEditMode)
                {
                    int code = SessionState.GetInt(Key + "_code", 1);
                    Parts = "";
                    Progress.DeleteTestSave();
                    Progress.UseMainSave();
                    if (Application.isBatchMode) EditorApplication.Exit(code);
                }
            };
        }

        static string Parts { get => SessionState.GetString(Key, ""); set => SessionState.SetString(Key, value); }

        [MenuItem("HBA/Bot/Prototype A - smoke test")] static void MenuAll() => Run(All);

        public static void Run(string parts)
        {
            if (EditorApplication.isPlaying) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            var problems = SceneCheck.Problems();
            SessionState.SetString(Key + "_scene", string.Join("\n", problems));
            SessionState.SetInt(Key + "_code", 1);
            Progress.UseTestSave();
            Progress.Reset();
            Parts = parts;
            EditorApplication.isPlaying = true;
        }

        public static string SceneProblems => SessionState.GetString(Key + "_scene", "");
        public static void SetResult(int code) => SessionState.SetInt(Key + "_code", code);

        public static void RunBatch()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-hbaBot");
            Run(i >= 0 && i + 1 < args.Length ? args[i + 1] : All);
        }

        /// <summary>Снимок того, что видит активная камера (игрока или камера сцены у кровати), вместе с интерфейсом.</summary>
        public static Texture2D Grab(int w = 1280, int h = 720)
        {
            var cam = Camera.allCameras.Where(c => c.enabled && c.targetTexture == null).OrderByDescending(c => c.depth).FirstOrDefault();
            if (!cam) return null;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.02f; }
            Canvas.ForceUpdateCanvases();
            // Экран желаний в игре рисуется поверх эффектов камеры, а здесь — через неё: снимаем его без эффектов.
            var urp = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool post = urp && urp.renderPostProcessing, flat = urp && Game.I && Game.I.Wishes.IsOpen;
            float psx = Shader.GetGlobalFloat("_HBAPsx");
            if (flat) { urp.renderPostProcessing = false; Shader.SetGlobalFloat("_HBAPsx", 0f); }
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            if (flat) { urp.renderPostProcessing = post; Shader.SetGlobalFloat("_HBAPsx", psx); }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            foreach (var c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            return tex;
        }

        public static void Shot(string name)
        {
            var tex = Grab();
            if (!tex) return;
            Directory.CreateDirectory("Screenshots");
            File.WriteAllBytes($"Screenshots/{name}.jpg", tex.EncodeToJPG(88));
            Object.DestroyImmediate(tex);
        }
    }

    public class Bot : MonoBehaviour
    {
        public string[] parts;
        /// <summary>Шаг игрового времени в кадре. Бот не ждёт реальных секунд: игра идёт так быстро, как считает компьютер.</summary>
        const float Step = 1f / 40f;
        const int MaxDays = 16;
        [System.Serializable] sealed class BatGripGeometry
        {
            public float pocketX,pocketY,pocketZ;
            public float[] profileZ,profileRadius;
        }

        readonly StringBuilder _log = new();
        readonly List<string> _failed = new();
        int _errors, _passed;
        float _t0;
        Game g;
        PlayerMotor p;

        void Awake()
        {
            // Editor startup resets both checkpoint slots and the selected slot.
            Progress.UseTestSave();
            Game.SkipTitle = true;
            Application.logMessageReceived += OnLog;
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            Time.captureDeltaTime = 0f;
        }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            // Поиск самого редактора иногда падает при старте в batchmode — это не игра.
            if (stack.Contains("UnityEditor.Search.")) { Log("  ошибка редактора Unity (не игра): SearchDatabase"); return; }
            _errors++;
            if (_errors < 20) _log.AppendLine($"  !! {type}: {msg}\n{stack}");
        }

        void Log(string s)
        {
            string line = $"[{Time.realtimeSinceStartup - _t0,6:0.0}s] {s}";
            _log.AppendLine(line);
            Debug.Log("[BOT] " + line);
        }

        void Check(bool ok, string what)
        {
            if (ok) _passed++; else _failed.Add(what);
            Log((ok ? "  PASS " : "  FAIL ") + what);
        }

        IEnumerator Start()
        {
            _t0 = Time.realtimeSinceStartup;
            StartCoroutine(Watchdog());
            while (Game.I == null) yield return null;
            g = Game.I;
            p = g.player;
            p.BotDriven = true;
            Time.captureDeltaTime = Step;
            Check(Progress.TestSave, "бот работает на тестовом сохранении");
            Check(BotPlaytest.SceneProblems == "", "ссылки и скрипты сцены Main целы" + (BotPlaytest.SceneProblems == "" ? "" : ":\n" + BotPlaytest.SceneProblems));
            yield return Until(() => g.Phase == Phase.Day, 20);
            foreach (var part in parts)
            {
                Log("=== " + part);
                switch (part)
                {
                    case "prototype-a": yield return PrototypeA(); break;
                    case "bat-grip": yield return FreshDay(); yield return BatGripCheck(); break;
                    case "perf": yield return Performance(); break;
                    case "logic": Logic(); yield return Upgrades(); break;
                    case "days": yield return PlayDays(); break;
                    case "stages": yield return Stages(); break;
                    case "finale": yield return LastWish(); break;
                    case "look": yield return Look(); break;
                }
            }
            Finish();
        }

        /// <summary>Ждать условие не дольше seconds игровых секунд.</summary>
        IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            for (float t = 0; t < seconds && !done() && Time.realtimeSinceStartup - t0 < 90f;)
            {
                if (!HitStop.Paused) t += Step; // мир может замереть — это время не считаем
                yield return null;
            }
        }

        IEnumerator Wait(float seconds) { for (float t = 0; t < seconds; t += Step) yield return null; }

        // Queue a key-down on an isolated test keyboard. Do not call the ritual's
        // internals: this exercises the exact Input System frame consumed in a real game.
        IEnumerator PressCandleE()
        {
            float end = Time.realtimeSinceStartup + 12f;
            while (!g.bedtime.AwaitingBlow && Time.realtimeSinceStartup < end) yield return null;
            if (!g.bedtime.AwaitingBlow) { Check(false, "Candle E prompt reached"); yield break; }
            var actual = Keyboard.current;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                for (int i = 0; i < 10 && g.bedtime.AwaitingBlow; i++) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                if (actual != null && actual.added) actual.MakeCurrent();
            }
        }

        // Capture the actual game view without editing the scene or leaving the player at the test mark.
        IEnumerator HousePhoto(string name, Vector3 feet, Vector3 target)
        {
            Vector3 was = p.transform.position;
            float yaw = p.Yaw, pitch = p.Pitch;
            bool frozen = p.Frozen;
            try
            {
                p.Frozen = true;
                p.SetPose(feet, yaw, 0);
                p.LookAt(target);
                yield return null;
                yield return null;
                BotPlaytest.Shot(name);
            }
            finally
            {
                p.SetPose(was, yaw, pitch);
                p.Frozen = frozen;
            }
        }

        // ================= логика без сцены =================

        // Real-time benchmark: the regular smoke test deliberately advances simulation faster than real time.
        IEnumerator Performance()
        {
            Time.captureDeltaTime = 0f;
            int originalVsync = QualitySettings.vSyncCount, originalTarget = Application.targetFrameRate;
            p.BotMove = Vector2.right;
            yield return new WaitForSecondsRealtime(.25f);
            Vector3 beforeImpact=p.transform.position;
            HitStop.Do(.05f);
            yield return null;
            yield return null;
            Check(Vector3.Distance(beforeImpact,p.transform.position)>.005f, "Player continues moving through impact stop");
            yield return Measure("day moving paced",3f);
            p.BotMove = Vector2.zero;
            p.SetPose(g.spawn.position,g.spawn.eulerAngles.y,4f);
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0; // comparable uncapped throughput
            yield return new WaitForSecondsRealtime(1f);
            Log($"PERF resolution {Screen.width}x{Screen.height}, GPU {SystemInfo.graphicsDeviceName}, vSync {QualitySettings.vSyncCount}, target {Application.targetFrameRate}");
            yield return Measure("day idle", 4f);
            p.BotMove = Vector2.right;
            yield return Measure("day moving", 3f);
            p.BotMove = Vector2.zero;
            g.candy.Burst(p.transform.position + p.transform.forward * .8f + Vector3.up * .8f,20,20,1.7f,Vector3.zero);
            yield return Measure("day candies", 3f);
            g.AdminEndDay();
            yield return Measure("dusk transition incl organ swap", 5f);
            float end = Time.realtimeSinceStartup + 18f;
            while (!g.stalker.Lit && Time.realtimeSinceStartup < end) yield return null;
            Check(g.Phase==Phase.Night && g.stalker.Lit,"night benchmark ready");
            yield return Measure("night no horror", 3f);
            HorrorMode.Horror=true;
            yield return Measure("night horror", 3f);
            HorrorMode.Horror=false;
            g.RequestSleep();
            yield return PressCandleE();
            end=Time.realtimeSinceStartup+20f;
            while (!g.Wishes.IsOpen && Time.realtimeSinceStartup<end) yield return null;
            Check(g.Wishes.IsOpen,"wish benchmark ready");
            if(g.Wishes.IsOpen) yield return Measure("wish screen",3f);
            QualitySettings.vSyncCount = originalVsync;
            Application.targetFrameRate = originalTarget;
            Log($"PERF paced settings vSync={originalVsync}, cap={originalTarget}");
            yield return Measure("wish screen paced",3f);
            Time.captureDeltaTime = Step;
        }

        IEnumerator Measure(string name, float seconds)
        {
            using var main=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"Main Thread");
            using var gc=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame");
            using var scan=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Scripts,"HBA.WorldStyle.Refresh");
            var frames=new List<float>(1024); var cpus=new List<float>(1024);
            long garbage=0, heapFrameMax=0, scans=0, scanMax=0;
            float end=Time.realtimeSinceStartup+seconds;
            yield return null;
            while(Time.realtimeSinceStartup<end)
            {
                frames.Add(Time.unscaledDeltaTime*1000f);
                if(main.Valid) cpus.Add(main.LastValue/1000000f);
                if(gc.Valid) {garbage+=gc.LastValue;heapFrameMax=System.Math.Max(heapFrameMax,gc.LastValue);}
                if(scan.Valid && scan.LastValue>0){scans++;scanMax=System.Math.Max(scanMax,scan.LastValue);}
                yield return null;
            }
            if(frames.Count==0){Log("PERF "+name+" no frames");yield break;}
            frames.Sort(); cpus.Sort();
            float pct(List<float> a,float k)=>a.Count>0?a[Mathf.Clamp(Mathf.CeilToInt(a.Count*k)-1,0,a.Count-1)]:0f;
            Log($"PERF {name}: n={frames.Count} avg={frames.Average():F2}ms p50={pct(frames,.5f):F2} p95={pct(frames,.95f):F2} p99={pct(frames,.99f):F2} max={frames.Last():F2} CPU95={pct(cpus,.95f):F2}ms GC={garbage/frames.Count}B/f maxGC={heapFrameMax} scanMax={scanMax/1000000f:F2}ms draw={UnityStats.drawCalls} tri={UnityStats.triangles}");
        }

        static bool FitsFrame(Camera cam, GameObject subject, float bottom, float top)
        {
            foreach (var r in subject.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                var b = r.localBounds;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 uv = cam.WorldToViewportPoint(r.transform.TransformPoint(
                        b.center + Vector3.Scale(b.extents, new Vector3(x,y,z))));
                    if (uv.z <= cam.nearClipPlane || uv.x < .05f || uv.x > .95f || uv.y < bottom || uv.y > top)
                        return false;
                }
            }
            return true;
        }

        // Gameplay-only smoke test. Never uses main save or legacy narrative assumptions.
        IEnumerator PrototypeA()
        {
            yield return FreshDay();
            Check(g.Phase == Phase.Day && Progress.D.day == 1 && Dread.Stage == 0, "Fresh birthday without story stages");
            yield return Wait(.22f);
            var childView = g.fists.psxView;
            var childSkin = childView ? childView.rig.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            Check(childSkin && childSkin.sharedMesh && childSkin.sharedMesh.name == "BirthdayHands",
                "First-person child skin installed on actual in-game rig");
            BotPlaytest.Shot("prototype_a_day_child_hands");
            var houseAt = g.house.transform;
            yield return HousePhoto("prototype_a_house_day", houseAt.TransformPoint(new Vector3(2.75f,.03f,4.35f)),
                houseAt.TransformPoint(new Vector3(0,1.8f,-.8f)));
            Check(!g.stalker.gameObject.activeSelf && !g.finale && Object.FindFirstObjectByType<HorrorMode>(), "Night mechanics installed; no finale");
            Check(g.spots.Hanging.Any(), "Starting pinata is available");
            Check(g.wishes.Count(w => w && w.kind != WishKind.LastWish) == 16, "16 progression wishes");

            g.OnPinataHit(null);
            yield return Until(() => g.TimerRunning, 5);
            Check(g.TimerRunning, "Day timer runs");
            int candyBefore = Progress.D.candy;
            g.candy.Burst(p.transform.position + p.transform.forward * 3.2f + Vector3.up * .5f, 2, 2, 0f, Vector3.zero);
            yield return Wait(.5f);
            var drop = g.candy.Live.FirstOrDefault(c => c && c.CanInteract);
            Check(drop && Progress.D.candy == candyBefore, "Candy outside the pickup circle waits for the player");
            if (drop)
            {
                int value = drop.Value;
                drop.Interact();
                yield return Until(() => Progress.D.candy > candyBefore, 5);
                Check(Progress.D.candy == candyBefore + value, "Candy Interact awards exactly its value");
            }
            int autoBefore = Progress.D.candy;
            g.candy.Burst(p.transform.position + p.transform.forward * .5f + Vector3.up * .5f, 2, 2, 0f, Vector3.zero);
            yield return Until(() => Progress.D.candy > autoBefore, 4);
            Check(Progress.D.candy > autoBefore, "Candy inside the pickup circle collects itself");

            var shed = Object.FindFirstObjectByType<ShedSecret>();
            var shut = shed ? shed.transform.localRotation : Quaternion.identity;
            int beforeShed = g.candy.LiveCount;
            if (shed) shed.Interact();
            yield return Wait(.3f);
            Check(shed && shed.CanInteract && !Progress.D.shedOpen && Quaternion.Angle(shut, shed.transform.localRotation) < 3f &&
                g.candy.LiveCount == beforeShed, "Shed stays locked and drops no candy");

            HorrorMode.Horror = true;
            HorrorMode.Blood = true;
            yield return Wait(.25f);
            Check(!GameObject.Find("Night heartbeat") && !GameObject.Find("Blood splat"), "Horror toggle has no daytime blood or heartbeat");
            HorrorMode.Horror = false;
            g.candy.Burst(p.transform.position + p.transform.forward * 1.4f + Vector3.up * .5f, 12, 12, 1.2f, Vector3.zero);
            yield return Wait(.6f);
            g.AdminEndDay();
            yield return Until(() => g.Phase == Phase.Night, 5);
            Check(g.Phase == Phase.Night, "Night reached");

            int nightCandy = Progress.D.candy;
            int nightDrops = g.candy.LiveCount;
            Check(nightDrops > 0 && g.candy.Live.All(c => c.IsNightLocked && !c.CanInteract),
                "Remaining candy stays in yard and cannot be collected at night");
            foreach (var c in g.candy.Live.ToArray()) c.Interact();
            yield return Wait(3.5f);
            Check(g.candy.LiveCount == nightDrops && Progress.D.candy == nightCandy, "Night candy remains without rewards");
            Check(g.candy.Live.Any(c => c.IsOrgan) && g.candy.Live.Any(c => !c.IsOrgan), "Only some night candies transform into organs");
            yield return Until(() => g.stalker.Lit, 15);
            Check(g.stalker.gameObject.activeSelf && g.stalker.Lit, "Night llama appears");
            yield return Until(() => childView && childView.NightBound, 2f);
            Check(childView && childView.NightBound, "Child wrist restraint follows the actual nighttime skeleton");
            yield return HousePhoto("prototype_a_house_night", houseAt.TransformPoint(new Vector3(2.75f,.03f,4.35f)),
                houseAt.TransformPoint(new Vector3(0,1.8f,-.8f)));
            yield return HousePhoto("prototype_a_room_doorway", houseAt.TransformPoint(new Vector3(0,.03f,-.38f)),
                g.house.momSpot.position + Vector3.up*1.20f);
            Check(!GameObject.Find("Night heartbeat") && !GameObject.Find("Blood splat"), "Night llama has no horror blood or heartbeat when disabled");
            HorrorMode.Horror = true;
            yield return Until(() => GameObject.Find("Blood splat"), 6);
            Check(GameObject.Find("Night heartbeat") && GameObject.Find("Blood splat"), "Horror on enables night llama heartbeat and blood puddles");
            HorrorMode.Horror = false;
            yield return Wait(.3f);
            var heart = GameObject.Find("Night heartbeat");
            Check(!GameObject.Find("Blood splat") && (!heart || !heart.GetComponent<AudioSource>().isPlaying),
                "Horror off clears blood and stops heartbeat immediately");
            g.RequestSleep();
            yield return Until(() => g.Phase == Phase.Bedtime, 10);
            Check(g.Phase == Phase.Bedtime, "Normal bedtime reached");
            yield return Until(() => g.bedtime.AwaitingBlow, 6f);
            yield return Wait(3f);
            Check(g.bedtime.AwaitingBlow && g.bedtime.flame.gameObject.activeInHierarchy && !g.Wishes.IsOpen,
                "Candle stays lit until E, no automatic blow");
            Check(p.cam.enabled && !g.bedtime.sideCam.enabled && !g.bedtime.hero.gameObject.activeInHierarchy &&
                Vector3.Distance(p.cam.transform.position,g.bedtime.heroHead.position) < .20f && p.Frozen,
                "Seated first-person camera, no player body or side shot");
            var framing = p.cam.WorldToViewportPoint(g.bedtime.flame.position);
            Check(framing.z > .25f && framing.z < .95f && Mathf.Abs(framing.x-.5f)<.15f &&
                framing.y>.25f && framing.y<.75f, "Candle framed at blowing distance");
            Check(FitsFrame(p.cam, g.mom.smallCake, .115f, .95f) &&
                FitsFrame(p.cam, g.mom.head.gameObject, .12f, .95f),
                "Whole plate, flame and mother's face fit above the interaction prompt");
            var candleLight = g.bedtime.flame.GetComponentInChildren<Light>();
            Check(candleLight && candleLight.intensity <= Mom.CandleIntensity + .001f &&
                candleLight.intensity > .01f && candleLight.range < 1.5f, "Candle uses subdued localized light");
            BotPlaytest.Shot("prototype_a_candle_ready");
            Vector3 eyeReady = p.cam.transform.position;
            Vector3 breathDir = Vector3.ProjectOnPlane(g.bedtime.flame.position - eyeReady, Vector3.up).normalized;
            Quaternion flameReady = g.bedtime.flame.rotation;
            var lamp = g.house.nightLights.FirstOrDefault(l => l && l.enabled);
            float litRoom = lamp ? lamp.intensity : 0f;
            float backwards = 0f, forwards = 0f, maxBend = 0f;
            bool smokePhoto = false, bendPhoto = false;
            yield return PressCandleE();
            for (float t = 0f; t < 1.9f && g.Phase == Phase.Bedtime; t += Step)
            {
                float offset = Vector3.Dot(p.cam.transform.position - eyeReady, breathDir);
                backwards = Mathf.Min(backwards, offset);
                forwards = Mathf.Max(forwards, offset);
                if (g.bedtime.flame.gameObject.activeSelf)
                {
                    maxBend = Mathf.Max(maxBend, Quaternion.Angle(flameReady, g.bedtime.flame.rotation));
                    if (!bendPhoto && maxBend > 48f)
                    {
                        bendPhoto = true;
                        BotPlaytest.Shot("prototype_a_candle_breath");
                    }
                }
                else if (!smokePhoto && lamp && lamp.intensity < litRoom * .79f && g.Hud.Fade < .30f)
                {
                    smokePhoto = true;
                    BotPlaytest.Shot("prototype_a_candle_smoke");
                }
                yield return null;
            }
            Check(backwards < -.02f && forwards > .07f && maxBend > 48f && bendPhoto,
                "E drives inhale, forward breath and visible flame deflection");
            Check(lamp && lamp.intensity < litRoom * .22f && smokePhoto &&
                g.Phase == Phase.Wishing, "Smoke precedes the gentle room-light fade and timely wish screen");
            yield return Until(() => g.Phase == Phase.Wishing, 30);
            Check(g.Phase == Phase.Wishing && g.Wishes.IsOpen && !g.bedtime.flame.gameObject.activeSelf &&
                !g.bedtime.AwaitingBlow && g.Hud.Fade > .99f, "E extinguishes flame, darkness leads to wishes");
            yield return Wait(.4f);
            var strength = g.wishes.First(w => w.kind == WishKind.Strength);
            var candle = g.wishes.First(w => w.kind == WishKind.Candle);
            var last = g.wishes.FirstOrDefault(w => w.kind == WishKind.LastWish);
            int hitsBefore = g.HitsNeeded, candlesBefore = g.Candles;
            var bat = g.wishes.First(w => w.kind == WishKind.Bat);
            Check(hitsBefore == 8 && !g.fists.BatEquipped && g.Wishes.StateOf(bat) == WishScreen.NodeState.Locked,
                "Eight baseline hits, bat locked");
            Progress.AddCandy(WishScreen.CostOf(strength) + WishScreen.CostOf(candle));
            int totalBefore = Progress.D.candy;
            int totalCost = WishScreen.CostOf(strength) + WishScreen.CostOf(candle);
            Check(g.Wishes.TryBuy(strength) && Progress.Level(WishKind.Strength) == 1 &&
                g.HitsNeeded == 7 && !g.fists.BatEquipped, "First strength purchase: seven hits, still fists");
            Check(g.Wishes.TryBuy(candle) && Progress.Level(WishKind.Candle) == 1 &&
                g.Candles == candlesBefore + 1, "Candle purchase adds candle");
            Check(Progress.D.candy == totalBefore - totalCost, "Wishes deduct the listed price");

            // Simulate a stale horror checkpoint without touching the real save.
            Progress.D.stage = Dread.Max;
            Progress.D.finaleQueued = true;
            Dread.Override = Dread.Max;
            Check(Dread.Stage == 0 && !Dread.LastWishVisible && (!last || !g.Wishes.TryBuy(last)),
                "Legacy horror stage and finale wish are ignored");
            g.Wishes.Close();
            yield return Until(() => g.Phase == Phase.Day, 20);
            Check(g.Phase == Phase.Day && Progress.D.day == 2 && Dread.Stage == 0 &&
                !Progress.D.finaleQueued && !g.finale, "Next birthday begins without finale");
            Check(p.cam.enabled && p.cam.transform.localPosition.sqrMagnitude < .0001f && !p.Frozen &&
                g.fists.Visible && !g.bedtime.Active && !g.bedtime.sideCam.enabled && !g.bedtime.hero.gameObject.activeSelf,
                "Next day restores player camera, hands and movement");
            var saved = Progress.Stored();
            Check(saved.day == 2 && saved.candy == Progress.D.candy &&
                saved.wish[(int)WishKind.Strength] == 1 && saved.wish[(int)WishKind.Candle] == 1 &&
                saved.stage == 0 && !saved.finaleQueued, "Day, candy and purchases persist in test save");
            yield return BatGripCheck();
              yield return Upgrades();
              AdminMenu.GoTo(7, 0);
              yield return Until(() => g.Phase == Phase.Day, 20);
              Check(g.unraveling.EyeAvailable && Dread.Stage == 0, "Ceiling eye on day seven, independent of story stage");
              Check(g.unraveling.memories.Length == 1 && g.unraveling.memories[0].kind == MemoryKind.MusicBox, "Only music box retained");
              int memories = Progress.D.fragments;
              g.unraveling.memories[0].Interact();
              yield return Wait(.2f);
              Check(Soundscape.I.BoxPlaying && Progress.D.fragments == memories, "Music box plays without story reward");
              yield return Until(() => g.unraveling.EyeOpen, 30);
              Check(g.unraveling.EyeOpen, "Ceiling eye animation opens");
          }
        IEnumerator BatGripCheck()
        {
            var childView=g.fists.psxView;
            var childSkin=childView ? childView.rig.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            // Exercise all three visual modes on test data: fists, bound wrists, and bat.
            // Use the real punch entry point; look away from targets and restore the pose/levels.
            int oldStrength = Progress.Level(WishKind.Strength), oldBat = Progress.Level(WishKind.Bat);
            Vector3 oldFeet = p.transform.position;
            float oldYaw = p.Yaw, oldPitch = p.Pitch;
            try
            {
                Progress.D.wish[(int)WishKind.Strength] = 3;
                Progress.D.wish[(int)WishKind.Bat] = 1;
                p.SetPose(oldFeet, oldYaw + 180f, -15f);
                WoodenBatView batView = null;
                yield return Until(() =>
                {
                    batView = childView ? childView.GetComponentInChildren<WoodenBatView>(true) : null;
                    return batView && batView.Ready;
                }, 2f);
                yield return Wait(.18f);
                var batModel = batView ? batView.transform.Find("Blender Wooden Bat") : null;
                Check(batView && batView.Ready && batModel && batModel.gameObject.activeInHierarchy,
                    "Child hand bat stance displays loaded Blender weapon");
                if (batModel)
                {
                    yield return new WaitForEndOfFrame();
                    BotPlaytest.Shot("prototype_a_child_bat");
                    var joints = childView.rig.GetComponentsInChildren<Transform>(true);
                    var fore = joints.FirstOrDefault(x => x.name == "forearm.R");
                    var hand = joints.FirstOrDefault(x => x.name == "hand.R");
                    Check(fore && hand, "Bat wrist uses the actual right arm joints");
                    float maxFlex=0f, maxGripMiss=0f, minAxisDot=1f;
                    float minSkinClearance=float.PositiveInfinity, minWristClearance=float.PositiveInfinity;
                    var gripJoints=joints.Where(x=>x.name.EndsWith(".R")&&(x.name.StartsWith("f_")||
                        x.name.StartsWith("palm.")||x.name.StartsWith("thumb."))&&!x.name.EndsWith("_end")).ToArray();
                    var idleFingerRotations=gripJoints.Select(t=>t.localRotation).ToArray();
                    float maxFingerChange=0f;
                    int skinContact=0;
                    var gripAsset=Resources.Load<TextAsset>("ChildArms/BatGripPose");
                    var geometry=gripAsset ? JsonUtility.FromJson<BatGripGeometry>(gripAsset.text) : null;
                    var sourceMesh=childSkin ? childSkin.sharedMesh : null;
                    var rest=sourceMesh ? sourceMesh.vertices : System.Array.Empty<Vector3>();
                    var weights=sourceMesh ? sourceMesh.boneWeights : System.Array.Empty<BoneWeight>();
                    var binds=sourceMesh ? sourceMesh.bindposes : System.Array.Empty<Matrix4x4>();
                    var triangles=sourceMesh ? sourceMesh.triangles : System.Array.Empty<int>();
                    var worldSkin=new Vector3[rest.Length];
                    var bones=childSkin ? childSkin.bones : System.Array.Empty<Transform>();
                    var boneWorld=new Matrix4x4[bones.Length];
                    const float contactTolerance=.003f;
                    void Surface(Vector3 world)
                    {
                        Vector3 local=hand.InverseTransformPoint(world);
                        // Ignore the other hand and sleeve far away. Coordinates are
                        // in the PSX skeleton's centimetre-scaled bone space.
                        if(Mathf.Abs(local.x)>.0018f || Mathf.Abs(local.z)>.0015f ||
                            local.y<-.0012f || local.y>.0023f) return;
                        Vector3 batPoint=batView.transform.InverseTransformPoint(world);
                        var zs=geometry.profileZ;var rs=geometry.profileRadius;
                        if(batPoint.y<zs[0] || batPoint.y>zs[zs.Length-1])return;
                        float radius=0f;
                        for(int k=0;k<zs.Length-1;k++)
                        {
                            if(batPoint.y>zs[k+1])continue;
                            radius=Mathf.Lerp(rs[k],rs[k+1],Mathf.InverseLerp(zs[k],zs[k+1],batPoint.y));break;
                        }
                        float clear=Mathf.Sqrt(batPoint.x*batPoint.x+batPoint.z*batPoint.z)-radius;
                        minSkinClearance=Mathf.Min(minSkinClearance,clear);
                        if(local.y<.00035f)minWristClearance=Mathf.Min(minWristClearance,clear);
                        if(Mathf.Abs(clear)<contactTolerance)skinContact++;
                    }
                    void SampleWrist()
                    {
                        if(!fore || !hand || geometry==null || !childSkin) return;
                        maxFlex=Mathf.Max(maxFlex,Vector3.Angle(hand.position-fore.position,hand.up));
                        for(int i=0;i<gripJoints.Length;i++)
                            maxFingerChange=Mathf.Max(maxFingerChange,Quaternion.Angle(idleFingerRotations[i],gripJoints[i].localRotation));
                        maxGripMiss=Mathf.Max(maxGripMiss,Vector3.Distance(batView.transform.position,
                            hand.TransformPoint(new Vector3(geometry.pocketX,geometry.pocketY,geometry.pocketZ))));
                        minAxisDot=Mathf.Min(minAxisDot,Vector3.Dot(hand.forward,batView.transform.up));
                        // Evaluate actual skin in world coordinates using the same
                        // bind matrices and four vertex weights as the live renderer.
                        // This avoids BakeMesh's scale-dependent local units on the FBX.
                        for(int i=0;i<bones.Length;i++)boneWorld[i]=bones[i].localToWorldMatrix*binds[i];
                        for(int i=0;i<rest.Length;i++)
                        {
                            var w=weights[i];
                            worldSkin[i]=boneWorld[w.boneIndex0].MultiplyPoint3x4(rest[i])*w.weight0+
                                boneWorld[w.boneIndex1].MultiplyPoint3x4(rest[i])*w.weight1+
                                boneWorld[w.boneIndex2].MultiplyPoint3x4(rest[i])*w.weight2+
                                boneWorld[w.boneIndex3].MultiplyPoint3x4(rest[i])*w.weight3;
                            Surface(worldSkin[i]);
                        }
                        for(int ti=0;ti<triangles.Length;ti+=3)
                        {
                            Vector3 x=worldSkin[triangles[ti]], y=worldSkin[triangles[ti+1]], z=worldSkin[triangles[ti+2]];
                            Surface((x+y)*.5f);Surface((y+z)*.5f);Surface((z+x)*.5f);Surface((x+y+z)/3f);
                        }
                    }
                    void MacroGrip(string file, Vector3 position)
                    {
                        if(!hand)return;
                        var temp=new GameObject("QA Grip Closeup",typeof(Camera));
                        var cam=temp.GetComponent<Camera>();
                        cam.CopyFrom(p.cam);
                        cam.enabled=false;
                        cam.transform.position=hand.TransformPoint(position);
                        Vector3 focus=hand.TransformPoint(new Vector3(.00033f,.0007f,-.00002f));
                        cam.transform.rotation=Quaternion.LookRotation(focus-cam.transform.position,hand.up);
                        cam.orthographic=true;cam.orthographicSize=.11f;cam.nearClipPlane=.01f;cam.farClipPlane=2f;
                        cam.cullingMask=1<<hand.gameObject.layer;
                        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.12f,.16f,.20f);
                        var rt=RenderTexture.GetTemporary(680,680,24,RenderTextureFormat.ARGB32);
                        var prev=RenderTexture.active;
                        cam.targetTexture=rt;cam.Render();cam.targetTexture=null;RenderTexture.active=rt;
                        var tex=new Texture2D(680,680,TextureFormat.RGB24,false);
                        tex.ReadPixels(new Rect(0,0,680,680),0,0);tex.Apply();
                        File.WriteAllBytes($"Screenshots/{file}.jpg",tex.EncodeToJPG(92));
                        RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
                        Object.Destroy(tex);Object.Destroy(temp);
                    }
                    var freeHand = joints.FirstOrDefault(x => x.name == "hand.L");
                    float maxFreeHandMovement=0f;
                    Vector3 leftRest = childView.transform.InverseTransformPoint(freeHand.position);
                    SampleWrist();
                    MacroGrip("prototype_a_bat_grip_closeup",new Vector3(.0034f,.0022f,.0012f));
                    yield return Until(() => g.fists.Ready, 2f);
                    g.fists.RequestPunch();
                    var trail = batView.GetComponentInChildren<TrailRenderer>(true);
                    bool swung=false;int samples=0;
                    // Observe the actual weapon and skin through its complete swing, not
                    // a static grip: check neutral wrist and attachment on every frame.
                    for (int frame=0;frame<90;frame++)
                    {
                        yield return null;
                        SampleWrist();samples++;
                        maxFreeHandMovement=Mathf.Max(maxFreeHandMovement,Vector3.Distance(leftRest,childView.transform.InverseTransformPoint(freeHand.position)));
                        if(frame==2)
                        {
                            yield return new WaitForEndOfFrame();
                            BotPlaytest.Shot("prototype_a_bat_windup");
                            MacroGrip("prototype_a_bat_windup_closeup",new Vector3(.0034f,.0022f,.0012f));
                            MacroGrip("prototype_a_bat_windup_endview",new Vector3(.0025f,.0022f,-.0021f));
                        }
                        if(!swung && trail && trail.emitting)
                        {
                            swung=true;
                            yield return new WaitForEndOfFrame();
                            BotPlaytest.Shot("prototype_a_bat_contact");
                        }
                        if(g.fists.Ready) break;
                    }
                    Check(swung && g.fists.Ready && trail && !trail.emitting, "Swing reaches idle and releases trail");
                    Check(maxFreeHandMovement > .01f, $"Empty hand counterbalances the swing ({maxFreeHandMovement*100f:F1} cm)");
                    yield return Wait(.3f);
                    Check(Vector3.Distance(leftRest,childView.transform.InverseTransformPoint(freeHand.position)) < .03f, "Empty hand settles back into idle");
                    for(int repeat=0;repeat<4;repeat++)
                    {
                        yield return Until(()=>g.fists.Ready,2f);
                        g.fists.RequestPunch();
                        yield return Until(()=>g.fists.Ready,2f);
                        Check(g.fists.Ready && !trail.emitting, $"Repeated swing {repeat+1} returns to idle");
                    }
                    Check(swung && batModel.gameObject.activeInHierarchy,
                        "Child hand weapon performs actual bat swing");
                    Check(samples>3 && maxFlex<=26.6f, $"Bat grip wrist flex remains natural across all {samples} frames (max {maxFlex:F1}°)");
                    Check(minAxisDot>.999f && maxGripMiss<.002f,
                        $"Handle remains inside the palm throughout swing (offset {maxGripMiss*1000f:F2} mm)");
                    Check(geometry!=null && skinContact>0 && minSkinClearance>=-.002f && minWristClearance>.004f,
                        $"Actual deformed skin fits wooden grip (penetration {Mathf.Max(0,-minSkinClearance)*1000f:F2} mm, wrist gap {minWristClearance*1000f:F1} mm, contacts {skinContact})");
                    Check(gripJoints.Length==19 && maxFingerChange<.2f,
                        $"Authored 19-joint grip never opens or resets during swing (rotation change {maxFingerChange:F3}°)");

                }
            }
            finally
            {
                Progress.D.wish[(int)WishKind.Strength] = oldStrength;
                Progress.D.wish[(int)WishKind.Bat] = oldBat;
                p.SetPose(oldFeet, oldYaw, oldPitch);
            }
            yield return Wait(.16f);
        }
        void Logic()
        {
            var old = Progress.Parse("{\"day\":5,\"candy\":42,\"wish\":[3,1,2,1,0,0,1,2,1,0,0,0,0,0,0,0],\"wishNights\":4,\"broken\":9,\"balloonGiven\":true}");
            Check(old.day == 5 && old.candy == 42 && old.broken == 9 && old.wishNights == 4 && old.balloonGiven, "старое сохранение: день, конфеты и счётчики на месте");
            Check(old.wish[7] == 2 && old.wish[8] == 1 && old.wish[(int)WishKind.LastWish] == 0, "старое сохранение: «Быстрые руки» остались навыком, а не последним желанием");
            Check(old.version == Progress.Version && old.wish.Length >= 24, "старое сохранение: версия и 24 места под желания");
            var horror = Progress.Parse("{\"day\":9,\"candy\":3,\"wish\":[1,1,1,1,1,0,0,1],\"wishNights\":6,\"broken\":30,\"balloonGiven\":true,\"fragments\":7,\"seen\":1,\"finaleQueued\":true,\"loops\":0}");
            Check(horror.wish[7] == 0 && horror.wish[15] == 1 && horror.finaleQueued && horror.fragments == 7, "сохранение хоррор-ветки: последнее желание переехало в слот 15, вещи целы");
            var horror2 = Progress.Parse("{\"day\":12,\"wish\":[1,1,1,1,1,0,0,1],\"finaleQueued\":false,\"loops\":1}");
            Check(horror2.wish[7] == 0 && horror2.wish[15] == 0 && horror2.loops == 1, "сохранение хоррор-ветки после финала: лишних навыков нет");
            var fresh = new ProgressData { day = 7, candy = 11, stage = 3, fragments = 5, seen = 2, loops = 1 };
            fresh.wish[7] = 3;
            string json = JsonUtility.ToJson(fresh);
            Check(JsonUtility.ToJson(Progress.Parse(json)) == json, "новое сохранение читается без изменений");

            var keep = Progress.D;
            Progress.D = new ProgressData { day = 30, fragments = 31 };
            for (int i = 0; i < 15; i++) Progress.D.wish[i] = 3;
            int prev = 0, jump = 0;
            for (int i = 0; i < 8; i++) { Dread.Advance(); jump = Mathf.Max(jump, Progress.D.stage - prev); prev = Progress.D.stage; }
            Check(jump == 1 && prev == Dread.Max, "стадия растёт по одной за утро и доходит до последней");
            Progress.D = new ProgressData { day = 30 };
            for (int i = 0; i < 8; i++) Dread.Advance();
            Check(Progress.D.stage == 0, "одни только дни без желаний и вещей распад не двигают");
            Progress.D = new ProgressData { day = 2, fragments = 31 };
            for (int i = 0; i < 15; i++) Progress.D.wish[i] = 3;
            for (int i = 0; i < 8; i++) Dread.Advance();
            Check(Progress.D.stage == 0, "первые два дня спокойны при любом прогрессе");
            Progress.D = new ProgressData { stage = 6, fragments = 7 };
            Check(Dread.LastWishVisible && !Dread.LastWishReady, "последнее желание закрыто, пока не начаты все ветки");
            foreach (var k in new[] { WishKind.Strength, WishKind.Reward, WishKind.Candle, WishKind.YardRight }) Progress.D.wish[(int)k] = 1;
            Check(Dread.LastWishReady, "последнее желание открывается: четыре ветки и три вещи");
            Progress.D.stage = 5;
            Check(Dread.LastWishVisible && !Dread.LastWishReady, "на пятой стадии последнее желание видно, но ещё закрыто");
            Progress.D.stage = 6;
            Progress.D.fragments = 3;
            Check(!Dread.LastWishReady, "двух вещей для последнего желания мало");
            Progress.D = new ProgressData { stage = 4, fragments = 31 };
            for (int i = 0; i < 15; i++) Progress.D.wish[i] = 3;
            Check(!Dread.LastWishVisible, "до пятой стадии последнее желание не видно");
            Progress.D = keep;
        }

        /// <summary>Каждый из 15 навыков: покупается, пишется в сохранение и действительно что-то меняет.</summary>
        IEnumerator Upgrades()
        {
            Progress.D = new ProgressData { candy = 100000 };
            string Effect(WishKind k) => k switch
            {
                WishKind.Candle => g.Candles.ToString(),
                WishKind.Strength => g.HitsNeeded + "/" + g.Damage,
                WishKind.Bat => g.HitsNeeded + "/" + g.Damage + "/" + g.fists.BatEquipped,
                WishKind.Reach => g.CandyPickupDistance.ToString("0.00"),
                WishKind.Reward => g.ScaleCandy(100).ToString(),
                WishKind.SleepMask => EchoMask.Unlocked.ToString(),
                WishKind.Speed => g.PunchTempo.ToString("0.00"),
                WishKind.Heavy => g.HeavyDamage.ToString("0.00"),
                WishKind.Counter => g.CounterDamage.ToString("0.00"),
                WishKind.GoldWrap => g.GoldBonusChance.ToString("0.00"),
                WishKind.Wax => g.SecondsPerCandle.ToString("0.0"),
                WishKind.ExtraTime => g.SecondsPerBreak.ToString("0.0"),
                WishKind.Respawn => g.RespawnFactor.ToString("0.00"),
                WishKind.Festive => g.FestiveChance.ToString("0.00"),
                _ => "",
            };
            void Rebuild() { g.pavilion.Apply(); g.spots.Prepare(); }
            // Дворы открывают стены, биту дают в сарае: в дереве их не купить.
            var yard = g.wishes.First(w => w.kind == WishKind.YardRight);
            Check(!g.Wishes.TryBuy(yard) && Progress.Level(WishKind.YardRight) == 0, "двор нельзя купить в дереве");
            Rebuild();
            var walls = g.pavilion.walls;
            void Hit(BreakableWall w) => w.OnBatHit(new BatHit { point = w.transform.position + Vector3.up * 1.4f, direction = -w.transform.forward, damage = 1, side = 1 });
            for (int i = 0; i < 3; i++) { Hit(walls[0]); yield return Wait(.25f); }
            Check(!walls[0].Broken && Progress.D.wallHits[0] == 0, "слабые кулаки не портят стену");
            Progress.D.wish[(int)WishKind.Strength] = 2;
            for (int i = 0; i < 30 && !walls[0].Broken; i++) { Hit(walls[0]); yield return Wait(.12f); }
            Check(walls[0].Broken && Progress.Level(WishKind.YardRight) == 1, "окрепшие кулаки ломают стену и открывают двор");
            for (int i = 0; i < 2; i++) { Hit(walls[1]); yield return Wait(.25f); }
            Check(!walls[1].Broken && Progress.D.wallHits[1] == 0, "вторую стену кулаками не взять");
            Progress.D.wish[(int)WishKind.Bat] = 1;
            for (int i = 0; i < 30 && !walls[1].Broken; i++) { Hit(walls[1]); yield return Wait(.12f); }
            Check(walls[1].Broken && Progress.Level(WishKind.Arch) == 1, "бита ломает вторую стену и открывает площадку");
            var todo = g.wishes.Where(w => w.kind is not (WishKind.LastWish or WishKind.YardRight or WishKind.Arch)).ToList();
            Check(todo.Count == 14, "в дереве 14 навыков");
            for (int guard = 0; todo.Count > 0 && guard < 40; guard++)
            {
                var w = todo.FirstOrDefault(x => g.Wishes.StateOf(x) == WishScreen.NodeState.Affordable);
                if (!w) break;
                todo.Remove(w);
                Rebuild();
                string before = Effect(w.kind), values = before;
                bool grows = true;
                for (int l = Progress.Level(w.kind); l < w.maxLevel; l++)
                {
                    g.Wishes.TryBuy(w);
                    Rebuild();
                    string now = Effect(w.kind);
                    grows &= now != before;
                    before = now;
                    values += " → " + now;
                }
                int level = Progress.Level(w.kind), candy = Progress.D.candy;
                Progress.Save();
                Progress.Load();
                bool saved = Progress.Level(w.kind) == level && Progress.D.candy == candy;
                Check(level == w.maxLevel && grows && saved && !g.Wishes.TryBuy(w), $"навык «{w.title}»: {values}");
            }
            Check(todo.Count == 0, "все навыки можно открыть по порядку" + (todo.Count == 0 ? "" : ": остались " + string.Join(", ", todo.Select(x => x.title))));
            Check(Progress.Level(WishKind.LastWish) == 0, "покупка навыков не трогает последнее желание");
            Check(g.fists && g.spots.spots.Count(s => s.active) == 3, "со всеми навыками во дворе три места для пиньят");
            yield return FreshDay();
        }

        IEnumerator FreshDay()
        {
            Progress.Reset();
            Dread.Override = -1;
            g.AdminGoTo(1);
            yield return Until(() => g.Phase == Phase.Day, 20);
        }

        // ================= дни подряд =================

        IEnumerator PlayDays()
        {
            yield return FreshDay();
            int lastWishDay = 0;
            var stageByDay = new List<int>();
            for (int n = 1; n <= MaxDays && lastWishDay == 0; n++)
            {
                yield return Until(() => g.Phase == Phase.Day, 30);
                yield return Wait(0.5f);
                int day = Progress.D.day, candy0 = Progress.D.candy, broken0 = Progress.D.broken;
                stageByDay.Add(Dread.Stage);
                if (n == 1)
                {
                    Check(PsxLook.Instance.Amount == 0f && !RenderSettings.fog, "первое утро: чистая рисованная картинка, без тумана и PSX");
                    Check(!g.unraveling.tape.Any(x => x.activeSelf) && !g.unraveling.guestTable.activeSelf && !g.unraveling.eye.gameObject.activeSelf, "первое утро: ни скотча, ни стола, ни глаза");
                    Check(g.wishes.All(w => w), "желания сцены на месте");
                }
                BotPlaytest.Shot($"day{day:00}_1_morning");
                yield return TouchMemories();
                yield return Fight(day == 1);
                yield return Until(() => g.Phase == Phase.Night, 5);
                p.BotMove = Vector2.zero;
                yield return CollectRemaining();
                yield return Wait(4.5f);
                int earned = Progress.D.candy - candy0;
                if (n == 1) yield return WalkHome();
                else if (n % 3 == 0) { p.LookAt(g.house.door.position + Vector3.up); yield return null; BotPlaytest.Shot($"day{day:00}_2_night"); }
                g.RequestSleep();
                yield return Until(() => g.Phase == Phase.Bedtime, 10);
                yield return Wait(1.8f);
                if (n == 1 || n % 4 == 0) BotPlaytest.Shot($"day{day:00}_3_bedtime");
                yield return PressCandleE();
                yield return Until(() => g.Phase == Phase.Wishing, 20);
                yield return Wait(0.3f);
                BotPlaytest.Shot($"day{day:00}_4_wishes");
                var names = new List<string>();
                for (var w = Next(); w && g.Wishes.TryBuy(w); w = Next()) names.Add(w.title);
                var last = g.wishes.First(w => w.kind == WishKind.LastWish);
                Log($"День {day}: стадия {Dread.Stage}, очки {Dread.Score}, вещей {Progress.Memories}; разбито {Progress.D.broken - broken0}, конфет {earned}; загадано: {(names.Count == 0 ? "—" : string.Join(", ", names))}; последнее желание: {g.Wishes.StateOf(last)}");
                if (n == 1) Check(Progress.D.broken > broken0 && earned > 0 && names.Count > 0, "первый день: ламы разбиты, конфеты собраны, желание куплено");
                if (g.Wishes.StateOf(last) == WishScreen.NodeState.Affordable) lastWishDay = day;
                int levels = Progress.WishLevels;
                g.Wishes.Close();
                yield return Until(() => g.Phase != Phase.Wishing, 5);
                if (n == 1)
                {
                    yield return Until(() => g.Phase == Phase.Day, 20);
                    int inMemory = Progress.WishLevels;
                    Progress.Load();
                    Check(Progress.D.day == 2 && Progress.WishLevels == levels && inMemory == levels, "второе утро: день и покупка записаны в сохранение");
                }
            }
            Log("Стадии по дням: " + string.Join(" ", stageByDay));
            Check(stageByDay.Take(2).All(s => s == 0), "первые два дня без распада");
            Check(stageByDay.Zip(stageByDay.Skip(1), (a, b) => b - a).All(d => d is 0 or 1), "стадии идут подряд, без скачков");
            Check(lastWishDay >= 10, $"последнее желание открылось честной игрой, когда пройдены все стадии (день {lastWishDay})");
        }

        WishData Next() => g.wishes.Where(x => x.kind != WishKind.LastWish && g.Wishes.StateOf(x) == WishScreen.NodeState.Affordable)
            .OrderBy(x => x.kind is WishKind.YardRight or WishKind.Arch ? 0 : 1).ThenBy(x => x.CostAt(Progress.Level(x.kind))).FirstOrDefault();

        /// <summary>Бить ближайшую ламу, пока горят свечи.</summary>
        IEnumerator Fight(bool shots)
        {
            int before = Progress.D.candy, broken = Progress.D.broken;
            bool early = false;
            float t = 0;
            Pinata seen = null;
            while (g.Phase == Phase.Day && t < 400)
            {
                t += Time.deltaTime; // мир может замереть — это время не считаем
                if (Progress.D.broken == broken && Progress.D.candy != before) early = true;
                if (GrabNearestCandy()) { yield return null; continue; }
                var target = g.spots.Hanging.OrderBy(x => (x.Center - p.transform.position).sqrMagnitude).FirstOrDefault();
                if (!target) { p.BotMove = Vector2.zero; yield return null; continue; }
                Vector3 c = target.Center, flat = new(c.x - p.transform.position.x, 0, c.z - p.transform.position.z);
                if (flat.magnitude > 0.95f) Walk(c);
                else
                {
                    p.BotMove = flat.magnitude < 0.6f ? new Vector2(0, -1) : Vector2.zero;
                    p.LookAt(c);
                    g.fists.RequestPunch();
                    if (shots && !seen) { seen = target; yield return Wait(0.6f); BotPlaytest.Shot("day01_2_hit"); }
                }
                yield return null;
            }
            p.BotMove = Vector2.zero;
            if (shots) Check(!early, "пока лама не разбита, конфеты не начисляются");
        }

        // Bot emulates the same aimed Interact action that the player invokes with E.
        bool GrabNearestCandy()
        {
            Candy c = g.candy.Live.Where(x => x && x.CanInteract)
                .OrderBy(x => (x.transform.position - p.transform.position).sqrMagnitude).FirstOrDefault();
            if (!c) return false;
            Vector3 pos = c.transform.position;
            if (Vector3.Distance(pos, p.cam.transform.position) > g.CandyPickupDistance * 0.9f)
                Walk(pos);
            else
            {
                p.BotMove = Vector2.zero;
                p.LookAt(pos);
                if (p.Focused is Candy focused && focused.CanInteract) focused.Interact();
            }
            return true;
        }

        IEnumerator CollectRemaining()
        {
            float elapsed = 0f;
            while (g.Phase == Phase.Night && elapsed < 8f && GrabNearestCandy())
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            p.BotMove = Vector2.zero;
        }
        IEnumerator WalkHome()
        {
            Vector3 door = g.house.door.position;
            Vector3 way = new(g.house.momLookAt ? g.house.momLookAt.position.x : door.x, 0, door.z);
            p.LookAt(way + Vector3.up);
            yield return null;
            BotPlaytest.Shot("day01_2_night");
            yield return WalkTo(way + Vector3.forward * 1.6f, 0.4f);
            yield return WalkTo(way + Vector3.back * 0.9f, 0.4f);
            var bed = Object.FindFirstObjectByType<BedSpot>();
            yield return WalkTo(bed.transform.position, 1.4f);
            p.LookAt(bed.transform.position + Vector3.up * 0.3f);
            yield return null;
            yield return null;
            BotPlaytest.Shot("day01_3_bedroom");
            Check(p.Focused is BedSpot, "ночью можно дойти до кровати и лечь");
            if (p.Focused is BedSpot) p.Focused.Interact();
        }

        IEnumerator TouchMemories()
        {
            foreach (var m in g.unraveling.memories.Where(x => x.gameObject.activeInHierarchy && !MemoryObject.Has(x.kind)).ToArray())
            {
                if (g.Phase != Phase.Day) yield break;
                yield return WalkTo(m.transform.position, 1.4f);
                p.LookAt(m.transform.position + Vector3.up * 0.1f);
                yield return null;
                yield return null;
                bool reachable = p.Focused == m;
                if (m.CanInteract) m.Interact();
                yield return Wait(1.2f);
                if (MemoryView.IsOpen) { BotPlaytest.Shot($"day{Progress.D.day:00}_memory_{m.kind}"); MemoryView.Close(); yield return Wait(0.1f); }
                Check(reachable && MemoryObject.Has(m.kind), $"вещь «{m.Prompt}»: до неё можно дойти, посмотреть, она засчитана");
            }
        }

        // ================= стадии распада =================

        IEnumerator Stages()
        {
            float lastPsx = -1f;
            for (int s = 0; s <= Dread.Max; s++)
            {
                Progress.Reset();
                Progress.D.wish[(int)WishKind.Candle] = 8;
                AdminMenu.GoTo(1 + s * 2, s);
                yield return Until(() => g.Phase == Phase.Day, 20);
                yield return Wait(0.6f);
                var u = g.unraveling;
                Log($"--- стадия {s}");
                BotPlaytest.Shot($"stage{s}_1_yard");
                p.LookAt(g.cake.transform.position + Vector3.up);
                yield return null;
                BotPlaytest.Shot($"stage{s}_2_left");
                Check(PsxLook.Instance.Amount > lastPsx || (s <= 1 && PsxLook.Instance.Amount == 0f), $"стадия {s}: PSX-эффект {PsxLook.Instance.Amount:0.00}, растёт постепенно");
                lastPsx = PsxLook.Instance.Amount;
                Check(u.tape.All(x => x.activeSelf == s >= 2) && u.peel.All(x => x.activeSelf == s >= 5) && u.guestTable.activeSelf == s >= 3, $"стадия {s}: скотч, картон и стол для гостей");
                Check(u.ceilingWhole.activeSelf == s < 4 && u.ceilingHoled.activeSelf == s >= 4 && u.eye.gameObject.activeSelf == s >= 4, $"стадия {s}: потолок с люком и глазом");
                Check(u.memories.Count(m => m.gameObject.activeSelf) == u.memories.Count(m => m.minStage <= s), $"стадия {s}: вещей во дворе {u.memories.Count(m => m.gameObject.activeSelf)}");
                Check(Mirror.FigureStill == s >= 3 && Mirror.FigureAway == s >= 6, $"стадия {s}: отражение в зеркале");
                if (s == 5) Check(p.HeadHeight < 1.2f && Progress.HasSeen(Seen.SmallDay), "стадия 5: день, когда игрок снова маленький");
                Check(g.HitsNeeded == 8 && g.Candles == 9, $"стадия {s}: навыки действуют как раньше");

                // события дня: ждём их, глядя во двор; удар запускает свечи
                g.OnPinataHit(null);
                p.SetPose(new Vector3(0, 0, 0.2f), 0, 0);
                bool figure = false, flicker = false, eyeOpen = false, silence = false, silenceShot = false, eyeShot = false, figureShot = false;
                float panel0 = g.atmosphere.panelLights[0].intensity;
                Quaternion lid = u.eyeLidUp ? u.eyeLidUp.localRotation : default;
                for (float t = 0; t < 75f && g.Phase == Phase.Day; t += Step)
                {
                    if (HitStop.Paused)
                    {
                        silence = true;
                        if (!silenceShot && t > 1f) { yield return new WaitForSecondsRealtime(3.2f); BotPlaytest.Shot($"stage{s}_4_silence"); silenceShot = true; }
                        yield return null;
                        continue;
                    }
                    if (u.figure.Visible)
                    {
                        figure = true;
                        if (!figureShot) { figureShot = true; p.LookAt(u.figure.transform.position + Vector3.up * 1.6f); yield return null; BotPlaytest.Shot($"stage{s}_3_figure"); }
                    }
                    if (Mathf.Abs(g.atmosphere.panelLights[0].intensity - panel0) > panel0 * 0.5f) flicker = true;
                    if (u.eyeLidUp && u.eye.gameObject.activeSelf && Quaternion.Angle(lid, u.eyeLidUp.localRotation) > 25f)
                    {
                        eyeOpen = true;
                        if (!eyeShot) { eyeShot = true; p.LookAt(u.eye.position); yield return null; BotPlaytest.Shot($"stage{s}_5_eye"); p.SetPose(new Vector3(0, 0, 0.2f), 0, 0); }
                    }
                    if (figure == s >= 2 && flicker == s >= 3 && eyeOpen == s >= 4 && silence == s >= 4 && t > (s < 2 ? 12f : 3f)) break;
                    yield return null;
                }
                Check(figure == s >= 2, $"стадия {s}: высокий {(s >= 2 ? "мелькнул" : "не появляется")}");
                Check(flicker == s >= 3, $"стадия {s}: свет {(s >= 3 ? "моргает" : "ровный")}");
                Check(eyeOpen == s >= 4, $"стадия {s}: глаз {(s >= 4 ? "открылся" : "спрятан")}");
                Check(silence == s >= 4, $"стадия {s}: {(s >= 4 ? "мир замер" : "время не останавливается")}");
                yield return Until(() => !HitStop.Paused, 60);
                Check(!HitStop.Paused && Time.timeScale > 0.5f && !g.mom.Frozen, $"стадия {s}: после событий время и мама идут дальше");

                // ночь этой стадии: игрок стоит там, где кончил бить, — у ветки
                Vector3 tree = g.spots.spots[0].hook.position;
                p.SetPose(new Vector3(tree.x, 0, tree.z - 1.6f), 0, 0);
                g.AdminEndDay();
                yield return Until(() => g.Phase == Phase.Night, 5);
                yield return null;
                Check(u.figure.Visible == s >= 6, $"стадия {s}: ночью у двери {(s >= 6 ? "стоит высокий" : "никого")} (от ветки {Vector3.Distance(p.transform.position, u.figure.transform.position):0.0} м)");
                if (s >= 6)
                {
                    yield return Wait(4f); // дверь открылась, за ним свет
                    Check(u.figure.Visible, "стадия 6: высокий ждёт, пока на него не посмотрят");
                    p.LookAt(u.figure.transform.position + Vector3.up * 1.6f);
                    yield return null;
                    BotPlaytest.Shot($"stage{s}_5_night_figure");
                }
                yield return Wait(s >= 6 ? 0.5f : 4.5f);
                p.SetPose(new Vector3(g.house.transform.position.x, 0, g.house.door.position.z + 2.8f), 180f, 0); // подошёл к дому
                p.LookAt(g.house.door.position + Vector3.up);
                yield return null;
                yield return null;
                Check(!u.figure.Visible, $"стадия {s}: в дом можно войти");
                BotPlaytest.Shot($"stage{s}_6_night");
                var mirror = Object.FindFirstObjectByType<Mirror>();
                if (mirror && s is 1 or 3 or 5 or 6)
                {
                    Vector3 at = mirror.glass.position - mirror.glass.forward * 1.5f;
                    p.SetPose(new Vector3(at.x, 0, at.z), 0, 0);
                    p.LookAt(mirror.glass.position);
                    yield return Wait(0.3f);
                    BotPlaytest.Shot($"stage{s}_7_mirror");
                }
                g.RequestSleep();
                yield return PressCandleE();
                yield return Until(() => g.Phase == Phase.Wishing, 30);
                yield return Wait(0.4f);
                BotPlaytest.Shot($"stage{s}_8_wishes");
                var lastWish = g.wishes.First(w => w.kind == WishKind.LastWish);
                Check(g.Wishes.StateOf(lastWish) == WishScreen.NodeState.Locked, $"стадия {s}: последнее желание закрыто без вещей и веток");
            }
            // четыре картинки каждой вещи на разных стадиях
            foreach (var (kind, s) in new[] { (MemoryKind.Photo, 1), (MemoryKind.Photo, 6), (MemoryKind.Drawing, 2), (MemoryKind.Drawing, 6), (MemoryKind.Card, 3), (MemoryKind.Gift, 5) })
            {
                var tex = kind switch { MemoryKind.Photo => MemoryArt.Photo(s), MemoryKind.Drawing => MemoryArt.Drawing(s), MemoryKind.Card => MemoryArt.Card(s), _ => MemoryArt.Gift(s) };
                Check(tex, $"картинка {kind} стадии {s}");
            }
        }

        // ================= последнее желание и финал =================

        IEnumerator LastWish()
        {
            Progress.Reset();
            foreach (var k in new[] { WishKind.Strength, WishKind.Reward, WishKind.Candle, WishKind.YardRight }) Progress.D.wish[(int)k] = 1;
            AdminMenu.GoTo(12, 6);
            yield return Until(() => g.Phase == Phase.Day, 20);
            foreach (var m in g.unraveling.memories)
            {
                m.Interact();
                yield return Wait(1.3f);
                if (m.kind != MemoryKind.MusicBox) { Check(MemoryView.IsOpen, $"{m.kind}: открывается вблизи"); BotPlaytest.Shot($"memory_{m.kind}"); }
                else Check(Soundscape.I.BoxPlaying, "шкатулка заводится");
                if (m.kind == MemoryKind.Gift) Check(m.Prompt == "заглянуть внутрь", "подарок открыт");
                MemoryView.Close();
                yield return Wait(0.1f);
            }
            Check(Progress.Memories == 5, "все пять вещей найдены");
            Progress.AddCandy(60);
            g.AdminEndDay();
            yield return Until(() => g.Phase == Phase.Night, 5);
            yield return Wait(4f);
            g.RequestSleep();
            yield return PressCandleE();
            yield return Until(() => g.Phase == Phase.Wishing, 30);
            yield return Wait(0.4f);
            BotPlaytest.Shot("finale_0_last_wish");
            var last = g.wishes.First(w => w.kind == WishKind.LastWish);
            Check(g.Wishes.StateOf(last) == WishScreen.NodeState.Affordable, "последнее желание можно загадать");
            Check(g.Wishes.TryBuy(last) && Progress.D.finaleQueued && Progress.D.candy == 0, "последнее желание забирает всё и ставит финал");
            yield return Until(() => g.finale.Running, 200);
            Check(g.finale.Running, "финал начался после экрана желаний");
            Check(Progress.Stored().finaleQueued, "последнее желание записано: выход из игры его не теряет");
            yield return Until(() => g.Phase == Phase.Day, 20);
            Progress.D.wish[(int)WishKind.SleepMask] = 1;
            g.ToggleMask();
            Check(!g.echo.On, "маска сна в финале не надевается");
            yield return Wait(3f);
            BotPlaytest.Shot("finale_1_morning");
            yield return WalkTo(g.spots.spots[0].pinata.Center, 2.6f);
            float next = 0;
            int n = 0;
            bool savedAtTitle = false;
            float t0 = Time.realtimeSinceStartup;
            for (float t = 0; g.finale.Running && Time.realtimeSinceStartup - t0 < 120; t += Step)
            {
                if (g.Phase == Phase.Title) savedAtTitle |= Progress.Stored().loops == 1 && Progress.Stored().stage == 2;
                if (t > next && g.Hud.Fade < 0.9f) { next = t + 2.5f; BotPlaytest.Shot($"finale_2_{n++:00}"); }
                yield return null;
            }
            Check(n > 6 && !g.finale.Running, $"финал дошёл до конца, кадров {n}");
            Check(savedAtTitle, "на титре «Снова» финал уже сохранён");
            yield return Until(() => g.Phase == Phase.Day, 60);
            yield return Wait(0.5f);
            BotPlaytest.Shot("finale_3_again");
            Check(Progress.D.loops == 1 && Progress.HasSeen(Seen.Ending) && !Progress.D.finaleQueued, "после финала новый круг, финал повторно не стоит");
            Check(Progress.D.stage == 2 && Dread.Stage == 2, $"новый круг начинается уже треснувшим (стадия {Dread.Stage})");
            Check(Progress.Level(WishKind.LastWish) == 0 && Progress.Memories == 5, "последнее желание снято, найденные вещи остались");
            WorldIsBack("после финала");

            // F1 посреди финала: прервать и вернуться к обычному дню
            Dread.Override = -1;
            AdminMenu.GoToFinale();
            yield return Until(() => g.Phase == Phase.Day, 20);
            p.SetPose(new Vector3(g.spots.spots[0].pinata.Center.x, 0, 1.2f), 0, 0);
            t0 = Time.realtimeSinceStartup;
            while (!g.finale.roomCam.enabled && Time.realtimeSinceStartup - t0 < 60) yield return null;
            Check(g.finale.roomCam.enabled, "финал запускается из F1");
            yield return Wait(2f);
            AdminMenu.GoTo(3, 0);
            yield return Until(() => g.Phase == Phase.Day, 20);
            yield return Wait(0.5f);
            WorldIsBack("после прерванного финала");
            BotPlaytest.Shot("finale_4_aborted");

            // игру закрыли посреди финала: при новом запуске он продолжается сразу, без лишнего дня
            Progress.D.finaleQueued = true;
            g.AdminGoTo(Progress.D.day);
            yield return null;
            yield return null;
            Check(g.finale.Running, "после перезапуска незаконченный финал идёт сразу");
            AdminMenu.GoTo(3, 0);
            yield return Until(() => g.Phase == Phase.Day, 20);
            Check(!g.finale.Running && g.Phase == Phase.Day, "F1 «Начать этот день» отменяет ждущий финал");

            // вещь сохраняется сразу, а конфеты дня — нет
            Progress.D.fragments = 0;
            Progress.Save();
            int candyWas = Progress.Stored().candy;
            Progress.AddCandy(77);
            Progress.FindMemory(MemoryKind.Photo);
            Check(Progress.Stored().fragments == 1 << (int)MemoryKind.Photo && Progress.Stored().candy == candyWas, "найденная вещь записана сразу, конфеты дня — только утром");
        }

        void WorldIsBack(string when)
        {
            Check(p.cam.enabled && p.cam.GetComponent<AudioListener>().enabled && !g.finale.roomCam.enabled && !g.finale.room.activeSelf, $"{when}: камера и слух снова у игрока");
            Check(!g.HudHidden && !g.Cinematic && !p.Frozen && !g.mom.Frozen && !g.finale.fringeVeil.activeSelf, $"{when}: управление и интерфейс вернулись");
            Check((g.unraveling.ceilingWhole.activeSelf ^ g.unraveling.ceilingHoled.activeSelf) && AudioListener.volume > 0.9f, $"{when}: потолок и звук на месте");
            Check(g.spots.Hanging.Any(x => x.visual.gameObject.activeSelf), $"{when}: лама снова висит на ветке");
        }

        // ================= F1 и вид =================

        IEnumerator Look()
        {
            yield return FreshDay();
            yield return Wait(0.5f);
            PlayerMotor.LockCursor(true);
            var es = EventSystem.current;
            AdminMenu.Toggle();
            yield return null;
            Check(AdminMenu.IsOpen && HitStop.Paused && Time.timeScale == 0f && Cursor.lockState == CursorLockMode.None && !g.fists.Ready, "F1 открыт: игра на паузе, курсор свободен, удары заблокированы");
            AdminMenu.Toggle();
            for (int i = 0; i < 6; i++) yield return null;
            Check(!AdminMenu.IsOpen && !AdminMenu.BlocksInput && !HitStop.Paused && Time.timeScale > 0.9f && (!es || es.enabled), "F1 закрыт: время и ввод вернулись");
            Check(Cursor.visible == false, "F1 закрыт: курсор снова у камеры");

            var style = WorldStyle.Instance;
            var cam = CameraLook.Instance;
            var psx = PsxLook.Instance;
            Check(style.Mode == WorldStyle.DefaultMode && !style.Outline && cam.Mode == CameraLook.DefaultMode && psx.Mode == PsxLook.DefaultMode && Mathf.Approximately(psx.Strength, PsxLook.DefaultStrength), "по умолчанию: Toon без обводки, Festive, PSX всегда 0.20");
            var ids = new HashSet<string>();
            string Pic(string name) { var t = BotPlaytest.Grab(320, 180); string h = Hash128.Compute(t.GetRawTextureData()).ToString(); DestroyImmediate(t); BotPlaytest.Shot("look_" + name); return h; }
            for (int i = 0; i < WorldStyle.Names.Length; i++) { style.SetMode(i); yield return null; ids.Add(Pic("style_" + WorldStyle.Names[i])); }
            Check(ids.Count == WorldStyle.Names.Length, "все стили мира дают разную картинку");
            style.ResetLook();
            ids.Clear();
            style.SetOutline(true, 1.6f, 0.9f);
            yield return null;
            ids.Add(Pic("outline"));
            style.ResetLook();
            for (int i = 0; i < CameraLook.Names.Length; i++) { cam.SetMode(i); yield return Wait(0.3f); ids.Add(Pic("camera_" + CameraLook.Names[i])); }
            Check(ids.Count == CameraLook.Names.Length + 1, "обводка и все наборы камеры видны на картинке");
            AdminMenu.ResetLook();
            psx.Set(2, 1f);
            yield return Wait(0.1f);
            Check(psx.Amount > 0.9f, "PSX «Всегда» включает эффект в любой день");
            Pic("psx_always");
            psx.Set(1, 1f);
            Dread.Override = 6;
            yield return Wait(0.1f);
            Check(psx.Amount == 0f, "PSX «Выкл» убирает эффект и на последней стадии");
            Dread.Override = -1;
            style.SetMode(0);
            style.SetOutline(true, 2f, 1f);
            cam.SetMode(1);
            AdminMenu.ResetLook();
            yield return null;
            Check(style.Mode == WorldStyle.DefaultMode && !style.Outline && cam.Mode == CameraLook.DefaultMode && psx.Mode == PsxLook.DefaultMode && Mathf.Approximately(psx.Strength, PsxLook.DefaultStrength), "«Вернуть вид по умолчанию» возвращает всё");
        }

        // ================= движение =================

        void Walk(Vector3 target)
        {
            Vector3 d = target - p.transform.position;
            d.y = 0;
            if (d.sqrMagnitude < 1e-4f) return;
            p.SetLook(Quaternion.LookRotation(d).eulerAngles.y, 8f);
            p.BotMove = new Vector2(0, 1);
        }

        IEnumerator WalkTo(Vector3 target, float tol)
        {
            float stuck = 0;
            Vector3 last = p.transform.position;
            for (float t = 0; t < 20f; t += Step)
            {
                Vector3 d = target - p.transform.position;
                d.y = 0;
                if (d.magnitude < tol) break;
                Walk(target);
                stuck += Step;
                if (stuck > 1.2f)
                {
                    if ((p.transform.position - last).magnitude < 0.25f) { p.BotMove = new Vector2(Random.value < 0.5f ? 1 : -1, 0.2f); yield return Wait(0.6f); }
                    last = p.transform.position;
                    stuck = 0;
                }
                yield return null;
            }
            p.BotMove = Vector2.zero;
        }

        void Finish()
        {
            Check(_errors == 0, $"ошибок в консоли: {_errors}");
            Log($"ИТОГ: PASS {_passed}, FAIL {_failed.Count}{(_failed.Count > 0 ? "\n  - " + string.Join("\n  - ", _failed) : "")}");
            BotPlaytest.SetResult(_failed.Count > 0 ? 1 : 0);
            Directory.CreateDirectory("Screenshots");
            File.WriteAllText($"Screenshots/bot_log_{string.Join("_", parts)}.txt", _log.ToString());
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1;
            EditorApplication.isPlaying = false;
        }

        IEnumerator Watchdog()
        {
            yield return new WaitForSecondsRealtime(900f);
            _failed.Add("таймаут 15 минут");
            Finish();
        }
    }
}

using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HBA.EditorTools
{
    /// <summary>Бот проходит несколько дней рождения подряд: утро перед домом, лама на ветке, кулаки, конфеты,
    /// гаснут свечи, дверь, ночная лама, спальня, кровать, «Загадай желание!», дерево желаний, «Доброе утро».
    /// Пишет лог и скриншоты в Screenshots/.
    /// Batchmode: Unity -batchmode -projectPath . -executeMethod HBA.EditorTools.BotPlaytest.RunBatch (без -quit и -nographics).</summary>
    [InitializeOnLoad]
    public static class BotPlaytest
    {
        const string Key = "hba_bot";
        const string SaveKey = "hba_yard_save_v2";

        static BotPlaytest()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
                    new GameObject("Bot").AddComponent<Bot>();
                if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key, false))
                {
                    SessionState.SetBool(Key, false);
                    PlayerPrefs.DeleteKey(SaveKey);
                    if (Application.isBatchMode) EditorApplication.Exit(Bot.ExitCode);
                }
            };
        }

        [MenuItem("HBA/Бот: пройти 7 дней и финал")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) return;
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            PlayerPrefs.DeleteKey(SaveKey);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        public static void RunBatch() => Run();

        [MenuItem("HBA/Бот: только финал")]
        public static void RunFinale()
        {
            SessionState.SetBool(Key + "_finale", true);
            Run();
        }

        public static void RunFinaleBatch() => RunFinale();
        public static bool FinaleOnly { get => SessionState.GetBool(Key + "_finale", false); set => SessionState.SetBool(Key + "_finale", value); }

        /// <summary>Снимок того, что видит активная камера (игрока или камера сцены у кровати), вместе с интерфейсом.</summary>
        public static void Shot(string name, int w = 1600, int h = 900)
        {
            var cam = Camera.allCameras.Where(c => c.enabled && c.targetTexture == null).OrderByDescending(c => c.depth).FirstOrDefault();
            if (!cam) return;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.02f; }
            Canvas.ForceUpdateCanvases();
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            foreach (var c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            Directory.CreateDirectory("Screenshots");
            File.WriteAllBytes($"Screenshots/{name}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }

    public class Bot : MonoBehaviour
    {
        public static int ExitCode;
        const float Speed = 2.5f;
        const int Days = 7;

        readonly StringBuilder _log = new();
        int _errors;
        float _t0;

        void Awake()
        {
            Game.SkipTitle = true;
            Application.logMessageReceived += OnLog;
        }

        void OnDestroy() => Application.logMessageReceived -= OnLog;

        void OnLog(string msg, string stack, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert)
            {
                _errors++;
                if (_errors < 20) _log.AppendLine($"  !! {type}: {msg}\n{stack}");
            }
        }

        void Log(string s)
        {
            string line = $"[{Time.realtimeSinceStartup - _t0,6:0.0}s] {s}";
            _log.AppendLine(line);
            Debug.Log("[BOT] " + line);
        }

        IEnumerator Start()
        {
            _t0 = Time.realtimeSinceStartup;
            StartCoroutine(Watchdog());
            while (Game.I == null) yield return null;
            var g = Game.I;
            var p = g.player;
            p.BotDriven = true;

            if (BotPlaytest.FinaleOnly)
            {
                BotPlaytest.FinaleOnly = false;
                while (g.Phase != Phase.Day) yield return null;
                Dread.Override = Dread.Max;
                g.AdminEndDay();
                while (g.Phase != Phase.Night) yield return null;
                while (g.Phase == Phase.Night) { g.RequestSleep(); yield return new WaitForSeconds(0.5f); }
                while (g.Phase != Phase.Wishing) yield return null;
                yield return new WaitForSecondsRealtime(0.4f);
                var lw = g.wishes.First(x => x.kind == WishKind.LastWish);
                Log($"последнее желание: {g.Wishes.StateOf(lw)}");
                g.Wishes.TryBuy(lw);
                yield return new WaitForSecondsRealtime(2.5f);
                yield return WatchFinale(g, p);
                Finish();
                yield break;
            }

            for (int day = 1; day <= Days; day++)
            {
                while (g.Phase != Phase.Day) yield return null;
                Time.timeScale = 1f;
                yield return new WaitForSeconds(0.3f);
                Snap($"d{day}_1_morning");
                int candy0 = Progress.D.candy, broken0 = Progress.D.broken;
                Log($"  стадия распада {Dread.Stage}, вещей во дворе {(g.unraveling && g.unraveling.memories != null ? g.unraveling.memories.Count(m => m && m.gameObject.activeSelf) : 0)}");
                yield return LookAtMemories(g, p, day);
                Log($"День {Progress.D.day}: свечей {g.cake.Count}, ударов на ламу {g.HitsNeeded}, стадия рук {Progress.FringeStage}, точек {g.spots.spots.Count(s => s.active)}");
                HitStop.BaseScale = Speed;
                Time.timeScale = Speed;
                bool closeShot = false, maskTried = false;
                while (g.Phase == Phase.Day)
                {
                    var target = g.spots.Hanging.OrderBy(x => (x.Center - p.transform.position).sqrMagnitude).FirstOrDefault();
                    if (target == null) { p.BotMove = Vector2.zero; yield return null; continue; }
                    Vector3 c = target.Center;
                    Vector3 flat = new(c.x - p.transform.position.x, 0, c.z - p.transform.position.z);
                    if (flat.magnitude > 0.95f)
                    {
                        Walk(p, c);
                    }
                    else
                    {
                        p.BotMove = flat.magnitude < 0.6f ? new Vector2(0, -1) : Vector2.zero;
                        p.LookAt(c);
                        if (!closeShot && day == 1) { closeShot = true; Time.timeScale = 1; yield return null; Snap($"d{day}_2_llama"); Time.timeScale = Speed; }
                        g.fists.RequestPunch();
                        if (!maskTried && EchoMask.Unlocked)
                        {
                            maskTried = true;
                            g.ToggleMask();
                            yield return new WaitForSeconds(0.6f);
                            Snap($"d{day}_mask");
                            g.ToggleMask();
                        }
                    }
                    yield return null;
                }
                p.BotMove = Vector2.zero;
                Time.timeScale = 1f;
                Log($"  ночь: разбито {Progress.D.broken - broken0}, конфет за день ~{Progress.D.candy - candy0}");
                yield return new WaitForSeconds(3.5f);
                // обернуться к дому
                p.LookAt(g.house.door ? g.house.door.position + Vector3.up * 0.5f : Vector3.back);
                yield return new WaitForSeconds(0.4f);
                Snap($"d{day}_3_night_door");
                p.LookAt(g.stalker.body ? g.stalker.body.position : Vector3.forward);
                yield return null;
                Snap($"d{day}_4_night_llama");
                Time.timeScale = Speed;

                // домой: к двери, внутрь, к кровати
                yield return WalkTo(p, new Vector3(0, 0, 0.3f), 0.35f);
                yield return WalkTo(p, new Vector3(0, 0, -2.3f), 0.35f);
                Time.timeScale = 1f;
                var mirror = Object.FindFirstObjectByType<Mirror>();
                if (mirror && (day == 1 || day == 3 || day == 5))
                {
                    // встать перед зеркалом: в отражении должен быть цветастый силуэт
                    Vector3 front = mirror.glass.position - mirror.glass.forward * 1.6f;
                    yield return WalkTo(p, new Vector3(front.x, 0, front.z), 0.3f);
                    Time.timeScale = 1f;
                    p.LookAt(mirror.glass.position);
                    yield return new WaitForSeconds(0.3f);
                    Snap($"d{day}_5_mirror");
                    Time.timeScale = Speed;
                }
                var bed = Object.FindFirstObjectByType<BedSpot>();
                p.LookAt(bed.transform.position + Vector3.up * 0.4f);
                yield return new WaitForSeconds(0.2f);
                Snap($"d{day}_6_bedroom");
                Time.timeScale = Speed;
                yield return WalkTo(p, bed.transform.position, 1.4f);
                p.LookAt(bed.transform.position + Vector3.up * 0.3f);
                yield return null;
                var f = p.Focused;
                Log($"  у кровати: в фокусе «{(f ? f.Prompt : "-")}»");
                if (f is BedSpot) f.Interact(); else { Log("  !! кровать не в фокусе, ложусь напрямую"); g.RequestSleep(); }

                Time.timeScale = 1f;
                while (g.Phase != Phase.Bedtime) yield return null;
                yield return new WaitForSeconds(1.6f);
                Snap($"d{day}_7_bedtime");
                while (g.Phase != Phase.Wishing) yield return null;
                yield return new WaitForSeconds(0.3f);
                Snap($"d{day}_8_wishes");
                int bought = 0;
                while (true)
                {
                    var w = g.wishes.Where(x => x.kind != WishKind.LastWish && g.Wishes.StateOf(x) == WishScreen.NodeState.Affordable)
                        .OrderBy(x => x.kind is WishKind.YardRight or WishKind.Arch ? 0 : 1)
                        .ThenBy(x => x.CostAt(Progress.Level(x.kind))).FirstOrDefault();
                    if (w == null || !g.Wishes.TryBuy(w)) break;
                    bought++;
                    Log($"  загадал «{w.title}» → ур. {Progress.Level(w.kind)}");
                }
                Log($"  желаний: {bought}, осталось конфет {Progress.D.candy}");
                Snap($"d{day}_9_wishes_after");
                var last = g.wishes.FirstOrDefault(x => x.kind == WishKind.LastWish);
                if (day == Days && last)
                {
                    Log($"  последнее желание: {g.Wishes.StateOf(last)}");
                    if (g.Wishes.StateOf(last) != WishScreen.NodeState.Affordable) Dread.Override = Dread.Max;
                    g.Wishes.Open();
                    yield return new WaitForSecondsRealtime(0.3f);
                    Snap($"d{day}_9b_last_wish");
                    g.Wishes.TryBuy(last);
                    Log($"  купил последнее желание, финал: {Progress.D.finaleQueued}");
                    yield return new WaitForSecondsRealtime(2.5f);
                    yield return WatchFinale(g, p);
                    break;
                }
                g.Wishes.Close();
            }
            while (g.Phase != Phase.Day) yield return null;
            yield return new WaitForSeconds(0.5f);
            Snap("d_after_morning");
            Log($"Итог: день {Progress.D.day}, конфет {Progress.D.candy}, разбито {Progress.D.broken}, ночей с желаниями {Progress.D.wishNights}");
            Finish();
        }

        /// <summary>Подойти к ближайшей вещи из детства, посмотреть её вблизи (снимок) и закрыть.</summary>
        IEnumerator LookAtMemories(Game g, PlayerMotor p, int day)
        {
            if (!g.unraveling || g.unraveling.memories == null) yield break;
            var m = g.unraveling.memories.Where(x => x && x.gameObject.activeInHierarchy && x.kind != MemoryKind.MusicBox)
                .OrderBy(x => (x.transform.position - p.transform.position).sqrMagnitude).FirstOrDefault();
            if (!m) yield break;
            Time.timeScale = Speed;
            yield return WalkTo(p, m.transform.position, 1.3f);
            Time.timeScale = 1f;
            p.LookAt(m.transform.position + Vector3.up * 0.15f);
            yield return null;
            Snap($"d{day}_0_memory_{m.kind}_world");
            m.Interact();
            yield return new WaitForSecondsRealtime(0.8f);
            Snap($"d{day}_0_memory_{m.kind}_view");
            MemoryView.Close();
            Log($"  посмотрел {m.kind}");
        }

        /// <summary>Финал идёт сам; бот только подходит к ламе и снимает кадры.</summary>
        IEnumerator WatchFinale(Game g, PlayerMotor p)
        {
            float t0 = Time.realtimeSinceStartup;
            while (g.Phase != Phase.Day && Time.realtimeSinceStartup - t0 < 60) yield return null;
            yield return new WaitForSeconds(2.8f);
            Snap("f1_morning");
            var pin = g.spots.spots[0].pinata;
            yield return WalkTo(p, pin.Center, 2.5f);
            Log("  подошёл к ламе");
            int n = 0;
            float next = 0;
            while (g.Phase != Phase.Title && Time.realtimeSinceStartup - t0 < 150)
            {
                if (Time.realtimeSinceStartup > next && g.Hud.Fade < 0.9f)
                {
                    next = Time.realtimeSinceStartup + 1.4f;
                    Snap($"f2_{n++:00}");
                }
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Snap("f3_title_again");
            Log($"Финал: петель {Progress.D.loops}, стадия {Dread.Stage}, видел финал {Progress.HasSeen(Seen.Ending)}");
        }

        void Walk(PlayerMotor p, Vector3 target)
        {
            Vector3 d = target - p.transform.position;
            d.y = 0;
            if (d.sqrMagnitude < 1e-4f) return;
            p.SetLook(Quaternion.LookRotation(d).eulerAngles.y, 8f);
            p.BotMove = new Vector2(0, 1);
        }

        IEnumerator WalkTo(PlayerMotor p, Vector3 target, float tol)
        {
            float t = 0, stuck = 0;
            Vector3 last = p.transform.position;
            while (t < 25f)
            {
                Vector3 d = target - p.transform.position;
                d.y = 0;
                if (d.magnitude < tol) break;
                Walk(p, target);
                t += Time.deltaTime;
                stuck += Time.deltaTime;
                if (stuck > 1.5f)
                {
                    if ((p.transform.position - last).magnitude < 0.2f) { Log($"  !! застрял у {p.transform.position}, иду к {target}"); p.BotMove = new Vector2(1, 0.3f); yield return new WaitForSeconds(0.5f); }
                    last = p.transform.position;
                    stuck = 0;
                }
                yield return null;
            }
            p.BotMove = Vector2.zero;
        }

        void Snap(string name)
        {
            BotPlaytest.Shot(name);
            Log($"  снимок {name}");
        }

        void Finish()
        {
            Log($"Ошибок в логе: {_errors}");
            ExitCode = _errors > 0 ? 1 : 0;
            Directory.CreateDirectory("Screenshots");
            File.WriteAllText("Screenshots/bot_log.txt", _log.ToString());
            Time.timeScale = 1;
            EditorApplication.isPlaying = false;
        }

        IEnumerator Watchdog()
        {
            yield return new WaitForSecondsRealtime(900f);
            Log("!! таймаут 15 минут");
            Finish();
        }
    }
}

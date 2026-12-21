using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HBA.EditorTools
{
    /// <summary>Бот проходит 3 дня рождения подряд: пробуждение, пиньяты, конфеты, ночь, свечи, желания, сон.
    /// На 2-й день надевает маску для сна. Пишет лог и скриншоты в Screenshots/.
    /// Batchmode: Unity -batchmode -projectPath . -executeMethod HBA.EditorTools.BotPlaytest.RunBatch (без -quit и -nographics).</summary>
    [InitializeOnLoad]
    public static class BotPlaytest
    {
        const string Key = "hba_bot";
        const string SaveKey = "hba_cycle_save_v1";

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

        [MenuItem("HBA/Бот: пройти 3 дня")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) return;
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            PlayerPrefs.DeleteKey(SaveKey);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        public static void RunBatch() => Run();

        public static void Shot(string name, int w = 1600, int h = 900)
        {
            var cam = Camera.main;
            if (!cam) return;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 0.05f; }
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
        const float Speed = 3f;
        const int Days = 3;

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
            while (Game.I == null) yield return null;
            var g = Game.I;
            HitStop.BaseScale = Speed;
            Time.timeScale = Speed;

            for (int day = 1; day <= Days; day++)
            {
                while (g.Phase != Phase.Wake) yield return null;
                Log($"День {Progress.D.day}: пробуждение, тебе {g.Age}, свечей {g.cake.Count}");
                if (day == 1)
                {
                    // кадры катсцены: веки, сел и трёт глаза, растяжка, окно
                    float[] at = { 2.2f, 6.8f, 8.4f, 9.9f };
                    float t0 = Time.time;
                    for (int i = 0; i < at.Length; i++)
                    {
                        while (Time.time - t0 < at[i]) yield return null;
                        Shot($"d1_0_cutscene_{i}");
                        Log($"    катсцена t={Time.time - t0:0.0}: руки {g.hands.Current}, взгляд {g.player.Yaw:0}/{g.player.Pitch:0}, левая {g.hands.left.localPosition}");
                    }
                }
                else yield return new WaitForSeconds(3.2f);
                Shot($"d{day}_1_bedroom");
                while (!g.bedroom.ceiling.gameObject.activeSelf || g.bedroom.ceiling.localPosition.y < 4f) { if (g.Phase == Phase.Day) break; yield return null; }
                yield return new WaitForSeconds(0.3f);
                Shot($"d{day}_2_unfold");
                while (g.Phase != Phase.Day) yield return null;
                yield return new WaitForSeconds(0.5f);
                Shot($"d{day}_3_yard");
                Log($"  день начался: пиньят {g.field.StandCount}, радиус двора {g.yard.Radius:0.0}");

                int startCandy = Progress.D.candy;
                int broken0 = Progress.D.broken;
                bool maskShot = false, fightShot = false;
                if (day == 2)
                {
                    Progress.D.wish[(int)WishKind.SleepMask] = 1; // проверка маски
                    g.ToggleMask();
                    Log($"  маска надета: {g.echo.On}");
                }
                g.player.BotDriven = true;
                float dayStart = Time.time;
                while (g.Phase == Phase.Day)
                {
                    var p = g.field.Nearest(g.player.transform.position);
                    if (p != null)
                    {
                        Vector3 to = p.Center - g.player.transform.position;
                        to.y = 0;
                        g.player.LookAt(p.Center);
                        g.player.BotMove = to.magnitude > 1.7f ? new Vector2(0, 1) : Vector2.zero;
                        if (to.magnitude < 2.3f) g.bat.RequestSwing();
                        if (!fightShot && to.magnitude < 2.3f && Time.time - dayStart > 4f) { fightShot = true; Shot($"d{day}_4_fight"); }
                    }
                    else g.player.BotMove = Vector2.zero;
                    if (day == 2 && !maskShot && Time.time - dayStart > 6f)
                    {
                        maskShot = true;
                        g.echo.Emit(g.player.transform.position, 2f);
                        yield return new WaitForSeconds(0.15f);
                        Shot("d2_5_mask");
                        g.ToggleMask();
                        Log($"  маска снята: {!g.echo.On}");
                    }
                    yield return null;
                }
                g.player.BotMove = Vector2.zero;
                Log($"  вечер: разбито {Progress.D.broken - broken0}, конфет за день {Progress.D.candy - startCandy}, всего {Progress.D.candy}");

                while (g.Phase != Phase.Night) yield return null;
                yield return new WaitForSeconds(0.6f);
                Shot($"d{day}_6_night_front");
                g.player.LookAt(g.night.transform.position + Vector3.up * 1.2f);
                yield return new WaitForSeconds(0.3f);
                Shot($"d{day}_7_night_bed");
                var f = g.player.Focused;
                Log($"  ночь: в фокусе «{(f ? (f.CanInteract ? f.Prompt : f.BlockedPrompt) : "-")}», бита {(g.bat.InHand ? "в руке" : "упала")}, руки {g.hands.Current}");

                // к торту
                yield return WalkTo(g, g.cake.top.position, 1.4f);
                g.player.LookAt(g.cake.top.position);
                yield return null;
                if (g.player.Focused != g.cake) Log("  !! торт не в фокусе, задуваю напрямую");
                g.cake.Interact();
                while (!g.Wishes.IsOpen) yield return null;
                yield return new WaitForSeconds(0.3f);
                Shot($"d{day}_8_wishes");
                int bought = 0;
                for (int guard = 0; guard < 40; guard++)
                {
                    var cheapest = g.wishes.Where(w => g.Wishes.StateOf(w) == WishScreen.NodeState.Affordable)
                        .OrderBy(w => w.CostAt(Progress.Level(w.kind))).FirstOrDefault();
                    if (cheapest == null || !g.Wishes.TryBuy(cheapest)) break;
                    bought++;
                    Log($"  загадал «{cheapest.title}» → ур. {Progress.Level(cheapest.kind)}");
                }
                Shot($"d{day}_9_wishes_after");
                g.Wishes.Close();
                Log($"  желаний: {bought}, осталось конфет {Progress.D.candy}");
                yield return new WaitForSeconds(0.5f);

                yield return WalkTo(g, g.night.bed.transform.position, 1.5f);
                g.player.LookAt(g.night.bed.transform.position + Vector3.up * 0.3f);
                yield return null;
                if (g.player.Focused != g.night.bed) Log("  !! кровать не в фокусе, ложусь напрямую");
                g.night.bed.Interact();
                g.player.BotDriven = false;
                while (g.Phase != Phase.Sleep) yield return null;
                yield return new WaitForSeconds(1.0f);
                Shot($"d{day}_10_sleep");
            }
            while (g.Phase != Phase.Wake) yield return null;
            Log($"Итог: день {Progress.D.day}, конфет {Progress.D.candy}, разбито {Progress.D.broken}, находок {Progress.D.oddFound}, " +
                $"желания [{string.Join(",", Progress.D.wish)}], ошибок {_errors}");
            Finish();
        }

        IEnumerator WalkTo(Game g, Vector3 target, float stop)
        {
            g.player.BotDriven = true;
            float t0 = Time.time;
            while (Time.time - t0 < 12f)
            {
                Vector3 to = target - g.player.transform.position;
                to.y = 0;
                if (to.magnitude < stop) break;
                g.player.LookAt(new Vector3(target.x, g.player.cam.transform.position.y, target.z));
                g.player.BotMove = new Vector2(0, 1);
                yield return null;
            }
            g.player.BotMove = Vector2.zero;
        }

        void Shot(string name)
        {
            BotPlaytest.Shot(name);
            Log($"  снимок {name}");
        }

        void Finish()
        {
            ExitCode = _errors > 0 ? 1 : 0;
            Directory.CreateDirectory("Screenshots");
            File.WriteAllText("Screenshots/bot_log.txt", _log.ToString());
            Time.timeScale = 1;
            HitStop.BaseScale = 1;
            EditorApplication.isPlaying = false;
        }

        void Update()
        {
            if (Time.realtimeSinceStartup - _t0 > 600f && EditorApplication.isPlaying)
            {
                Log("!! таймаут 10 минут");
                _errors++;
                Finish();
            }
        }
    }
}

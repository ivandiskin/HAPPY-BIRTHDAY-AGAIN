using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HBA.EditorTools
{
    /// <summary>Автопрохождение в Play Mode: бот берёт палку, бьёт, собирает, покупает, проходит до финала.
    /// Пишет тайминги и скриншоты в Screenshots/. Запуск из batchmode:
    /// Unity -batchmode -projectPath ... -executeMethod HBA.EditorTools.AutoPlaytest.Run  (без -quit и без -nographics)</summary>
    [InitializeOnLoad]
    public static class AutoPlaytest
    {
        const string Key = "hba_autotest";

        static AutoPlaytest()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
                    new GameObject("AutoPlayer").AddComponent<AutoPlayer>();
                if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key, false))
                {
                    SessionState.SetBool(Key, false);
                    if (Application.isBatchMode) EditorApplication.Exit(AutoPlayer.ExitCode);
                }
            };
        }

        [MenuItem("HBA/Автопрохождение (бот)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) return;
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            PlayerPrefs.DeleteKey("hba_save_v1");
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        /// <summary>Снимок кадра с камеры игры, вместе с интерфейсом.</summary>
        public static void Shot(string name, int w = 1920, int h = 1080)
        {
            var cam = Camera.main;
            if (!cam) return;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 0.1f; }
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
            Debug.Log($"[HBA] screenshot {name}");
        }
    }

    public class AutoPlayer : MonoBehaviour
    {
        public static int ExitCode;
        public static float Speed = 3f;

        readonly StringBuilder _log = new();
        int _errors;
        float _t0;

        float T => Time.time - _t0;

        void Log(string s)
        {
            string line = $"[{Mathf.FloorToInt(T / 60f)}:{Mathf.FloorToInt(T % 60f):00}] {s}";
            _log.AppendLine(line);
            Debug.Log("[HBA] " + line);
        }

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        void OnLog(string msg, string st, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert) { _errors++; _log.AppendLine("ERROR: " + msg + "\n" + st); }
        }

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            _t0 = Time.time;
            var g = Game.I;
            var player = FindFirstObjectByType<PlayerController>();
            var hanger = FindFirstObjectByType<PinataHanger>();
            var stick = FindFirstObjectByType<StickPickup>();
            var stands = FindObjectsByType<UpgradeStand>(FindObjectsSortMode.None);
            var cake = FindFirstObjectByType<CandleCake>();
            var slots = FindObjectsByType<PinataSlot>(FindObjectsSortMode.None);
            AutoPlaytest.Shot("01_start");

            // "человеческие" задержки: осмотреться, дойти
            yield return new WaitForSeconds(3f);
            Time.timeScale = HitStop.BaseScale = Speed;
            stick.Interact(player);
            Log("взял палку");
            yield return new WaitForSeconds(1.5f);

            float firstHit = -1, firstBuy = -1;
            int purchases = 0, lastCandles = 0;
            bool shotHit = false, shotTable = false, shotShelf = false;
            float lastSwing = 0;
            g.Hit += () => { if (firstHit < 0) { firstHit = T; Log("первый удар"); } };
            g.CandleLit += n => Log($"свеча {n}");

            while (T < 20 * 60)
            {
                var p = hanger.Current;
                if (p == null && g.CandlesLit >= 5) break;

                // покупки: самое дешёвое из доступного
                var can = stands.Where(s => g.CanBuy(s.kind)).OrderBy(s => g.Upgrade(s.kind).CostForNext(g.Level(s.kind))).FirstOrDefault();
                if (can != null)
                {
                    if (!shotTable)
                    {
                        shotTable = true;
                        Stand(player, can.transform.position + new Vector3(-1.4f, 0, 0), can.transform.position + Vector3.up * 0.25f);
                        Time.timeScale = HitStop.BaseScale = 1f;
                        yield return new WaitForSeconds(1.2f);
                        AutoPlaytest.Shot("03_upgrade_table");
                        Time.timeScale = HitStop.BaseScale = Speed;
                    }
                    yield return new WaitForSeconds(1.5f); // дойти до стола
                    can.Interact(player);
                    purchases++;
                    if (firstBuy < 0) firstBuy = T;
                    Log($"купил {can.kind} → ур.{g.Level(can.kind)}, конфет осталось {g.Data.candy}");
                    yield return new WaitForSeconds(0.5f);
                    continue;
                }

                if (p == null || !p.gameObject.activeSelf || p.Broken)
                {
                    yield return new WaitForSeconds(0.25f);
                    continue;
                }

                if (!shotShelf && g.CandlesLit >= 2)
                {
                    shotShelf = true;
                    var s0 = slots.First(s => s.index == 2);
                    Stand(player, s0.transform.position + new Vector3(1.5f, 0, 0), s0.transform.position + Vector3.up * 0.1f);
                    Time.timeScale = HitStop.BaseScale = 1f;
                    yield return new WaitForSeconds(0.5f);
                    AutoPlaytest.Shot("04_shelf");
                    Time.timeScale = HitStop.BaseScale = Speed;
                }

                // встать перед пиньятой (со стороны двери) и бить
                Vector3 c = p.Center;
                Stand(player, new Vector3(c.x, 0, c.z - 1.5f), c);
                if (Time.time - lastSwing >= g.balance.swingInterval)
                {
                    lastSwing = Time.time;
                    player.bat.RequestSwing();
                }
                if (!shotHit && firstHit > 0 && g.Data.hits >= 3)
                {
                    shotHit = true;
                    Time.timeScale = HitStop.BaseScale = 1f;
                    yield return new WaitForSeconds(0.2f);
                    player.bat.RequestSwing();
                    yield return new WaitForSeconds(0.17f); // ровно в момент удара
                    AutoPlaytest.Shot("02_hit");
                    Time.timeScale = HitStop.BaseScale = Speed;
                }
                if (g.CandlesLit != lastCandles)
                {
                    lastCandles = g.CandlesLit;
                    if (lastCandles == 1)
                    {
                        yield return new WaitForSeconds(1.0f);
                        Time.timeScale = HitStop.BaseScale = 1f;
                        yield return new WaitForSeconds(0.4f);
                        AutoPlaytest.Shot("05_first_candle");
                        Time.timeScale = HitStop.BaseScale = Speed;
                    }
                }
                yield return null;
            }

            Log($"все свечи, ударов {g.Data.hits}, покупок {purchases}");
            Stand(player, cake.transform.position + new Vector3(0, 0, -1.3f), cake.transform.position);
            Time.timeScale = HitStop.BaseScale = 1f;
            yield return new WaitForSeconds(0.5f);
            AutoPlaytest.Shot("06_cake_ready");
            float gameTime = T;
            cake.Interact(player);
            yield return new WaitForSeconds(7f);
            AutoPlaytest.Shot("07_finale");

            Log($"ИТОГ: время до задувания {gameTime / 60f:0.0} мин (бот, без хождения по комнате), первый удар {firstHit:0} c, первая покупка {firstBuy:0} c, ударов {g.Data.hits}, ошибок в консоли {_errors}");

            // проверка сохранения: прогресс записан
            string json = PlayerPrefs.GetString("hba_save_v1", "");
            Log("сохранение: " + (json.Length > 0 ? json : "ПУСТО"));

            Directory.CreateDirectory("Screenshots");
            File.WriteAllText("Screenshots/autotest_log.txt", _log.ToString());
            ExitCode = _errors == 0 && g.CandlesLit >= 5 ? 0 : 3;
            HitStop.BaseScale = 1f;
            EditorApplication.isPlaying = false;
        }

        static void Stand(PlayerController player, Vector3 feet, Vector3 look)
        {
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = feet;
            cc.enabled = true;
            player.LookAt(look);
        }
    }
}

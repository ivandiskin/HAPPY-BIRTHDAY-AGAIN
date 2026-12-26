using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HBA
{
    /// <summary>Консоль разработчика: клавиша слева от «1» (~ / ё). Только в редакторе и отладочных сборках.
    /// Пока отсюда включаются хоррор и кровь: help, horror, blood, scare.</summary>
    [DefaultExecutionOrder(-9999)]
    public sealed class DevConsole : MonoBehaviour
    {
        const string Field = "hba_console";
        const int MaxLines = 9;

        static DevConsole _instance;
        /// <summary>Открыта или только что закрыта: игра не должна видеть нажатия.</summary>
        public static bool IsOpen => _instance && (_instance._open || Time.frameCount <= _instance._closeFrame);

        readonly List<string> _log = new();
        bool _open;
        int _closeFrame = -10;
        string _line = "", _last = "";
        GUIStyle _text, _input;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            if (!FindFirstObjectByType<DevConsole>())
                new GameObject("DevConsole").AddComponent<DevConsole>();
        }

        void Awake()
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
            Print("Консоль. help — список команд, Esc — закрыть.");
        }

        void OnDestroy() { if (_instance == this) _instance = null; }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.backquoteKey.wasPressedThisFrame) { if (_open) Close(); else if (!AdminMenu.IsOpen && Game.I) Open(); }
                else if (_open && kb.escapeKey.wasPressedThisFrame) Close();
            }
            // Esc в редакторе сам снимает захват мыши — возвращаем его после закрытия.
            if (!_open && Time.frameCount <= _closeFrame && Game.I)
                PlayerMotor.LockCursor(Game.I.Phase is Phase.Morning or Phase.Day or Phase.Night);
        }

        void Open() { _open = true; _line = ""; }

        void Close()
        {
            _open = false;
            _line = "";
            _closeFrame = Time.frameCount + 2;
        }

        void Print(string s)
        {
            _log.Add(s);
            if (_log.Count > MaxLines) _log.RemoveAt(0);
        }

        // ---------------- команды ----------------

        void Run(string raw)
        {
            raw = raw.Trim();
            if (raw.Length == 0) return;
            _last = raw;
            Print("> " + raw);
            var p = raw.ToLowerInvariant().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            switch (p[0])
            {
                case "help":
                case "помощь":
                    Print("horror [on|off] — хоррор ночью: сердце, кровь с ламы, моргающий свет");
                    Print("blood [on|off] — кровь только с ночной ламы при horror on");
                    Print("scare — напугать прямо сейчас");
                    Print("По-русски: хоррор, кровь, испуг, помощь");
                    break;
                case "horror":
                case "хоррор":
                    if (Flag(p, ref HorrorMode.Horror))
                    {
                        if (HorrorMode.Horror) HorrorMode.Blood = true;
                        Print(HorrorMode.Horror ? "Хоррор включён, действует ночью." : "Хоррор выключен.");
                    }
                    break;
                case "blood":
                case "кровь":
                    if (Flag(p, ref HorrorMode.Blood)) Print(HorrorMode.Blood ? "Кровь включена." : "Кровь выключена.");
                    break;
                case "scare":
                case "испуг":
                    HorrorMode.Scare();
                    Print(HorrorMode.Ready ? "Бу." : "Хоррор не создан в этой сцене.");
                    break;
                default:
                    Print("Нет такой команды. Напиши help.");
                    break;
            }
        }

        /// <summary>Без аргумента переключает. false — аргумент не понят, значение не тронуто.</summary>
        bool Flag(string[] p, ref bool value)
        {
            if (p.Length < 2) { value = !value; return true; }
            switch (p[1])
            {
                case "on": case "1": case "вкл": value = true; return true;
                case "off": case "0": case "выкл": value = false; return true;
            }
            Print("Не понял «" + p[1] + "». Нужно on или off.");
            return false;
        }

        // ---------------- окно ----------------

        void OnGUI()
        {
            if (!_open) return;
            var e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { Run(_line); _line = ""; e.Use(); }
                else if (e.keyCode == KeyCode.UpArrow) { _line = _last; e.Use(); }
            }
            _text ??= new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = false, normal = { textColor = new Color(0.86f, 0.84f, 0.92f) } };
            _input ??= new GUIStyle(GUI.skin.textField) { fontSize = 16 };
            GUI.depth = -1001;
            var old = GUI.matrix;
            float s = Mathf.Clamp(Screen.height / 720f, 0.7f, 2.2f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Mathf.Min(760f, Screen.width / s - 24f), h = MaxLines * 20f + 46f;
            var box = new Rect(12f, Screen.height / s - h - 12f, w, h);
            GUI.color = new Color(0.04f, 0.02f, 0.05f, 0.92f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            for (int i = 0; i < _log.Count; i++)
                GUI.Label(new Rect(box.x + 10f, box.y + 6f + i * 20f, w - 20f, 22f), _log[i], _text);
            GUI.SetNextControlName(Field);
            string typed = GUI.TextField(new Rect(box.x + 8f, box.yMax - 34f, w - 16f, 26f), _line, 60, _input);
            // Символ самой клавиши консоли в строку не попадает (в русской раскладке это «ё»).
            _line = typed.Replace("\u0060", "").Replace("~", "").Replace("ё", "").Replace("Ё", "");
            if (GUI.GetNameOfFocusedControl() != Field) GUI.FocusControl(Field);
            GUI.matrix = old;
        }
    }
}

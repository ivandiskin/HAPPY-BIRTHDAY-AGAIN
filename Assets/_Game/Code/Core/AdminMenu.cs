using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HBA
{
    /// <summary>F1: внешний вид и короткий блок проверки. Только в редакторе и отладочных сборках.
    /// Проверка всегда идёт на тестовом сохранении: свой прогресс она не меняет.</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class AdminMenu : MonoBehaviour
    {
        static AdminMenu _instance;
        public static bool IsOpen => _instance && _instance._open;
        public static bool BlocksInput => _instance && (_instance._open ||
            Time.frameCount <= _instance._closeFrame || (_instance._waitForMouseRelease &&
            Mouse.current != null && Mouse.current.leftButton.isPressed));

        bool _open, _wasPaused, _waitForMouseRelease;
        int _closeFrame = -10, _day, _stage = -1;
        Vector2 _scroll;
        EventSystem _eventSystem;
        bool _eventSystemWasEnabled;
        GUIStyle _head, _note;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            if (!FindFirstObjectByType<AdminMenu>())
                new GameObject("AdminMenu").AddComponent<AdminMenu>();
        }

        void Awake() { _instance = this; DontDestroyOnLoad(gameObject); }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) { if (_open) Close(); else Open(); }
            else if (_open && kb != null && kb.escapeKey.wasPressedThisFrame) Close();

            if (_open) return;
            // Esc в редакторе сам снимает захват мыши — возвращаем его ещё пару кадров после закрытия.
            if (Time.frameCount <= _closeFrame) ReturnCursor();
            if (!BlocksInput)
            {
                _waitForMouseRelease = false;
                RestoreEventSystem();
            }
        }

        void LateUpdate()
        {
            if (!_open) return;
            PlayerMotor.LockCursor(false);
            CaptureEventSystem();
        }

        public static void Toggle()
        {
            if (!_instance) return;
            if (_instance._open) _instance.Close(); else _instance.Open();
        }

        void Open()
        {
            if (!Game.I) return;
            _open = true;
            _day = Progress.D.day;
            _stage = Dread.Override;
            _wasPaused = HitStop.Paused;
            HitStop.SetPaused(true);
            CaptureEventSystem();
            PlayerMotor.LockCursor(false);
        }

        void Close()
        {
            if (!_open) return;
            _open = false;
            _closeFrame = Time.frameCount + 2;
            _waitForMouseRelease = true;
            HitStop.SetPaused(_wasPaused);
            ReturnCursor();
        }

        /// <summary>В игре мышь снова ведёт камеру; на титуле, у кровати и в желаниях курсор нужен свободным.</summary>
        static void ReturnCursor()
        {
            if (Game.I) PlayerMotor.LockCursor(Game.I.Phase is Phase.Morning or Phase.Day or Phase.Night);
        }

        void CaptureEventSystem()
        {
            if (_eventSystem || !EventSystem.current) return;
            _eventSystem = EventSystem.current;
            _eventSystemWasEnabled = _eventSystem.enabled;
            _eventSystem.enabled = false;
        }

        void RestoreEventSystem()
        {
            if (_eventSystem) _eventSystem.enabled = _eventSystemWasEnabled;
            _eventSystem = null;
        }

        void OnDisable()
        {
            Close();
            RestoreEventSystem();
        }

        void OnDestroy() { if (_instance == this) _instance = null; }

        // ---------------- окно ----------------

        void OnGUI()
        {
            var g = Game.I;
            if (!_open || !g) return;
            _head ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.8f, 0.45f) } };
            _note ??= new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 11, normal = { textColor = new Color(0.72f, 0.74f, 0.88f) } };
            GUI.depth = -1000;
            var oldMatrix = GUI.matrix;
            float s = Mathf.Clamp(Screen.height / 720f, 0.7f, 2.2f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            var box = new Rect(12, 12, Mathf.Min(430f, Screen.width / s - 24), Mathf.Min(640f, Screen.height / s - 24));
            GUI.color = new Color(0.05f, 0.045f, 0.11f, 0.95f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUILayout.BeginArea(new Rect(box.x + 12, box.y + 8, box.width - 24, box.height - 16));
            GUILayout.BeginHorizontal();
            GUILayout.Label("F1 · меню разработчика", _head);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Закрыть", GUILayout.Width(80))) Close();
            GUILayout.EndHorizontal();
            // ширину задаём сами: иначе длинные ряды кнопок раздвигают содержимое шире окна
            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            _width = box.width - 24 - 24;
            GUILayout.BeginVertical(GUILayout.Width(_width));
            DrawLook();
            DrawChecks(g);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.matrix = oldMatrix;
        }

        float _width; // ширина содержимого окна

        void Head(string title) { GUILayout.Space(8); GUILayout.Label(title, _head); }

        void DrawLook()
        {
            var style = WorldStyle.Instance;
            var look = CameraLook.Instance;
            var psx = PsxLook.Instance;
            if (style)
            {
                Head("Стиль мира");
                int mode = GUILayout.Toolbar(style.Mode, WorldStyle.Names, GUILayout.Width(_width));
                if (mode != style.Mode) style.SetMode(mode);
                bool outline = GUILayout.Toggle(style.Outline, " Обводка");
                float width = style.OutlineWidth, power = style.OutlineStrength;
                if (outline)
                {
                    width = Slider("Толщина", width, 0.5f, 3f);
                    power = Slider("Плотность", power, 0f, 1f);
                }
                if (outline != style.Outline || width != style.OutlineWidth || power != style.OutlineStrength)
                    style.SetOutline(outline, width, power);
            }
            if (look)
            {
                Head("Камера");
                int preset = GUILayout.Toolbar(look.Mode, CameraLook.Names, GUILayout.Width(_width));
                if (preset != look.Mode) look.SetMode(preset);
                if (look.Mode != 0)
                {
                    float bloom = Slider("Свечение", look.BloomStrength, 0f, 1.6f);
                    float vignette = Slider("Виньетка", look.VignetteStrength, 0f, 0.65f);
                    float grain = Slider("Зерно", look.GrainStrength, 0f, 0.5f);
                    if (bloom != look.BloomStrength || vignette != look.VignetteStrength || grain != look.GrainStrength)
                        look.SetValues(look.Blur, look.FocusDistance, bloom, vignette, grain, look.Chromatic, look.Lens, look.Backdrop);
                }
            }
            if (psx)
            {
                Head("PSX-эффект");
                int mode = GUILayout.Toolbar(psx.Mode, PsxLook.Names, GUILayout.Width(_width));
                float strength = mode == 1 ? psx.Strength : Slider("Сила", psx.Strength, 0f, 1f);
                if (mode != psx.Mode || strength != psx.Strength) psx.Set(mode, strength);
            }
            GUILayout.Space(4);
            if (GUILayout.Button("Вернуть вид по умолчанию")) ResetLook();
        }

        public static void ResetLook()
        {
            if (WorldStyle.Instance) WorldStyle.Instance.ResetLook();
            if (CameraLook.Instance) CameraLook.Instance.SetMode(CameraLook.DefaultMode);
            if (PsxLook.Instance) PsxLook.Instance.ResetLook();
        }

        static float Slider(string title, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(title, GUILayout.Width(92));
            float next = GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true));
            GUILayout.Label(next.ToString("0.00"), GUILayout.Width(38));
            GUILayout.EndHorizontal();
            return Mathf.Abs(next - value) < 0.0005f ? value : next;
        }

        // ---------------- проверка ----------------

        void DrawChecks(Game g)
        {
            Head("Проверка");
            GUILayout.Label($"Сейчас: {g.Phase}, день {Progress.D.day}, стадия {Dread.Stage}, очки {Dread.Score}, найдено вещей {Progress.Memories}, конфет {Progress.D.candy}", _note);
            GUILayout.Label(Progress.TestSave ? "Тестовое сохранение. Свой прогресс не меняется." : "Любая кнопка ниже включит тестовое сохранение.", _note);

            GUILayout.BeginHorizontal();
            GUILayout.Label("День", GUILayout.Width(46));
            if (GUILayout.Button("−", GUILayout.Width(28))) _day = Mathf.Max(1, _day - 1);
            GUILayout.Label(_day.ToString(), GUILayout.Width(28));
            if (GUILayout.Button("+", GUILayout.Width(28))) _day++;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Стадия", GUILayout.Width(46));
            _stage = GUILayout.Toolbar(_stage + 1, new[] { "Авто", "0", "1", "2", "3", "4", "5", "6" }, GUILayout.Width(_width - 54)) - 1;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Начать этот день")) { Close(); GoTo(_day, _stage); }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+100 конфет")) AddCandy(100);
            if (GUILayout.Button("+1000 конфет")) AddCandy(1000);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = g.Phase == Phase.Day && !g.Cinematic && !g.HudHidden;
            if (GUILayout.Button("Закончить день")) { Close(); Progress.UseTestSave(); g.AdminEndDay(); }
            GUI.enabled = g.Phase == Phase.Night;
            if (GUILayout.Button("Лечь спать")) { Close(); Progress.UseTestSave(); g.AdminSleepNow(); }
            GUI.enabled = g.finale;
            if (GUILayout.Button("Финал")) { Close(); GoToFinale(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (Progress.TestSave && GUILayout.Button("Вернуться к своему сохранению")) { Close(); BackToMainSave(); }
        }

        static void AddCandy(int n) { Progress.UseTestSave(); Progress.AddCandy(n); }

        public static void GoTo(int day, int stage)
        {
            Progress.UseTestSave();
            Progress.D.seen = 0; // однократные события можно увидеть ещё раз
            Progress.D.finaleQueued = false; // нужен обычный день, а не финал
            Progress.D.wish[(int)WishKind.LastWish] = 0;
            Dread.Override = stage;
            Game.I.AdminGoTo(day);
        }

        public static void GoToFinale()
        {
            Progress.UseTestSave();
            Dread.Override = Dread.Max;
            Game.I.AdminGoTo(Progress.D.day, true);
        }

        public static void BackToMainSave()
        {
            Progress.UseMainSave();
            Dread.Override = -1;
            Progress.Load();
            Game.I.AdminGoTo(Progress.D.day);
        }
    }
}

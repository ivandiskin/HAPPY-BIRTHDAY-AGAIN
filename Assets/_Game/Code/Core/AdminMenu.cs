using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HBA
{
    /// <summary>F1: live tuning and debugging. Balance edits target a runtime clone, never the source asset.</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class AdminMenu : MonoBehaviour
    {
        static AdminMenu _instance;
        public static bool IsOpen => _instance && _instance._open;
        public static bool BlocksInput => _instance && (_instance._open ||
            Time.frameCount <= _instance._closeFrame || (_instance._waitForMouseRelease &&
            Mouse.current != null && Mouse.current.leftButton.isPressed));

        static readonly string[] Tabs = { "Прогресс", "Удары", "Мир / время", "Visual" };
        bool _open, _wasPaused, _restartConfirm, _waitForMouseRelease;
        int _tab, _closeFrame = -1;
        Vector2 _scroll;
        Game _g;
        Balance _originalBalance, _runtimeBalance;
        Fists _originalFists;
        PlayerMotor _originalPlayer;
        float _originalOut, _originalBack, _originalRadius, _originalLook, _originalAccel, _originalDecel;
        CursorLockMode _savedCursorLock;
        bool _savedCursorVisible;
        Phase _openedPhase;
        EventSystem _eventSystem;
        bool _eventSystemWasEnabled;
        string _candyText, _dayText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // This tool is for editor/debug builds only, not the release game.
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            if (!FindFirstObjectByType<AdminMenu>())
                new GameObject("AdminMenu").AddComponent<AdminMenu>();
        }

        void Awake() { _instance = this; DontDestroyOnLoad(gameObject); }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame)
            {
                if (_open) Close(); else Open();
            }
            else if (_open && kb != null && kb.escapeKey.wasPressedThisFrame)
                Close();

            if (!_open && !BlocksInput)
            {
                _waitForMouseRelease = false;
                RestoreEventSystem();
            }
        }

        void LateUpdate()
        {
            if (!_open) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            CaptureEventSystem();
        }

        void Open()
        {
            _g = Game.I;
            if (!_g || !_g.balance) return;
            if (_runtimeBalance == null || _g.balance != _runtimeBalance)
            {
                if (_runtimeBalance) Destroy(_runtimeBalance);
                _originalBalance = _g.balance;
                _runtimeBalance = Instantiate(_originalBalance);
                _runtimeBalance.name = _originalBalance.name + " (F1 runtime)";
                _runtimeBalance.hideFlags = HideFlags.DontSave;
                _g.balance = _runtimeBalance;
                _originalFists = _g.fists;
                _originalPlayer = _g.player;
                if (_originalFists)
                {
                    _originalOut = _originalFists.outTime;
                    _originalBack = _originalFists.backTime;
                    _originalRadius = _originalFists.radius;
                }
                if (_originalPlayer) { _originalLook = _originalPlayer.lookSensitivity; _originalAccel = _originalPlayer.moveAcceleration; _originalDecel = _originalPlayer.moveDeceleration; }
            }

            _open = true;
            _restartConfirm = false;
            _openedPhase = _g.Phase;
            _savedCursorLock = Cursor.lockState;
            _savedCursorVisible = Cursor.visible;
            _wasPaused = HitStop.Paused;
            HitStop.SetPaused(true);
            CaptureEventSystem();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _candyText = Progress.D.candy.ToString();
            _dayText = Progress.D.day.ToString();
        }

        void CaptureEventSystem()
        {
            if (_eventSystem) return;
            if (!EventSystem.current) return;
            _eventSystem = EventSystem.current;
            _eventSystemWasEnabled = _eventSystem.enabled;
            _eventSystem.enabled = false;
        }

        void RestoreEventSystem()
        {
            if (_eventSystem) _eventSystem.enabled = _eventSystemWasEnabled;
            _eventSystem = null;
        }

        void Close()
        {
            if (!_open) return;
            _open = false;
            _restartConfirm = false;
            _closeFrame = Time.frameCount + 1;
            _waitForMouseRelease = true;
            HitStop.SetPaused(_wasPaused);

            // Respect UI phases and the prior cursor state rather than always forcing lock.
            var g = Game.I;
            if (g && (g.Phase == Phase.Title || g.Phase == Phase.Wishing || g.Phase == Phase.Bedtime))
                PlayerMotor.LockCursor(false);
            else if (g && g.Phase != _openedPhase)
                PlayerMotor.LockCursor(true);
            else
            {
                Cursor.lockState = _savedCursorLock;
                Cursor.visible = _savedCursorVisible;
            }
        }

        void OnDisable()
        {
            Close();
            RestoreEventSystem();
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (_g && _originalBalance && _g.balance == _runtimeBalance)
                _g.balance = _originalBalance;
            if (_runtimeBalance) Destroy(_runtimeBalance);
        }

        void OnGUI()
        {
            if (!_open || !_g || !_g.balance) return;
            GUI.depth = -1000;
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            float s = Mathf.Clamp(Screen.height / 800f, 0.65f, 1.8f);
            GUIUtility.ScaleAroundPivot(new Vector2(s, s), Vector2.zero);
            float width = Mathf.Min(490f, Screen.width / s - 20);
            var box = new Rect(10, 10, width, Screen.height / s - 20);
            GUI.color = new Color(0.025f, 0.035f, 0.09f, 0.97f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;

            try
            {
                GUILayout.BeginArea(new Rect(box.x + 12, box.y + 8, box.width - 24, box.height - 16));
                GUILayout.BeginHorizontal();
                GUILayout.Label("DEVELOPER CONSOLE  /  F1", GUILayout.Height(26));
                if (GUILayout.Button("Закрыть", GUILayout.Width(88), GUILayout.Height(26))) Close();
                GUILayout.EndHorizontal();
                GUILayout.Label($"Фаза: {_g.Phase}    День: {Progress.D.day}    Конфеты: {Progress.D.candy}");
                GUILayout.Label("ПАУЗА  •  изменения действуют в текущем запуске");
                GUILayout.Space(5);
                int newTab = GUILayout.Toolbar(_tab, Tabs, GUILayout.Height(30));
                if (newTab != _tab) { _tab = newTab; _scroll = Vector2.zero; }
                GUILayout.Space(4);
                _scroll = GUILayout.BeginScrollView(_scroll);
                switch (_tab)
                {
                    case 0: DrawProgress(); break;
                    case 1: DrawCombat(); break;
                    case 2: DrawWorld(); break;
                    case 3: DrawStyle(); break;
                }
                GUILayout.EndScrollView();
                GUILayout.Space(4);
                GUILayout.Label("F1 / Esc — закрыть  •  Drag sliders / + / −");
                GUILayout.EndArea();
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.color = oldColor;
            }
        }

        static void Section(string title)
        {
            GUILayout.Space(8);
            var color = GUI.color;
            GUI.color = new Color(0.70f, 0.78f, 1f);
            GUILayout.Label(title.ToUpperInvariant());
            GUI.color = color;
            GUILayout.Space(2);
        }

        void DrawProgress()
        {
            Section("Конфеты и день");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Баланс", GUILayout.Width(92));
            _candyText = GUILayout.TextField(_candyText ?? "", 9, GUILayout.Width(100));
            if (GUILayout.Button("Задать") && int.TryParse(_candyText, out int candy))
                SetCandy(Mathf.Clamp(candy, 0, 10000000));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+100")) SetCandy(Mathf.Min(10000000, Progress.D.candy + 100));
            if (GUILayout.Button("+1000")) SetCandy(Mathf.Min(10000000, Progress.D.candy + 1000));
            if (GUILayout.Button("0")) SetCandy(0);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Номер дня", GUILayout.Width(92));
            _dayText = GUILayout.TextField(_dayText ?? "", 6, GUILayout.Width(100));
            if (GUILayout.Button("Задать") && int.TryParse(_dayText, out int day))
            {
                Progress.D.day = Mathf.Clamp(day, 1, 100000);
                _dayText = Progress.D.day.ToString();
                Progress.AddCandy(0);
            }
            GUILayout.EndHorizontal();

            Section("Уровни желаний");
            GUILayout.Label("Радиус, сила и награда — сразу; новые зоны и свечи — с нового дня.");
            foreach (WishKind kind in Enum.GetValues(typeof(WishKind)))
            {
                int maximum = 5;
                if (_g.wishes != null)
                    foreach (var wish in _g.wishes)
                        if (wish && wish.kind == kind) { maximum = Mathf.Max(1, wish.maxLevel); break; }
                int old = Progress.Level(kind);
                int next = IntRow(WishName(kind), old, 0, maximum);
                if (next != old)
                {
                    Progress.D.wish[(int)kind] = next;
                    Progress.AddCandy(0);
                }
            }

            Section("Хоррор и тестовая навигация");
            int fringe = Progress.FringeStage;
            int nextFringe = IntRow("Бумага на руках", fringe, 0, 3);
            if (nextFringe != fringe)
            {
                Progress.D.wishNights = nextFringe == 0 ? 0 : nextFringe == 1 ? 1 : nextFringe == 2 ? 3 : 5;
                if (_g.fists) _g.fists.SetFringe(Progress.FringeStage);
                Progress.AddCandy(0);
            }
            if (EnabledButton("Маска сна: вкл / выкл", _g.Phase == Phase.Day && _g.echo))
            {
                _g.ToggleMaskForce();
                Progress.AddCandy(0);
            }
            if (EnabledButton("Закончить день → ночь", _g.Phase == Phase.Day && _g.cake))
            {
                _g.OnPinataHit(null);
                _g.AdminEndDay();
                Close();
            }
            if (EnabledButton("Лечь спать → желания", _g.Phase == Phase.Night && _g.stalker && _g.stalker.gameObject.activeSelf))
            {
                _g.AdminSleepNow();
                Close();
            }
            Section("Распад");
            int stage = Dread.Stage;
            int forced = IntRow(Dread.Override >= 0 ? "Стадия (вручную)" : "Стадия (по дням)", stage, 0, Dread.Max);
            if (forced != stage) Dread.Override = forced;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Стадия по прогрессу")) Dread.Override = -1;
            if (EnabledButton("Применить к двору", _g.unraveling && (_g.Phase == Phase.Day || _g.Phase == Phase.Morning)))
                _g.unraveling.Morning(Dread.Stage);
            GUILayout.EndHorizontal();
            GUILayout.Label($"Найдено вещей: {System.Convert.ToString(Progress.D.fragments, 2)}   Петель: {Progress.D.loops}");
            if (PsxLook.Instance)
            {
                bool psx = GUILayout.Toggle(PsxLook.Instance.On, "Приставочная картинка (дизеринг, низкое разрешение)");
                if (psx != PsxLook.Instance.On) PsxLook.Instance.On = psx;
            }
            if (EnabledButton("Последнее желание → финал сегодня ночью", !Progress.D.finaleQueued))
            {
                Progress.D.finaleQueued = true;
                Progress.D.wish[(int)WishKind.LastWish] = 1;
            }
            GUILayout.Space(4);
            if (!_restartConfirm)
            {
                if (GUILayout.Button("Перезапустить с нуля…")) _restartConfirm = true;
            }
            else
            {
                GUILayout.Label("Сбросить текущий прогресс и перезагрузить сцену?");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Сбросить")) { Close(); _g.AdminRestart(); }
                if (GUILayout.Button("Отмена")) _restartConfirm = false;
                GUILayout.EndHorizontal();
            }
        }

        void SetCandy(int n)
        {
            Progress.AddCandy(n - Progress.D.candy);
            _candyText = Progress.D.candy.ToString();
        }

        void DrawCombat()
        {
            var b = _g.balance;
            Section("Основные удары");
            b.punchInterval = FloatRow("КД (сек)", b.punchInterval, 0.15f, 2f, 0.01f, 2);
            b.punchReach = FloatRow("Дальность", b.punchReach, 0.5f, 5f, 0.05f);
            if (_g.fists)
            {
                var f = _g.fists;
                f.outTime = FloatRow("Вылет руки (с)", f.outTime, 0.04f, 0.6f, 0.01f, 2);
                f.backTime = FloatRow("Возврат руки (с)", f.backTime, 0.05f, 1.2f, 0.01f, 2);
                f.radius = FloatRow("Радиус попадания", f.radius, 0.05f, 0.8f, 0.01f, 2);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Инструмент (тест)");
                if(GUILayout.Button(f.batOverride<0?"Авто":f.batOverride==0?"Кулаки":"Дубинка"))
                    f.batOverride=f.batOverride<0?0:f.batOverride==0?1:-1;
                GUILayout.EndHorizontal();
                float realInterval = Mathf.Max(b.punchInterval, f.outTime + f.backTime + 0.03f);
                GUILayout.Label($"Фактический интервал не меньше {realInterval:0.00} сек");
            }
            b.baseHits = IntRow("База HP / ударов", b.baseHits, 1, 50);
            GUILayout.Label($"Урон сейчас: {_g.Damage:0.##}   Ударов на базовую ламу: {_g.HitsNeeded}");
            GUILayout.Label("База HP новой пиньяты применяется при её появлении.");

            Section("Ощущение попаданий");
            b.hitStop = FloatRow("Hit-stop", b.hitStop, 0f, 0.2f, 0.005f, 3);
            b.breakHitStop = FloatRow("Stop при сломе", b.breakHitStop, 0f, 0.4f, 0.01f, 2);
            b.hitShake = FloatRow("Shake при ударе", b.hitShake, 0f, 1f, 0.01f, 2);
            b.breakShake = FloatRow("Shake при сломе", b.breakShake, 0f, 2f, 0.05f);
            b.knockback = FloatRow("Отдача", b.knockback, 0f, 200f, 5f, 0);
            b.scrapsPerHit = IntRow("Обрывков за удар", b.scrapsPerHit, 0, 60);
            Section("Движение и сбор");
            b.walkSpeed = FloatRow("Скорость", b.walkSpeed, 0.5f, 12f, 0.1f);
            if (_g.player) { _g.player.moveAcceleration = FloatRow("Разгон", _g.player.moveAcceleration, 3f, 60f, 1f); _g.player.moveDeceleration = FloatRow("Торможение", _g.player.moveDeceleration, 3f, 80f, 1f); }
            if (_g.player) _g.player.lookSensitivity = FloatRow("Чувствительность", _g.player.lookSensitivity, 0.01f, 0.5f, 0.01f, 2);
            b.pickupRadius = FloatRow("Радиус сбора", b.pickupRadius, 0.1f, 10f, 0.1f);
            b.reachPerLevel = FloatRow("Бонус сбора / lvl", b.reachPerLevel, 0f, 2f, 0.05f, 2);
            b.autoPickupLevel = IntRow("Автосбор с lvl", b.autoPickupLevel, 1, 10);
        }

        void DrawStyle()
        {
            var style = WorldStyle.Instance;
            if (!style) { GUILayout.Label("World style unavailable"); return; }
            Section("World shader");
            GUILayout.Label("Flat / Soft / Toon / Painted (brushy cel shading)");
            int next = GUILayout.Toolbar(style.Mode, WorldStyle.Names, GUILayout.Height(33));
            if (next != style.Mode) style.SetMode(next);
            GUILayout.Label("Art shaders use no cast/received lighting shadows.");
            Section("Screen-space outline");
            bool outline = GUILayout.Toggle(style.Outline, "Enable outline");
            float width = FloatRow("Width (pixels)", style.OutlineWidth, 0.5f, 3f, 0.25f, 2);
            float strength = FloatRow("Opacity", style.OutlineStrength, 0f, 1f, 0.05f, 2);
            if (outline != style.Outline || width != style.OutlineWidth || strength != style.OutlineStrength)
                style.SetOutline(outline, width, strength);
            if (GUILayout.Button("Reset visual style")) style.ResetLook();
            GUILayout.Space(8);
            GUILayout.Label("Changes preview live, including while paused. Original returns stock materials.");
            DrawCameraLook();
        }
        void DrawCameraLook()
        {
            var look = CameraLook.Instance;
            if(!look) return;
            Section("Camera effects");
            int preset = GUILayout.Toolbar(look.Mode, CameraLook.Names, GUILayout.Height(33));
            if (preset != look.Mode) look.SetMode(preset);
            if (look.Mode == 0)
            {
                GUILayout.Label("Original camera and backdrop. Choose a preset to tune effects.");
                return;
            }
            float blur=FloatRow("Backdrop softness",look.Blur,0f,1.5f,.05f,2);
            bool dof=GUILayout.Toggle(look.DepthBlur, "Experimental depth of field");
            if(dof!=look.DepthBlur) look.SetDepthBlur(dof);
            float focus=FloatRow("Sharp range (m)",look.FocusDistance,2.5f,16f,.25f,2);
            float bloom=FloatRow("Bloom",look.BloomStrength,0f,1.6f,.05f,2);
            float vig=FloatRow("Vignette",look.VignetteStrength,0f,.65f,.05f,2);
            float grain=FloatRow("Grain",look.GrainStrength,0f,.5f,.025f,2);
            float chroma=FloatRow("Color fringe",look.Chromatic,0f,.25f,.025f,2);
            float lens=FloatRow("Lens distortion",look.Lens,-.25f,.25f,.025f,2);
            float backdrop=FloatRow("Even sky light",look.Backdrop,0f,1f,.05f,2);
            if(blur!=look.Blur||focus!=look.FocusDistance||bloom!=look.BloomStrength||
                vig!=look.VignetteStrength||grain!=look.GrainStrength||chroma!=look.Chromatic||
                lens!=look.Lens||backdrop!=look.Backdrop)
                look.SetValues(blur,focus,bloom,vig,grain,chroma,lens,backdrop);
            if(GUILayout.Button("Reset camera preset")) look.SetMode(look.Mode);
            GUILayout.Label("Effects fade into the original night look. Depth of field may blur world signs.");
        }
        void DrawWorld()
        {
            var b = _g.balance;
            Section("День и торт");
            int maxCandles = _g.cake ? Mathf.Max(1, _g.cake.candles.Count) : 12;
            b.startCandles = IntRow("Старт свечей", b.startCandles, 1, maxCandles);
            b.secondsPerCandle = FloatRow("Секунд / свечу", b.secondsPerCandle, 1f, 120f, 1f, 0);
            b.startTimerAfter = FloatRow("Старт таймера", b.startTimerAfter, 0f, 60f, 0.5f);
            int desired = Mathf.Min(_g.Candles, maxCandles);
            GUILayout.Label($"Следующий торт: {desired} свечей = {desired * b.secondsPerCandle:0.#} сек");
            if (EnabledButton("Применить сейчас (перезапуск таймера)", _g.cake && (_g.Phase == Phase.Day || _g.Phase == Phase.Morning)))
            {
                var cake = _g.cake;
                bool burning = cake.Burning;
                cake.Setup(_g.Candles, Progress.D.balloonGiven || Progress.Level(WishKind.Candle) > 0);
                if (burning) cake.StartBurning(b.secondsPerCandle);
            }
            if (_g.atmosphere)
            {
                float previous = _g.atmosphere.T;
                float light = FloatRow("Свет: день → ночь", previous, 0f, 1f, 0.01f, 2);
                if (!Mathf.Approximately(previous, light)) _g.atmosphere.Set(light);
            }

            Section("Пиньяты и экономика");
            b.candyPerPinata = IntRow("Конфет / пиньяту", b.candyPerPinata, 0, 250);
            b.respawnDelay = FloatRow("КД появления", b.respawnDelay, 0.05f, 10f, 0.05f, 2);
            b.bigPinataWeight = FloatRow("Большая: множитель", b.bigPinataWeight, 1f, 15f, 0.25f, 2);
            b.maxCandyObjects = IntRow("Лимит объектов", b.maxCandyObjects, 1, 80);
            b.rewardPerLevel = FloatRow("Бонус награды / lvl", b.rewardPerLevel, 0f, 2f, 0.05f, 2);

            Section("Маска и ночная лама");
            b.maskMultiplier = FloatRow("Маска: конфеты ×", b.maskMultiplier, 1f, 10f, 0.1f);
            b.echoSpeed = FloatRow("Скорость эха", b.echoSpeed, 1f, 30f, 0.5f);
            b.echoLife = FloatRow("Длина эха (сек)", b.echoLife, 0.2f, 10f, 0.1f);
            b.stepEchoDistance = FloatRow("Между эхом шагов", b.stepEchoDistance, 0.2f, 5f, 0.1f);
            b.stalkerDistance = FloatRow("Дистанция ламы", b.stalkerDistance, 0.5f, 8f, 0.1f);
            b.stalkerSpeed = FloatRow("Скорость ламы", b.stalkerSpeed, 0.1f, 10f, 0.1f);

            Section("Сброс настройки");
            if (GUILayout.Button("Вернуть параметры исходного Balance / Fists"))
            {
                if (_originalBalance && _runtimeBalance)
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(_originalBalance), _runtimeBalance);
                if (_originalFists)
                {
                    _originalFists.outTime = _originalOut;
                    _originalFists.backTime = _originalBack;
                    _originalFists.radius = _originalRadius;
                }
                if (_originalPlayer) { _originalPlayer.lookSensitivity = _originalLook; _originalPlayer.moveAcceleration = _originalAccel; _originalPlayer.moveDeceleration = _originalDecel; }
            }
        }

        static bool EnabledButton(string label, bool enabled)
        {
            bool old = GUI.enabled;
            GUI.enabled = old && enabled;
            bool pressed = GUILayout.Button(label);
            GUI.enabled = old;
            return enabled && pressed;
        }

        static int IntRow(string title, int value, int min, int max) =>
            Mathf.RoundToInt(FloatRow(title, value, min, max, 1f, 0));

        static float FloatRow(string title, float value, float min, float max, float step, int digits = 1)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(title, GUILayout.Width(142));
            float clamped = Mathf.Clamp(value, min, max);
            float slide = GUILayout.HorizontalSlider(clamped, min, max, GUILayout.MinWidth(55), GUILayout.ExpandWidth(true));
            float next = value;
            if (!Mathf.Approximately(slide, clamped))
                next = Mathf.Clamp(Mathf.Round(slide / step) * step, min, max);
            GUILayout.Label(next.ToString("F" + digits), GUILayout.Width(48));
            if (GUILayout.Button("−", GUILayout.Width(27))) next = Mathf.Clamp(next - step, min, max);
            if (GUILayout.Button("+", GUILayout.Width(27))) next = Mathf.Clamp(next + step, min, max);
            GUILayout.EndHorizontal();
            return next;
        }

        static string WishName(WishKind kind) => kind switch
        {
            WishKind.Candle => "Свечи",
            WishKind.Strength => "Сила",
            WishKind.Reward => "Награда",
            WishKind.Reach => "Радиус сбора",
            WishKind.YardRight => "Правый двор",
            WishKind.Arch => "Арка",
            WishKind.SleepMask => "Маска сна",
            WishKind.LastWish => "Последнее желание",
            _ => kind.ToString()
        };
    }
}

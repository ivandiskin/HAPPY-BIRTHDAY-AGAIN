using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HBA.EditorTools
{
    /// <summary>Съёмка трейлера: игра идёт покадрово, режиссёр ведёт камеру и удары, каждый кадр пишется в Recordings/trailer/ИМЯ.
    /// Рядом лежит sounds.tsv: какой звук игры, на какой секунде, с какой громкостью и стороны. Дорожку сводит отдельный скрипт.</summary>
    [InitializeOnLoad]
    public static class TrailerShoot
    {
        const string Key = "hba_trailer";
        public const string All = "01,02,03,04,05,06,07,08,09,10,11";
        public const string Root = "Recordings/trailer";
        /// <summary>Второй трейлер (TrailerCine.cs): те же приёмы плюс пролёты.</summary>
        public const string Cine = "21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36";
        /// <summary>Третий трейлер (TrailerThird.cs): новые сцены, остальное взято из второго.</summary>
        public const string Third = "41,42,43,44,45,46,47,48";
        public static int Height { get => SessionState.GetInt(Key + "_h", 720); private set => SessionState.SetInt(Key + "_h", value); }

        static TrailerShoot()
        {
            if (Order != "") Progress.UseTestSave();
            EditorApplication.playModeStateChanged += s =>
            {
                if (Order == "") return;
                if (s == PlayModeStateChange.EnteredPlayMode) new GameObject("TrailerDirector").AddComponent<TrailerDirector>();
                if (s == PlayModeStateChange.EnteredEditMode)
                {
                    Order = "";
                    Progress.DeleteTestSave();
                    Progress.UseMainSave();
                }
            };
        }

        public static string Order { get => SessionState.GetString(Key, ""); private set => SessionState.SetString(Key, value); }
        public static int Fps { get => SessionState.GetInt(Key + "_fps", 30); private set => SessionState.SetInt(Key + "_fps", value); }

        [MenuItem("HBA/Трейлер/Снять черновик 1")] static void MenuAll() => Run(All);
        [MenuItem("HBA/Трейлер/Снять синематик")] static void MenuCine() => Run(Cine, 60, 1080);
        [MenuItem("HBA/Трейлер/Снять третий трейлер")] static void MenuThird() => Run(Third, 60, 1080);

        public static void Run(string shots, int fps = 30, int height = 720)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Order = shots;
            Fps = fps;
            Height = height;
            Progress.UseTestSave();
            EditorApplication.isPlaying = true;
        }
    }

    [DefaultExecutionOrder(30000)]
    public partial class TrailerDirector : MonoBehaviour
    {
        Game g;
        PlayerMotor p;
        int _fps, _frame;
        bool _rec, _subs;
        string _dir;
        readonly StringBuilder _sounds = new();
        float _yaw, _pitch;
        Vector3 _pos;

        float Dt => 1f / _fps;

        // ---------------- запись ----------------

        void Awake()
        {
            Progress.UseTestSave();
            Game.SkipTitle = true;
            _fps = TrailerShoot.Fps;
            // Надписи растрируются под размер окна Game: на съёмку оно должно быть в размер кадра.
            var view = GameView();
            _viewSize = view ? (int)_viewIndex.GetValue(view) : -1;
            PlayModeWindow.SetCustomRenderingResolution((uint)(TrailerShoot.Height * 16 / 9), (uint)TrailerShoot.Height, "Трейлер");
        }

        int _viewSize = -1;
        static PropertyInfo _viewIndex;
        static EditorWindow GameView()
        {
            var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            _viewIndex = type?.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (_viewIndex == null) return null;
            var all = Resources.FindObjectsOfTypeAll(type);
            return all.Length > 0 ? (EditorWindow)all[0] : null;
        }

        void OnDestroy()
        {
            var view = GameView();
            if (view && _viewSize >= 0) _viewIndex.SetValue(view, _viewSize);
            Time.captureDeltaTime = 0f;
            Sfx.Journal = null;
        }

        IEnumerator Start()
        {
            while (Game.I == null || Game.I.Hud == null) yield return null;
            g = Game.I;
            p = g.player;
            p.BotDriven = true;
            g.balance = Instantiate(g.balance); // сцены подкручивают числа, ассет не трогаем
            _balance = Instantiate(g.balance);
            Time.captureDeltaTime = Dt;
            Sfx.Journal = Note;
            foreach (var shot in TrailerShoot.Order.Split(','))
            {
                var m = GetType().GetMethod("Shot" + shot, BindingFlags.Instance | BindingFlags.NonPublic);
                if (m == null) { Debug.LogError("[TRAILER] нет сцены " + shot); continue; }
                Random.InitState(1000 + int.Parse(shot));
                _dir = TrailerShoot.Root + "/" + shot;
                if (Directory.Exists(_dir)) foreach (var f in Directory.GetFiles(_dir, "f_*.jpg")) File.Delete(f);
                Directory.CreateDirectory(_dir);
                _frame = 0;
                _sounds.Clear();
                yield return (IEnumerator)m.Invoke(this, null);
                _rec = false;
                File.WriteAllText(_dir + "/sounds.tsv", _sounds.ToString());
                Debug.Log($"[TRAILER] сцена {shot}: {_frame} кадров, {_frame / (float)_fps:0.00} с");
            }
            EditorApplication.isPlaying = false;
        }

        void Note(AudioClip clip, Vector3 pos, float delay, float volume, float pitch, float spatial)
        {
            if (!_rec) return;
            var ear = p.cam.transform;
            Vector3 to = pos - ear.position;
            float d = to.magnitude;
            float far = Mathf.Clamp01(1f - (d - 2f) / 28f);
            float gain = volume * Mathf.Lerp(1f, far, spatial);
            float pan = d > 0.05f ? Vector3.Dot(to / d, ear.right) * spatial : 0f;
            string file = AssetDatabase.GetAssetPath(clip);
            _sounds.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.0000}\t{1}\t{2:0.000}\t{3:0.000}\t{4:0.000}",
                _frame * Dt + Mathf.Max(0f, delay), string.IsNullOrEmpty(file) ? clip.name : file, gain, pitch, pan));
        }

        void LateUpdate()
        {
            if (!g || !g.Hud) return;
            // Подсказки «[E] …» в кадре не нужны, строки снизу — только где их просит сцена.
            if (Get(g.Hud, "_prompt") is Text prompt) prompt.transform.parent.gameObject.SetActive(_prompts);
            if (Get(g.Hud, "_subtitle") is Text sub) sub.enabled = _subs;
            PlaceFly();
            if (!_rec) return;
            var tex = BotPlaytest.Grab(TrailerShoot.Height * 16 / 9, TrailerShoot.Height);
            if (tex)
            {
                File.WriteAllBytes($"{_dir}/f_{_frame:0000}.jpg", tex.EncodeToJPG(94));
                DestroyImmediate(tex);
            }
            _frame++;
        }

        // ---------------- помощники ----------------

        static FieldInfo Field(object o, string name)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null) return f;
            }
            return null;
        }
        static object Get(object o, string name) => Field(o, name)?.GetValue(o);
        static void Put(object o, string name, object v) => Field(o, name).SetValue(o, v);
        static IEnumerator Part(object o, string name) =>
            (IEnumerator)o.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(o, null);

        static void Lvl(WishKind k, int level) => Progress.D.wish[(int)k] = level;

        /// <summary>Чистый день с нужным прогрессом. Игра после этого сама фазы не меняет.</summary>
        IEnumerator NewDay(System.Action setup = null)
        {
            _rec = _subs = _prompts = _flying = false;
            Tune();
            Progress.Reset();
            setup?.Invoke();
            g.AdminGoTo(1);
            g.HudHidden = true;
            while (g.Phase != Phase.Day) yield return null;
            g.StopAllCoroutines();
            g.Hud.Abort();
            g.Hud.SetFade(0f);
            p.Frozen = true;
            p.BotMove = Vector2.zero;
            _subs = false;
            // Обучающая подсказка над тортом в трейлере лишняя.
            foreach (var h in FindObjectsByType<CakeTimeHint>(FindObjectsSortMode.None))
            {
                h.enabled = false;
                if (Get(h, "_canvas") is Canvas c) c.enabled = false;
            }
            yield return Wait(0.3f);
        }

        IEnumerator Wait(float seconds)
        {
            _rec = false;
            for (int i = Mathf.RoundToInt(seconds * _fps); i > 0; i--) yield return null;
        }

        /// <summary>Записать seconds секунд; act получает время от начала куска.</summary>
        IEnumerator Roll(float seconds, System.Action<float> act)
        {
            int n = Mathf.RoundToInt(seconds * _fps);
            for (int i = 0; i < n; i++)
            {
                act(i * Dt);
                _rec = true;
                yield return null;
            }
            _rec = false;
        }

        bool At(float t, float when) => t >= when - 1e-4f && t - Dt < when - 1e-4f;
        /// <summary>Удар, чей контакт придётся на долю when.</summary>
        bool Hit(float t, float when, float lead = 0.1f)
        {
            bool first = At(t, when - lead);
            if (first) _asked = Time.time;
            // Рука могла ещё не вернуться: просим каждый кадр, пока удар не принят.
            if (first || (t > when - lead && t < when + 0.05f && (float)Get(g.fists, "_last") < _asked)) g.fists.RequestPunch();
            return first;
        }
        float _asked;

        struct Key
        {
            public float t, h;
            public Vector3 pos, look;
            public Key(float t, float x, float z, Vector3 look, float h = 1.6f) { this.t = t; pos = new Vector3(x, 0, z); this.look = look; this.h = h; }
        }
        static Vector3 V(float x, float y, float z) => new(x, y, z);

        /// <summary>Плавный проезд по ключам: место, точка взгляда, высота глаз. Сверху чуть дыхания руки.</summary>
        void Cam(float t, float shaky, params Key[] k)
        {
            int i = 0;
            while (i < k.Length - 2 && t > k[i + 1].t) i++;
            Key a = k[i], b = k.Length > 1 ? k[i + 1] : k[i];
            float s = k.Length > 1 ? Mathf.Clamp01((t - a.t) / Mathf.Max(1e-3f, b.t - a.t)) : 0f;
            s = s * s * (3f - 2f * s);
            p.Frozen = true;
            p.HeadHeight = Mathf.Lerp(a.h, b.h, s) + Mathf.Sin(t * 2.1f) * 0.008f * shaky;
            p.SetPose(Vector3.Lerp(a.pos, b.pos, s), p.Yaw, p.Pitch);
            p.LookAt(Vector3.Lerp(a.look, b.look, s));
            p.SetLook(p.Yaw + (Mathf.PerlinNoise(t * 0.9f, 3.1f) - 0.5f) * 1.6f * shaky, p.Pitch + (Mathf.PerlinNoise(7.7f, t * 1.1f) - 0.5f) * 1.2f * shaky);
        }

        /// <summary>Идти ногами игры к точке и плавно вести взгляд.</summary>
        void Walk(Vector3 to, Vector3 look, float pace = 1f, float turn = 5f)
        {
            p.Frozen = false;
            Vector3 d = Vector3.ProjectOnPlane(to - p.transform.position, Vector3.up);
            Vector3 l = p.transform.InverseTransformDirection(d);
            p.BotMove = d.magnitude < 0.12f ? Vector2.zero : new Vector2(l.x, l.z).normalized * Mathf.Min(pace, d.magnitude * 2f);
            Gaze(look, turn);
        }

        void Gaze(Vector3 look, float turn = 5f)
        {
            Vector3 d = look - p.cam.transform.position;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            float k = 1f - Mathf.Exp(-turn * Dt);
            p.SetLook(Mathf.LerpAngle(p.Yaw, yaw, k), Mathf.Lerp(p.Pitch, pitch, k));
        }

        void Stand(float x, float z, Vector3 look)
        {
            p.HeadHeight = p.standHeight;
            p.SetPose(V(x, 0, z), p.Yaw, 0);
            p.LookAt(look);
        }

        static void Hp(Pinata pin, float hp) => typeof(Pinata).GetProperty("Hp").GetSetMethod(true).Invoke(pin, new object[] { hp });
        /// <summary>k-й удар из n: на последнем пиньята лопается, до него не раньше.</summary>
        static void Plan(Pinata pin, int k, int n) => Hp(pin, k >= n ? 0.001f : pin.MaxHp * (1f - (k - 1f) / n) + 0.001f);
        Pinata Pin(int i) => g.spots.spots[i].pinata;

        static T Near<T>(float x, float z, string name = null) where T : Component
        {
            T best = null;
            float bd = 1.2f;
            foreach (var c in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                float d = Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), new Vector2(x, z));
                if (d < bd && (name == null || c.name == name)) { best = c; bd = d; }
            }
            return best;
        }
        static void Toughness(Breakable b, int hits) { b.hits = hits; b.Restore(); }

        // ---------------- сцены (время в комментариях — по раскадровке) ----------------

        /// <summary>0–4. Утро: торт, мама машет, пиньята.</summary>
        IEnumerator Shot01()
        {
            yield return NewDay();
            g.mom.Waving = true;
            g.fists.Show(false);
            yield return Wait(1f);
            _subs = true;
            yield return Roll(4f, t =>
            {
                if (At(t, 1.0f)) g.mom.Say("С днём рождения, солнышко!", 2.4f);
                if (At(t, 2.6f)) g.fists.Show(true);
                Cam(t, 1f,
                    new Key(0f, -2.3f, 0.5f, V(-3.5f, 1.15f, 2.4f)),
                    new Key(0.7f, -2.2f, 0.5f, V(-3.4f, 1.15f, 2.5f)),
                    new Key(1.7f, -1.4f, 0.8f, V(-1.0f, 1.35f, 4f)),
                    new Key(2.5f, -1.0f, 0.9f, V(-0.8f, 1.35f, 4f)),
                    new Key(3.5f, 0.3f, 1.4f, V(0.5f, 1.3f, 3f)),
                    new Key(4f, 0.45f, 1.55f, V(0.5f, 1.3f, 3f)));
            });
        }

        /// <summary>4–12. Кулаки в такт, конфеты сами собираются, стена пока не поддаётся.</summary>
        IEnumerator Shot02()
        {
            yield return NewDay(() => { Lvl(WishKind.Reward, 3); Lvl(WishKind.Reach, 2); Lvl(WishKind.Speed, 2); });
            var pin = Pin(0);
            Stand(0.5f, 1.65f, pin.Center);
            yield return Wait(0.4f);
            g.HudHidden = false;
            int k = 0;
            yield return Roll(3f, t =>
            {
                Gaze(pin.Hanging ? pin.Center : V(0.5f, 1.2f, 3f), 4f);
                for (int i = 0; i < 5; i++) if (Hit(t, 0.5f + 0.5f * i)) Plan(pin, ++k, 5);
            });

            // 7–9: пробежка по лужайке с рассыпанными конфетами
            yield return NewDay(() => { Lvl(WishKind.Reward, 3); });
            Stand(4.4f, 0.9f, V(0f, 0.5f, 1.2f));
            for (int i = 0; i < 5; i++) g.candy.Burst(V(2.2f - 0.95f * i, 0.5f, 0.95f + 0.25f * (i % 2)), 6, 4, 1.1f, Vector3.zero);
            yield return Wait(1.3f);
            g.HudHidden = false;
            yield return Roll(2f, t => Walk(V(-1.6f, 0, 1.05f), V(-3.2f, 0.75f, 1.7f), 0.6f, 2.5f));

            // 9–10.5: другой угол, короткая серия
            yield return NewDay(() => { Lvl(WishKind.Reward, 5); Lvl(WishKind.Reach, 3); Lvl(WishKind.Speed, 2); });
            pin = Pin(0);
            Stand(1.75f, 3.5f, pin.Center);
            yield return Wait(0.4f);
            g.HudHidden = false;
            k = 0;
            yield return Roll(1.5f, t =>
            {
                Gaze(pin.Hanging ? pin.Center : V(0.3f, 0.7f, 2.9f), 5f);
                for (int i = 0; i < 2; i++) if (Hit(t, 0.5f + 0.5f * i)) Plan(pin, ++k, 2);
            });

            // 10.5–12: стена только пружинит
            yield return NewDay(() => Lvl(WishKind.Speed, 2));
            Stand(3.95f, 2.0f, V(5.2f, 1.45f, 2.0f));
            yield return Wait(0.4f);
            _subs = true;
            yield return Roll(1.5f, t =>
            {
                Gaze(V(5.2f, 1.45f, 2.05f), 3f);
                Hit(t, 0.5f); Hit(t, 1.0f);
            });
        }

        /// <summary>12–17. Яркое дерево желаний.</summary>
        IEnumerator Shot03()
        {
            yield return NewDay(() => { Progress.D.candy = 420; Lvl(WishKind.Reward, 1); Lvl(WishKind.Speed, 1); });
            g.SetPhase(Phase.Wishing);
            g.Wishes.Open();
            yield return Wait(0.6f);
            WishData W(WishKind k) { foreach (var w in g.wishes) if (w && w.kind == k) return w; return null; }
            void Pick(WishKind k) { Put(g.Wishes, "_hover", W(k)); Part0(g.Wishes, "Refresh"); }
            yield return Roll(5f, t =>
            {
                if (At(t, 0.4f)) Pick(WishKind.Strength);
                if (At(t, 1.0f)) g.Wishes.TryBuy(W(WishKind.Strength));
                if (At(t, 1.6f)) Pick(WishKind.Reach);
                if (At(t, 2.0f)) g.Wishes.TryBuy(W(WishKind.Reach));
                if (At(t, 2.6f)) Pick(WishKind.Speed);
                if (At(t, 3.0f)) g.Wishes.TryBuy(W(WishKind.Speed));
                if (At(t, 3.4f)) Pick(WishKind.Strength);
                if (At(t, 4.0f)) g.Wishes.TryBuy(W(WishKind.Strength));
            });
            g.Wishes.Close();
        }
        static void Part0(object o, string name) => o.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(o, null);

        /// <summary>17–24. Та же стена: трещины, обвал, новый двор.</summary>
        IEnumerator Shot04()
        {
            yield return NewDay(() => { Lvl(WishKind.Strength, 3); Lvl(WishKind.Speed, 2); });
            Stand(3.95f, 2.0f, V(5.2f, 1.45f, 2.0f));
            yield return Wait(0.4f);
            int k = 0;
            yield return Roll(7f, t =>
            {
                for (int i = 0; i < 4; i++) if (Hit(t, 0.5f + 0.5f * i)) Progress.D.wallHits[0] = 3 * ++k - 1;
                if (t < 3.4f) Gaze(V(5.2f, 1.45f, 2.05f), 3f);
                else if (t < 5.2f) Walk(V(6.9f, 0, 1.6f), V(11.5f, 1.1f, 1.4f), 0.75f, 2.2f);
                else Walk(V(8.0f, 0, 0.9f), V(12.5f, 1.5f, -2.5f), 0.45f, 1.6f);
            });
        }

        void OpenYards(int walls)
        {
            Progress.D.walls = walls;
            if ((walls & 1) != 0) Lvl(WishKind.YardRight, 1);
            if ((walls & 2) != 0) Lvl(WishKind.Arch, 1);
        }

        /// <summary>24–30. Барбекю: шары, стол, гриль, дуделка.</summary>
        IEnumerator Shot05()
        {
            yield return NewDay(() => { OpenYards(1); Lvl(WishKind.Strength, 3); Lvl(WishKind.Speed, 2); });
            Stand(8.15f, -2.45f, V(8.15f, 1.35f, -3.7f));
            yield return Wait(0.4f);
            yield return Roll(1.5f, t =>
            {
                Gaze(t < 0.6f ? V(8.1f, 1.35f, -3.6f) : t < 1.1f ? V(8.5f, 1.35f, -3.8f) : V(7.8f, 1.35f, -3.8f), 14f);
                Hit(t, 0.5f); Hit(t, 1.0f);
            });

            Toughness(Near<Breakable>(11.8f, 1.5f, "PicnicTable"), 1);
            Stand(10.3f, 0.9f, V(11.6f, 0.85f, 1.35f));
            yield return Wait(0.3f);
            yield return Roll(1.5f, t => { Gaze(V(11.6f, 0.8f, 1.4f), 4f); Hit(t, 0.5f); });

            yield return NewDay(() => { OpenYards(1); Lvl(WishKind.Strength, 3); Lvl(WishKind.Speed, 2); });

            Toughness(Near<Breakable>(14.1f, 3.5f, "Grill"), 1);
            Stand(13.0f, 2.6f, V(14.0f, 0.95f, 3.45f));
            yield return Wait(0.3f);
            yield return Roll(1.5f, t => { Gaze(V(14.0f, 0.95f, 3.45f), 4f); Hit(t, 0.5f); });

            yield return NewDay(() => OpenYards(1));
            var horn = PartyHorn.I.transform.position;
            g.fists.Show(false);
            yield return Wait(0.5f);
            yield return Roll(1.5f, t =>
            {
                if (At(t, 0.45f)) PartyHorn.I.Interact();
                if (At(t, 1.0f)) PartyHorn.TryToot();
                Cam(t, 0.5f,
                    new Key(0f, horn.x - 0.75f, horn.z - 0.75f, horn, 1.45f),
                    new Key(0.45f, horn.x - 0.65f, horn.z - 0.65f, horn, 1.4f),
                    new Key(0.95f, horn.x - 0.9f, horn.z - 0.9f, V(12.4f, 1.6f, -1.8f)),
                    new Key(1.5f, horn.x - 0.95f, horn.z - 0.95f, V(12.4f, 1.6f, -1.8f)));
            });
        }

        void Knock(ShedSecret shed) { Put(shed, "_toots", 0); Put(shed, "_knocksLeft", 1); Put(shed, "_knockIn", -1f); }

        /// <summary>30–36. Три раза подудел — из сарая три раза стукнули.</summary>
        IEnumerator Shot06()
        {
            yield return NewDay(() => { Progress.D.horn = true; });
            var shed = FindFirstObjectByType<ShedSecret>(FindObjectsInactive.Include);
            Stand(-3.3f, -1.2f, V(0.3f, 1.6f, 3.2f));
            g.fists.Show(false);
            yield return Wait(0.5f);
            yield return Roll(6f, t =>
            {
                Put(shed, "_toots", 0);
                Put(shed, "_knockIn", 99f);
                for (int i = 0; i < 3; i++)
                {
                    if (At(t, 0.5f + 0.5f * i)) PartyHorn.TryToot();
                    if (At(t, 2.0f + 0.5f * i) || At(t, 4.5f + 0.5f * i)) Knock(shed);
                }
                if (t < 2.5f) Gaze(V(0.3f, 1.6f, 3.2f), 2f);
                else if (t < 3.8f) Gaze(V(-3.6f, 1.1f, -4.1f), 3.2f);
                else Walk(V(-3.6f, 0, -2.75f), V(-3.6f, 1.05f, -4.1f), 0.42f, 3f);
            });
        }

        /// <summary>36–41. Замок падает, дверь, игрушки под лампочкой, бита.</summary>
        IEnumerator Shot07()
        {
            yield return NewDay(() => { Progress.D.horn = true; });
            g.fists.Show(false);
            var shed = FindFirstObjectByType<ShedSecret>(FindObjectsInactive.Include);
            var bat = FindFirstObjectByType<BatPickup>(FindObjectsInactive.Include);
            Vector3 l = shed.padlock.position;
            shed.StartCoroutine(Part(shed, "OpenUp"));
            Cam(0, 0, new Key(0, l.x + 0.12f, l.z + 0.85f, l, l.y + 0.12f));
            yield return Wait(0.9f);
            yield return Roll(1f, t => Cam(t, 0.5f,
                new Key(0f, l.x + 0.12f, l.z + 0.85f, l, l.y + 0.12f),
                new Key(1f, l.x + 0.12f, l.z + 0.95f, l + V(0, -0.45f, 0.1f), l.y + 0.12f)));
            yield return Wait(0.2f);
            yield return Roll(2.5f, t => Cam(t, 0.6f,
                new Key(0f, -3.7f, -1.9f, V(-4.2f, 1.0f, -4.8f)),
                new Key(2.5f, -4.1f, -3.1f, V(-4.36f, 0.75f, -4.9f))));
            yield return Wait(0.3f);
            Vector3 b = bat ? bat.transform.position : V(-4.4f, 0.4f, -4.6f);
            yield return Roll(1.5f, t =>
            {
                if (At(t, 0.8f) && bat) { bat.Interact(); g.fists.Show(true); }
                Cam(t, 0.4f,
                    new Key(0f, -4.2f, -3.45f, V(-4.5f, 0.65f, -5f), 1.35f),
                    new Key(0.8f, -4.2f, -3.65f, Vector3.Lerp(V(-4.5f, 0.6f, -5f), b, 0.45f), 1.3f),
                    new Key(1.5f, -4.2f, -3.6f, V(-4.4f, 0.8f, -5f), 1.4f));
            });
        }

        /// <summary>41–47. Снова весело, но не совсем: бита, вторая стена, качели сами по себе, мама ближе.</summary>
        IEnumerator Shot08()
        {
            void Setup() { OpenYards(1); Lvl(WishKind.Bat, 1); Lvl(WishKind.Strength, 3); Lvl(WishKind.Speed, 2); Lvl(WishKind.Reward, 5); Lvl(WishKind.Reach, 3); }
            const float lead = 0.14f;
            yield return NewDay(Setup);
            // Мама — сразу за пиньятой, не машет.
            g.mom.Waving = false;
            g.mom.transform.SetPositionAndRotation(V(0.75f, 0, 4.35f), Quaternion.Euler(0, 185, 0));
            var pin = Pin(0);
            Stand(0.5f, 1.45f, pin.Center);
            yield return Wait(0.5f);
            int k;
            yield return Roll(1.5f, t =>
            {
                Gaze(t < 0.6f ? pin.Center : V(0.7f, 1.35f, 4.3f), 4f);
                if (Hit(t, 0.5f, lead)) Plan(pin, 1, 1);
            });

            // Стена уже в трещинах от прошлых ударов: хватает одного.
            yield return NewDay(() => { Setup(); Progress.D.wallHits[1] = 9; Progress.D.wallAt[2] = 0.05f; Progress.D.wallAt[3] = 1.45f; });
            Stand(10.5f, 4.75f, V(10.5f, 1.45f, 6.1f));
            yield return Wait(0.4f);
            yield return Roll(2f, t =>
            {
                if (Hit(t, 0.5f, lead)) Progress.D.wallHits[1] = 11;
                if (t < 1.3f) Gaze(V(10.5f, 1.4f, 6.1f), 3f);
                else Walk(V(10.5f, 0, 6.6f), V(10.3f, 1.5f, 12f), 0.6f, 2f);
            });

            yield return NewDay(() => { Setup(); OpenYards(3); });
            g.fists.Show(false);
            foreach (var s in FindObjectsByType<Springy>(FindObjectsSortMode.None))
                if (s.name.StartsWith("Seat")) s.idleDay = 24f;
            g.mom.Waving = false;
            g.mom.transform.SetPositionAndRotation(V(5.5f, 0, 13.05f), Quaternion.LookRotation(Vector3.right));
            yield return Wait(1.2f);
            yield return Roll(1f, t => Cam(t, 0.6f,
                new Key(0f, 9.9f, 13.0f, V(6.0f, 1.35f, 13.0f)),
                new Key(1f, 9.3f, 13.0f, V(6.0f, 1.35f, 13.0f))));

            g.fists.Show(true);
            foreach (var s in g.spots.spots) if (s.big) pin = s.pinata;
            Stand(10.5f, 11.4f, pin.Center);
            yield return Wait(0.5f);
            k = 0;
            yield return Roll(1.5f, t =>
            {
                Gaze(pin.Hanging ? pin.Center : V(10.5f, 1.2f, 13.2f), 4f);
                for (int i = 0; i < 2; i++) if (Hit(t, 0.5f + 0.5f * i, lead)) Plan(pin, ++k, 2);
            });
        }

        /// <summary>47–53. Свеча гаснет, ночь, руки, сверху спускается лама и щёлкает свет.</summary>
        IEnumerator Shot09()
        {
            yield return NewDay();
            g.fists.Show(false);
            Vector3 c = g.cake.transform.position;
            Vector3 flame = V(c.x, 1.3f, c.z);
            foreach (var cd in g.cake.candles) if (cd.flame && cd.flame.gameObject.activeInHierarchy) flame = cd.flame.position;
            yield return Wait(0.5f);
            yield return Roll(1f, t =>
            {
                if (At(t, 0.5f)) { g.cake.Extinguish(); StartCoroutine(g.atmosphere.Fade(0.6f, 0.5f)); }
                Cam(t, 0.3f, new Key(0f, flame.x + 0.75f, flame.z - 0.85f, flame, flame.y + 0.15f), new Key(1f, flame.x + 0.65f, flame.z - 0.72f, flame, flame.y + 0.12f));
            });

            // Только для видео: ночь светлее, чем в игре. После выхода из Play всё возвращается.
            var a = g.atmosphere;
            a.topNightIntensity = 0.42f;
            a.topNight = new Color(0.45f, 0.55f, 1f);
            a.ambSkyNight *= 3.4f; a.ambEqNight *= 3.4f; a.ambGroundNight *= 3.4f;
            void Night(float k) { a.Set(k); if (a.nightVolume) a.nightVolume.weight = Mathf.Min(a.nightVolume.weight, 0.42f); RenderSettings.fogDensity = Mathf.Min(RenderSettings.fogDensity, 0.02f); }
            g.SetPhase(Phase.Night);
            g.spots.EndDay();
            g.mom.BedMode(g.house.momSpot, g.house.momLookAt);
            yield return Wait(1.2f);
            Night(0.6f);
            g.fists.Show(true);
            Cam(0, 0, new Key(0, 0.5f, 0.55f, V(0.5f, 0.75f, 2.0f)));
            yield return Wait(0.4f);
            yield return Roll(5f, t =>
            {
                if (At(t, 0.4f)) g.stalker.Show(p, g.spots);
                Night(Mathf.Lerp(0.6f, 1f, t / 1.2f));
                Cam(t, 1f,
                    new Key(0f, 0.5f, 0.55f, V(0.5f, 0.75f, 2.0f)),
                    new Key(0.8f, 0.5f, 0.55f, V(0.45f, 0.85f, 2.1f)),
                    new Key(1.5f, 0.5f, 0.55f, V(0.5f, 2.9f, 3f)),
                    new Key(2.5f, 0.5f, 0.6f, V(0.5f, 2.0f, 3f)),
                    new Key(3.8f, 0.5f, 0.85f, V(0.5f, 1.95f, 3f)),
                    new Key(5f, 0.5f, 1.25f, V(0.5f, 1.85f, 3f)));
            });
        }

        /// <summary>53–58. Нарисованное небо, лестница, чёрная дверь; вдали на секунду кто-то стоит.</summary>
        IEnumerator Shot10()
        {
            yield return NewDay(() => { OpenYards(7); });
            g.fists.Show(false);
            var room = FindFirstObjectByType<SkyRoom>(FindObjectsInactive.Include);
            Put(room, "_figureShown", true);
            room.figure.Hide();
            Cam(0, 0, new Key(0, 10.5f, 20.6f, V(10.5f, 2.6f, 32f)));
            yield return Wait(0.6f);
            yield return Roll(5f, t =>
            {
                if (At(t, 1.9f)) room.figure.Glimpse(room.figureSpot.position, p.transform.position, false, 1f, 60f);
                if (At(t, 3.3f)) room.figure.Hide();
                if (At(t, 4.0f)) { Put(room, "_creaked", true); Sfx.Play(g.sfx.creak, room.doorPoint.position + Vector3.up, 0.8f, 0.62f, 0.02f); }
                Cam(t, 0.6f,
                    new Key(0f, 10.5f, 20.6f, V(10.5f, 2.6f, 32f)),
                    new Key(1.6f, 10.5f, 21.6f, V(10.7f, 2.8f, 32f)),
                    new Key(2.6f, 10.5f, 22.1f, V(13.6f, 2.6f, 38f)),
                    new Key(3.4f, 10.5f, 22.4f, V(13.6f, 2.6f, 38f)),
                    new Key(5f, 10.5f, 23.4f, V(10.6f, 3.6f, 32.4f)));
            });
        }

        /// <summary>58–61. Чёрный экран, мамин голос строкой, название.</summary>
        IEnumerator Shot11()
        {
            yield return NewDay();
            g.fists.Show(false);
            g.Hud.SetFade(1f);
            var canvas = (Canvas)Get(g.Hud, "_canvas");
            var title = Ui.Label(canvas.transform, "HAPPY BIRTHDAY\nAGAIN", 128, TextAnchor.MiddleCenter, new Color(1f, 0.45f, 0.62f));
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            title.rectTransform.anchoredPosition = new Vector2(0, 20);
            title.rectTransform.sizeDelta = new Vector2(1700, 420);
            title.lineSpacing = 0.8f;
            title.gameObject.SetActive(false);
            var voice = Ui.Label(canvas.transform, "<color=#ffb3c7>Мама:</color> С днём рождения!", 54, TextAnchor.MiddleCenter, new Color(1f, 0.96f, 0.88f));
            voice.rectTransform.anchorMin = voice.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            voice.rectTransform.anchoredPosition = new Vector2(0, 0);
            voice.rectTransform.sizeDelta = new Vector2(1600, 120);
            voice.transform.SetAsLastSibling();
            voice.gameObject.SetActive(false);
            yield return Roll(3.5f, t =>
            {
                g.Hud.SetFade(1f);
                if (At(t, 0.4f)) voice.gameObject.SetActive(true);
                if (At(t, 1.5f)) { voice.gameObject.SetActive(false); title.gameObject.SetActive(true); title.transform.SetAsLastSibling(); }
            });
            Destroy(title.gameObject);
            Destroy(voice.gameObject);
        }
    }
}

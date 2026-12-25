using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HBA
{
    /// <summary>Режиссёр распада. Каждое утро раскладывает двор для стадии <see cref="Dread.Stage"/>:
    /// что сдвинулось, что появилось, какого цвета туман. Днём запускает события стадии
    /// (силуэт вдалеке, моргающий свет, глаз в потолке, остановка мира, день «маленького роста»).
    /// Ночью меняет зеркало. Ничего не объясняет.</summary>
    public class Unraveling : MonoBehaviour
    {
        [Header("Сцена")]
        public TallFigure figure;
        public MemoryObject[] memories;
        [Tooltip("Стол с пустыми стульями и колпаками: гости, которые не пришли (стадия 3+).")]
        public GameObject guestTable;
        [Tooltip("Малярный скотч по углам стен: двор склеен (стадия 2+).")]
        public GameObject[] tape;
        [Tooltip("Отклеившаяся роспись, под ней картон (стадия 5+).")]
        public GameObject[] peel;
        [Tooltip("Сдувшийся шар на месте красного (стадия 3+).")]
        public GameObject balloonDeflated;
        public Transform[] glimpseSpots;
        [Tooltip("Где он стоит весь день на последних стадиях (под деревом, за ламой).")]
        public Transform watchSpot;
        [Header("Глаз в потолке")]
        [Tooltip("Обычный потолок сцены. Со стадии 4 вместо него — потолок с люком.")]
        public GameObject ceilingWhole;
        public GameObject ceilingHoled;
        public Transform eye, eyeBall, eyeLidUp, eyeLidDown;

        Game _g;
        int _stage;
        bool _silenceDone, _smallDay, _eyeOpen;
        float _eyeOpenAmount;
        Quaternion _lidUpRest, _lidDownRest;
        Volume _grade;
        /// <summary>Финал в комнате: решётка распада почти снята, чтобы ночь читалась, а не тонула.</summary>
        [System.NonSerialized] public float gradeCap = 1f;
        ColorAdjustments _color;
        Vignette _vignette;
        ChromaticAberration _chroma;
        FilmGrain _grain;
        float _flickerUntil;
        Coroutine _day;
        Vector3 _cakeEuler, _momDayPos;
        bool _initPos, _silence;
        Quaternion _momRot;
        // Свет, каким он настроен в сцене: распад только уводит от него.
        Color _fog0, _top0, _bg0;
        float _fogDensity0, _topIntensity0;
        float[] _panel0;

        public int Stage => _stage;
        public bool SmallDay => _smallDay;

        void Awake()
        {
            _g = FindFirstObjectByType<Game>();
            if (eyeLidUp) _lidUpRest = eyeLidUp.localRotation;
            if (eyeLidDown) _lidDownRest = eyeLidDown.localRotation;
            BuildGrade();
        }

        void BuildGrade()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            _grade = gameObject.AddComponent<Volume>();
            _grade.isGlobal = true;
            _grade.priority = 20f;
            _grade.sharedProfile = profile;
            _color = profile.Add<ColorAdjustments>(false);
            _color.colorFilter.overrideState = _color.hueShift.overrideState = _color.postExposure.overrideState = true;
            _vignette = profile.Add<Vignette>(false);
            _vignette.intensity.overrideState = _vignette.color.overrideState = _vignette.smoothness.overrideState = true;
            _vignette.smoothness.value = 0.6f;
            _chroma = profile.Add<ChromaticAberration>(false);
            _chroma.intensity.overrideState = true;
            _grain = profile.Add<FilmGrain>(false);
            _grain.intensity.overrideState = _grain.type.overrideState = true;
            _grain.type.value = FilmGrainLookup.Medium2;
            _grade.weight = 0;
        }

        // ---------------- утро ----------------

        /// <summary>Под чёрным экраном: разложить двор для стадии.</summary>
        public void Morning(int stage)
        {
            _stage = stage;
            _silenceDone = false;
            Abort();
            _eyeOpenAmount = 0;
            if (!_initPos && _g)
            {
                _initPos = true;
                if (_g.cake) _cakeEuler = _g.cake.transform.eulerAngles;
                if (_g.momDaySpot) _momDayPos = _g.momDaySpot.position;
                var a0 = _g.atmosphere;
                if (a0)
                {
                    _fog0 = a0.dayFogColor; _fogDensity0 = a0.dayFogDensity;
                    _top0 = a0.topDay; _topIntensity0 = a0.topDayIntensity; _bg0 = a0.bgDay;
                }
            }

            if (figure) figure.Hide();
            if (memories != null) foreach (var m in memories) if (m)
            {
                // Keep birthday props, not story fragments. The music box always plays cleanly.
                if (m.kind == MemoryKind.Gift) m.Prepare(m.minStage);
                else if (m.kind == MemoryKind.MusicBox) m.Prepare(0);
                else m.gameObject.SetActive(false);
            }
            Set(guestTable, stage >= 3);
            Set(tape, stage >= 2);
            Set(peel, stage >= 5);
            if (ceilingHoled)
            {
                if (ceilingWhole) ceilingWhole.SetActive(stage < 4);
                ceilingHoled.SetActive(stage >= 4);
            }
            if (eye) eye.gameObject.SetActive(stage >= 4);
            SetLids(0);

            // знакомое не на своём месте: торт поворачивается, мама с каждым днём стоит ближе к дому
            if (_g && _g.cake) _g.cake.transform.eulerAngles = _cakeEuler + new Vector3(0, stage * 23f, 0);
            if (_g && _g.momDaySpot)
            {
                Vector3 door = _g.house && _g.house.door ? _g.house.door.position : _momDayPos;
                door.y = _momDayPos.y;
                _g.momDaySpot.position = Vector3.MoveTowards(_momDayPos, door, Mathf.Max(0, stage - 1) * 0.35f);
                if (_g.mom) _g.mom.DayMode(_g.momDaySpot);
            }
            if (_g && _g.cake && _g.cake.balloon && balloonDeflated)
            {
                // сдулся только тот шар, который уже появился у торта
                bool deflate = stage >= 3 && _g.cake.balloon.activeSelf;
                balloonDeflated.SetActive(deflate);
                if (deflate) _g.cake.balloon.SetActive(false);
            }

            // пиньяты: пятна, дрожь
            if (_g && _g.spots)
                foreach (var s in _g.spots.spots)
                    if (s.pinata) s.pinata.SetCorruption(stage);

            // «маленький рост»: один день, когда игрок снова ребёнок
            _smallDay = stage == 5 && !Progress.HasSeen(Seen.SmallDay);
            if (_smallDay) Progress.MarkSeen(Seen.SmallDay);
            ApplyHeight(_smallDay);

            // туман и цвет: от того света, что настроен в сцене, к сиреневой мгле. Стадии 0–1 его не трогают
            if (_g && _g.atmosphere)
            {
                var a = _g.atmosphere;
                float t = Look(stage);
                a.dayFogColor = Color.Lerp(_fog0, new Color(0.38f, 0.27f, 0.47f), t);
                a.dayFogDensity = Mathf.Lerp(_fogDensity0, 0.07f, t * t);
                a.topDayIntensity = Mathf.Lerp(_topIntensity0, _topIntensity0 * 0.45f, t);
                a.topDay = Color.Lerp(_top0, new Color(0.86f, 0.72f, 1f), t);
                a.bgDay = Color.Lerp(_bg0, new Color(0.24f, 0.16f, 0.3f), t);
                a.Set(0);
            }
            if (_g && _g.mom) _g.mom.Unsettle(stage);
            if (_g && _g.house) _g.house.SetAjar(stage >= 4 ? 14f : 0f);
            Mirror.FigureStill = stage >= 3;
            Mirror.FigureScale = stage >= 5 ? 0.56f : 1f;
            Mirror.FigureAway = stage >= 6;
        }

        /// <summary>Насколько меняется картинка: первые две стадии — ничего, дальше плавно до единицы.</summary>
        static float Look(int stage) => Mathf.Clamp01((stage - 1) / (float)(Dread.Max - 1));

        /// <summary>Прервать всё, что идёт, и вернуть управление временем (утро, конец дня, прыжок из F1).</summary>
        public void Abort()
        {
            StopAllCoroutines();
            _day = null;
            _eyeOpen = false;
            RestorePanels();
            if (_silence) EndSilence();
            if (_pulse) { _pulse = false; Soundscape.I?.Silence(false); }
        }

        void ApplyHeight(bool small)
        {
            if (!_g || !_g.player) return;
            _g.player.HeadHeight = small ? 0.98f : _g.player.standHeight;
            PinataSpots.HeightMul = small ? 0.72f : 1f;
            _g.player.SpeedMul = small ? 0.8f : 1f;
        }

        static void Set(GameObject go, bool on) { if (go) go.SetActive(on); }
        static void Set(GameObject[] arr, bool on) { if (arr != null) foreach (var g in arr) if (g) g.SetActive(on); }

        // ---------------- день ----------------

        public void BeginDay()
        {
            Abort();
            _day = StartCoroutine(DayRoutine());
        }

        public void EndDay()
        {
            if (_silence && _g) _g.Hud.SetFade(0); // день кончился на чёрном кадре остановки
            Abort();
            if (figure && _stage < 6) figure.Hide();
        }

        IEnumerator DayRoutine()
        {
            var g = _g;
            int s = _stage;
            if (s >= 6 && figure && watchSpot)
                figure.Watch(watchSpot.position, g.player.transform.position, true);

            float t0 = Time.time;
            float nextGlimpse = Time.time + Random.Range(7f, 13f);
            int glimpses = s switch { 2 => 1, 3 => 2, 4 => 2, 5 => 3, _ => 0 };
            float nextEye = Time.time + Random.Range(14f, 22f);
            float nextFlicker = Time.time + Random.Range(5f, 12f);

            while (g.Phase == Phase.Day || g.Phase == Phase.Morning)
            {
                if (glimpses > 0 && Time.time > nextGlimpse && figure && !figure.Visible)
                {
                    var spot = PickGlimpseSpot();
                    if (spot)
                    {
                        figure.Glimpse(spot.position, g.player.transform.position, s >= 4);
                        glimpses--;
                    }
                    nextGlimpse = Time.time + Random.Range(10f, 18f);
                }
                if (s >= 3 && Time.time > nextFlicker)
                {
                    nextFlicker = Time.time + Random.Range(6f, 14f) * Mathf.Lerp(1.4f, 0.6f, Dread.T);
                    StartCoroutine(Flicker(Random.Range(0.25f, 0.9f)));
                }
                if (s >= 4 && eye && Time.time > nextEye && !_eyeOpen)
                {
                    StartCoroutine(EyeGlimpse(Random.Range(2.6f, 4f)));
                    nextEye = Time.time + Random.Range(22f, 35f);
                }
                if (s >= 4 && !_silenceDone && !Progress.HasSeen(Seen.Silence) && g.cake.Burning && !g.cake.BurnedOut && Time.time - t0 > 9f && !MemoryView.IsOpen)
                {
                    _silenceDone = true;
                    yield return Silence();
                }
                if (s >= 6 && Random.value < 0.12f * Time.deltaTime && Soundscape.I && !Soundscape.I.Silent)
                    StartCoroutine(SilencePulse(Random.Range(1.2f, 2.4f)));
                yield return null;
            }
        }

        Transform PickGlimpseSpot()
        {
            if (glimpseSpots == null || glimpseSpots.Length == 0) return null;
            var cam = _g.player.cam.transform;
            Transform best = null;
            float bestScore = -1;
            foreach (var t in glimpseSpots)
            {
                if (!t || !t.gameObject.activeInHierarchy) continue;
                Vector3 d = t.position - cam.position;
                float dist = new Vector2(d.x, d.z).magnitude;
                if (dist < 6f) continue;
                // лучше всего — на краю зрения: заметно, но не в упор
                float ang = Vector3.Angle(Vector3.ProjectOnPlane(cam.forward, Vector3.up), Vector3.ProjectOnPlane(d, Vector3.up));
                float score = (ang > 25f && ang < 70f ? 2f : ang < 25f ? 0.5f : 0.2f) + Random.value * 0.4f;
                if (score > bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        IEnumerator Flicker(float seconds)
        {
            var a = _g.atmosphere;
            if (!a || a.panelLights == null || _panel0 != null) yield break;
            _flickerUntil = Time.time + seconds;
            var baseI = _panel0 = new float[a.panelLights.Length];
            for (int i = 0; i < baseI.Length; i++) if (a.panelLights[i]) baseI[i] = a.panelLights[i].intensity;
            while (Time.time < _flickerUntil)
            {
                for (int i = 0; i < baseI.Length; i++)
                    if (a.panelLights[i]) a.panelLights[i].intensity = baseI[i] * (Random.value < 0.45f ? 0.05f : 1f);
                // рисованный стиль днём не зависит от ламп, поэтому моргает и сама картинка
                _flicker = Random.value < 0.45f ? -0.55f : 0f;
                yield return new WaitForSeconds(Random.Range(0.03f, 0.11f));
            }
            RestorePanels();
        }

        float _flicker;

        void RestorePanels()
        {
            _flicker = 0f;
            if (_panel0 == null) return;
            var lights = _g && _g.atmosphere ? _g.atmosphere.panelLights : null;
            for (int i = 0; lights != null && i < _panel0.Length; i++) if (lights[i]) lights[i].intensity = _panel0[i];
            _panel0 = null;
        }

        bool _pulse;

        IEnumerator SilencePulse(float seconds)
        {
            _pulse = true;
            Soundscape.I?.Silence(true);
            yield return new WaitForSeconds(seconds);
            Soundscape.I?.Silence(false);
            _pulse = false;
        }

        // ---------------- глаз в потолке ----------------

        IEnumerator EyeGlimpse(float seconds)
        {
            _eyeOpen = true;
            float t = 0;
            bool caught = false;
            while (t < seconds)
            {
                t += Time.deltaTime;
                // если игрок посмотрит прямо на глаз — тот моргает и закрывается
                var cam = _g.player.cam.transform;
                if (!caught && Vector3.Angle(cam.forward, eye.position - cam.position) < 14f && t > 0.6f)
                {
                    caught = true;
                    Progress.MarkSeen(Seen.EyeCaught);
                    Soundscape.I?.Sting(0.45f, 1.3f);
                    t = Mathf.Max(t, seconds - 0.35f);
                }
                yield return null;
            }
            _eyeOpen = false;
        }

        void SetLids(float open)
        {
            // модель хранит открытые веки; закрытые — повернуть их друг к другу
            if (eyeLidUp) eyeLidUp.localRotation = _lidUpRest * Quaternion.Euler(Mathf.Lerp(-48f, 0f, open), 0, 0);
            if (eyeLidDown) eyeLidDown.localRotation = _lidDownRest * Quaternion.Euler(Mathf.Lerp(42f, 0f, open), 0, 0);
        }

        void LateUpdate()
        {
            if (eye && eye.gameObject.activeInHierarchy && _g && _g.player)
            {
                _eyeOpenAmount = Mathf.MoveTowards(_eyeOpenAmount, _eyeOpen ? 1f : 0f, Time.deltaTime * (_eyeOpen ? 1.4f : 5f));
                SetLids(_eyeOpenAmount);
                if (eyeBall && _eyeOpenAmount > 0.05f)
                {
                    Vector3 to = _g.player.cam.transform.position - eyeBall.position;
                    eyeBall.rotation = Quaternion.Slerp(eyeBall.rotation, Quaternion.LookRotation(to, eye.up), Time.deltaTime * 6f);
                }
            }
            if (_grade)
            {
                float target = Look(Dread.Stage);
                bool night = _g && _g.atmosphere && _g.atmosphere.T > 0.5f;
                _grade.weight = Mathf.MoveTowards(_grade.weight, Mathf.Min(target, gradeCap), Time.deltaTime * (gradeCap < 1f ? 3f : 0.3f));
                float k = target;
                _color.colorFilter.value = Color.Lerp(Color.white, new Color(0.9f, 0.78f, 1f), k);
                _color.hueShift.value = Mathf.Lerp(0, -8f, k);
                _color.postExposure.value = Mathf.Lerp(0, night ? -0.2f : -0.35f, k) + (k > 0f ? _flicker / Mathf.Max(0.25f, _grade.weight) : 0f);
                _vignette.intensity.value = Mathf.Lerp(0.1f, 0.42f, k);
                _vignette.color.value = new Color(0.08f, 0.0f, 0.1f);
                _chroma.intensity.value = Mathf.Lerp(0f, 0.22f, k * k);
                _grain.intensity.value = Mathf.Lerp(0f, 0.35f, k);
            }
        }

        // ---------------- остановка мира (стадия 4) ----------------

        /// <summary>Посреди праздника пропадает весь звук и замирает всё, кроме взгляда игрока.
        /// Мама медленно поворачивается к нему, все пиньяты — тоже. За мамой стоит он. Чёрный кадр — и праздник продолжается.</summary>
        IEnumerator Silence()
        {
            var g = _g;
            var mom = g.mom;
            _silence = true;
            Soundscape.I?.SilenceNow(true);
            HitStop.SetPaused(true);
            Transform momT = mom.transform;
            _momRot = momT.rotation;
            Vector3 toPlayer = Vector3.ProjectOnPlane(g.player.transform.position - momT.position, Vector3.up);
            Quaternion momFace = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : _momRot;
            if (figure) figure.Scripted(momT.position - toPlayer.normalized * 1.3f, g.player.transform.position, false);
            foreach (var p in g.spots.Hanging) p.FacePlayerNow();
            mom.Frozen = true;
            for (float t = 0; t < 4.2f;)
            {
                yield return null;
                if (AdminMenu.IsOpen) continue; // F1 сам держит паузу
                t += Time.unscaledDeltaTime;
                momT.rotation = Quaternion.Slerp(_momRot, momFace, Ease.InOutCubic(t / 3f));
                mom.StareAtPlayer(Time.unscaledDeltaTime);
            }
            g.Hud.SetFade(1);
            yield return new WaitForSecondsRealtime(0.18f);
            while (AdminMenu.IsOpen) yield return null;
            Progress.MarkSeen(Seen.Silence);
            EndSilence();
            g.Hud.SetFade(0);
            Soundscape.I?.Sting(0.7f);
        }

        /// <summary>Снять остановку мира: время, звук, мама и фигура снова живут своей жизнью.</summary>
        void EndSilence()
        {
            _silence = false;
            if (figure) figure.Hide();
            if (_g.mom)
            {
                _g.mom.transform.rotation = _momRot;
                _g.mom.Frozen = false;
            }
            HitStop.SetPaused(false);
            Soundscape.I?.SilenceNow(false);
        }

        // ---------------- ночь ----------------

        public void Night(int stage)
        {
            EndDay();
            ApplyHeight(false);
            if (stage >= 6 && figure && _g && _g.house)
            {
                // он стоит перед дверью, спиной к свету, и исчезает, только когда игрок подошёл или долго смотрит.
                // Дальше от двери, чем достаёт её створка; двор тесный, поэтому расстояние меньше дневного
                Vector3 door = _g.house.door ? _g.house.door.position : _g.house.transform.position;
                door.x = _g.house.transform.position.x;
                figure.Glimpse(door + Vector3.forward * 1.2f, _g.player.transform.position, true, 1.7f, 1.5f);
            }
        }

        // ---------------- реакции ----------------

        public void OnHit(Pinata p)
        {
            if (_stage < 3 || !p) return;
            float r = Random.value;
            if (_stage >= 5 && r < (_stage >= 6 ? 0.7f : 0.4f)) Soundscape.I?.Whimper(p.Center, 0.35f + 0.1f * (_stage - 5));
            else if (r < 0.35f) Soundscape.I?.Breath(p.Center, 0.4f);
        }

        public void OnMemoryTouched(MemoryObject m)
        {
            // тронутая вещь на поздних стадиях отвечает: свет моргает, где-то за стеной стук
            if (_stage >= 3 && _g && _g.sfx && Random.value < 0.6f)
            {
                StartCoroutine(Flicker(0.4f));
                Sfx.Play(_g.sfx.thud, m.transform.position + Vector3.up * 3f, 0.4f, 0.6f);
            }
        }
    }
}

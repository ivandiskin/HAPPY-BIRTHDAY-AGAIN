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
        public GameObject ceilingCover;   // целая плитка неба; выключена — в потолке дыра
        public Transform eye, eyeBall, eyeLidUp, eyeLidDown;
        [Header("Пиньяты")]
        public Material stain;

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
        bool _initPos;

        public int Stage => _stage;
        public bool SmallDay => _smallDay;

        void Awake()
        {
            _g = GetComponentInParent<Game>() ?? FindFirstObjectByType<Game>();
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
            _eyeOpen = false;
            _eyeOpenAmount = 0;
            if (_day != null) { StopCoroutine(_day); _day = null; }
            if (!_initPos && _g)
            {
                _initPos = true;
                if (_g.cake) _cakeEuler = _g.cake.transform.eulerAngles;
                if (_g.momDaySpot) _momDayPos = _g.momDaySpot.position;
            }

            if (figure) figure.Hide();
            if (memories != null) foreach (var m in memories) if (m) m.Prepare(stage);
            Set(guestTable, stage >= 3);
            Set(tape, stage >= 2);
            Set(peel, stage >= 5);
            if (ceilingCover) ceilingCover.SetActive(stage < 4);
            if (eye) eye.gameObject.SetActive(stage >= 4);
            SetLids(0);

            // знакомое не на своём месте: торт поворачивается, мама с каждым днём стоит ближе к дому
            if (_g && _g.cake) _g.cake.transform.eulerAngles = _cakeEuler + new Vector3(0, stage * 23f, 0);
            if (_g && _g.momDaySpot)
            {
                _g.momDaySpot.position = Vector3.MoveTowards(_momDayPos, new Vector3(0, 0, 1.2f), stage * 0.35f);
                if (_g.mom) _g.mom.DayMode(_g.momDaySpot);
            }
            if (_g && _g.cake && _g.cake.balloon && balloonDeflated)
            {
                bool deflate = stage >= 3 && _g.cake.balloon.activeSelf;
                balloonDeflated.SetActive(stage >= 3);
                if (deflate) _g.cake.balloon.SetActive(false);
            }

            // пиньяты: пятна, дрожь
            if (_g && _g.spots)
                foreach (var s in _g.spots.spots)
                    if (s.pinata) s.pinata.SetCorruption(stage, stain);

            // «маленький рост»: один день, когда игрок снова ребёнок
            _smallDay = stage == 5 && !Progress.HasSeen(Seen.SmallDay);
            if (_smallDay) Progress.MarkSeen(Seen.SmallDay);
            ApplyHeight(_smallDay);

            // туман и цвет: пастель → сиреневая мгла
            if (_g && _g.atmosphere)
            {
                var a = _g.atmosphere;
                float t = Dread.T;
                a.dayFogColor = Color.Lerp(new Color(0.88f, 0.86f, 0.96f), new Color(0.38f, 0.27f, 0.47f), t);
                a.dayFogDensity = Mathf.Lerp(0.012f, 0.07f, t * t);
                a.topDayIntensity = Mathf.Lerp(1.25f, 0.55f, t);
                a.topDay = Color.Lerp(new Color(1f, 0.97f, 0.9f), new Color(0.86f, 0.72f, 1f), t);
                a.bgDay = Color.Lerp(new Color(0.55f, 0.75f, 0.95f), new Color(0.24f, 0.16f, 0.3f), t);
                a.Set(0);
            }
            if (_g && _g.mom) _g.mom.Unsettle(stage);
            if (_g && _g.house) _g.house.SetAjar(stage >= 4 ? 14f : 0f);
            Mirror.FigureStill = stage >= 3;
            Mirror.FigureScale = stage >= 5 ? 0.56f : 1f;
            Mirror.FigureAway = stage >= 6;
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
            if (_day != null) StopCoroutine(_day);
            _day = StartCoroutine(DayRoutine());
        }

        public void EndDay()
        {
            if (_day != null) { StopCoroutine(_day); _day = null; }
            if (figure && _stage < 6) figure.Hide();
            _eyeOpen = false;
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
                if (s == 4 && !_silenceDone && g.cake.Burning && Time.time - t0 > 9f)
                {
                    _silenceDone = true;
                    yield return Silence();
                }
                if (s >= 6 && Random.value < 0.002f && Soundscape.I && !Soundscape.I.Silent)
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
            if (!a || a.panelLights == null) yield break;
            _flickerUntil = Time.time + seconds;
            var baseI = new float[a.panelLights.Length];
            for (int i = 0; i < baseI.Length; i++) if (a.panelLights[i]) baseI[i] = a.panelLights[i].intensity;
            while (Time.time < _flickerUntil)
            {
                for (int i = 0; i < baseI.Length; i++)
                    if (a.panelLights[i]) a.panelLights[i].intensity = baseI[i] * (Random.value < 0.45f ? 0.05f : 1f);
                yield return new WaitForSeconds(Random.Range(0.03f, 0.11f));
            }
            for (int i = 0; i < baseI.Length; i++) if (a.panelLights[i]) a.panelLights[i].intensity = baseI[i];
        }

        IEnumerator SilencePulse(float seconds)
        {
            Soundscape.I?.Silence(true);
            yield return new WaitForSeconds(seconds);
            Soundscape.I?.Silence(false);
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
                float target = Dread.T;
                bool night = _g && _g.atmosphere && _g.atmosphere.T > 0.5f;
                _grade.weight = Mathf.MoveTowards(_grade.weight, Mathf.Min(target, gradeCap), Time.deltaTime * (gradeCap < 1f ? 3f : 0.3f));
                float k = Dread.T;
                _color.colorFilter.value = Color.Lerp(Color.white, new Color(0.9f, 0.78f, 1f), k);
                _color.hueShift.value = Mathf.Lerp(0, -8f, k);
                _color.postExposure.value = Mathf.Lerp(0, night ? -0.2f : -0.35f, k);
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
            Soundscape.I?.SilenceNow(true);
            float oldScale = HitStop.BaseScale;
            Time.timeScale = 0.0001f;
            HitStop.Paused = true;
            var mom = g.mom;
            Quaternion momRot = mom.transform.rotation;
            Vector3 toPlayer = Vector3.ProjectOnPlane(g.player.transform.position - mom.transform.position, Vector3.up);
            Quaternion momFace = Quaternion.LookRotation(toPlayer);
            if (figure)
            {
                Vector3 behind = mom.transform.position - toPlayer.normalized * 1.3f;
                figure.Scripted(behind, g.player.transform.position, false);
            }
            foreach (var p in g.spots.Hanging) p.FacePlayerNow();
            mom.Frozen = true;
            for (float t = 0; t < 4.2f; t += Time.unscaledDeltaTime)
            {
                mom.transform.rotation = Quaternion.Slerp(momRot, momFace, Ease.InOutCubic(t / 3f));
                mom.StareAtPlayer(Time.unscaledDeltaTime);
                yield return null;
            }
            g.Hud.SetFade(1);
            yield return new WaitForSecondsRealtime(0.18f);
            if (figure) figure.Hide();
            mom.transform.rotation = momRot;
            mom.Frozen = false;
            HitStop.Paused = false;
            Time.timeScale = oldScale;
            Soundscape.I?.SilenceNow(false);
            Soundscape.I?.Sting(0.7f);
            g.Hud.SetFade(0);
            Progress.MarkSeen(Seen.Silence);
        }

        // ---------------- ночь ----------------

        public void Night(int stage)
        {
            EndDay();
            ApplyHeight(false);
            if (stage >= 6 && figure && _g && _g.house)
            {
                // он стоит в дверях дома, спиной к свету, и отходит, только когда игрок подходит
                Vector3 door = _g.house.door ? _g.house.door.position : _g.house.transform.position;
                figure.Glimpse(door + Vector3.forward * 1.4f + Vector3.right * 1.1f, _g.player.transform.position, true);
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

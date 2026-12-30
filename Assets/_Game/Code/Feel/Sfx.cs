using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Пул источников звука. Не повторяет один и тот же вариант подряд и чуть гуляет по высоте.
    /// Плюс два тихих фона (день и ночь), которые можно коротко приглушить под сильный удар.</summary>
    public class Sfx : MonoBehaviour
    {
        const int Voices = 28;
        const float DayVolume = 0.22f, NightVolume = 0.30f;
        /// <summary>Лесенка подбора: мажорная пентатоника, полутоны. Восемь шагов, выше +9 не лезет.</summary>
        static readonly int[] PickupSteps = { 0, 2, 4, 4, 7, 7, 9, 9 };

        static Sfx _i;
#if UNITY_EDITOR
        /// <summary>Съёмка трейлера: журнал звуков (клип, место, задержка, громкость, высота, доля объёмности). В игре всегда null.</summary>
        public static System.Action<AudioClip, Vector3, float, float, float, float> Journal;
        static bool Filming => Journal != null;
#else
        const bool Filming = false;
#endif
        /// <summary>При покадровой съёмке звуковая карта идёт быстрее или медленнее игры, поэтому паузы считаем по игровому времени.</summary>
        static double Clock => Filming ? Time.unscaledTimeAsDouble : AudioSettings.dspTime;
        readonly List<AudioSource> _pool = new();
        readonly double[] _startAt = new double[Voices]; // когда голос звучит/зазвучит (dsp)
        AudioSource _nightBed, _dayBed;
        float _nightVol, _dayVol;                        // громкость фонов без приглушения
        float _duck, _duckAmount, _duckHold, _duckRelease = 0.3f;
        // Candy uses a separate small 2D voice pool, not the generic spatial impact queue.
        readonly AudioSource[] _candyVoices = new AudioSource[2];
        AudioSource _goldVoice;
        double _lastCandyAt = double.NegativeInfinity;
        double _lastGoldAt = double.NegativeInfinity;
        int _pickupStep;
        readonly Dictionary<AudioClip[], int> _last = new();

        void Awake()
        {
            _i = this;
            // Separate 2D beds preserve the authored loops and never steal a transient voice.
            _nightBed = CreateBed(180);
            _dayBed = CreateBed(180);
            for (int i = 0; i < _candyVoices.Length; i++)
                _candyVoices[i] = CreatePickupVoice("CandyPickup" + i);
            _goldVoice = CreatePickupVoice("GoldCandyPickup");
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("sfx" + i);
                go.transform.SetParent(transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0.65f;
                a.minDistance = 2f;
                a.maxDistance = 30f;
                a.rolloffMode = AudioRolloffMode.Linear;
                _pool.Add(a);
                _startAt[i] = double.NegativeInfinity;
            }
        }

        AudioSource CreateBed(int priority)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = true;
            a.spatialBlend = 0f;
            a.volume = 0f;
            a.priority = priority;
            return a;
        }

        AudioSource CreatePickupVoice(string voiceName)
        {
            var child = new GameObject(voiceName);
            child.transform.SetParent(transform, false);
            var a = child.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            a.loop = false;
            a.priority = 90;
            return a;
        }

        /// <summary>
        /// Short, round candy pops. Multiple collections in a burst coalesce to one
        /// audible beat at most every 75 ms; every candy still pays out normally.
        /// Gold gets its own soft musical chime and does not consume a normal voice.
        /// </summary>
        public static bool PlayCandyPickup(AudioBank bank, bool gold, int combo)
        {
            if (!_i || !bank) return false;
            return _i.PlayPickup(bank, gold, combo);
        }

        bool PlayPickup(AudioBank bank, bool gold, int combo)
        {
            double now = Clock;
            AudioSource voice = null;
            AudioClip clip;
            if (combo <= 0) _pickupStep = 0;
            if (gold)
            {
                // Distinct reward, but don't pile several long chimes on top of each other.
                if (!_goldVoice || now - _lastGoldAt < 0.35 || (!Filming && _goldVoice.isPlaying)) return false;
                voice = _goldVoice;
                clip = Choose(bank.pickup);
                if (!clip) return false;
                _lastGoldAt = now;
                voice.pitch = 1.12f;
                voice.volume = 0.78f;
            }
            else
            {
                // лесенка идёт по слышимым ноткам, а не по конфетам: в залпе ступеньки не проскакивают
                int step = Mathf.Min(_pickupStep, PickupSteps.Length - 1);
                float k = step / (PickupSteps.Length - 1f);
                if (now - _lastCandyAt < Mathf.Lerp(0.075f, 0.095f, k)) return false;
                foreach (var a in _candyVoices)
                    if (a && (Filming || !a.isPlaying)) { voice = a; break; }
                if (!voice) return false;
                clip = Choose(bank.candy);
                if (!clip) clip = Choose(bank.pickup);
                if (!clip) return false;
                _lastCandyAt = now;
                _pickupStep++;
                voice.pitch = Mathf.Pow(2f, PickupSteps[step] / 12f) * (1f + Random.Range(-0.008f, 0.008f));
                voice.volume = Mathf.Lerp(0.72f, 0.54f, k); // выше — тише, чтобы залп не резал ухо
            }

#if UNITY_EDITOR
            Journal?.Invoke(clip, Vector3.zero, 0f, voice.volume, voice.pitch, 0f);
#endif
            voice.clip = clip;
            voice.Play();
            return true;
        }

        AudioClip Choose(AudioClip[] variants)
        {
            if (variants == null || variants.Length == 0) return null;
            int idx = Random.Range(0, variants.Length);
            if (variants.Length > 1 && _last.TryGetValue(variants, out int prev) && prev == idx)
                idx = (idx + 1 + Random.Range(0, variants.Length - 1)) % variants.Length;
            _last[variants] = idx;
            return variants[idx];
        }

        void Update()
        {
            var g = Game.I;
            var bank = g ? g.sfx : null;
            float dt = Time.unscaledDeltaTime;

            // приглушение: быстро вниз, подержать, плавно назад
            if (_duckHold > 0f)
            {
                _duckHold -= dt;
                _duck = Mathf.MoveTowards(_duck, _duckAmount, dt / 0.04f);
            }
            else _duck = Mathf.MoveTowards(_duck, 0f, dt * _duckAmount / _duckRelease);

            // 30s seamless authentic room recording; quiet under localized creaks & gameplay.
            bool night = g && g.Phase == Phase.Night;
            UpdateBed(_nightBed, bank ? bank.nightTone : null, ref _nightVol, night ? NightVolume : 0f, dt * 0.22f);

            // дневной двор затихает вместе со светом: на последней свече птиц почти не слышно
            bool day = g && g.Phase is Phase.Morning or Phase.Day;
            float hush = g && g.atmosphere ? Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(g.atmosphere.T * 4f)) : 1f;
            hush *= Mathf.Lerp(1f, 0.1f, Mathf.Clamp01((Dread.Stage - 1) / 4f)); // со второй стадии распада птиц всё меньше
            UpdateBed(_dayBed, bank ? bank.dayTone : null, ref _dayVol, day ? DayVolume * hush : 0f, dt * 0.12f);
        }

        void UpdateBed(AudioSource bed, AudioClip clip, ref float vol, float target, float step)
        {
            if (!clip) target = 0f;
            if (target > 0f)
            {
                if (bed.clip != clip)
                {
                    bed.Stop();
                    bed.clip = clip;
                    vol = 0f;
                }
                if (!bed.isPlaying) bed.Play();
            }
            vol = Mathf.MoveTowards(vol, target, step);
            bed.volume = vol * (1f - _duck);
            if (target <= 0f && bed.isPlaying && vol <= 0.0001f) bed.Stop();
        }

        void OnDestroy()
        {
            if (_i == this) _i = null;
        }

        /// <summary>Коротко приглушить только фон (день/ночь): amount 0..1, секунды реальные.</summary>
        public static void Duck(float amount, float hold, float release)
        {
            if (_i == null) return;
            amount = Mathf.Clamp01(amount);
            if (amount <= 0f || amount < _i._duck || (_i._duckHold > 0f && amount < _i._duckAmount)) return; // слабый удар не перебивает сильный
            _i._duckAmount = amount;
            _i._duckHold = Mathf.Max(0.04f, hold);
            _i._duckRelease = Mathf.Max(0.01f, release);
        }

        public static void Play(AudioClip[] variants, Vector3 pos, float volume = 1f, float pitch = 1f, float jitter = 0.08f)
        {
            if (_i == null) return;
            _i.Emit(_i.Choose(variants), pos, 0f, volume, pitch, jitter, 0.65f);
        }

        public static void Play(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, float jitter = 0.08f)
        {
            if (_i == null) return;
            _i.Emit(clip, pos, 0f, volume, pitch, jitter, 0.65f);
        }

        /// <summary>То же, но через delay реальных секунд (хит-стоп на задержку не влияет). delay ≤ 0 — сразу.</summary>
        public static void PlayDelayed(AudioClip[] variants, Vector3 pos, float delay, float volume = 1f, float pitch = 1f, float jitter = 0.08f)
        {
            if (_i == null) return;
            _i.Emit(_i.Choose(variants), pos, delay, volume, pitch, jitter, 0.65f);
        }

        /// <summary>Звук «в голове» (без положения в мире).</summary>
        public static void Play2D(AudioClip[] variants, float volume = 1f, float pitch = 1f) => Play2D(variants, volume, pitch, 0.04f);

        public static void Play2D(AudioClip[] variants, float volume, float pitch, float jitter)
        {
            if (_i == null) return;
            _i.Emit(_i.Choose(variants), Vector3.zero, 0f, volume, pitch, jitter, 0f);
        }

        void Emit(AudioClip clip, Vector3 pos, float delay, float volume, float pitch, float jitter, float spatial)
        {
            if (!clip) return;
            double now = AudioSettings.dspTime;
            int v = FreeVoice(now);
            var a = _pool[v];
            a.Stop(); // снимает и чужое расписание, если голос украден
            a.transform.position = pos;
            a.spatialBlend = spatial;
            a.pitch = pitch * (1f + Random.Range(-jitter, jitter)) * (Time.timeScale > 0.5f ? 1f : 0.85f);
            a.volume = volume;
#if UNITY_EDITOR
            Journal?.Invoke(clip, pos, delay, volume, a.pitch, spatial);
#endif
            a.clip = clip;
            if (delay > 0f)
            {
                _startAt[v] = now + delay;
                a.PlayScheduled(_startAt[v]);
            }
            else
            {
                _startAt[v] = now;
                a.Play();
            }
        }

        /// <summary>Свободный голос; если все заняты — самый старый. Ещё не начавшиеся отложенные свободными не считаются.</summary>
        int FreeVoice(double now)
        {
            int oldest = 0;
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].isPlaying && _startAt[i] <= now) return i;
                if (_startAt[i] < _startAt[oldest]) oldest = i;
            }
            return oldest;
        }
    }
}

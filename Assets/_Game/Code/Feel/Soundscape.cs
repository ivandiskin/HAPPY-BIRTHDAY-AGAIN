using System;
using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Звуковой мир, синтезированный при запуске (никаких новых файлов):
    /// музыкальная шкатулка с «Happy Birthday» (чистая / поплывшая / задом наперёд), два гула (день и страх),
    /// дыхание, всхлип, сердце. Тишина — тоже инструмент: <see cref="Silence"/> выключает вообще всё.</summary>
    public class Soundscape : MonoBehaviour
    {
        public static Soundscape I { get; private set; }
        const int Rate = 22050; // нарочно бедно: как старая приставка

        public enum Box { Clean, Warped, Reversed }

        AudioClip _boxClean, _boxWarped, _boxReversed, _padDay, _padDread, _breath, _whimper, _heart, _sting;
        AudioSource _box, _dayBed, _dreadBed, _oneShot;
        AudioLowPassFilter _muffle;
        float _silence, _silenceTarget, _muffleAmount, _muffleTarget = 0f;
        float _nextDistant;

        public bool Silent => _silenceTarget > 0.5f;

        void Awake()
        {
            I = this;
            _boxClean = MusicBox("box_clean", 0f, 1f, false);
            _boxWarped = MusicBox("box_warped", 1f, 0.82f, false);
            _boxReversed = Reverse(_boxClean, "box_reversed");
            _padDay = Pad("pad_day", new[] { 196f, 246.94f, 293.66f, 392f }, 0.0f, 0.09f);
            _padDread = Pad("pad_dread", new[] { 61.74f, 65.41f, 92.5f, 98f, 146.83f }, 0.7f, 0.12f);
            _breath = Breath();
            _whimper = Whimper();
            _heart = Heart();
            _sting = Sting();

            _box = Source("MusicBox", 0.9f, false);
            _box.spatialBlend = 0.75f;
            _box.minDistance = 1.2f;
            _box.maxDistance = 14f;
            _dayBed = Source("DayBed", 0f, true);
            _dayBed.clip = _padDay;
            _dreadBed = Source("DreadBed", 0f, true);
            _dreadBed.clip = _padDread;
            _oneShot = Source("OneShot", 1f, false);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            AudioListener.volume = 1f;
        }

        AudioSource Source(string name, float vol, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.volume = vol;
            a.spatialBlend = 0f;
            a.rolloffMode = AudioRolloffMode.Linear;
            return a;
        }

        // ---------------- управление ----------------

        public void PlayBox(Box kind, Vector3? at = null, float volume = 0.8f, float pitch = 1f)
        {
            _box.Stop();
            _box.clip = kind switch { Box.Warped => _boxWarped, Box.Reversed => _boxReversed, _ => _boxClean };
            _box.spatialBlend = at.HasValue ? 0.8f : 0f;
            if (at.HasValue) _box.transform.position = at.Value;
            _box.volume = volume;
            _box.pitch = pitch;
            _box.Play();
        }

        public void StopBox(float fade = 0.4f) => StartCoroutine(FadeOut(_box, fade));
        public bool BoxPlaying => _box && _box.isPlaying;

        /// <summary>Шкатулка обрывается на полуслове: последняя нота тянется и замедляется.</summary>
        public IEnumerator BoxWindDown(float seconds)
        {
            float p0 = _box.pitch;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                _box.pitch = Mathf.Lerp(p0, 0.25f, t / seconds);
                _box.volume *= 0.995f;
                yield return null;
            }
            _box.Stop();
            _box.pitch = 1f;
        }

        IEnumerator FadeOut(AudioSource a, float d)
        {
            float v0 = a.volume;
            for (float t = 0; t < d; t += Time.unscaledDeltaTime) { a.volume = Mathf.Lerp(v0, 0, t / d); yield return null; }
            a.Stop();
            a.volume = v0;
        }

        /// <summary>Полная тишина (на всё, включая шаги и удары).</summary>
        public void Silence(bool on) => _silenceTarget = on ? 1f : 0f;
        public void SilenceNow(bool on) { _silenceTarget = _silence = on ? 1f : 0f; AudioListener.volume = 1f - _silence; }

        /// <summary>Глухо, как из-под одеяла (0..1).</summary>
        public void Muffle(float amount) => _muffleTarget = Mathf.Clamp01(amount);

        public void Breath(Vector3 at, float vol = 0.6f) => Sfx.Play(_breath, at, vol, UnityEngine.Random.Range(0.9f, 1.08f), 0.02f);
        public void Whimper(Vector3 at, float vol = 0.5f) => Sfx.Play(_whimper, at, vol, UnityEngine.Random.Range(0.92f, 1.06f), 0.02f);
        public void Heart(float vol = 0.8f) { _oneShot.pitch = 1f; _oneShot.PlayOneShot(_heart, vol); }
        /// <summary>Низкий удар-«понимание»: для внезапных кадров.</summary>
        public void Sting(float vol = 0.9f, float pitch = 1f) { _oneShot.pitch = pitch; _oneShot.PlayOneShot(_sting, vol); }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _silence = Mathf.MoveTowards(_silence, _silenceTarget, dt * (_silenceTarget > _silence ? 6f : 0.8f));
            AudioListener.volume = 1f - _silence;

            var cam = Camera.main;
            if (cam && !_muffle) _muffle = cam.GetComponent<AudioLowPassFilter>() ?? cam.gameObject.AddComponent<AudioLowPassFilter>();
            _muffleAmount = Mathf.MoveTowards(_muffleAmount, _muffleTarget, dt * 0.8f);
            if (_muffle) _muffle.cutoffFrequency = Mathf.Lerp(22000f, 650f, _muffleAmount);

            var g = Game.I;
            float dread = Dread.T;
            bool outside = g && g.Phase is Phase.Morning or Phase.Day;
            bool night = g && g.Phase is Phase.Night or Phase.Bedtime;
            float day = outside ? Mathf.Lerp(0.07f, 0.0f, dread) : 0f;
            float fear = outside ? Mathf.Lerp(0.0f, 0.16f, dread) : night ? 0.05f + 0.08f * dread : 0f;
            if (g && g.Phase == Phase.Title) { day = 0.05f; fear = 0f; }
            Blend(_dayBed, day, dt);
            Blend(_dreadBed, fear, dt);
            _dreadBed.pitch = Mathf.Lerp(1f, 0.82f, dread);

            // Далёкие звуки во дворе: шаги за стеной, глухой стук, дверь. Чем дальше, тем чаще.
            if (outside && Dread.Stage >= 2 && Time.time > _nextDistant && g.sfx)
            {
                _nextDistant = Time.time + UnityEngine.Random.Range(14f, 30f) * Mathf.Lerp(1.3f, 0.5f, dread);
                Vector3 far = g.player.transform.position + Quaternion.Euler(0, UnityEngine.Random.Range(0, 360f), 0) * Vector3.forward * 9f;
                int pick = UnityEngine.Random.Range(0, 3);
                if (pick == 0) Sfx.Play(g.sfx.thud, far, 0.35f, 0.55f, 0.05f);
                else if (pick == 1) Sfx.Play(g.sfx.creak, far, 0.25f, 0.7f, 0.05f);
                else if (Dread.Stage >= 3) Whimper(far, 0.18f);
            }
        }

        static void Blend(AudioSource a, float target, float dt)
        {
            if (target > 0.001f && !a.isPlaying) a.Play();
            a.volume = Mathf.MoveTowards(a.volume, target, dt * 0.05f);
            if (target <= 0.001f && a.volume <= 0.001f && a.isPlaying) a.Stop();
        }

        // ---------------- синтез ----------------

        static AudioClip Make(string name, float seconds, Func<int, float> sample)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static AudioClip Reverse(AudioClip src, string name)
        {
            var d = new float[src.samples];
            src.GetData(d, 0);
            Array.Reverse(d);
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        /// <summary>«Happy Birthday to You» на гребёнке шкатулки (мелодия — общественное достояние).
        /// warp: 0 — ровно; 1 — пружина ослабла: ноты плывут, пропадают, темп проседает к концу.</summary>
        static AudioClip MusicBox(string name, float warp, float tempo, bool _)
        {
            // ноты (МИДИ) и длительности (доли)
            int[] notes = { 74, 74, 76, 74, 79, 78, 74, 74, 76, 74, 81, 79, 74, 74, 86, 83, 79, 78, 76, 84, 84, 83, 79, 81, 79 };
            float[] beats = { .75f, .25f, 1, 1, 1, 2, .75f, .25f, 1, 1, 1, 2, .75f, .25f, 1, 1, 1, 1, 2, .75f, .25f, 1, 1, 1, 3 };
            float beat = 0.46f / tempo;
            var rnd = new System.Random(7);
            var starts = new float[notes.Length];
            float t0 = 0.15f;
            for (int i = 0; i < notes.Length; i++)
            {
                starts[i] = t0;
                float slow = 1f + warp * 0.6f * (i / (float)notes.Length) * (i / (float)notes.Length);
                t0 += beats[i] * beat * slow;
            }
            float total = t0 + 2.2f;
            var freq = new float[notes.Length];
            var amp = new float[notes.Length];
            for (int i = 0; i < notes.Length; i++)
            {
                float detune = warp * (float)(rnd.NextDouble() - 0.5) * 0.9f; // полутона
                freq[i] = 440f * Mathf.Pow(2f, (notes[i] - 69 + 12 + detune) / 12f);
                amp[i] = warp > 0 && rnd.NextDouble() < 0.12 * warp ? 0f : 0.32f; // зубец не задет
            }
            return Make(name, total, i =>
            {
                float t = i / (float)Rate;
                float s = 0;
                float wow = 1f + warp * 0.012f * Mathf.Sin(t * 2.3f);
                for (int k = 0; k < notes.Length; k++)
                {
                    float dtn = t - starts[k];
                    if (dtn < 0 || dtn > 2.6f) continue;
                    float env = Mathf.Exp(-dtn * 2.6f) * Mathf.Min(1f, dtn * 400f);
                    float f = freq[k] * wow;
                    float w = 2f * Mathf.PI * f * dtn;
                    // гребёнка: основной тон + негармонические обертоны, которые гаснут быстрее
                    s += amp[k] * env * (Mathf.Sin(w) + 0.35f * Mathf.Exp(-dtn * 7f) * Mathf.Sin(w * 2.76f) + 0.12f * Mathf.Exp(-dtn * 14f) * Mathf.Sin(w * 5.4f));
                    if (dtn < 0.008f) s += amp[k] * 0.25f * (Hash(i) - 0.5f) * (1f - dtn / 0.008f); // щелчок штифта
                }
                return s * 0.7f;
            });
        }

        /// <summary>Бесшовный гул: частоты округлены до кратных 1/длина, поэтому петля не щёлкает.</summary>
        static AudioClip Pad(string name, float[] chord, float roughness, float gain)
        {
            const float len = 8f;
            var f = new float[chord.Length];
            for (int k = 0; k < chord.Length; k++) f[k] = Mathf.Round(chord[k] * len) / len;
            return Make(name, len, i =>
            {
                float t = i / (float)Rate;
                float s = 0;
                for (int k = 0; k < f.Length; k++)
                {
                    float lfo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t * (k + 1) / len);
                    s += lfo * (Mathf.Sin(2f * Mathf.PI * f[k] * t) + roughness * 0.3f * Mathf.Sin(2f * Mathf.PI * (f[k] * 2f + 1f / len) * t));
                }
                return s / f.Length * gain * 4f;
            });
        }

        static float Hash(int i)
        {
            uint x = (uint)i * 747796405u + 2891336453u;
            x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u;
            return ((x >> 22) ^ x) / (float)uint.MaxValue;
        }

        /// <summary>Детский вдох-выдох: шум через простой фильтр, две огибающие.</summary>
        static AudioClip Breath()
        {
            float lp = 0;
            return Make("breath", 1.5f, i =>
            {
                float t = i / (float)Rate;
                float env = t < 0.6f ? Mathf.Sin(t / 0.6f * Mathf.PI) * 0.7f : t > 0.75f ? Mathf.Sin((t - 0.75f) / 0.7f * Mathf.PI) : 0f;
                float n = Hash(i) * 2f - 1f;
                lp += (n - lp) * (t < 0.6f ? 0.18f : 0.1f);
                return lp * env * 0.9f;
            });
        }

        /// <summary>Короткий всхлип: глиссандо вниз с дрожью.</summary>
        static AudioClip Whimper()
        {
            float ph = 0, lp = 0;
            return Make("whimper", 0.8f, i =>
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(640f, 430f, t / 0.8f) * (1f + 0.03f * Mathf.Sin(t * 38f));
                ph += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Min(1f, t * 20f) * Mathf.Exp(-t * 2.4f) * (0.75f + 0.25f * Mathf.Sin(t * 22f));
                lp += ((Hash(i) * 2 - 1) - lp) * 0.3f;
                return (Mathf.Sin(ph) * 0.5f + Mathf.Sin(ph * 2f) * 0.18f + lp * 0.2f) * env * 0.55f;
            });
        }

        static AudioClip Heart()
        {
            return Make("heart", 1.1f, i =>
            {
                float t = i / (float)Rate;
                float a = Mathf.Exp(-t * 18f) * Mathf.Sin(2f * Mathf.PI * 52f * t);
                float t2 = t - 0.28f;
                float b = t2 > 0 ? Mathf.Exp(-t2 * 22f) * Mathf.Sin(2f * Mathf.PI * 46f * t2) * 0.7f : 0f;
                return (a + b) * 0.95f;
            });
        }

        static AudioClip Sting()
        {
            return Make("sting", 3.2f, i =>
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 1.1f);
                float s = Mathf.Sin(2f * Mathf.PI * 41f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 43.5f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 123f * t * (1f - t * 0.05f));
                return s * env * 0.45f;
            });
        }
    }
}

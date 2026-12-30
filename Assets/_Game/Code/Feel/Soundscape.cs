using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Звук распада. Только настоящие записи из <see cref="AudioBank"/>: ничего не синтезируется.
    /// Страх строится из тех же звуков двора — ниже, глуше, не вовремя. Тишина — тоже инструмент: <see cref="Silence"/>.</summary>
    public class Soundscape : MonoBehaviour
    {
        public static Soundscape I { get; private set; }

        public enum Box { Clean, Warped, Reversed }

        AudioSource _box, _bed, _oneShot;
        AudioLowPassFilter _muffle;
        Coroutine _boxRun;
        float _silence, _silenceTarget, _muffleAmount, _muffleTarget;
        float _nextDistant;

        static AudioBank Bank => Game.I ? Game.I.sfx : null;
        public bool Silent => _silenceTarget > 0.5f;

        void Awake()
        {
            I = this;
            _box = Source("MusicBox", false);
            _box.minDistance = 1.2f;
            _box.maxDistance = 14f;
            _bed = Source("DreadBed", true);
            _oneShot = Source("OneShot", false);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            AudioListener.volume = 1f;
        }

        AudioSource Source(string sourceName, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 0f;
            a.rolloffMode = AudioRolloffMode.Linear;
            return a;
        }

        // ---------------- шкатулка ----------------

        public bool BoxPlaying => _boxRun != null;

        /// <summary>Завести шкатулку. С записью в банке (musicBox) играет её: чисто, проседая или задом наперёд.
        /// Без записи слышен только завод: пружина тикает, а мелодии нет.</summary>
        public void PlayBox(Box kind, Vector3 at, float volume = 0.8f, float pitch = 1f)
        {
            StopBox();
            _boxRun = StartCoroutine(RunBox(kind, at, volume, pitch));
        }

        public void StopBox()
        {
            if (_boxRun != null) StopCoroutine(_boxRun);
            _boxRun = null;
            _box.Stop();
        }

        IEnumerator RunBox(Box kind, Vector3 at, float volume, float pitch)
        {
            var bank = Bank;
            if (bank && bank.musicBox)
            {
                _box.clip = bank.musicBox;
                _box.transform.position = at;
                _box.spatialBlend = 0.8f;
                _box.volume = volume;
                float speed = pitch * (kind == Box.Warped ? 0.82f : 1f);
                _box.pitch = kind == Box.Reversed ? -speed : speed;
                _box.Play();
                if (kind == Box.Reversed) _box.time = Mathf.Max(0f, bank.musicBox.length - 0.05f);
                while (_box.isPlaying)
                {
                    if (kind == Box.Warped) _box.pitch = Mathf.MoveTowards(_box.pitch, 0.55f, Time.deltaTime * 0.012f);
                    yield return null;
                }
            }
            else if (bank)
            {
                // Пружина раскручивается: тики ускоряются, потом сходят на нет.
                float low = kind == Box.Clean ? 1.25f : kind == Box.Warped ? 0.9f : 0.62f;
                for (int i = 0; i < 22; i++)
                {
                    float k = i / 21f;
                    Sfx.Play(bank.tick, at, volume * Mathf.Lerp(0.6f, 0.25f, k), pitch * low * Mathf.Lerp(1f, 0.8f, k), 0.03f);
                    yield return new WaitForSeconds(Mathf.Lerp(0.16f, 0.6f, k * k));
                }
                Sfx.Play(bank.squeak, at, volume * 0.3f, pitch * low);
            }
            _boxRun = null;
        }

        // ---------------- тишина и глухота ----------------

        /// <summary>Полная тишина (на всё, включая шаги и удары).</summary>
        public void Silence(bool on) => _silenceTarget = on ? 1f : 0f;
        public void SilenceNow(bool on) { _silenceTarget = _silence = on ? 1f : 0f; AudioListener.volume = 1f - _silence; }

        /// <summary>Глухо, как из-под одеяла (0..1).</summary>
        public void Muffle(float amount) => _muffleTarget = Mathf.Clamp01(amount);

        /// <summary>Вернуть обычный звук (утро, прыжок по дням из F1).</summary>
        public void ResetAll()
        {
            StopBox();
            SilenceNow(false);
            _muffleTarget = _muffleAmount = 0f;
        }

        // ---------------- короткие звуки ----------------

        /// <summary>Дыхание рядом: запись выдоха, которым задувают свечи, медленнее.</summary>
        public void Breath(Vector3 at, float vol = 0.6f)
        {
            if (Bank) Sfx.Play(Bank.blow, at, vol * 0.7f, 0.62f, 0.08f);
        }

        /// <summary>Тихий всхлип: почти голос, но не голос. Единственный синтезированный звук, взят из хоррор-версии.</summary>
        public void Whimper(Vector3 at, float vol = 0.5f)
        {
            if (!_whimper) _whimper = MakeWhimper();
            Sfx.Play(_whimper, at, vol, Random.Range(0.86f, 1.06f), 0.03f);
        }

        static AudioClip _whimper;
        static AudioClip MakeWhimper()
        {
            const int rate = 22050;
            const float len = 0.8f;
            var data = new float[(int)(rate * len)];
            float phase = 0f, low = 0f;
            var rnd = new System.Random(5);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float f = Mathf.Lerp(640f, 430f, t / len) * (1f + 0.03f * Mathf.Sin(t * 38f));
                phase += 2f * Mathf.PI * f / rate;
                float env = Mathf.Min(1f, t * 20f) * Mathf.Exp(-t * 2.4f) * (0.75f + 0.25f * Mathf.Sin(t * 22f)) * Mathf.Clamp01((len - t) * 12f);
                low += ((float)rnd.NextDouble() * 2f - 1f - low) * 0.3f;
                data[i] = (Mathf.Sin(phase) * 0.5f + Mathf.Sin(phase * 2f) * 0.18f + low * 0.2f) * env * 0.55f;
            }
            var clip = AudioClip.Create("whimper", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Два глухих толчка: сердце.</summary>
        public void Heart(float vol = 0.8f)
        {
            if (!Bank) return;
            Sfx.Play(Bank.thump, ListenerPos, vol, 0.6f, 0.02f);
            Sfx.PlayDelayed(Bank.thump, ListenerPos, 0.28f, vol * 0.7f, 0.52f, 0.02f);
        }

        /// <summary>Низкий удар-«понимание» для внезапных кадров.</summary>
        public void Sting(float vol = 0.9f, float pitch = 1f)
        {
            var b = Bank;
            if (!b || b.breakBoom == null || b.breakBoom.Length == 0 || !b.breakBoom[0]) return;
            _oneShot.pitch = 0.55f * pitch;
            _oneShot.PlayOneShot(b.breakBoom[0], vol);
        }

        static Vector3 ListenerPos => Game.I && Game.I.player ? Game.I.player.cam.transform.position : Vector3.zero;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _silence = Mathf.MoveTowards(_silence, _silenceTarget, dt * (_silenceTarget > _silence ? 6f : 0.8f));
            AudioListener.volume = 1f - _silence;

            _muffleAmount = Mathf.MoveTowards(_muffleAmount, _muffleTarget, dt * 0.8f);
            if (!_muffle && _muffleAmount > 0f && Camera.main) _muffle = Camera.main.gameObject.AddComponent<AudioLowPassFilter>();
            if (_muffle)
            {
                _muffle.enabled = _muffleAmount > 0.001f;
                _muffle.cutoffFrequency = Mathf.Lerp(22000f, 650f, Mathf.Sqrt(_muffleAmount));
            }

            var g = Game.I;
            if (!g || !g.sfx) return;
            int stage = Dread.Stage;
            bool outside = g.Phase is Phase.Morning or Phase.Day;

            // Со второй стадии ночной гул дома слышен и днём — ниже и всё громче. Птиц глушит Sfx.
            float bed = outside && stage >= 2 ? Mathf.Lerp(0.04f, 0.26f, (stage - 2) / 4f) : 0f;
            if (g.sfx.nightTone)
            {
                if (bed > 0f && !_bed.isPlaying) { _bed.clip = g.sfx.nightTone; _bed.pitch = 0.6f; _bed.volume = 0f; _bed.Play(); }
                _bed.volume = Mathf.MoveTowards(_bed.volume, bed, dt * 0.05f);
                if (bed <= 0f && _bed.isPlaying && _bed.volume <= 0.0005f) _bed.Stop();
            }

            // Далёкие звуки за стенами: шаг, дверь, скрип. Чем дальше, тем чаще.
            if (outside && stage >= 2 && !g.Cinematic && Time.time > _nextDistant)
            {
                bool first = _nextDistant <= 0f;
                _nextDistant = Time.time + Random.Range(14f, 30f) * Mathf.Lerp(1.3f, 0.5f, Dread.T);
                if (first) return;
                Vector3 far = g.player.transform.position + Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward * 9f;
                int pick = Random.Range(0, 3);
                if (pick == 0) Sfx.Play(g.sfx.thud, far, 0.35f, 0.55f, 0.05f);
                else if (pick == 1) Sfx.Play(g.sfx.creak, far, 0.25f, 0.7f, 0.05f);
                else if (stage >= 3) Whimper(far, 0.18f);
            }
        }
    }
}

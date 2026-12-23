using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Пул источников звука. Не повторяет один и тот же вариант подряд и чуть гуляет по высоте.</summary>
    public class Sfx : MonoBehaviour
    {
        static Sfx _i;
        readonly List<AudioSource> _pool = new();
        AudioSource _nightBed;
        // Candy uses a separate small 2D voice pool, not the generic spatial impact queue.
        readonly AudioSource[] _candyVoices = new AudioSource[2];
        AudioSource _goldVoice;
        double _lastCandyAt = double.NegativeInfinity;
        double _lastGoldAt = double.NegativeInfinity;
        readonly Dictionary<AudioClip[], int> _last = new();
        int _next;

        void Awake()
        {
            _i = this;
            // A separate 2D bed preserves the authored room-tone loop and never steals a transient voice.
            _nightBed = gameObject.AddComponent<AudioSource>();
            _nightBed.playOnAwake = false;
            _nightBed.loop = true;
            _nightBed.spatialBlend = 0f;
            _nightBed.volume = 0f;
            _nightBed.priority = 180;
            for (int i = 0; i < _candyVoices.Length; i++)
                _candyVoices[i] = CreatePickupVoice("CandyPickup" + i);
            _goldVoice = CreatePickupVoice("GoldCandyPickup");
            for (int i = 0; i < 20; i++)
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
            }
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
            double now = AudioSettings.dspTime;
            AudioSource voice = null;
            AudioClip clip;
            if (gold)
            {
                // Distinct reward, but don't pile several long chimes on top of each other.
                if (!_goldVoice || now - _lastGoldAt < 0.35 || _goldVoice.isPlaying) return false;
                voice = _goldVoice;
                clip = Choose(bank.pickup);
                if (!clip) return false;
                _lastGoldAt = now;
                voice.pitch = 1.12f;
                voice.volume = 0.78f;
            }
            else
            {
                if (now - _lastCandyAt < 0.075) return false;
                foreach (var a in _candyVoices)
                    if (a && !a.isPlaying) { voice = a; break; }
                if (!voice) return false;
                clip = Choose(bank.candy);
                if (!clip) clip = Choose(bank.pickup);
                if (!clip) return false;
                _lastCandyAt = now;
                // Very small combo lift, no previous 40% squeal/pitch escalation.
                voice.pitch = 1f + Mathf.Min(Mathf.Max(combo, 0), 4) * 0.022f + Random.Range(-0.02f, 0.02f);
                voice.volume = 0.72f;
            }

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
            var clip = g && g.sfx ? g.sfx.nightTone : null;
            bool night = g && g.Phase == Phase.Night && clip != null;
            if (night && _nightBed.clip != clip)
            {
                _nightBed.Stop();
                _nightBed.clip = clip;
                _nightBed.volume = 0f;
            }
            if (night && !_nightBed.isPlaying) _nightBed.Play();

            // 30s seamless authentic room recording; quiet under localized creaks & gameplay.
            float target = night ? 0.30f : 0f;
            _nightBed.volume = Mathf.MoveTowards(_nightBed.volume, target, Time.unscaledDeltaTime * 0.22f);
            if (!night && _nightBed.isPlaying && _nightBed.volume <= 0.0001f) _nightBed.Stop();
        }

        void OnDestroy()
        {
            if (_i == this) _i = null;
        }

        public static void Play(AudioClip[] variants, Vector3 pos, float volume = 1f, float pitch = 1f, float jitter = 0.08f)
        {
            if (_i == null) return;
            Play(_i.Choose(variants), pos, volume, pitch, jitter);
        }

        public static void Play(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, float jitter = 0.08f)
        {
            if (_i == null || clip == null) return;
            var a = _i._pool[_i._next];
            _i._next = (_i._next + 1) % _i._pool.Count;
            a.transform.position = pos;
            a.pitch = pitch * (1f + Random.Range(-jitter, jitter)) * Mathf.Max(0.2f, Time.timeScale > 0.5f ? 1f : 0.85f);
            a.volume = volume;
            a.clip = clip;
            a.Play();
        }

        /// <summary>Звук «в голове» (без положения в мире).</summary>
        public static void Play2D(AudioClip[] variants, float volume = 1f, float pitch = 1f)
        {
            if (_i == null) return;
            var cam = Camera.main;
            Play(variants, cam ? cam.transform.position : Vector3.zero, volume, pitch, 0.04f);
        }
    }
}

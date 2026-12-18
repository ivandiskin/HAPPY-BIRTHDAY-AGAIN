using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Пул источников звука. Не повторяет один и тот же вариант подряд и чуть гуляет по высоте.</summary>
    public class Sfx : MonoBehaviour
    {
        static Sfx _i;
        readonly List<AudioSource> _pool = new();
        readonly Dictionary<AudioClip[], int> _last = new();
        int _next;

        void Awake()
        {
            _i = this;
            for (int i = 0; i < 16; i++)
            {
                var go = new GameObject("sfx" + i);
                go.transform.SetParent(transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0.6f;
                a.minDistance = 2f;
                a.maxDistance = 25f;
                a.rolloffMode = AudioRolloffMode.Linear;
                _pool.Add(a);
            }
        }

        public static void Play(AudioClip[] variants, Vector3 pos, float volume = 1f, float pitch = 1f, float pitchJitter = 0.08f)
        {
            if (_i == null || variants == null || variants.Length == 0) return;
            int idx = Random.Range(0, variants.Length);
            if (variants.Length > 1 && _i._last.TryGetValue(variants, out int prev) && prev == idx)
                idx = (idx + 1 + Random.Range(0, variants.Length - 1)) % variants.Length;
            _i._last[variants] = idx;
            Play(variants[idx], pos, volume, pitch, pitchJitter);
        }

        public static AudioSource Play(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, float pitchJitter = 0.05f)
        {
            if (_i == null || clip == null) return null;
            var a = _i._pool[_i._next];
            _i._next = (_i._next + 1) % _i._pool.Count;
            a.transform.position = pos;
            a.clip = clip;
            a.spatialBlend = 0.6f;
            a.volume = volume;
            a.pitch = pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
            a.Play();
            return a;
        }

        /// <summary>Звук "в голове" (интерфейс, покупки).</summary>
        public static void Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            var a = Play(clip, Camera.main ? Camera.main.transform.position : Vector3.zero, volume, pitch, 0.02f);
            if (a != null) a.spatialBlend = 0f;
        }
    }
}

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

        public static void Play(AudioClip[] variants, Vector3 pos, float volume = 1f, float pitch = 1f, float jitter = 0.08f)
        {
            if (_i == null || variants == null || variants.Length == 0) return;
            int idx = Random.Range(0, variants.Length);
            if (variants.Length > 1 && _i._last.TryGetValue(variants, out int prev) && prev == idx)
                idx = (idx + 1 + Random.Range(0, variants.Length - 1)) % variants.Length;
            _i._last[variants] = idx;
            Play(variants[idx], pos, volume, pitch, jitter);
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

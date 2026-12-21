using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Короткая остановка кадра. Новый вызов перехватывает восстановление у старого.</summary>
    public class HitStop : MonoBehaviour
    {
        static HitStop _i;
        static int _id;
        /// <summary>Обычная скорость игры (бот-тестер ускоряет).</summary>
        public static float BaseScale = 1f;
        public static bool Paused;

        void Awake()
        {
            _i = this;
            Time.timeScale = BaseScale;
        }

        public static void Do(float duration)
        {
            if (_i == null || duration <= 0 || Paused) return;
            _i.StartCoroutine(_i.Run(duration));
        }

        public static void SetPaused(bool p)
        {
            Paused = p;
            Time.timeScale = p ? 0f : BaseScale;
        }

        IEnumerator Run(float duration)
        {
            int my = ++_id;
            Time.timeScale = 0.04f * BaseScale;
            yield return new WaitForSecondsRealtime(duration / Mathf.Max(1f, BaseScale));
            if (my == _id && !Paused) Time.timeScale = BaseScale;
        }
    }
}

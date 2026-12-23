using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Короткая остановка кадра и, по желанию, плавный выход через замедление.
    /// Новый вызов перехватывает восстановление у старого.</summary>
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

        /// <param name="freeze">Секунды почти полной остановки (реальное время).</param>
        /// <param name="slow">Скорость сразу после остановки (1 — без замедления).</param>
        /// <param name="slowTime">За сколько секунд вернуться к обычной скорости.</param>
        public static void Do(float freeze, float slow = 1f, float slowTime = 0f)
        {
            if (_i == null || freeze <= 0 || Paused) return;
            _i.StartCoroutine(_i.Run(freeze, slow, slowTime));
        }

        public static void SetPaused(bool p)
        {
            Paused = p;
            Time.timeScale = p ? 0f : BaseScale;
        }

        IEnumerator Run(float freeze, float slow, float slowTime)
        {
            int my = ++_id;
            float speed = Mathf.Max(1f, BaseScale);
            Time.timeScale = 0.04f * BaseScale;
            yield return new WaitForSecondsRealtime(freeze / speed);
            for (float t = 0; t < slowTime / speed && my == _id; t += Time.unscaledDeltaTime)
            {
                if (!Paused)
                {
                    float k = t * speed / slowTime;
                    Time.timeScale = Mathf.Lerp(slow, 1f, k * k) * BaseScale;
                }
                yield return null;
            }
            if (my == _id && !Paused) Time.timeScale = BaseScale;
        }
    }
}

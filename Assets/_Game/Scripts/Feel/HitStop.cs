using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Короткая остановка кадра. Новый вызов перехватывает восстановление у старого.</summary>
    public class HitStop : MonoBehaviour
    {
        static HitStop _i;
        static int _id;
        public static bool Paused; // меню паузы держит timeScale = 0, hit-stop его не трогает
        /// <summary>Обычная скорость игры (автотест ускоряет).</summary>
        public static float BaseScale = 1f;

        void Awake() => _i = this;

        public static void Do(float duration)
        {
            if (_i == null || duration <= 0 || Paused) return;
            _i.StartCoroutine(_i.Run(duration));
        }

        IEnumerator Run(float duration)
        {
            int my = ++_id;
            Time.timeScale = 0.03f * BaseScale;
            yield return new WaitForSecondsRealtime(duration);
            if (my == _id && !Paused) Time.timeScale = BaseScale;
        }
    }
}

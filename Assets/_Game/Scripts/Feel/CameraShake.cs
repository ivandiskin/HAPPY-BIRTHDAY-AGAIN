using UnityEngine;

namespace HBA
{
    /// <summary>Тряска от "травмы": лёгкие удары почти не трясут, тяжёлые — заметно.
    /// Висит на пустом объекте между головой игрока и камерой, двигает только его.</summary>
    public class CameraShake : MonoBehaviour
    {
        public static CameraShake I { get; private set; }
        public static bool Enabled = true;

        float _trauma;
        float _t;

        void Awake() => I = this;

        public static void Add(float amount)
        {
            if (I == null || !Enabled) return;
            I._trauma = Mathf.Clamp01(I._trauma + amount);
        }

        void LateUpdate()
        {
            var st = Game.I != null ? Game.I.style : null;
            if (_trauma <= 0f || st == null)
            {
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
                return;
            }
            // Реальное время: во время hit-stop тряска продолжает затухать, а не замирает.
            float dt = Time.unscaledDeltaTime;
            _trauma = Mathf.Max(0, _trauma - st.shakeDecay * dt);
            _t += dt * 28f;
            float s = _trauma * _trauma;
            transform.localRotation = Quaternion.Euler(
                st.shakeMaxAngle * s * Mathf.Sin(_t * 1.7f),
                st.shakeMaxAngle * s * Mathf.Sin(_t * 2.3f + 1f),
                st.shakeMaxAngle * 0.6f * s * Mathf.Sin(_t * 1.1f + 2f));
            transform.localPosition = new Vector3(
                st.shakeMaxOffset * s * Mathf.Sin(_t * 2.9f),
                st.shakeMaxOffset * s * Mathf.Sin(_t * 3.7f + 0.5f), 0);
        }
    }
}

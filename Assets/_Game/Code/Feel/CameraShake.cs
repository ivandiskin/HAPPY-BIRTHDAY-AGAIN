using UnityEngine;

namespace HBA
{
    /// <summary>Тряска от «травмы»: висит на пустом объекте между головой и камерой и двигает только его.</summary>
    public class CameraShake : MonoBehaviour
    {
        static CameraShake _i;
        public float maxAngle = 2.6f;
        public float maxOffset = 0.05f;
        public float decay = 1.8f;

        float _trauma, _t;

        void Awake() => _i = this;

        public static void Add(float amount)
        {
            if (_i) _i._trauma = Mathf.Clamp01(_i._trauma + amount);
        }

        void LateUpdate()
        {
            if (_trauma <= 0f)
            {
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
                return;
            }
            float dt = Time.unscaledDeltaTime;
            _trauma = Mathf.Max(0, _trauma - decay * dt);
            _t += dt * 28f;
            float s = _trauma * _trauma;
            transform.localRotation = Quaternion.Euler(maxAngle * s * Mathf.Sin(_t * 1.7f), maxAngle * s * Mathf.Sin(_t * 2.3f + 1f), maxAngle * 0.6f * s * Mathf.Sin(_t * 1.1f + 2f));
            transform.localPosition = new Vector3(maxOffset * s * Mathf.Sin(_t * 2.9f), maxOffset * s * Mathf.Sin(_t * 3.7f + 0.5f), 0);
        }
    }
}

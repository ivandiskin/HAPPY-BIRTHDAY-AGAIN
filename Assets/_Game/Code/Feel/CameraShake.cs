using UnityEngine;

namespace HBA
{
    /// <summary>Тряска от «травмы» и направленный толчок камеры на пружине.
    /// Висит на пустом объекте между головой и камерой и двигает только его. Время — реальное, чтобы работать в стоп-кадре.</summary>
    public class CameraShake : MonoBehaviour
    {
        static CameraShake _i;
        /// <summary>Общая сила тряски и толчков, 0 — выключено.</summary>
        public static float Strength = 1f;
        public float maxAngle = 2.6f;
        public float maxOffset = 0.05f;
        public float decay = 1.8f;

        const float Omega = 24f, Zeta = 0.5f;
        /// <summary>Импульс скорости, при котором пик пружины равен заданной величине.</summary>
        const float Impulse = Omega / 0.546f;

        Camera _cam;
        float _baseFov, _trauma, _t;
        Vector4 _kick, _kickVel; // x — тангаж, y — рыскание, z — крен, w — угол обзора

        void Awake()
        {
            _i = this;
            _cam = GetComponentInChildren<Camera>();
            if (_cam) _baseFov = _cam.fieldOfView;
        }

        public static void Add(float amount)
        {
            if (_i) _i._trauma = Mathf.Clamp01(_i._trauma + amount);
        }

        /// <summary>Толчок: градусы в пике. pitch больше нуля — вниз, fov меньше нуля — «наезд».</summary>
        public static void Kick(float pitch, float yaw, float roll, float fov = 0f)
        {
            if (!_i) return;
            _i._kickVel += new Vector4(pitch, yaw, roll, fov) * Impulse;
            float m = _i._kickVel.magnitude;
            if (m > 9f * Impulse) _i._kickVel *= 9f * Impulse / m;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (HitStop.Paused) return;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _kickVel += (-Omega * Omega * _kick - 2f * Zeta * Omega * _kickVel) * h;
                _kick += _kickVel * h;
            }
            if (_kick.sqrMagnitude < 1e-6f && _kickVel.sqrMagnitude < 1e-4f) _kick = _kickVel = Vector4.zero;

            _trauma = Mathf.Max(0, _trauma - decay * dt);
            _t += dt * 28f;
            float s = _trauma * _trauma * Strength;
            Vector4 k = _kick * Strength;
            transform.localRotation = Quaternion.Euler(
                k.x + maxAngle * s * Mathf.Sin(_t * 1.7f),
                k.y + maxAngle * s * Mathf.Sin(_t * 2.3f + 1f),
                k.z + maxAngle * 0.6f * s * Mathf.Sin(_t * 1.1f + 2f));
            transform.localPosition = new Vector3(maxOffset * s * Mathf.Sin(_t * 2.9f), maxOffset * s * Mathf.Sin(_t * 3.7f + 0.5f), 0);
            if (_cam && _baseFov > 0f) _cam.fieldOfView = _baseFov + k.w;
        }
    }
}

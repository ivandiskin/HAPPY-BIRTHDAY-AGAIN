using UnityEngine;

namespace HBA
{
    /// <summary>Качели, доска-качалка, лошадка на пружине: удар раскачивает, а в тишине они чуть двигаются сами.</summary>
    public class Springy : MonoBehaviour, IHittable
    {
        [Tooltip("Что поворачивается.")]
        public Transform pivot;
        public Vector3 axis = Vector3.right;
        public float maxAngle = 55f, stiffness = 9f, damping = 0.35f;
        [Tooltip("Сам по себе, градусы: днём и ночью.")]
        public float idleDay = 1.5f, idleNight = 11f;
        public float push = 95f;
        [Tooltip("Скрип на краях размаха.")]
        public bool creaks = true;

        Quaternion _rest;
        float _angle, _vel, _seed, _nextCreak;

        void Awake()
        {
            if (!pivot) pivot = transform;
            _rest = pivot.localRotation;
            _seed = Mathf.Abs(transform.position.x * 3.1f + transform.position.z * 1.7f);
        }

        public void OnBatHit(BatHit hit)
        {
            var g = Game.I;
            if (!g) return;
            g.OnSceneryHit();
            Vector3 world = pivot.parent ? pivot.parent.TransformDirection(_rest * axis) : _rest * axis;
            Vector3 arm = hit.point - pivot.position;
            float side = Mathf.Sign(Vector3.Dot(Vector3.Cross(world, arm), hit.direction));
            _vel += side * push * (hit.heavy || hit.bat ? 1.5f : 1f);
            Fx.Impact(hit.point, hit.direction, 0.7f, hit.bat);
            Sfx.Play(hit.bat ? g.sfx.hitBat : g.sfx.hit, hit.point, 0.5f, 1.2f);
            if (creaks) Sfx.Play(g.sfx.creak, pivot.position, 0.35f, 1.2f);
        }

        void Update()
        {
            var g = Game.I;
            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            float night = g && g.Phase == Phase.Night ? 1f : 0f;
            float idle = Mathf.Lerp(idleDay, idleNight, night) * Mathf.Sin(Time.time * Mathf.Sqrt(stiffness) * 0.98f + _seed);
            _vel += (-stiffness * _angle - damping * _vel) * dt;
            _angle = Mathf.Clamp(_angle + _vel * dt, -maxAngle, maxAngle);
            if (Mathf.Abs(_angle) >= maxAngle) _vel *= -0.3f;
            pivot.localRotation = _rest * Quaternion.AngleAxis(_angle + idle, axis);
            if (creaks && night > 0f && g.sfx && Time.time > _nextCreak)
            {
                if (_nextCreak > 0f) Sfx.Play(g.sfx.creak, pivot.position, 0.22f, 1.25f, 0.05f);
                _nextCreak = Time.time + Random.Range(3.2f, 5.5f);
            }
        }
    }
}

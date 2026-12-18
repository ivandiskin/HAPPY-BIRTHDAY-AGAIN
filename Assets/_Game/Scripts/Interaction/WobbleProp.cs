using UnityEngine;

namespace HBA
{
    /// <summary>Предмет, который смешно реагирует на удар: качается, пылит, мигает светом.</summary>
    public class WobbleProp : MonoBehaviour, IHittable
    {
        public Transform pivot;
        public Light flickerLight;
        public bool dust;
        public float stiffness = 60f, damping = 4f, kick = 25f;
        public AudioClip sound;

        Vector2 _a, _v;
        float _flicker;
        float _lightBase;

        void Start() { if (flickerLight) _lightBase = flickerLight.intensity; }

        public void OnBatHit(BatHit hit)
        {
            if (hit.fromGuest) return;
            Vector3 d = pivot ? pivot.InverseTransformDirection(hit.direction) : hit.direction;
            _v += new Vector2(d.z, -d.x) * kick * 8f;
            if (sound) Sfx.Play(sound, hit.point, 0.9f, 1f, 0.12f);
            else Sfx.Play(Game.I.style.thud, hit.point, 0.9f);
            if (dust) Fx.Dust(hit.point, 20);
            _flicker = 0.8f;
            CameraShake.Add(0.12f);
        }

        void Update()
        {
            _v += (-stiffness * _a - damping * _v) * Time.deltaTime;
            _a += _v * Time.deltaTime;
            if (pivot) pivot.localRotation = Quaternion.Euler(_a.x, 0, _a.y);
            if (flickerLight)
            {
                _flicker = Mathf.Max(0, _flicker - Time.deltaTime);
                flickerLight.intensity = _flicker > 0 && Random.value < 0.4f ? _lightBase * 0.15f : _lightBase;
            }
        }
    }
}

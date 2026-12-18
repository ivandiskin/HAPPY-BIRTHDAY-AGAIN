using UnityEngine;

namespace HBA
{
    /// <summary>Шарик: ударь — лопнет.</summary>
    public class Balloon : MonoBehaviour, IHittable
    {
        public GameObject body;
        float _phase;

        void Start() => _phase = Random.value * 10f;

        void Update()
        {
            // шарики ленивые: медленно покачиваются
            if (body.activeSelf) transform.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 0.6f + _phase) * 4f, 0, Mathf.Sin(Time.time * 0.45f + _phase) * 5f);
        }

        public void OnBatHit(BatHit hit)
        {
            if (!body.activeSelf || hit.fromGuest) return;
            body.SetActive(false);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Sfx.Play(Game.I.style.balloonPop, hit.point, 1f, 1f, 0.15f);
            Fx.Confetti(hit.point, 25);
            CameraShake.Add(0.25f);
        }
    }
}

using UnityEngine;

namespace HBA
{
    /// <summary>Гость Гоша. Появляется после покупки и сам лупит пиньяту палочкой.
    /// Двигается рывками, без плавности — так задумано.</summary>
    public class Guest : MonoBehaviour, IHittable
    {
        public PinataHanger hanger;
        public GameObject visual;
        public Transform armPivot;
        public Transform head;
        [Tooltip("Если гостя ещё нет — откуда дудит дудка при поломке.")]
        public Transform fallbackHornPoint;
        public Vector3 armUp = new(-150, 0, 0);
        public Vector3 armDown = new(-60, 0, 0);
        public Vector3 armRest = new(-10, 0, 10);
        public float reach = 2.2f;

        float _timer;
        float _armState; // >0 — рука поднята
        float _twitchTimer;
        float _hurt;

        Game G => Game.I;

        void Start()
        {
            G.UpgradeBought += k => { if (k == UpgradeKind.Guest) Refresh(true); };
            G.PinataDefeated += (_, _) => Toot();
            Refresh(false);
        }

        void Refresh(bool justBought)
        {
            bool on = G.Data.guestLevel > 0;
            if (visual.activeSelf != on) visual.SetActive(on);
            if (justBought && on)
            {
                Fx.Confetti(transform.position + Vector3.up, 20);
                Sfx.Play(G.style.horn, transform.position + Vector3.up, 0.8f, 1.3f);
            }
        }

        void Toot()
        {
            var at = visual.activeSelf ? head : fallbackHornPoint;
            if (at) Sfx.Play(G.style.horn, at.position, 0.9f, Random.Range(0.9f, 1.15f), 0f);
        }

        void Update()
        {
            if (!visual.activeSelf) return;
            float rate = G.GuestHitsPerSecond;
            var p = hanger.Current;
            bool canHit = !G.Finished && p != null && p.gameObject.activeSelf && !p.Broken && Vector3.Distance(transform.position, p.Center) < reach + 1f;

            // голова дёргается в случайные моменты
            _twitchTimer -= Time.deltaTime;
            if (_twitchTimer <= 0)
            {
                _twitchTimer = Random.Range(0.25f, 1.2f);
                head.localRotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(-25f, 25f), Random.Range(-15f, 15f));
            }

            if (_hurt > 0)
            {
                _hurt -= Time.deltaTime;
                visual.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_hurt * 60f) * 8f);
            }
            else visual.transform.localRotation = Quaternion.identity;

            if (canHit && rate > 0)
            {
                // смотрит на пиньяту
                Vector3 to = Vector3.ProjectOnPlane(p.Center - transform.position, Vector3.up);
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);

                _timer += Time.deltaTime;
                float interval = 1f / rate;
                if (_armState <= 0 && _timer >= interval - 0.12f) _armState = 0.12f; // замах — рывком
                if (_timer >= interval)
                {
                    _timer = 0;
                    p.OnBatHit(new BatHit
                    {
                        point = p.Center + (transform.position - p.Center).normalized * 0.2f,
                        direction = (p.Center - transform.position).normalized,
                        damage = G.Damage,
                        fromGuest = true
                    });
                }
            }

            if (_armState > 0)
            {
                _armState -= Time.deltaTime;
                armPivot.localRotation = Quaternion.Euler(_armState > 0 ? armUp : armDown);
            }
            else if (!canHit) armPivot.localRotation = Quaternion.Euler(armRest);
        }

        public void OnBatHit(BatHit hit)
        {
            if (hit.fromGuest) return;
            _hurt = 0.4f;
            Sfx.Play(G.style.squeak, head.position, 1f, Random.Range(0.9f, 1.3f));
            CameraShake.Add(0.1f);
        }
    }
}

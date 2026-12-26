using UnityEngine;

namespace HBA
{
    /// <summary>Мама. Днём стоит во дворе и машет, ночью ждёт у кровати с маленьким тортом.
    /// Улыбка всегда одна и та же. Голова поворачивается за игроком чуть быстрее, чем стоило бы.</summary>
    public class Mom : MonoBehaviour
    {
        public Transform head, armL, armR;
        public GameObject smallCake;
        public Transform smallCakeFlame;
        [Tooltip("Насколько голова может повернуться за игроком, градусов.")]
        public float headTurn = 70f;

        public bool Waving { get; set; }
        bool _holding;
        Quaternion _headBase = Quaternion.identity, _armLBase = Quaternion.identity, _armRBase = Quaternion.identity;
        float _wave, _cakeW;
        Light _candleLamp;
        public const float CandleIntensity = .14f;
        const float CandleRange = 1.35f;


        void Awake()
        {
            if (head) _headBase = head.localRotation;
            if (armL) _armLBase = armL.localRotation;
            if (armR) _armRBase = armR.localRotation;
            if (smallCakeFlame)
            {
                _candleLamp = smallCakeFlame.GetComponentInChildren<Light>(true);
                // This small candle lights the tray and her hands, not the whole bedroom.
                // An instance override keeps the large timer-cake material unchanged.
                var renderer = smallCakeFlame.GetComponent<Renderer>();
                if (renderer)
                {
                    var paint = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(paint);
                    Color amber = new(1.20f, .82f, .22f);
                    paint.SetColor("_BaseColor", amber);
                    paint.SetColor("_Color", amber);
                    paint.SetColor("_EmissionColor", new Color(.8f, .24f, .018f));
                    renderer.SetPropertyBlock(paint);
                }
                RestoreCandleLight();
            }
        }

        public void DayMode(Transform spot)
        {
            Place(spot.position, spot.rotation);
            _holding = false;
            Waving = false;
            if (smallCake) smallCake.SetActive(false);
        }

        public void BedMode(Transform spot, Transform lookAt)
        {
            Vector3 fwd = lookAt ? Vector3.ProjectOnPlane(lookAt.position - spot.position, Vector3.up) : spot.forward;
            Place(spot.position, fwd.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(fwd) : spot.rotation);
            _holding = true;
            Waving = false;
            if (smallCake) smallCake.SetActive(true);
            if (smallCakeFlame)
            {
                RestoreCandleLight();
                smallCakeFlame.gameObject.SetActive(true);
            }
        }

        public void RestoreCandleLight()
        {
            if (!_candleLamp) return;
            _candleLamp.intensity = CandleIntensity;
            _candleLamp.range = CandleRange;
            _candleLamp.color = new Color(1f, .62f, .30f);
        }

        void Place(Vector3 p, Quaternion r) => transform.SetPositionAndRotation(p, r);

        public void Say(string line, float seconds)
        {
            var g = Game.I;
            if (string.IsNullOrEmpty(line)) return;
            if (g && g.Hud) g.Hud.Subtitle(Dread.MomName(_stage), line, seconds);
        }

        // ---------------- распад ----------------
        int _stage;
        float _twitch;
        /// <summary>Сцена «тишины»: голову и руки ведёт режиссёр.</summary>
        public bool Frozen { get; set; }

        /// <summary>Чем дальше, тем меньше мама машет и тем дальше поворачивается голова — за пределы, где шее положено остановиться.</summary>
        public void Unsettle(int stage)
        {
            _stage = stage;
            headTurn = stage >= 5 ? 175f : stage >= 3 ? 110f : 70f;
        }

        public bool WavesToday => _stage < 4;

        /// <summary>Голова поворачивается к игроку без ограничений (используется, когда всё остальное замерло).</summary>
        public void StareAtPlayer(float dt)
        {
            var g = Game.I;
            if (!head || !g || !g.player) return;
            Vector3 to = transform.InverseTransformPoint(g.player.cam.transform.position) - transform.InverseTransformPoint(head.position);
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -25f, 25f);
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(pitch, yaw, 0) * _headBase, 1f - Mathf.Exp(-3f * dt));
        }

        // Arms are single rigid meshes with their origins at the shoulders. Aim the
        // existing palms just below the rim; the plate itself stays level while offered.
        void SupportPlate(Transform arm, Quaternion bind, float dt)
        {
            if (!arm) return;
            float side = Mathf.Sign(transform.InverseTransformPoint(arm.position).x);
            Vector3 palm = smallCake.transform.position + transform.right * (side * .13f) - Vector3.up * .027f;
            Quaternion basis = arm.parent ? arm.parent.rotation : Quaternion.identity;
            Vector3 down = transform.rotation * new Vector3(side * .070f, -.622f, .029f);
            Quaternion target = Quaternion.Inverse(basis) * Quaternion.FromToRotation(down, palm - arm.position) * basis * bind;
            arm.localRotation = Quaternion.Slerp(arm.localRotation, target, 1f - Mathf.Exp(-16f * dt));
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            var g = Game.I;
            if (Frozen) return;
            // голова — за игроком (или за камерой сцены у кровати)
            if (head && g && g.player)
            {
                Transform target = g.player.cam.transform;
                if (target)
                {
                    Vector3 to = transform.InverseTransformPoint(target.position) - transform.InverseTransformPoint(head.position);
                    float yaw = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -headTurn, headTurn);
                    float pitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -25f, 25f);
                    var want = Quaternion.Euler(pitch, yaw, 0) * _headBase;
                    // поздние стадии: редкий резкий рывок головы, будто кадр пропущен
                    if (_stage >= 3)
                    {
                        _twitch -= dt;
                        if (_twitch <= 0)
                        {
                            _twitch = Random.Range(2.5f, 7f) * (_stage >= 5 ? 0.5f : 1f);
                            want *= Quaternion.Euler(Random.Range(-8f, 8f), 0, Random.Range(-25f, 25f));
                            head.localRotation = want;
                        }
                    }
                    head.localRotation = Quaternion.Slerp(head.localRotation, want, 1f - Mathf.Exp(-9f * dt));
                }
            }

            _cakeW = Mathf.MoveTowards(_cakeW, _holding ? 1f : 0f, dt * 3f);
            _wave += dt * 7f;
            if (g && g.bedtime && g.bedtime.Active && smallCake)
            {
                SupportPlate(armL, _armLBase, dt);
                SupportPlate(armR, _armRBase, dt);
                return;
            }
            if (armR)
            {
                float side = Mathf.Sign(armR.localPosition.x == 0 ? 1 : armR.localPosition.x);
                // машет: рука поднята в сторону и качается
                Quaternion wave = Quaternion.Euler(0, 0, side * (135f + Mathf.Sin(_wave) * 22f));
                Quaternion hold = Quaternion.Euler(-62f, side * -30f, 0);
                Quaternion r = Waving ? wave : Quaternion.identity;
                r = Quaternion.Slerp(r, hold, _cakeW);
                armR.localRotation = Quaternion.Slerp(armR.localRotation, r * _armRBase, 1f - Mathf.Exp(-10f * dt));
            }
            if (armL)
            {
                float side = Mathf.Sign(armL.localPosition.x == 0 ? -1 : armL.localPosition.x);
                Quaternion hold = Quaternion.Euler(-62f, side * -30f, 0);
                Quaternion r = Quaternion.Slerp(Quaternion.identity, hold, _cakeW);
                armL.localRotation = Quaternion.Slerp(armL.localRotation, r * _armLBase, 1f - Mathf.Exp(-10f * dt));
            }
        }
    }
}

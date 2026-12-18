using UnityEngine;

namespace HBA
{
    /// <summary>Бита в руке: замах → удар (попадание в момент касания) → доводка → возврат.
    /// Анимация процедурная, позы задаются в инспекторе.</summary>
    public class BatSwing : MonoBehaviour
    {
        [System.Serializable]
        public struct Pose
        {
            public Vector3 position;
            public Vector3 euler;
            public Pose(Vector3 p, Vector3 e) { position = p; euler = e; }
        }

        [Tooltip("Узел, который двигается (дочерний к камере). В нём лежат виды биты.")]
        public Transform holder;
        [Tooltip("Виды биты по порядку: палка, бейсбольная, абсурдная.")]
        public GameObject[] tiers;
        [Tooltip("С какого уровня биты включается вид с тем же индексом.")]
        public int[] tierFromLevel = { 1, 4, 7 };
        public Transform cam;

        public float reach = 2.4f;
        public float radius = 0.28f;

        public Pose rest = new(new Vector3(0.32f, -0.38f, 0.5f), new Vector3(10, 0, -30));
        public Pose windup = new(new Vector3(0.44f, -0.26f, 0.38f), new Vector3(-25, 5, -65));
        public Pose impact = new(new Vector3(0.12f, -0.30f, 0.58f), new Vector3(78, 0, 25));
        public Pose follow = new(new Vector3(-0.18f, -0.42f, 0.45f), new Vector3(100, 0, 75));
        public Pose missFollow = new(new Vector3(-0.3f, -0.5f, 0.4f), new Vector3(130, 30, 120));
        public Pose hidden = new(new Vector3(0.3f, -0.9f, 0.3f), new Vector3(-40, 0, -30));

        public float windupTime = 0.08f, strikeTime = 0.06f, followTime = 0.09f, recoverTime = 0.2f;

        public bool HasBat { get; private set; }

        enum Phase { Hidden, Raise, Idle, Windup, Strike, Follow, Recover }
        Phase _phase = Phase.Hidden;
        float _t;
        float _lastSwing = -10f;
        bool _queued;
        bool _missed;
        bool _heavyNext;
        Pose _from;
        readonly RaycastHit[] _hits = new RaycastHit[12];

        void Start()
        {
            SetPose(hidden);
            if (Game.I != null)
            {
                Game.I.UpgradeBought += k => { if (k == UpgradeKind.Bat) { _heavyNext = true; RefreshTier(); } };
                if (Game.I.Data.stickTaken) Give(false);
            }
            RefreshTier();
        }

        public void Give(bool animate = true)
        {
            HasBat = true;
            _phase = animate ? Phase.Raise : Phase.Idle;
            _t = 0;
            if (!animate) SetPose(rest);
        }

        public void RefreshTier()
        {
            if (tiers == null || Game.I == null) return;
            int lvl = Game.I.Data.batLevel;
            int active = 0;
            for (int i = 0; i < tierFromLevel.Length; i++) if (lvl >= tierFromLevel[i]) active = i;
            for (int i = 0; i < tiers.Length; i++) if (tiers[i]) tiers[i].SetActive(i == active);
        }

        public void RequestSwing()
        {
            if (!HasBat) return;
            float interval = Game.I ? Game.I.balance.swingInterval : 0.45f;
            if (_phase is Phase.Idle or Phase.Recover && Time.time - _lastSwing >= interval * 0.85f)
                StartSwing();
            else
                _queued = true; // буфер: клик чуть раньше не теряется
        }

        void StartSwing()
        {
            _queued = false;
            _lastSwing = Time.time;
            _from = CurrentPose();
            _phase = Phase.Windup;
            _t = 0;
        }

        void Update()
        {
            _t += Time.deltaTime;
            switch (_phase)
            {
                case Phase.Raise:
                    Blend(hidden, rest, Ease.OutBack(Mathf.Clamp01(_t / 0.35f)));
                    if (_t >= 0.35f) Go(Phase.Idle);
                    break;
                case Phase.Idle:
                    IdleSway();
                    break;
                case Phase.Windup:
                    Blend(_from, windup, Ease.OutCubic(Mathf.Clamp01(_t / windupTime)));
                    if (_t >= windupTime) Go(Phase.Strike);
                    break;
                case Phase.Strike:
                    Blend(windup, impact, Ease.InQuad(Mathf.Clamp01(_t / strikeTime)));
                    if (_t >= strikeTime) { DoHit(); Go(Phase.Follow); }
                    break;
                case Phase.Follow:
                    Blend(impact, _missed ? missFollow : follow, Ease.OutCubic(Mathf.Clamp01(_t / (_missed ? followTime * 1.8f : followTime))));
                    if (_t >= (_missed ? followTime * 1.8f : followTime)) { _from = CurrentPose(); Go(Phase.Recover); }
                    break;
                case Phase.Recover:
                    float rt = _missed ? recoverTime * 1.4f : recoverTime;
                    Blend(_from, rest, Ease.InOutCubic(Mathf.Clamp01(_t / rt)));
                    if (_queued && Time.time - _lastSwing >= (Game.I ? Game.I.balance.swingInterval : 0.45f)) StartSwing();
                    else if (_t >= rt) Go(Phase.Idle);
                    break;
            }
            if (_phase == Phase.Idle && _queued) StartSwing();
        }

        void Go(Phase p) { _phase = p; _t = 0; }

        void IdleSway()
        {
            float s = Mathf.Sin(Time.time * 1.3f);
            holder.localPosition = rest.position + new Vector3(0, s * 0.006f, 0);
            holder.localRotation = Quaternion.Euler(rest.euler + new Vector3(s * 1.2f, 0, Mathf.Sin(Time.time * 0.9f) * 1.5f));
        }

        void DoHit()
        {
            var st = Game.I ? Game.I.style : null;
            _missed = false;
            var ray = new Ray(cam.position, cam.forward);
            int n = Physics.SphereCastNonAlloc(ray, radius, _hits, reach, ~(1 << 2), QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (_hits[i].collider.GetComponentInParent<PlayerController>()) continue;
                if (_hits[i].distance < bestDist) { best = _hits[i]; bestDist = _hits[i].distance; }
            }

            if (bestDist < float.MaxValue)
            {
                // SphereCast, начавшийся внутри коллайдера, даёт точку (0,0,0) — подставим точку на луче.
                Vector3 point = best.distance <= 0f ? cam.position + cam.forward * 0.8f : best.point;
                var hittable = best.collider.GetComponentInParent<IHittable>();
                if (hittable != null)
                {
                    hittable.OnBatHit(new BatHit
                    {
                        point = point,
                        normal = best.normal,
                        direction = cam.forward,
                        damage = Game.I ? Game.I.Damage : 1f,
                        heavy = _heavyNext
                    });
                    _heavyNext = false;
                    return;
                }
                // попали во что-то твёрдое, но неинтересное
                if (st) Sfx.Play(st.thud, point, 0.8f);
                CameraShake.Add(st ? st.missTrauma * 2f : 0.1f);
                return;
            }

            // промах: свист, бита улетает по инерции дальше, чем надо
            _missed = true;
            if (st) Sfx.Play(st.miss, cam.position + cam.forward, 0.7f, 1f, 0.15f);
            CameraShake.Add(st ? st.missTrauma : 0.05f);
        }

        Pose CurrentPose() => new(holder.localPosition, holder.localRotation.eulerAngles);

        void Blend(Pose a, Pose b, float k)
        {
            holder.localPosition = Vector3.LerpUnclamped(a.position, b.position, k);
            holder.localRotation = Quaternion.SlerpUnclamped(Quaternion.Euler(a.euler), Quaternion.Euler(b.euler), k);
        }

        void SetPose(Pose p)
        {
            holder.localPosition = p.position;
            holder.localRotation = Quaternion.Euler(p.euler);
        }
    }

    public static class Ease
    {
        public static float OutCubic(float t) => 1 - Mathf.Pow(1 - t, 3);
        public static float InQuad(float t) => t * t;
        public static float InOutCubic(float t) => t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
        }
    }
}

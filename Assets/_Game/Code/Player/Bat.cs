using UnityEngine;

namespace HBA
{
    /// <summary>Бита в руке: замах → удар (попадание в момент касания) → доводка → возврат.
    /// Анимация процедурная. Вид биты зависит от уровня желания «Бита потяжелее».</summary>
    public class Bat : MonoBehaviour
    {
        [System.Serializable]
        public struct Pose
        {
            public Vector3 position;
            public Vector3 euler;
            public Pose(Vector3 p, Vector3 e) { position = p; euler = e; }
        }

        [Tooltip("Узел под камерой, который двигается. В нём лежат виды биты.")]
        public Transform holder;
        [Tooltip("Виды биты по порядку: палка, бейсбольная, резиновая курица.")]
        public GameObject[] tiers;
        [Tooltip("С какого уровня желания «Бита потяжелее» включается вид с тем же индексом.")]
        public int[] tierFromLevel = { 0, 2, 5 };
        public Transform cam;
        public float reach = 2.6f;
        public float radius = 0.3f;

        public Pose rest = new(new Vector3(0.32f, -0.38f, 0.5f), new Vector3(10, 0, -30));
        public Pose windup = new(new Vector3(0.44f, -0.26f, 0.38f), new Vector3(-25, 5, -65));
        public Pose impact = new(new Vector3(0.12f, -0.30f, 0.58f), new Vector3(78, 0, 25));
        public Pose follow = new(new Vector3(-0.18f, -0.42f, 0.45f), new Vector3(100, 0, 75));
        public Pose missFollow = new(new Vector3(-0.3f, -0.5f, 0.4f), new Vector3(130, 30, 120));
        public Pose hidden = new(new Vector3(0.3f, -0.95f, 0.3f), new Vector3(-40, 0, -30));
        public float windupTime = 0.08f, strikeTime = 0.06f, followTime = 0.09f, recoverTime = 0.2f;

        public bool InHand { get; private set; }
        public bool Ready => InHand && _phase == Phase.Idle;
        public event System.Action<BatHit> Hit;

        enum Phase { Hidden, Raise, Idle, Windup, Strike, Follow, Recover, Lower }
        Phase _phase = Phase.Hidden;
        float _t, _lastSwing = -10f;
        bool _missed;
        Pose _from;
        GameObject _dropped;
        readonly RaycastHit[] _hits = new RaycastHit[12];

        void Start()
        {
            SetPose(hidden);
            RefreshTier();
            Progress.Changed += RefreshTier;
        }

        void OnDestroy() => Progress.Changed -= RefreshTier;

        public void RefreshTier()
        {
            if (tiers == null) return;
            int lvl = Progress.Level(WishKind.Damage);
            int active = 0;
            for (int i = 0; i < tierFromLevel.Length; i++) if (lvl >= tierFromLevel[i]) active = i;
            for (int i = 0; i < tiers.Length; i++) if (tiers[i]) tiers[i].SetActive(i == active);
        }

        GameObject ActiveTier()
        {
            foreach (var t in tiers) if (t && t.activeSelf) return t;
            return null;
        }

        /// <summary>Достать биту (утро).</summary>
        public void Raise()
        {
            if (_dropped) Destroy(_dropped);
            holder.gameObject.SetActive(true);
            InHand = true;
            _phase = Phase.Raise;
            _t = 0;
        }

        /// <summary>Убрать мгновенно (катсцены).</summary>
        public void HideInstant()
        {
            InHand = false;
            _phase = Phase.Hidden;
            SetPose(hidden);
        }

        /// <summary>Ночь: бита выпадает из рук и падает на землю.</summary>
        public void Drop()
        {
            if (!InHand) return;
            InHand = false;
            var src = ActiveTier();
            if (src)
            {
                _dropped = Instantiate(src, src.transform.position, src.transform.rotation);
                _dropped.name = "DroppedBat";
                _dropped.transform.localScale = src.transform.lossyScale;
                foreach (var c in _dropped.GetComponentsInChildren<Collider>()) Destroy(c);
                var col = _dropped.AddComponent<CapsuleCollider>();
                col.direction = 2;
                col.radius = 0.05f;
                col.height = 0.75f;
                col.center = new Vector3(0, 0, 0.37f);
                var rb = _dropped.AddComponent<Rigidbody>();
                rb.mass = 0.8f;
                rb.linearVelocity = cam.forward * 0.6f + Vector3.down * 0.5f;
                rb.angularVelocity = new Vector3(Random.Range(-4f, 4f), 2f, Random.Range(-3f, 3f));
            }
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.thud, transform.position, 0.8f, 0.8f);
            SetPose(hidden);
            _phase = Phase.Hidden;
        }

        public void RequestSwing()
        {
            if (!InHand || _phase != Phase.Idle) return;
            var g = Game.I;
            float interval = g ? g.SwingInterval : 0.42f;
            if (Time.time - _lastSwing < interval) return;
            _lastSwing = Time.time;
            _from = rest;
            _phase = Phase.Windup;
            _t = 0;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;
            switch (_phase)
            {
                case Phase.Hidden: SetPose(hidden); break;
                case Phase.Raise:
                    Blend(hidden, rest, Ease.OutBack(_t / 0.35f));
                    if (_t >= 0.35f) { _phase = Phase.Idle; _t = 0; }
                    break;
                case Phase.Idle:
                    float s = Mathf.Sin(Time.time * 1.6f) * 0.006f;
                    SetPose(new Pose(rest.position + new Vector3(0, s, 0), rest.euler));
                    break;
                case Phase.Windup:
                    Blend(_from, windup, Ease.OutCubic(_t / windupTime));
                    if (_t >= windupTime) { _phase = Phase.Strike; _t = 0; }
                    break;
                case Phase.Strike:
                    Blend(windup, impact, Ease.InCubic(_t / strikeTime));
                    if (_t >= strikeTime) { _missed = !DoStrike(); _phase = Phase.Follow; _t = 0; }
                    break;
                case Phase.Follow:
                    Blend(impact, _missed ? missFollow : follow, Ease.OutCubic(_t / followTime));
                    if (_t >= followTime) { _phase = Phase.Recover; _t = 0; }
                    break;
                case Phase.Recover:
                    Blend(_missed ? missFollow : follow, rest, Ease.InOutCubic(_t / recoverTime));
                    if (_t >= recoverTime) { _phase = Phase.Idle; _t = 0; }
                    break;
            }
        }

        bool DoStrike()
        {
            var g = Game.I;
            var ray = new Ray(cam.position, cam.forward);
            int n = Physics.SphereCastNonAlloc(ray, radius, _hits, reach, ~(1 << 2), QueryTriggerInteraction.Ignore);
            IHittable best = null;
            RaycastHit bestHit = default;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                var target = h.collider.GetComponentInParent<IHittable>();
                if (target == null) continue;
                if (h.distance < bestDist) { best = target; bestHit = h; bestDist = h.distance; }
            }
            if (best == null)
            {
                if (g && g.sfx) Sfx.Play(g.sfx.miss, cam.position + cam.forward, 0.5f);
                return false;
            }
            Vector3 point = bestHit.point == Vector3.zero ? cam.position + cam.forward * bestDist : bestHit.point;
            var hit = new BatHit
            {
                point = point,
                direction = cam.forward,
                damage = g ? g.Damage : 1f,
                heavy = Random.value < 0.15f,
            };
            if (hit.heavy) hit.damage *= 1.8f;
            best.OnBatHit(hit);
            Hit?.Invoke(hit);
            if (g && g.echo) g.echo.Emit(point, 2.2f);
            return true;
        }

        void Blend(Pose a, Pose b, float t)
        {
            holder.localPosition = Vector3.LerpUnclamped(a.position, b.position, t);
            holder.localRotation = Quaternion.SlerpUnclamped(Quaternion.Euler(a.euler), Quaternion.Euler(b.euler), t);
        }

        void SetPose(Pose p)
        {
            holder.localPosition = p.position;
            holder.localRotation = Quaternion.Euler(p.euler);
        }
    }
}

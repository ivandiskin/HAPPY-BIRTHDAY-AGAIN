using UnityEngine;

namespace HBA
{
    /// <summary>Кулаки от первого лица. ЛКМ — удар, руки чередуются (левая, правая).
    /// Анимация процедурная: рука уходит вперёд, попадание проверяется в момент вытяжения.
    /// На руках постепенно появляется бумажная бахрома (стадии 0..3).</summary>
    public class Fists : MonoBehaviour
    {
        public Transform cam;
        public PsxFistView psxView;
        int _activePunchSide = -1;
        bool _attackWithBat;
        [System.NonSerialized] public int batOverride = -1; // F1: -1 progression, 0 fists, 1 bat
        public bool BatEquipped => batOverride < 0 ? Progress.Level(WishKind.Strength)>0 : batOverride==1;
        [Tooltip("Локоть левой и правой руки (дети камеры).")]
        public Transform left, right;
        [Tooltip("Стадии бахромы: [стадия-1] → объекты на обеих руках.")]
        public GameObject[] stage1, stage2, stage3;
        public float radius = 0.22f;

        // как в превью Hands_FP: локти ниже и чуть впереди камеры, предплечья смотрят вверх-вперёд
        public Vector3 restL = new(-0.17f, -0.3f, 0.16f), restR = new(0.17f, -0.3f, 0.16f);
        public Vector3 restEuler = new(-16f, 0f, 0f);
        public Vector3 jabL = new(-0.06f, -0.2f, 0.42f), jabR = new(0.06f, -0.2f, 0.42f);
        public Vector3 jabEuler = new(-6f, 0f, 0f);
        public Vector3 hidden = new(0f, -0.7f, -0.1f);
        public float outTime = 0.10f, backTime = 0.22f;
        [Header("Wooden Bat Timing")] public float batOutTime=.16f, batBackTime=.29f;

        public bool Visible { get; private set; } = true;
        public float EffectiveCooldown => Mathf.Max(Game.I && Game.I.balance ? Game.I.balance.punchInterval : 0.48f, (BatEquipped&&psxView?batOutTime+batBackTime:outTime+backTime) + 0.03f);
        public bool Ready => Visible && CanPunch && !AdminMenu.BlocksInput && _t[0] >= 1f && _t[1] >= 1f && Time.time - _last >= EffectiveCooldown;

        static bool CanPunch => Game.I && (Game.I.Phase == Phase.Day || Game.I.Phase == Phase.Morning);

        readonly float[] _t = { 1f, 1f };      // 0..1 — фаза удара каждой руки (1 — в покое)
        readonly bool[] _struck = { true, true };
        int _next;                             // какая рука бьёт следующей (0 — левая)
        float _last = -10f, _show = 1f, _bob;
        readonly RaycastHit[] _hits = new RaycastHit[12];

        public void Show(bool on) => Visible = on;

        public void SetFringe(int stage)
        {
            // бахрома растёт, а не заменяется: прошлые стадии остаются
            Toggle(stage1, stage >= 1);
            Toggle(stage2, stage >= 2);
            Toggle(stage3, stage >= 3);
            if (psxView) psxView.SetFringe(stage);
        }

        static void Toggle(GameObject[] arr, bool on)
        {
            if (arr == null) return;
            foreach (var g in arr) if (g) g.SetActive(on);
        }

        public void RequestPunch()
        {
            var g = Game.I;
            if (!Visible || g == null || (g.Phase != Phase.Day && g.Phase != Phase.Morning)) return;
            if (!Ready) return;
            _last = Time.time;
            _attackWithBat=BatEquipped && psxView;
            int side=_attackWithBat?1:_next;
            _t[side]=0f;_struck[side]=false;_activePunchSide=side;
            if(!_attackWithBat)_next=1-_next;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _show = Mathf.MoveTowards(_show, Visible ? 1f : 0f, dt * 4f);
            var g = Game.I;
            bool moving = g && g.player && g.player.Moving;
            _bob += dt * (moving ? 9f : 1.6f);
            if (!CanPunch)
            {
                _activePunchSide = -1;
                _t[0] = _t[1] = 1f;
                _struck[0] = _struck[1] = true;
            }
            float activeOut=_attackWithBat?batOutTime:outTime;
            float activeBack=_attackWithBat?batBackTime:backTime;
            float total = activeOut + activeBack;
            for (int i = 0; i < 2; i++)
            {
                if (_t[i] < 1f)
                {
                    _t[i] = Mathf.Min(1f, _t[i] + dt / total);
                    if (!_struck[i] && _t[i] * total >= activeOut) { _struck[i] = true; Strike(i); }
                }
                if (!psxView) Pose(i);
            }
            if (psxView) psxView.RenderPose(_activePunchSide, _activePunchSide < 0 ? 1f : _t[_activePunchSide],
                activeOut, activeBack, _show, moving, dt, CanPunch && (_activePunchSide>=0&&_t[_activePunchSide]<1f?_attackWithBat:BatEquipped));
        }

        void Pose(int i)
        {
            var arm = i == 0 ? left : right;
            if (!arm) return;
            float total = outTime + backTime;
            float time = _t[i] * total;
            float k = time < outTime ? Ease.OutCubic(time / outTime) : 1f - Ease.InOutCubic((time - outTime) / backTime);
            if (_t[i] >= 1f) k = 0;
            Vector3 rest = i == 0 ? restL : restR;
            Vector3 jab = i == 0 ? jabL : jabR;
            float side = i == 0 ? -1f : 1f;
            Vector3 bob = new(Mathf.Sin(_bob + i * 1.3f) * 0.006f, Mathf.Abs(Mathf.Sin(_bob)) * 0.01f, 0);
            Vector3 pos = Vector3.LerpUnclamped(rest, jab, k) + bob;
            pos = Vector3.Lerp(rest + hidden, pos, Ease.OutCubic(_show));
            arm.localPosition = pos;
            arm.localRotation = Quaternion.Euler(Vector3.LerpUnclamped(restEuler, jabEuler, k) + new Vector3(0, -side * 4f * k, side * 8f * k));
            arm.gameObject.SetActive(_show > 0.01f);
        }

        void Strike(int i)
        {
            var g = Game.I;
            if (g == null) return;
            var ray = new Ray(cam.position, cam.forward);
            int n = Physics.SphereCastNonAlloc(ray, radius, _hits, g.balance.punchReach, ~(1 << 2), QueryTriggerInteraction.Ignore);
            IHittable best = null;
            RaycastHit bestHit = default;
            float bestDist = float.MaxValue;
            for (int j = 0; j < n; j++)
            {
                var h = _hits[j];
                var target = h.collider.GetComponentInParent<IHittable>();
                if (target == null) continue;
                if (h.distance < bestDist) { best = target; bestHit = h; bestDist = h.distance; }
            }
            if (best == null)
            {
                if (g.sfx) Sfx.Play(g.sfx.miss, cam.position + cam.forward, 0.35f);
                return;
            }
            Vector3 point = bestHit.point == Vector3.zero ? cam.position + cam.forward * bestDist : bestHit.point;
            Vector3 dir = cam.forward + cam.right * (i == 0 ? 0.25f : -0.25f);
            best.OnBatHit(new BatHit { point = point, direction = dir.normalized, damage = g.Damage, heavy = false });
            if (g.echo) g.echo.Emit(point, 2.2f);
        }
    }
}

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
        public bool BatEquipped => Progress.Level(WishKind.Bat) > 0;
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
        /// <summary>Попаданий подряд. Промах или долгая пауза обнуляют.</summary>
        public int Combo { get; private set; }
        /// <summary>Серия и навык «Быстрые руки» ускоряют удары: 1 — обычный темп, меньше — быстрее.</summary>
        float Tempo
        {
            get
            {
                var g = Game.I;
                var b = g ? g.balance : null;
                return b ? Mathf.Max(.05f, Mathf.Lerp(1f, b.comboInterval, Combo / (float)Mathf.Max(1, b.comboFull)) * g.PunchTempo) : 1f;
            }
        }
        public float EffectiveCooldown => Mathf.Max(Game.I && Game.I.balance ? Game.I.balance.punchInterval : 0.48f,
            (BatEquipped && psxView ? batOutTime + batBackTime : outTime + backTime) + 0.03f) * Tempo;
        public bool Ready => Visible && CanPunch && !AdminMenu.BlocksInput && _t[0] >= 1f && _t[1] >= 1f && Time.time - _last >= EffectiveCooldown;

        static bool CanPunch => Game.I && (Game.I.Phase == Phase.Day || Game.I.Phase == Phase.Morning);

        readonly float[] _t = { 1f, 1f };      // 0..1 — фаза удара каждой руки (1 — в покое)
        readonly bool[] _struck = { true, true };
        int _next;                             // какая рука бьёт следующей (0 — левая)
        float _last = -10f, _show = 1f, _bob;
        const float BufferTime = 0.16f;        // клик чуть раньше готовности не теряется
        float _buffered = -10f, _rate = 1f, _lastHit = -10f;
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
            if (!Visible || g == null || g.UiBlocksInput || !CanPunch) return;
            if (!Ready) { _buffered = Time.time; return; }
            _buffered = -10f;
            _last = Time.time;
            _rate = Tempo;
            _attackWithBat=BatEquipped && psxView;
            int side=_attackWithBat?1:_next;
            _t[side]=0f;_struck[side]=false;_activePunchSide=side;
            if(!_attackWithBat)_next=1-_next;

            // Замах: свист и лёгкий подворот камеры сразу по клику — ответ на ввод без задержки.
            float s = side == 0 ? -1f : 1f;
            if (g.sfx)
            {
                var swing = _attackWithBat ? g.sfx.swingBat : g.sfx.swingFist;
                if (swing != null && swing.Length > 0)
                    Sfx.Play(swing, cam.position + cam.forward * 0.5f, _attackWithBat ? 0.5f : 0.34f, 1f + 0.02f * Mathf.Min(Combo, 8), 0.06f);
            }
            CameraShake.Kick(0.25f, -s * 0.35f, s * (_attackWithBat ? 0.9f : 0.5f), 0.5f);
            if (psxView) psxView.Kick(new Vector3(0f, 0f, 0.025f), new Vector3(1f, 0f, -s * 1.2f));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _show = Mathf.MoveTowards(_show, Visible ? 1f : 0f, dt * 4f);
            var g = Game.I;
            if (Combo > 0 && Time.time - _lastHit > (g && g.balance ? g.balance.comboWindow : 1.7f)) Combo = 0;
            if (Visible && CanPunch && !(g && g.UiBlocksInput) && Time.time - _buffered <= BufferTime && Ready) RequestPunch();
            bool moving = g && g.player && g.player.Moving;
            _bob += dt * (moving ? 9f : 1.6f);
            if (!CanPunch || !Visible || (g && g.UiBlocksInput))
            {
                _activePunchSide = -1;
                _t[0] = _t[1] = 1f;
                _struck[0] = _struck[1] = true;
                _buffered = -10f;
            }
            float activeOut=Mathf.Max(.001f, (_attackWithBat?batOutTime:outTime)*_rate);
            float activeBack=Mathf.Max(.001f, (_attackWithBat?batBackTime:backTime)*_rate);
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
            if (_activePunchSide >= 0 && _t[_activePunchSide] >= 1f)
                _activePunchSide = -1;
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
            // Сначала честный удар, потом прощающий: цель качается, обидных промахов быть не должно.
            float reach = g.balance.punchReach + (_attackWithBat ? .25f : 0f);
            var best = Find(radius, reach, out var bestHit, out float bestDist)
                ?? Find(radius * 1.7f, reach + 0.25f, out bestHit, out bestDist);
            float s = i == 0 ? -1f : 1f;
            if (best == null)
            {
                Combo = 0;
                if (g.sfx && (g.sfx.swingFist == null || g.sfx.swingFist.Length == 0))
                    Sfx.Play(g.sfx.miss, cam.position + cam.forward, 0.35f);
                if (psxView) psxView.Kick(new Vector3(-s * 0.012f, -0.01f, 0.03f), new Vector3(2f, 0f, -s * 1.5f));
                return;
            }
            Combo++;
            _lastHit = Time.time;
            bool heavy = g.balance.heavyEvery > 0 && Combo % g.balance.heavyEvery == 0;
            Vector3 point = bestHit.point == Vector3.zero ? cam.position + cam.forward * bestDist : bestHit.point;
            Vector3 dir = cam.forward + cam.right * (i == 0 ? 0.25f : -0.25f);
            best.OnBatHit(new BatHit { point = point, direction = dir.normalized, damage = g.Damage * (heavy ? g.HeavyDamage : 1f), heavy = heavy, bat = _attackWithBat, combo = Combo, side = s });
            float power = heavy || _attackWithBat ? 1.5f : 1f;
            if (psxView) psxView.Kick(new Vector3(-s * 0.008f, 0.006f, -0.045f) * power, new Vector3(-2.2f, s * 1.2f, s * 1.5f) * power);
            if (g.echo) g.echo.Emit(point, 2.2f);
        }

        IHittable Find(float r, float reach, out RaycastHit hit, out float dist)
        {
            int n = Physics.SphereCastNonAlloc(new Ray(cam.position, cam.forward), r, _hits, reach, ~(1 << 2), QueryTriggerInteraction.Ignore);
            IHittable best = null;
            hit = default;
            dist = float.MaxValue;
            for (int j = 0; j < n; j++)
            {
                var target = _hits[j].collider.GetComponentInParent<IHittable>();
                if (target == null || _hits[j].distance >= dist) continue;
                best = target;
                hit = _hits[j];
                dist = hit.distance;
            }
            return best;
        }
    }
}

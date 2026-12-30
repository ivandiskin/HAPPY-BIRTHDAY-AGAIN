using UnityEngine;
using UnityEngine.InputSystem;

namespace HBA
{
    /// <summary>Игрок от первого лица: взгляд, ходьба, E — действие, ЛКМ — удар кулаком, Q — маска сна.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        public Transform head;
        public Camera cam;
        public float lookSensitivity = 0.09f;
        public float interactDistance = 2.8f;
        [Tooltip("Насколько близко к центру прицела должна быть конфета, м.")]
        public float candyAimRadius = 0.24f;
        public float standHeight = 1.6f;
        [Min(0.1f)] public float moveAcceleration = 16f;
        [Min(0.1f)] public float moveDeceleration = 23f;
        public Vector3 PlanarVelocity => _planarVelocity;

        /// <summary>Катсцена: управление выключено, позой рулит код.</summary>
        public bool Frozen { get; set; }
        /// <summary>Множитель скорости: ночью медленнее.</summary>
        public float SpeedMul { get; set; } = 1f;
        public Interactable Focused { get; private set; }
        public float Pitch => _pitch;
        public float Yaw => transform.eulerAngles.y;
        public bool Moving { get; private set; }

        // бот-тестер подменяет ввод
        public Vector2 BotMove { get; set; }
        public bool BotDriven { get; set; }

        CharacterController _cc;
        float _pitch, _yVel, _stepAcc, _bob;
        Vector3 _headBase, _planarVelocity;
        float _bobWeight;
        bool _leftFoot;
        const float GrabRepeat = 0.16f;
        float _nextGrab;
        readonly RaycastHit[] _hits = new RaycastHit[32]; // россыпь конфет не должна вытеснить дверь или вещь

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _headBase = new Vector3(0, standHeight, 0);
        }

        public float HeadHeight
        {
            get => _headBase.y;
            set { _headBase.y = value; ApplyHead(); }
        }

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>Поставить тело и взгляд (катсцены, телепорт).</summary>
        public void SetPose(Vector3 pos, float yaw, float pitch)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            _cc.enabled = true;
            // Disabling the controller can reset ignored pairs: restore once per teleport, not every physics step.
            if (Game.I && Game.I.candy)
                foreach (var candy in Game.I.candy.Live)
                    if (candy) candy.IgnorePlayerCollision();
            _pitch = pitch;
            _yVel = 0;
            _planarVelocity = Vector3.zero;
            _bob = _bobWeight = _stepAcc = 0;
            Moving = false;
            ApplyHead();
        }

        public void SetLook(float yaw, float pitch)
        {
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            _pitch = pitch;
            ApplyHead();
        }

        public void LookAt(Vector3 point)
        {
            Vector3 d = point - cam.transform.position;
            Vector3 flat = Vector3.ProjectOnPlane(d, Vector3.up);
            if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(flat);
            _pitch = Mathf.Clamp(-Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg, -85f, 85f);
            ApplyHead();
        }

        void ApplyHead()
        {
            head.localPosition = _headBase + new Vector3(Mathf.Sin(_bob * 0.5f) * 0.025f, Mathf.Abs(Mathf.Sin(_bob * 0.5f)) * 0.04f - 0.02f, 0) * (Frozen ? 0 : _bobWeight);
            head.localRotation = Quaternion.Euler(_pitch, 0, 0);
        }

        void Update()
        {
            if (Frozen) { _planarVelocity = Vector3.zero; _bobWeight = 0; Focused = null; Moving = false; return; }
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var game = Game.I;
            bool uiOpen = game && game.UiBlocksInput;
            if (uiOpen) { _planarVelocity = Vector3.zero; _bobWeight = 0; Focused = null; Moving = false; ApplyHead(); return; }

            Vector2 mv = Vector2.zero;
            if (!uiOpen && kb != null && mouse != null && !BotDriven)
            {
                if (kb.escapeKey.wasPressedThisFrame) LockCursor(false);
                if (Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame) { LockCursor(true); return; }
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
                    transform.Rotate(0, d.x, 0);
                    _pitch = Mathf.Clamp(_pitch - d.y, -85f, 85f);
                }
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mv.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mv.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mv.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mv.x -= 1;
            }
            if (BotDriven) mv = BotMove;

            // The world briefly freezes on impact, but first-person locomotion stays responsive.
            float dt = HitStop.Paused ? 0f : Mathf.Min(Time.unscaledDeltaTime * HitStop.BaseScale, .05f);
            float speed = (game && game.balance ? game.balance.walkSpeed : 4f) * SpeedMul;
            Vector3 move = transform.forward * mv.y + transform.right * mv.x;
            if (move.sqrMagnitude > 1) move.Normalize();
            Vector3 desired = move * speed;
            // Momentum stays in world space, so looking/turning does not instantly redirect the body.
            bool braking = desired.sqrMagnitude < 0.0001f || Vector3.Dot(desired, _planarVelocity) < 0f;
            float rate = Mathf.Max(0.1f, braking ? moveDeceleration : moveAcceleration);
            _planarVelocity = Vector3.MoveTowards(_planarVelocity, desired, rate * dt);
            if (desired.sqrMagnitude < 0.0001f && _planarVelocity.sqrMagnitude < 0.0004f)
                _planarVelocity = Vector3.zero;
            _yVel = _cc.isGrounded ? -1f : _yVel - 18f * dt;
            Vector3 before = transform.position;
            CollisionFlags flags = _cc.Move((_planarVelocity + Vector3.up * _yVel) * dt);
            Vector3 delta = transform.position - before;
            delta.y = 0;
            // Resolve velocity against actual collision response to prevent stored momentum through walls.
            if ((flags & CollisionFlags.Sides) != 0 && dt > 0.00001f)
                _planarVelocity = Vector3.ClampMagnitude(delta / dt, _planarVelocity.magnitude);
            float actualSpeed = dt > 0.00001f ? delta.magnitude / dt : 0f;
            Moving = actualSpeed > 0.075f;
            _bobWeight = Mathf.MoveTowards(_bobWeight, Mathf.Clamp01(actualSpeed / Mathf.Max(0.1f, speed)), dt * 7f);
            if (Moving)
            {
                _bob += delta.magnitude * 4.2f / Mathf.Max(0.3f, SpeedMul);
                _stepAcc += delta.magnitude;
                float stepDist = game ? game.balance.stepEchoDistance : 1.2f;
                if (_stepAcc >= stepDist)
                {
                    _stepAcc = 0;
                    if (game && game.echo) game.echo.Emit(transform.position + Vector3.up * 0.1f, 1f);
                    if (game && game.sfx) Footstep(game);
                }
            }
            ApplyHead();


            Focused = FindInteractable();
            if (!BotDriven && kb != null)
            {
                // Конфеты собираются и с зажатой E, одна за другой; всё остальное — только по нажатию.
                bool act = kb.eKey.wasPressedThisFrame || (Focused is Candy && kb.eKey.isPressed && Time.time >= _nextGrab);
                if (act && Focused != null && Focused.CanInteract)
                {
                    _nextGrab = Time.time + GrabRepeat;
                    Focused.Interact();
                }
                else if (kb.eKey.wasPressedThisFrame && (Focused == null || !Focused.CanInteract)) PartyHorn.TryToot();
                if (kb.qKey.wasPressedThisFrame && game) game.ToggleMask();
            }
            if (!BotDriven && mouse != null && Cursor.lockState == CursorLockMode.Locked && mouse.leftButton.isPressed && game && game.fists)
                game.fists.RequestPunch();
        }

        /// <summary>Шаг: трава или доски, левая и правая нога чуть в стороны. Ночью — осторожнее и тише.</summary>
        void Footstep(Game game)
        {
            _leftFoot = !_leftFoot;
            Vector3 foot = transform.position + transform.right * (_leftFoot ? -0.12f : 0.12f);
            bool wood = OnWood(game);
            var clips = wood ? game.sfx.stepWood : game.sfx.stepGrass;
            if (wood && (clips == null || clips.Length == 0)) clips = game.sfx.stepGrass;
            float quiet = Mathf.Lerp(0.5f, 1f, SpeedMul) * (game.Phase == Phase.Night ? 0.75f : 1f);
            Sfx.Play(clips, foot, 0.3f * quiet, _leftFoot ? 0.97f : 1.03f, 0.1f);
        }

        /// <summary>Газон — один большой коллайдер Turf; всё, что принадлежит домику, — дощатый пол.</summary>
        bool OnWood(Game game)
        {
            if (!game.house) return false;
            if (game.house.PlayerInside(transform.position)) return true;
            return Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out var hit, 0.8f,
                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                   && hit.collider.transform.IsChildOf(game.house.transform);
        }

        Interactable FindInteractable()
        {
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            int n = Physics.SphereCastNonAlloc(ray, 0.15f, _hits, interactDistance, ~(1 << 2), QueryTriggerInteraction.Collide);
            Interactable best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                var it = h.collider.GetComponentInParent<Interactable>();
                if (it == null || !it.isActiveAndEnabled) continue;
                if (string.IsNullOrEmpty(it.CanInteract ? it.Prompt : it.BlockedPrompt)) continue;
                if (h.distance < bestDist) { best = it; bestDist = h.distance; }
            }
            var candy = FindCandy(ray, out float candyDist);
            return candy && candyDist < bestDist ? candy : best;
        }

        /// <summary>Конфеты лежат на слое Ignore Raycast (чтобы не мешать ударам), поэтому луч их не видит:
        /// берём ту, что ближе всего к центру прицела и не закрыта стеной или дверью.</summary>
        Candy FindCandy(Ray ray, out float distance)
        {
            distance = float.MaxValue;
            var pool = Game.I ? Game.I.candy : null;
            if (!pool) return null;
            Candy best = null;
            float bestOffSq = candyAimRadius * candyAimRadius;
            float range = Game.I ? Game.I.CandyPickupDistance : interactDistance;
            float rangeSq = range * range;
            foreach (var c in pool.Live)
            {
                if (!c || !c.CanInteract) continue;
                Vector3 to = c.transform.position - ray.origin;
                float distanceSq = to.sqrMagnitude;
                if (distanceSq > rangeSq) continue;
                float along = Vector3.Dot(to, ray.direction);
                if (along < 0.1f) continue;
                float offSq = Mathf.Max(0f, distanceSq - along * along);
                if (offSq >= bestOffSq) continue;
                if (Blocked(ray.origin, to)) continue;
                best = c;
                bestOffSq = offSq;
                distance = along;
            }
            return best;
        }

        /// <summary>Стена или закрытая дверь между глазами и конфетой. Свой коллайдер, куски пиньят и сами конфеты не мешают.</summary>
        bool Blocked(Vector3 from, Vector3 to)
        {
            int n = Physics.RaycastNonAlloc(from, to, _hits, to.magnitude - 0.2f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!_hits[i].rigidbody && !_hits[i].collider.transform.IsChildOf(transform)) return true;
            return false;
        }
    }
}

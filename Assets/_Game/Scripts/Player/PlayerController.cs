using UnityEngine;
using UnityEngine.InputSystem;

namespace HBA
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public Transform head;          // поворот по вертикали
        public Camera cam;
        public BatSwing bat;
        public float walkSpeed = 3.2f;
        public float lookSensitivity = 0.09f;
        public float interactDistance = 2.6f;
        [Tooltip("Наклон головы на старте: смотрим на стол с палкой.")]
        public float startPitch = 22f;

        public Interactable Focused { get; private set; }
        /// <summary>Финал и пауза выключают управление.</summary>
        public bool Frozen { get; set; }

        CharacterController _cc;
        float _pitch;
        float _yVel;
        readonly RaycastHit[] _hits = new RaycastHit[8];

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _pitch = startPitch;
            head.localRotation = Quaternion.Euler(_pitch, 0, 0);
        }

        void OnEnable() => LockCursor(true);

        /// <summary>Повернуть взгляд на точку (используется автотестом).</summary>
        public void LookAt(Vector3 point)
        {
            Vector3 d = point - cam.transform.position;
            Vector3 flat = Vector3.ProjectOnPlane(d, Vector3.up);
            if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(flat);
            _pitch = -Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg;
            head.localRotation = Quaternion.Euler(_pitch, 0, 0);
        }

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            if (Frozen) { Focused = null; return; }
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame) LockCursor(true);

            // взгляд
            Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
            transform.Rotate(0, d.x, 0);
            _pitch = Mathf.Clamp(_pitch - d.y, -80f, 80f);
            head.localRotation = Quaternion.Euler(_pitch, 0, 0);

            // ходьба
            Vector2 mv = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mv.y += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mv.y -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mv.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mv.x -= 1;
            Vector3 move = (transform.forward * mv.y + transform.right * mv.x);
            if (move.sqrMagnitude > 1) move.Normalize();
            _yVel = _cc.isGrounded ? -1f : _yVel - 18f * Time.deltaTime;
            _cc.Move((move * walkSpeed + Vector3.up * _yVel) * Time.deltaTime);

            // взаимодействие
            Focused = FindInteractable();
            if (Focused != null && kb.eKey.wasPressedThisFrame) Focused.Interact(this);

            if (bat != null && bat.HasBat && mouse.leftButton.wasPressedThisFrame) bat.RequestSwing();
        }

        Interactable FindInteractable()
        {
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            int n = Physics.SphereCastNonAlloc(ray, 0.12f, _hits, interactDistance, ~(1 << 2), QueryTriggerInteraction.Collide);
            Interactable best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                var it = h.collider.GetComponentInParent<Interactable>();
                if (it == null || !it.isActiveAndEnabled || !it.CanInteract || string.IsNullOrEmpty(it.Prompt)) continue;
                if (h.distance < bestDist) { best = it; bestDist = h.distance; }
            }
            return best;
        }
    }
}

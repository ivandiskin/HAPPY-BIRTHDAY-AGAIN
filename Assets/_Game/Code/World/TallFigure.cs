using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Высокий. Безликий, в детском праздничном колпаке. Никогда не нападает на игрока.
    /// Glimpse — стоит вдалеке и исчезает, стоит посмотреть прямо или подойти.
    /// Watch — просто стоит и поворачивает голову за игроком (поздние дни).
    /// В финале подходит к пиньяте с той же битой, которую игрок купил себе («Кулаки покрепче»).</summary>
    public class TallFigure : MonoBehaviour
    {
        public Transform body, armL, armR, hat, bat;
        [Tooltip("Насколько близко можно подойти, прежде чем он исчезнет.")]
        public float vanishDistance = 4.5f;
        [Tooltip("Сколько секунд можно смотреть прямо, прежде чем он исчезнет.")]
        public float stareTime = 0.35f;

        enum Mode { Hidden, Glimpse, Watch, Scripted }
        Mode _mode = Mode.Hidden;
        float _stare, _sway, _stareLimit, _vanishAt;
        Quaternion _armLRest = Quaternion.identity, _armRRest = Quaternion.identity;
        Quaternion _armRPose = Quaternion.identity;
        bool _init;

        public bool Visible => _mode != Mode.Hidden && gameObject.activeSelf;
        public event System.Action Vanished;

        void Init()
        {
            if (_init) return;
            _init = true;
            if (armL) _armLRest = armL.localRotation;
            if (armR) _armRRest = _armRPose = armR.localRotation;
        }

        void Awake() => Init();

        public void Hide()
        {
            _mode = Mode.Hidden;
            gameObject.SetActive(false);
        }

        void Place(Vector3 pos, Vector3 faceTo)
        {
            Init();
            Vector3 f = Vector3.ProjectOnPlane(faceTo - pos, Vector3.up);
            transform.SetPositionAndRotation(pos, f.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(f) : transform.rotation);
            gameObject.SetActive(true);
        }

        /// <param name="vanishAt">С какого расстояния исчезает (0 — обычное).</param>
        /// <param name="stare">Сколько секунд выдерживает прямой взгляд (0 — обычное).</param>
        public void Glimpse(Vector3 pos, Vector3 faceTo, bool withBat = false, float vanishAt = 0, float stare = 0)
        {
            _vanishAt = vanishAt > 0 ? vanishAt : vanishDistance;
            _stareLimit = stare > 0 ? stare : stareTime;
            Place(pos, faceTo);
            if (bat) bat.gameObject.SetActive(withBat);
            _mode = Mode.Glimpse;
            _stare = 0;
        }

        public void Watch(Vector3 pos, Vector3 faceTo, bool withBat)
        {
            Place(pos, faceTo);
            if (bat) bat.gameObject.SetActive(withBat);
            _mode = Mode.Watch;
        }

        public void Scripted(Vector3 pos, Vector3 faceTo, bool withBat)
        {
            Place(pos, faceTo);
            if (bat) bat.gameObject.SetActive(withBat);
            _mode = Mode.Scripted;
        }

        void Update()
        {
            var g = Game.I;
            if (_mode == Mode.Hidden || g == null || g.player == null) return;
            float dt = Time.deltaTime;
            _sway += dt;
            // почти неподвижен: еле заметное покачивание, как будто дышит не в такт
            if (body) body.localRotation = Quaternion.Euler(Mathf.Sin(_sway * 0.7f) * 1.2f, 0, Mathf.Sin(_sway * 0.43f) * 0.8f);
            if (armR && _mode != Mode.Scripted) armR.localRotation = Quaternion.Slerp(armR.localRotation, _armRRest, dt * 4f);

            var cam = g.player.cam.transform;
            Vector3 head = transform.position + Vector3.up * 2.45f;
            Vector3 to = head - cam.position;
            if (_mode == Mode.Glimpse)
            {
                float ang = Vector3.Angle(cam.forward, to);
                bool seen = ang < 11f && !Blocked(cam.position, head);
                _stare = seen ? _stare + dt : Mathf.Max(0, _stare - dt);
                float flat = new Vector2(to.x, to.z).magnitude;
                if (_stare > _stareLimit || flat < _vanishAt)
                {
                    Hide();
                    Vanished?.Invoke();
                }
            }
            else if (_mode == Mode.Watch)
            {
                // всё тело медленно поворачивается за игроком: чуть медленнее, чем нужно
                Vector3 f = Vector3.ProjectOnPlane(cam.position - transform.position, Vector3.up);
                if (f.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(f), 9f * dt);
            }
        }

        static bool Blocked(Vector3 from, Vector3 to)
        {
            return Physics.Linecast(from, to, out var hit, ~((1 << 2) | (1 << Mirror.FirstPersonLayer)), QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<TallFigure>() == null;
        }

        // ---------------- финал ----------------

        public IEnumerator WalkTo(Vector3 target, float speed)
        {
            Init();
            while (true)
            {
                Vector3 d = target - transform.position;
                d.y = 0;
                if (d.magnitude < 0.05f) break;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 120f * Time.deltaTime);
                transform.position += d.normalized * Mathf.Min(d.magnitude, speed * Time.deltaTime);
                // тяжёлая неровная походка
                if (body) body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(Time.time * 4.2f)) * 0.04f, 0);
                if (armL) armL.localRotation = _armLRest * Quaternion.Euler(Mathf.Sin(Time.time * 4.2f) * 9f, 0, 0);
                yield return null;
            }
            if (body) body.localPosition = Vector3.zero;
        }

        public void Face(Vector3 point)
        {
            Vector3 f = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (f.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(f);
        }

        /// <summary>Замах и удар правой рукой с битой. onImpact — в момент удара.</summary>
        public IEnumerator Swing(System.Action onImpact, float windUp = 0.55f)
        {
            Init();
            if (!armR) { onImpact?.Invoke(); yield break; }
            Quaternion raised = _armRRest * Quaternion.Euler(-160f, 0, -20f);
            Quaternion follow = _armRRest * Quaternion.Euler(35f, 0, 10f);
            for (float t = 0; t < windUp; t += Time.deltaTime)
            {
                armR.localRotation = Quaternion.Slerp(_armRRest, raised, Ease.OutCubic(t / windUp));
                yield return null;
            }
            yield return new WaitForSeconds(0.12f);
            const float down = 0.11f;
            for (float t = 0; t < down; t += Time.deltaTime)
            {
                armR.localRotation = Quaternion.Slerp(raised, follow, Ease.InCubic(t / down));
                yield return null;
            }
            onImpact?.Invoke();
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                armR.localRotation = Quaternion.Slerp(follow, _armRRest, Ease.InOutCubic(t / 0.6f));
                yield return null;
            }
        }
    }
}

using UnityEngine;

namespace HBA
{
    /// <summary>Ночная лама. Подвешена на длинной верёвке, которая уходит вверх в темноту.
    /// Белый пучок сверху выхватывает её. Плывёт за игроком: сначала смещается верх подвеса, потом догоняет корпус;
    /// когда игрок останавливается, лама ещё раз качается. У двери остаётся снаружи. Урона не наносит.</summary>
    public class NightLlama : MonoBehaviour
    {
        public Transform body;        // модель ламы, корень = точка верёвки
        public LineRenderer rope;
        public Light spot;
        [Tooltip("Видимый белый пучок света сверху (конус, вершина у потолка).")]
        public Transform beam;
        public float ceiling = 5f;
        public float anchorHeight = 6f;
        public float ropeLength = 3.4f;
        [Tooltip("Лама не заходит за эту линию по Z (порог дома).")]
        public float doorZ = -0.9f;
        public Vector2 xLimits = new(-5.4f, 5.4f), zLimits = new(-0.9f, 4.9f);

        PlayerMotor _player;
        Vector3 _anchor, _bodyPos, _bodyPrev;
        float _yaw, _creakIn;

        public void Show(PlayerMotor player, Vector3 start)
        {
            _player = player;
            // не появляться прямо на игроке: если он рядом с веткой — лама выплывает у него за спиной
            Vector3 pp = player.transform.position;
            if (new Vector2(start.x - pp.x, start.z - pp.z).magnitude < 2.4f)
                start = pp - player.transform.forward * 3f;
            start.x = Mathf.Clamp(start.x, xLimits.x, xLimits.y);
            start.z = Mathf.Clamp(start.z, Mathf.Max(zLimits.x, doorZ), zLimits.y);
            _anchor = new Vector3(start.x, anchorHeight, start.z);
            _bodyPos = _bodyPrev = _anchor + Vector3.down * ropeLength;
            _creakIn = Random.Range(1.5f, 3f);
            gameObject.SetActive(true);
            if (body) _yaw = body.eulerAngles.y;
        }

        public void Hide() => gameObject.SetActive(false);

        /// <summary>Редкий тихий скрип подвеса: слышно, где она, раньше, чем видно.</summary>
        void Creak(Game g, float dt)
        {
            _creakIn -= dt;
            if (_creakIn > 0f || !g || !g.sfx) return;
            _creakIn = Random.Range(4f, 8f);
            float r = Random.value;
            var clips = r < 0.6f ? g.sfx.ropeStrain : r < 0.85f ? g.sfx.creak : g.sfx.squeak;
            if (clips == null || clips.Length == 0) clips = g.sfx.creak;
            Sfx.Play(clips, _bodyPos + Vector3.up * 0.5f, 0.35f, 0.8f, 0.1f);
        }

        void Update()
        {
            if (_player == null) return;
            var g = Game.I;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            float dist = g ? g.balance.stalkerDistance : 2.6f;
            float speed = g ? g.balance.stalkerSpeed : 1.1f;

            // цель: позади игрока на своей стороне, но не ближе dist; в дом не заходит
            Vector3 p = _player.transform.position;
            Vector3 flat = new(_anchor.x - p.x, 0, _anchor.z - p.z);
            if (flat.sqrMagnitude < 0.01f) flat = -_player.transform.forward;
            Vector3 target = p + flat.normalized * dist;
            target.x = Mathf.Clamp(target.x, xLimits.x, xLimits.y);
            target.z = Mathf.Clamp(target.z, Mathf.Max(zLimits.x, doorZ), zLimits.y);
            target.y = anchorHeight;
            float k = Mathf.Clamp01((new Vector3(target.x - _anchor.x, 0, target.z - _anchor.z)).magnitude / 1.5f);
            _anchor = Vector3.MoveTowards(_anchor, target, speed * Mathf.Lerp(0.25f, 1f, k) * dt);

            // корпус — маятник (Верле): верх подвеса двигается первым, корпус догоняет и качается
            Vector3 vel = (_bodyPos - _bodyPrev) * 0.985f;
            _bodyPrev = _bodyPos;
            _bodyPos += vel + Vector3.down * 9.81f * dt * dt;
            Vector3 d = _bodyPos - _anchor;
            _bodyPos = _anchor + d.normalized * ropeLength;

            if (body)
            {
                Vector3 hang = (_bodyPos - _anchor).normalized;
                Vector3 look = new(p.x - _bodyPos.x, 0, p.z - _bodyPos.z);
                if (look.sqrMagnitude > 0.01f)
                    _yaw = Mathf.MoveTowardsAngle(_yaw, Quaternion.LookRotation(look).eulerAngles.y, 40f * dt);
                body.SetPositionAndRotation(_bodyPos, Quaternion.FromToRotation(Vector3.down, hang) * Quaternion.Euler(0, _yaw, 0));
            }
            if (rope)
            {
                rope.SetPosition(0, _anchor + Vector3.up * 3f);
                rope.SetPosition(1, _bodyPos);
            }
            Creak(g, dt);
            if (beam) beam.position = new Vector3(_bodyPos.x, ceiling - 0.02f, _bodyPos.z);
            if (spot)
            {
                spot.transform.position = new Vector3(_bodyPos.x, anchorHeight - 1.2f, _bodyPos.z);
                spot.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            }
        }
    }
}

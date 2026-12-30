using UnityEngine;

namespace HBA
{
    /// <summary>Ночная лама. Спускается сквозь потолок на верёвке, как дневная пиньята; в темноте видны только красные глаза.
    /// Чуть позже над ней щёлкает и включается белый пучок, и она плывёт за игроком: сначала смещается верх подвеса,
    /// потом догоняет корпус; когда игрок останавливается, лама ещё раз качается. У двери остаётся снаружи. Урона не наносит.</summary>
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
        [Tooltip("Дворы за стенами: x, z, ширина, глубина.")]
        public Rect[] yards = { new(6.3f, -5.7f, 9.7f, 11f), new(4.6f, 7.2f, 11.4f, 10.2f) };
        [Tooltip("Через сколько секунд лама перебирается в другой двор вслед за игроком.")]
        public float moveDelay = 1.5f;

        [Header("Появление")]
        [Tooltip("Сколько секунд лама спускается с потолка.")]
        public float dropTime = 1.9f;
        [Tooltip("Через сколько секунд после спуска над ней включается свет.")]
        public float lightDelay = 0.9f;

        // Модель смотрит вдоль −X, глаза по бокам головы.
        const float FaceYaw = 90f;

        const float StartRope = 0.05f, BlackoutDistance = 1.7f;

        PlayerMotor _player;
        PinataSpots _spots;
        int _yard;              // 0 — двор у дома, дальше yards
        float _awayFor;
        Vector3 _anchor, _bodyPos, _bodyPrev;
        float _yaw, _creakIn, _dropT, _rope, _lightIn;
        float _previousStep = 1f / 60f;
        bool _lit;
        Material _eyeMat;
        Light _eyeLight;

        /// <summary>Свет над ламой горит: она уже спустилась и ходит за игроком.</summary>
        public bool Lit => _lit && gameObject.activeSelf;
        public Vector3 BodyCenter => _bodyPos + Vector3.down * 0.45f;

        /// <summary>Спускается там, где днём висела ближайшая к игроку пиньята.</summary>
        public void Show(PlayerMotor player, PinataSpots spots)
        {
            _player = player;
            _spots = spots;
            Vector3 start = NearestSpot(player.transform.position);
            _yard = Mathf.Max(0, YardOf(start));
            Drop(start);
            BuildEyes();
            gameObject.SetActive(true);
        }

        Vector3 NearestSpot(Vector3 p)
        {
            int yard = YardOf(p);
            float best = float.MaxValue;
            Vector3 at = _spots.NightStart;
            foreach (var s in _spots.spots)
            {
                if (!s.active || !s.hook) continue;
                // Пиньята за стеной может быть ближе по прямой, но рядом с игроком та, что в его дворе.
                float d = FlatDistance(s.hook.position, p) + (yard >= 0 && YardOf(s.hook.position) != yard ? 100f : 0f);
                if (d < best) { best = d; at = s.hook.position; }
            }
            return at;
        }

        void Drop(Vector3 start)
        {
            Vector3 pp = _player.transform.position;
            start = InYard(start);
            // Не падать на голову: игрок ровно под веткой — лама спускается вплотную рядом.
            if (FlatDistance(start, pp) < 1.3f)
            {
                Vector3 side = new(start.x - pp.x, 0, start.z - pp.z);
                if (side.sqrMagnitude < 0.01f) side = _player.transform.forward;
                start = InYard(pp + side.normalized * 1.3f);
                if (FlatDistance(start, pp) < 1f) start = InYard(pp - side.normalized * 1.3f); // там стена
            }
            _anchor = new Vector3(start.x, anchorHeight, start.z);
            _dropT = 0f;
            _awayFor = 0f;
            _rope = StartRope;
            _lightIn = lightDelay;
            _bodyPos = _bodyPrev = _anchor + Vector3.down * _rope;
            _previousStep = 1f / 60f;
            _creakIn = Random.Range(1.5f, 3f);
            Vector3 look = new(pp.x - start.x, 0, pp.z - start.z);
            if (look.sqrMagnitude > 0.01f) _yaw = Quaternion.LookRotation(look).eulerAngles.y + FaceYaw;
            SetLight(false);
            if (rope) rope.enabled = false;
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.squeak, new Vector3(start.x, ceiling, start.z), 0.4f, 0.75f);
        }

        /// <summary>Игрок ушёл в другой двор: свет гаснет, и лама спускается уже там.</summary>
        void ChangeYard(Game g, Vector3 p, float dt)
        {
            int yard = YardOf(p);
            if (yard < 0 || yard == _yard || _rope < ropeLength) { _awayFor = 0f; return; }
            _awayFor += dt;
            if (_awayFor < moveDelay) return;
            if (g && g.sfx) Sfx.Play(g.sfx.thud, new Vector3(_anchor.x, ceiling, _anchor.z), 0.5f, 1.9f);
            _yard = yard;
            Drop(NearestSpot(p));
        }

        /// <summary>0 — двор у дома, 1.. — дворы за стенами, −1 — проём, дом или небо.</summary>
        int YardOf(Vector3 p)
        {
            const float edge = 0.7f; // границы отступают от стен
            for (int i = 0; i < yards.Length; i++)
                if (p.x > yards[i].xMin - edge && p.x < yards[i].xMax + edge && p.z > yards[i].yMin - edge && p.z < yards[i].yMax + edge) return i + 1;
            return p.x > xLimits.x - edge && p.x < xLimits.y + edge && p.z > doorZ && p.z < zLimits.y + edge ? 0 : -1;
        }

        public void Hide() => gameObject.SetActive(false);

        /// <summary>Свет гаснет, а когда со щелчком загорается снова — лама уже почти вплотную.</summary>
        public void Blackout(float seconds)
        {
            if (!Lit || !_player) return;
            SetLight(false);
            _lightIn = Mathf.Max(0.1f, seconds);
            Vector3 p = _player.transform.position;
            Vector3 dir = new(_anchor.x - p.x, 0, _anchor.z - p.z);
            if (dir.sqrMagnitude < 0.01f) dir = -_player.transform.forward;
            Vector3 at = InYard(p + dir.normalized * BlackoutDistance);
            at.y = anchorHeight;
            Vector3 shift = at - _anchor;
            _anchor += shift;
            _bodyPos += shift;
            _bodyPrev += shift;
        }

        Vector3 InYard(Vector3 p)
        {
            if (_yard > 0)
            {
                var y = yards[_yard - 1];
                p.x = Mathf.Clamp(p.x, y.xMin, y.xMax);
                p.z = Mathf.Clamp(p.z, y.yMin, y.yMax);
                return p;
            }
            p.x = Mathf.Clamp(p.x, xLimits.x, xLimits.y);
            p.z = Mathf.Clamp(p.z, Mathf.Max(zLimits.x, doorZ), zLimits.y);
            return p;
        }

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        void SetLight(bool on)
        {
            _lit = on;
            if (spot) spot.enabled = on;
            if (beam) beam.gameObject.SetActive(on);
        }

        // ---------- красные глаза ----------

        void BuildEyes()
        {
            if (_eyeMat || !body) return;
            // The pupil disc centers and normals come from the imported Whole
            // mesh's M_Ink geometry. Keep the original spherical look, but seat
            // each 50mm sphere 12mm into its eye so no orb floats above the head.
            MeshFilter whole = null;
            foreach (var mf in body.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh && mf.sharedMesh.name == "Whole") { whole = mf; break; }
            if (!whole) return;

            var root = new GameObject("RedEyes") { layer = whole.gameObject.layer }.transform;
            root.SetParent(whole.transform, false);
            _eyeMat = RedEyes.CreateMaterial();

            Vector3 left = new(-.328648f,-.138143f, .077695f);
            Vector3 right = new(-.333008f,-.146881f,-.077501f);
            Vector3 leftNormal = new(-.552581f,.348470f, .757115f);
            Vector3 rightNormal = new(-.620365f,.225639f,-.751155f);
            RedEyes.Pair(root, left - leftNormal * .012f, right - rightNormal * .012f, .05f, _eyeMat);

            // A small red spill preserves the horror feel without washing out the face.
            _eyeLight = new GameObject("EyeGlow").AddComponent<Light>();
            _eyeLight.transform.SetParent(root, false);
            _eyeLight.transform.localPosition = (left + right) * .5f + Vector3.left * .024f;
            _eyeLight.type = LightType.Point;
            _eyeLight.color = new Color(1f, .06f, .03f);
            _eyeLight.range = .55f;
            _eyeLight.shadows = LightShadows.None;
        }

        void PulseEyes()
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 2.3f);
            if (_eyeMat) RedEyes.SetGlow(_eyeMat, pulse * .85f);
            if (_eyeLight) _eyeLight.intensity = .28f * pulse;

        }

        void OnDestroy() { if (_eyeMat) Destroy(_eyeMat); }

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

        /// <summary>Спуск как у дневной пиньяты: плавный разгон и торможение. Потом пауза в темноте, щелчок — и свет.</summary>
        void Appear(Game g, float dt)
        {
            if (_rope < ropeLength)
            {
                _dropT += dt;
                float t = dropTime > 0f ? Mathf.Clamp01(_dropT / dropTime) : 1f;
                _rope = t >= 1f ? ropeLength : Mathf.Lerp(StartRope, ropeLength, t * t * t * (t * (6f * t - 15f) + 10f));
                if (t < 1f) return;
                // верёвка натянулась: ламу чуть качнуло вбок
                _bodyPrev -= (body ? body.forward : Vector3.right) * (0.45f * dt);
                if (g && g.sfx) Sfx.Play(g.sfx.ropeStrain, _bodyPos, 0.55f, 0.8f);
                return;
            }
            if (_lit) return;
            _lightIn -= dt;
            if (_lightIn > 0f) return;
            SetLight(true);
            if (g && g.sfx) Sfx.Play(g.sfx.thud, new Vector3(_anchor.x, ceiling, _anchor.z), 0.5f, 1.9f); // щёлкнул выключатель
        }

        /// <summary>Верх подвеса плывёт за игроком: держится позади на своей стороне, не ближе dist; в дом не заходит.</summary>
        void Follow(Game g, Vector3 p, float dt)
        {
            float dist = g ? g.balance.stalkerDistance : 2.6f;
            float speed = g ? g.balance.stalkerSpeed : 0.6f;
            Vector3 flat = new(_anchor.x - p.x, 0, _anchor.z - p.z);
            if (flat.sqrMagnitude < 0.01f) flat = -_player.transform.forward;
            Vector3 target = InYard(p + flat.normalized * dist);
            target.y = anchorHeight;
            float k = Mathf.Clamp01(FlatDistance(target, _anchor) / 1.5f);
            _anchor = Vector3.MoveTowards(_anchor, target, speed * Mathf.Lerp(0.25f, 1f, k) * dt);
        }

        void Update()
        {
            if (_player == null) return;
            var g = Game.I;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            Vector3 p = _player.transform.position;
            ChangeYard(g, p, dt);
            Appear(g, dt);
            if (_lit) Follow(g, p, dt); // пока свет не зажёгся, висит на месте

            // корпус — маятник (Верле): верх подвеса двигается первым, корпус догоняет и качается
            // Verlet displacement is stored per frame: compensate uneven frame duration.
            // Damping keeps the authored 60 Hz look independent of the actual refresh rate.
            Vector3 vel = (_bodyPos - _bodyPrev) * (dt / Mathf.Max(.0001f, _previousStep))
                * Mathf.Pow(.985f, dt * 60f);
            _previousStep = dt;
            _bodyPrev = _bodyPos;
            _bodyPos += vel + Vector3.down * 9.81f * dt * dt;
            Vector3 d = _bodyPos - _anchor;
            _bodyPos = _anchor + (d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down) * _rope;

            if (body)
            {
                Vector3 hang = (_bodyPos - _anchor).normalized;
                Vector3 look = new(p.x - _bodyPos.x, 0, p.z - _bodyPos.z);
                if (look.sqrMagnitude > 0.01f)
                    _yaw = Mathf.MoveTowardsAngle(_yaw, Quaternion.LookRotation(look).eulerAngles.y + FaceYaw, 28f * dt);
                body.SetPositionAndRotation(_bodyPos, Quaternion.FromToRotation(Vector3.down, hang) * Quaternion.Euler(0, _yaw, 0));
            }
            if (rope)
            {
                // верёвка выходит ровно из потолка: выше него её не рисуем
                Vector3 up = _anchor - _bodyPos;
                float k = up.y > 0.001f ? Mathf.Clamp01((ceiling - _bodyPos.y) / up.y) : 0f;
                rope.enabled = k > 0f;
                rope.SetPosition(0, _bodyPos + up * k);
                rope.SetPosition(1, _bodyPos);
            }
            PulseEyes();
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

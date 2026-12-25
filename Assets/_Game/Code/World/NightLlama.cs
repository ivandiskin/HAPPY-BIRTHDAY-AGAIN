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

        [Header("Появление")]
        [Tooltip("Сколько секунд лама спускается с потолка.")]
        public float dropTime = 1.9f;
        [Tooltip("Через сколько секунд после спуска над ней включается свет.")]
        public float lightDelay = 0.9f;

        // Модель смотрит вдоль −X, глаза по бокам головы.
        const float FaceYaw = 90f;

        const float StartRope = 0.05f, BlackoutDistance = 1.7f;

        PlayerMotor _player;
        Vector3 _anchor, _bodyPos, _bodyPrev;
        float _yaw, _creakIn, _dropT, _rope, _lightIn;
        bool _lit;
        Material _eyeMat;
        Mesh _eyeMesh;

        /// <summary>Свет над ламой горит: она уже спустилась и ходит за игроком.</summary>
        public bool Lit => _lit && gameObject.activeSelf;
        public Vector3 BodyCenter => _bodyPos + Vector3.down * 0.45f;

        public void Show(PlayerMotor player, Vector3 start)
        {
            _player = player;
            // не падать прямо на игрока: если он рядом с веткой — лама спускается у него за спиной
            Vector3 pp = player.transform.position;
            start = InYard(start);
            if (FlatDistance(start, pp) < 2.4f)
            {
                start = InYard(pp - player.transform.forward * 3f);
                if (FlatDistance(start, pp) < 1.5f) start = InYard(pp + player.transform.forward * 3f); // сзади стена
            }
            _anchor = new Vector3(start.x, anchorHeight, start.z);
            _dropT = 0f;
            _rope = StartRope;
            _lightIn = lightDelay;
            _bodyPos = _bodyPrev = _anchor + Vector3.down * _rope;
            _creakIn = Random.Range(1.5f, 3f);
            Vector3 look = new(pp.x - start.x, 0, pp.z - start.z);
            if (look.sqrMagnitude > 0.01f) _yaw = Quaternion.LookRotation(look).eulerAngles.y + FaceYaw;
            SetLight(false);
            BuildEyes();
            if (rope) rope.enabled = false;
            gameObject.SetActive(true);
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.squeak, new Vector3(start.x, ceiling, start.z), 0.4f, 0.75f);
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
            // The original llama pupils are flat ink discs in Whole submesh 7.
            // Match their imported vertices exactly, rather than detached spheres
            // (which used legacy coordinates and floated above the face).
            MeshFilter whole = null;
            foreach (var mf in body.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh && mf.sharedMesh.name == "Whole") { whole = mf; break; }
            if (!whole) return;

            var root = new GameObject("RedEyes") { layer = whole.gameObject.layer };
            root.transform.SetParent(whole.transform, false);
            _eyeMat = RedEyes.CreateMaterial();
            var vertices = new Vector3[]
            {
                new(-.317543f,-.127870f, .081071f), new(-.322046f,-.148416f, .087241f),
                new(-.316128f,-.138143f, .086832f), new(-.339753f,-.148416f, .074319f),
                new(-.331832f,-.152671f, .082058f), new(-.335250f,-.127870f, .068149f),
                new(-.341169f,-.138143f, .068558f), new(-.325464f,-.123615f, .073332f),
                new(-.339439f,-.136893f,-.069187f), new(-.342386f,-.156870f,-.072754f),
                new(-.344187f,-.146881f,-.068266f), new(-.326576f,-.156870f,-.085814f),
                new(-.335091f,-.161007f,-.080023f), new(-.323629f,-.136893f,-.082247f),
                new(-.321828f,-.146881f,-.086735f), new(-.330924f,-.132755f,-.074978f)
            };
            var side = new[] { 0,1,2, 0,3,1, 1,3,4, 3,0,5, 3,5,6, 5,0,7 };
            var triangles = new int[side.Length * 2];
            for (int i = 0; i < side.Length; i++)
            {
                triangles[i] = side[i];
                triangles[i + side.Length] = side[i] + 8;
            }
            // Displace each disc by a fraction of a millimetre along its actual
            // outward normal to avoid z-fighting without covering the cream rim.
            for (int i = 0; i < 16; i += 8)
            {
                Vector3 normal = Vector3.Cross(vertices[i + 1] - vertices[i], vertices[i + 2] - vertices[i]).normalized;
                if (normal.z * vertices[i].z < 0f) normal = -normal;
                for (int j = i; j < i + 8; j++) vertices[j] += normal * .0008f;
            }
            _eyeMesh = new Mesh { name = "Night llama pupil glow", hideFlags = HideFlags.DontSave };
            _eyeMesh.vertices = vertices;
            _eyeMesh.triangles = triangles;
            _eyeMesh.RecalculateNormals();
            _eyeMesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = _eyeMesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _eyeMat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void PulseEyes()
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 2.3f);
            if (_eyeMat) RedEyes.SetGlow(_eyeMat, pulse * .62f);

        }

        void OnDestroy() { if (_eyeMat) Destroy(_eyeMat); if (_eyeMesh) Destroy(_eyeMesh); }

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
            Appear(g, dt);
            if (_lit) Follow(g, p, dt); // пока свет не зажёгся, висит на месте

            // корпус — маятник (Верле): верх подвеса двигается первым, корпус догоняет и качается
            Vector3 vel = (_bodyPos - _bodyPrev) * 0.985f;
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

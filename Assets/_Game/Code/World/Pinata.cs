using System;
using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Пиньята на верёвке: прочность, 3 стадии повреждений, раскачка, разлёт на куски, конфеты.
    /// Пиньяты — гости, которые не пришли: у каждой есть имя гостя.
    /// Корень — точка верёвки, модель висит ниже (Visual).</summary>
    public class Pinata : MonoBehaviour, IHittable
    {
        public Transform visual;
        public GameObject whole;
        public GameObject[] damageStages;
        public Rigidbody[] pieces;
        public Transform candyPoint;
        public LineRenderer rope;
        [Tooltip("Множитель прочности и конфет (большая пиньята — больше).")]
        public float weight = 1f;
        public float spinKick = 90f;
        public float swingDamping = 0.9f;

        public string Guest { get; private set; }
        public float MaxHp { get; private set; }
        public float Hp { get; private set; }
        public bool Broken { get; private set; }
        public bool Hanging => gameObject.activeSelf && !Broken;
        public float HpFraction => MaxHp > 0 ? Hp / MaxHp : 1f;
        public Vector3 Center => candyPoint ? candyPoint.position : transform.position + Vector3.down * 0.4f;

        public event Action<Pinata> BrokeApart;
        public event Action<Pinata> Cleared;

        Transform _hook;
        const float InitialRopeLength = 0.05f;
        float _rope, _ropeTarget, _lowerTime, _lowerDuration;
        bool _lowering;
        Vector2 _tilt, _tiltVel;
        float _yaw, _yawVel, _faceYaw, _squash;
        int _stage, _candyBase;
        Vector3 _visualScale;
        Pose[] _pieceRest;
        Vector3[] _pieceScale;
        Coroutine _routine;

        void Awake() => Init();

        /// <summary>Может вызываться до Awake: пиньяту выключают раньше, чем она успевает проснуться.</summary>
        void Init()
        {
            if (_pieceRest != null) return;
            _visualScale = visual.localScale;
            int n = pieces.Length;
            _pieceRest = new Pose[n];
            _pieceScale = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var t = pieces[i].transform;
                _pieceRest[i] = new Pose(t.localPosition, t.localRotation);
                _pieceScale[i] = t.localScale;
            }
        }

        /// <summary>Повесить: полная прочность, целая модель, спуск сверху.</summary>
        public void Hang(Transform hook, float ropeLength, float hp, int candy, string guest, float faceYaw)
        {
            Init();
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            _hook = hook;
            _ropeTarget = Mathf.Max(InitialRopeLength, ropeLength);
            _rope = InitialRopeLength;
            _lowerTime = 0f;
            _lowerDuration = Mathf.Clamp(Mathf.Sqrt(_ropeTarget) * 1.15f, 1.6f, 2.1f);
            _lowering = true;
            MaxHp = Hp = hp * weight;
            _candyBase = Mathf.Max(0, Mathf.RoundToInt(candy * weight));
            Guest = guest;
            Broken = false;
            _stage = 0;
            // A tiny initial swing and twist read as a weight hanging on a rope.
            _tilt = new Vector2(UnityEngine.Random.Range(0.12f, 0.18f), 0.07f);
            _tiltVel = new Vector2(0.20f, 0.12f);
            _faceYaw = faceYaw;
            _yaw = faceYaw + UnityEngine.Random.Range(-18f, 18f);
            _yawVel = UnityEngine.Random.Range(-14f, 14f);
            _squash = 0f;
            ResetVisual();
            if (rope) rope.enabled = true;
            ApplyPose();
            gameObject.SetActive(true);
            SetColliders(false);
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.squeak, hook.position, 0.5f);
        }

        void SetColliders(bool on)
        {
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic) c.enabled = on;
        }

        void ResetVisual()
        {
            visual.localScale = _visualScale;
            if (whole) whole.SetActive(true);
            foreach (var s in damageStages) if (s) s.SetActive(false);
            for (int i = 0; i < pieces.Length; i++)
            {
                var rb = pieces[i];
                rb.isKinematic = true;
                var t = rb.transform;
                t.localPosition = _pieceRest[i].position;
                t.localRotation = _pieceRest[i].rotation;
                t.localScale = _pieceScale[i];
                rb.gameObject.SetActive(false);
            }
        }

        /// <summary>Вечер: пиньята уезжает вверх в темноту.</summary>
        public void LiftAway()
        {
            if (!gameObject.activeSelf) return;
            _lowering = false;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(LiftRoutine());
        }

        IEnumerator LiftRoutine()
        {
            Broken = true;
            SetColliders(false);
            float start = _rope;
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                _ropeTarget = _rope = Mathf.Lerp(start, -6f, Ease.InCubic(t / 1.6f));
                yield return null;
            }
            ResetVisual();
            gameObject.SetActive(false);
            _routine = null;
        }

        void Update()
        {
            if (_hook == null) return;
            float dt = Time.deltaTime;
            bool landed = false;
            float ropeSpeed = 0f;
            if (_lowering && !Broken)
            {
                _lowerTime = Mathf.Min(_lowerDuration, _lowerTime + dt);
                float t = _lowerTime / _lowerDuration;
                // Quintic payout: smooth acceleration, peak velocity, smooth braking.
                // Position, velocity and acceleration match the resting pose at both ends.
                float payout = t * t * t * (t * (6f * t - 15f) + 10f);
                _rope = Mathf.Lerp(InitialRopeLength, _ropeTarget, payout);
                ropeSpeed = (_ropeTarget - InitialRopeLength) * 30f * t * t * (1f - t) * (1f - t) / _lowerDuration;
                if (_lowerTime >= _lowerDuration)
                {
                    _rope = _ropeTarget;
                    _lowering = false;
                    landed = true;
                }
            }
            if (!Broken)
            {
                // Integrate the pendulum in small steps, including the angular damping
                // from paying out a longer rope. This avoids artificial jerks at low FPS.
                float L = Mathf.Max(0.4f, _rope + 0.3f);
                int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.016f), 1, 24);
                float step = dt / steps;
                float damping = swingDamping + 2f * ropeSpeed / L;
                for (int i = 0; i < steps; i++)
                {
                    _tiltVel += (-(9.81f / L) * _tilt - damping * _tiltVel) * step;
                    _tilt += _tiltVel * step;
                    _tilt = Vector2.ClampMagnitude(_tilt, 1.1f);
                    _yawVel += Mathf.DeltaAngle(_yaw, _faceYaw) * 1.2f * step;
                    _yawVel -= _yawVel * 1.6f * step;
                    _yaw += _yawVel * step;
                }
            }
            _squash = Mathf.Lerp(_squash, 0, 1f - Mathf.Exp(-14f * dt));
            if (!Broken)
                visual.localScale = Vector3.Scale(_visualScale, new Vector3(1 + _squash, 1 - _squash * 1.2f, 1 + _squash));
            ApplyPose();
            if (landed) SetColliders(true);
        }

        void ApplyPose()
        {
            Vector3 dir = new(_tilt.x, 0, _tilt.y);
            float ang = dir.magnitude;
            Vector3 hang = ang > 1e-4f ? Vector3.down * Mathf.Cos(ang) + dir / ang * Mathf.Sin(ang) : Vector3.down;
            Quaternion tiltRot = Quaternion.FromToRotation(Vector3.down, hang);
            transform.SetPositionAndRotation(_hook.position + hang * _rope, tiltRot * Quaternion.Euler(0, _yaw, 0));
            if (rope && rope.enabled)
            {
                rope.SetPosition(0, _hook.position);
                rope.SetPosition(1, transform.position);
            }
        }

        public void OnBatHit(BatHit hit)
        {
            if (Broken || _lowering) return;
            var g = Game.I;
            var b = g ? g.balance : null;
            Hp -= hit.damage;
            g?.OnPinataHit(this);
            if (g && g.unraveling) g.unraveling.OnHit(this);

            Vector3 push = Vector3.ProjectOnPlane(hit.direction, Vector3.up);
            if (push.sqrMagnitude < 0.01f) push = Vector3.ProjectOnPlane(Center - hit.point, Vector3.up);
            push.Normalize();
            float strength = Mathf.Lerp(0.5f, 1.2f, Mathf.Clamp01(hit.damage / MaxHp * 6f)) * (hit.heavy ? 1.4f : 1f) / Mathf.Sqrt(weight);
            float k = (b ? b.knockback : 70f) * Mathf.Deg2Rad * strength;
            _tiltVel += new Vector2(push.x, push.z) * k;
            float side = Vector3.Dot(Vector3.Cross(push, Vector3.up), hit.point - Center);
            _yawVel += Mathf.Clamp(side * 8f, -1f, 1f) * spinKick * strength + UnityEngine.Random.Range(-20f, 20f);
            _squash = 0.12f * strength;

            if (Hp <= 0)
            {
                Hp = 0;
                _routine = StartCoroutine(BreakRoutine(hit));
                return;
            }
            if (g && g.sfx)
            {
                float pitch = Mathf.Lerp(0.92f, 1.25f, 1f - HpFraction);
                Sfx.Play(hit.heavy ? g.sfx.hitHeavy : g.sfx.hit, hit.point, hit.heavy ? 1f : 0.85f, pitch, 0.07f);
            }
            if (b)
            {
                HitStop.Do(hit.heavy ? b.hitStop * 1.6f : b.hitStop);
                CameraShake.Add(hit.heavy ? b.hitShake * 1.5f : b.hitShake);
                Fx.Scraps(hit.point, -hit.direction + Vector3.up * 0.3f, hit.heavy ? b.scrapsPerHit * 2 : b.scrapsPerHit);
            }
            UpdateStage(hit);
        }

        void UpdateStage(BatHit hit)
        {
            int stages = damageStages.Length;
            if (stages == 0) return;
            int want = Mathf.Clamp(Mathf.FloorToInt((1f - HpFraction) * (stages + 1)), 0, stages);
            var g = Game.I;
            while (_stage < want)
            {
                if (damageStages[_stage]) damageStages[_stage].SetActive(true);
                _stage++;
                if (g && g.sfx) Sfx.Play(g.sfx.crunch, hit.point, 0.7f);
            }
        }

        IEnumerator BreakRoutine(BatHit hit)
        {
            Broken = true;
            var g = Game.I;
            var b = g ? g.balance : null;
            HitStop.Do(b ? b.breakHitStop : 0.1f);
            if (g && g.sfx)
            {
                Sfx.Play(g.sfx.breakBurst, Center, 1f, 1f, 0.05f);
                Sfx.Play(g.sfx.crunch, Center, 0.9f, 0.8f);
            }
            if (b) CameraShake.Add(b.breakShake);
            Fx.Scraps(Center, Vector3.up, 40);
            Fx.Confetti(Center, 40);

            if (whole) whole.SetActive(false);
            foreach (var s in damageStages) if (s) s.SetActive(false);
            SetColliders(false);
            Vector3 c0 = Center;
            foreach (var rb in pieces)
            {
                rb.gameObject.SetActive(true);
                rb.isKinematic = false;
                Vector3 away = (rb.worldCenterOfMass - c0).normalized + Vector3.up * 0.4f + hit.direction * 0.6f;
                rb.linearVelocity = away * UnityEngine.Random.Range(2.5f, 4.5f);
                rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
            }
            // Award the entire reward once at destruction, before the first yield.
            // The day may end in this frame and cancel the visual cleanup coroutine.
            if (g)
            {
                g.candy.Burst(c0, g.ScaleCandy(_candyBase), g.balance.maxCandyObjects, 3.8f, hit.direction * 0.3f);
                g.OnPinataBroken(this, c0);
            }
            _candyBase = 0;
            BrokeApart?.Invoke(this);

            yield return new WaitForSeconds(2.4f);
            if (rope) rope.enabled = false;
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float s = 1f - t / 0.5f;
                for (int i = 0; i < pieces.Length; i++) pieces[i].transform.localScale = _pieceScale[i] * s;
                yield return null;
            }
            ResetVisual();
            gameObject.SetActive(false);
            _routine = null;
            Cleared?.Invoke(this);
        }

        void OnDisable()
        {
            if (_pieceRest != null && Broken) ResetVisual();
        }

        // ---------------- распад ----------------
        int _corruption;
        float _nextTwitch;
        MaterialPropertyBlock _mpb;

        /// <summary>Бумага темнеет и грязнеет, яркие цвета тускнеют. Со стадии 5 пиньята сама вздрагивает,
        /// когда её не трогают, будто дышит.</summary>
        public void SetCorruption(int stage, Material stain)
        {
            _corruption = stage;
            _mpb ??= new MaterialPropertyBlock();
            float dull = Mathf.Clamp01((stage - 1) / 5f);
            Color tint = Color.Lerp(Color.white, new Color(0.62f, 0.5f, 0.58f), dull);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer) continue;
                var m = r.sharedMaterial;
                if (!m || !m.HasProperty("_BaseColor")) continue;
                r.GetPropertyBlock(_mpb);
                Color c = m.GetColor("_BaseColor");
                // насыщенность уходит, остаётся грязно-розовое
                float grey = c.grayscale;
                Color washed = Color.Lerp(c, new Color(grey, grey, grey, c.a), dull * 0.6f) * tint;
                washed.a = c.a;
                _mpb.SetColor("_BaseColor", washed);
                r.SetPropertyBlock(_mpb);
            }
            _nextTwitch = Time.time + UnityEngine.Random.Range(3f, 7f);
        }

        /// <summary>Толкнуть без урона (удар в финале).</summary>
        public void Kick(Vector3 dir, float strength)
        {
            dir = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
            _tiltVel += new Vector2(dir.x, dir.z) * strength;
            _yawVel += UnityEngine.Random.Range(-60f, 60f) * strength;
            _squash = 0.15f;
        }

        /// <summary>Сразу закончить спуск (финал: лама уже висит, когда мы приходим).</summary>
        public void SettleNow()
        {
            if (_lowering) _lowerTime = _lowerDuration;
        }

        /// <summary>Повернуть «лицом» к игроку разом (сцена тишины).</summary>
        public void FacePlayerNow()
        {
            var g = Game.I;
            if (!g || !g.player) return;
            Vector3 d = Vector3.ProjectOnPlane(g.player.transform.position - transform.position, Vector3.up);
            if (d.sqrMagnitude < 1e-4f) return;
            // модель смотрит вдоль -Z от точки верёвки: та же формула, что и в PinataSpots (180 + yaw крючка)
            _faceYaw = _yaw = Quaternion.LookRotation(-d).eulerAngles.y;
            _yawVel = 0;
            _tilt = _tiltVel = Vector2.zero;
            ApplyPose();
        }

        void LateUpdate()
        {
            if (_corruption < 5 || Broken || _lowering || !gameObject.activeSelf) return;
            if (Time.time < _nextTwitch) return;
            _nextTwitch = Time.time + UnityEngine.Random.Range(2.5f, 6f) * (_corruption >= 6 ? 0.6f : 1f);
            // судорожный вдох: сжатие и маленький рывок на верёвке без всякого удара
            _squash = -0.06f;
            _tiltVel += UnityEngine.Random.insideUnitCircle * 0.25f;
            _yawVel += UnityEngine.Random.Range(-30f, 30f);
            if (UnityEngine.Random.value < 0.5f) Soundscape.I?.Breath(Center, 0.25f);
        }
    }
}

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
        [Tooltip("Во сколько раз быстрее настоящего маятника пиньята возвращается под удар.")]
        public float swingGravity = 1.9f;
        [Tooltip("Дальше этого (м) от точки покоя пиньята не улетает.")]
        public float maxSwing = 0.75f;

        public string Guest { get; private set; }
        public float MaxHp { get; private set; }
        public float Hp { get; private set; }
        public bool Broken { get; private set; }
        /// <summary>Праздничная лама: золотая, искрит, конфет в ней больше.</summary>
        public bool Festive { get; private set; }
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
        float _yaw, _yawVel, _faceYaw;
        int _stage, _candyBase;
        Vector3 _visualScale, _visualPos, _bodyCenter;
        Quaternion _visualRot;

        // «Желе»: сжатие вдоль удара, сдвиг и крен модели на пружинах. Реальное время — видно и в стоп-кадре.
        float _squash, _squashVel, _flash, _nextTremble, _nextStrain;
        Vector3 _squashAxis = Vector3.forward, _punch, _punchVel, _twist, _twistVel;

        // Верёвка: волна после удара и отскок оборванного конца.
        const int RopePoints = 12;
        float _ropeWave, _snap = -1f;
        Vector3 _ropeWaveDir = Vector3.right;

        // Вспышка попадания: цвет материалов ненадолго светлеет через MaterialPropertyBlock.
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        Renderer[] _flashRenderers;
        Color[][] _flashColors;
        MaterialPropertyBlock _mpb;
        bool _flashApplied, _goldApplied;
        int _corruption, _corruptionApplied;
        float _nextTwitch;
        static readonly Color Gold = new(1f, 0.72f, 0.18f);
        float _nextSpark;
        Pose[] _pieceRest;
        Vector3[] _pieceScale;
        Coroutine _routine;

        void Awake() => Init();

        /// <summary>Может вызываться до Awake: пиньяту выключают раньше, чем она успевает проснуться.</summary>
        void Init()
        {
            if (_pieceRest != null) return;
            _visualScale = visual.localScale;
            _visualPos = visual.localPosition;
            _visualRot = visual.localRotation;
            _bodyCenter = candyPoint ? transform.InverseTransformPoint(candyPoint.position) : Vector3.down * 0.4f;
            if (rope) rope.positionCount = RopePoints;
            CacheFlash();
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

        void CacheFlash()
        {
            _mpb = new MaterialPropertyBlock();
            var list = new System.Collections.Generic.List<Renderer>();
            if (whole) list.AddRange(whole.GetComponentsInChildren<Renderer>(true));
            foreach (var s in damageStages) if (s) list.AddRange(s.GetComponentsInChildren<Renderer>(true));
            foreach (var p in pieces) if (p) list.AddRange(p.GetComponentsInChildren<Renderer>(true));
            _flashRenderers = list.ToArray();
            _flashColors = new Color[_flashRenderers.Length][];
            for (int i = 0; i < _flashRenderers.Length; i++)
            {
                var mats = _flashRenderers[i].sharedMaterials;
                _flashColors[i] = new Color[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                    _flashColors[i][m] = mats[m] && mats[m].HasProperty(BaseColorId) ? mats[m].GetColor(BaseColorId) : Color.white;
            }
        }

        void ApplyFlash()
        {
            bool flash = _flash > 0.01f;
            if (!flash && !_flashApplied && _goldApplied == Festive && _corruptionApplied == _corruption) return;
            _flashApplied = flash;
            _goldApplied = Festive;
            _corruptionApplied = _corruption;
            // Со второй стадии распада бумага выцветает и грязнеет.
            float dull = Mathf.Clamp01((_corruption - 1) / 5f);
            Color dirt = Color.Lerp(Color.white, new Color(0.62f, 0.5f, 0.58f), dull);
            bool on = flash || Festive || dull > 0f;
            for (int i = 0; i < _flashRenderers.Length; i++)
                for (int m = 0; m < _flashColors[i].Length; m++)
                {
                    if (on)
                    {
                        Color c = _flashColors[i][m];
                        float a = c.a;
                        if (dull > 0f)
                        {
                            float grey = c.grayscale;
                            c = Color.Lerp(c, new Color(grey, grey, grey), dull * 0.6f) * dirt;
                        }
                        // Золото сохраняет светлое и тёмное, чтобы полосы и глаза читались.
                        if (Festive) c = Color.Lerp(c, Gold * Mathf.Lerp(0.55f, 1.2f, c.grayscale), 0.8f);
                        if (flash) c = Color.Lerp(c, new Color(1.7f, 1.6f, 1.4f), _flash);
                        c.a = a;
                        _mpb.SetColor(BaseColorId, c);
                    }
                    _flashRenderers[i].SetPropertyBlock(on ? _mpb : null, m);
                }
        }

        /// <summary>Повесить: полная прочность, целая модель, спуск сверху.</summary>
        public void Hang(Transform hook, float ropeLength, float hp, int candy, string guest, float faceYaw, bool festive = false)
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
            Festive = festive;
            _nextSpark = 0f;
            _stage = 0;
            // A tiny initial swing and twist read as a weight hanging on a rope.
            _tilt = new Vector2(UnityEngine.Random.Range(0.12f, 0.18f), 0.07f);
            _tiltVel = new Vector2(0.20f, 0.12f);
            _faceYaw = faceYaw;
            _yaw = faceYaw + UnityEngine.Random.Range(-18f, 18f);
            _yawVel = UnityEngine.Random.Range(-14f, 14f);
            _snap = -1f;
            _ropeWave = 0f;
            ResetVisual();
            if (rope) rope.enabled = true;
            ApplyPose();
            gameObject.SetActive(true);
            SetColliders(false);
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.squeak, hook.position, 0.25f);
            if (festive && g && g.sfx) Sfx.PlayDelayed(g.sfx.horn, hook.position, 0.5f, 0.35f);
        }

        void SetColliders(bool on)
        {
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic) c.enabled = on;
        }

        void ResetVisual()
        {
            ResetJelly();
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

        void ResetJelly()
        {
            _squash = _squashVel = _flash = 0f;
            _punch = _punchVel = _twist = _twistVel = Vector3.zero;
            visual.localScale = _visualScale;
            visual.localPosition = _visualPos;
            visual.localRotation = _visualRot;
            ApplyFlash();
        }

        const float JellyOmega = 34f, JellyDamp = 2f * 0.24f * JellyOmega;

        /// <summary>Толчок модели внутри маятника: worldPush — направление, power — сила 0..2.</summary>
        void KickJelly(Vector3 worldPush, Vector3 point, float power)
        {
            Vector3 dir = transform.InverseTransformDirection(worldPush);
            _squashAxis = dir;
            _squashVel += 0.24f * power * JellyOmega;
            _punchVel += dir * (0.07f * power * JellyOmega);
            Vector3 arm = transform.InverseTransformPoint(point) - _bodyCenter;
            _twistVel += Vector3.ClampMagnitude(Vector3.Cross(arm, dir) * 60f + UnityEngine.Random.insideUnitSphere * 5f, 16f) * (power * JellyOmega);
        }

        void StepJelly()
        {
            if (HitStop.Paused) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _squashVel += (-JellyOmega * JellyOmega * _squash - JellyDamp * _squashVel) * h;
                _squash += _squashVel * h;
                _punchVel += (-JellyOmega * JellyOmega * _punch - JellyDamp * _punchVel) * h;
                _punch += _punchVel * h;
                _twistVel += (-JellyOmega * JellyOmega * _twist - JellyDamp * _twistVel) * h;
                _twist += _twistVel * h;
            }
            // Плющится вдоль удара и раздаётся поперёк, вокруг центра туловища, а не точки верёвки.
            float s = Mathf.Clamp(_squash, -0.3f, 0.34f);
            Vector3 a = new(Mathf.Abs(_squashAxis.x), Mathf.Abs(_squashAxis.y), Mathf.Abs(_squashAxis.z));
            Vector3 k = Vector3.one + Vector3.one * (s * 0.45f) - a * (s * 1.45f);
            Quaternion rot = Quaternion.Euler(_twist);
            visual.localScale = Vector3.Scale(_visualScale, k);
            visual.localRotation = rot * _visualRot;
            visual.localPosition = _bodyCenter + rot * Vector3.Scale(_visualPos - _bodyCenter, k) + _punch;
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 9f);
            ApplyFlash();
        }

        /// <summary>Вечер: пиньята уезжает вверх в темноту.</summary>
        public void LiftAway()
        {
            if (!gameObject.activeSelf) return;
            _lowering = false;
            if (_routine != null) StopCoroutine(_routine);
            ResetJelly();
            _snap = -1f;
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
                    _tiltVel += (-(9.81f * (_lowering ? 1f : swingGravity) / L) * _tilt - damping * _tiltVel) * step;
                    _tilt += _tiltVel * step;
                    // Мягкий предел: у края гасим только скорость наружу.
                    float limit = Mathf.Min(1.1f, maxSwing / L), r = _tilt.magnitude;
                    if (!_lowering && r > limit)
                    {
                        Vector2 o = _tilt / r;
                        float outward = Vector2.Dot(_tiltVel, o);
                        if (outward > 0f) _tiltVel -= o * (outward * Mathf.Clamp01(18f * step));
                    }
                    _tilt = Vector2.ClampMagnitude(_tilt, 1.1f);
                    _yawVel += Mathf.DeltaAngle(_yaw, _faceYaw) * 1.2f * step;
                    _yawVel -= _yawVel * 1.6f * step;
                    _yaw += _yawVel * step;
                }
            }
            if (!Broken)
            {
                StepJelly();
                TrembleWhenAlmostBroken();
                TwitchAlone();
                if (Festive && Time.time >= _nextSpark)
                {
                    _nextSpark = Time.time + UnityEngine.Random.Range(0.35f, 0.7f);
                    Fx.Sparks(Center + UnityEngine.Random.insideUnitSphere * 0.35f, 2);
                }
            }
            _ropeWave *= Mathf.Exp(-4.5f * dt);
            if (_snap >= 0f) _snap += dt;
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
            if (rope && rope.enabled) DrawRope();
        }

        void DrawRope()
        {
            Vector3 a = _hook.position, b = transform.position;
            float wave = _ropeWave;
            if (_snap >= 0f)
            {
                // Груз пропал: конец верёвки подскакивает и болтается.
                float k = 0.42f * (1f - Mathf.Exp(-9f * _snap)) + 0.16f * Mathf.Sin(_snap * 13f) * Mathf.Exp(-3f * _snap);
                b = Vector3.LerpUnclamped(b, a, k) + _ropeWaveDir * (0.22f * Mathf.Sin(_snap * 7f) * Mathf.Exp(-1.6f * _snap));
                wave = 0.16f * Mathf.Exp(-2.2f * _snap);
            }
            for (int i = 0; i < RopePoints; i++)
            {
                float t = i / (RopePoints - 1f);
                float w = wave > 0.0005f ? wave * Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * 9f - Time.time * 38f) : 0f;
                rope.SetPosition(i, Vector3.LerpUnclamped(a, b, t) + _ropeWaveDir * w);
            }
        }

        /// <summary>Остался один удар: пиньята дрожит, внутри гремят конфеты — «ещё чуть-чуть!».</summary>
        void TrembleWhenAlmostBroken()
        {
            var g = Game.I;
            if (_lowering || !g || Hp >= MaxHp || Hp > g.Damage + 0.001f || Time.time < _nextTremble) return;
            _nextTremble = Time.time + UnityEngine.Random.Range(0.45f, 0.7f);
            _squashAxis = Vector3.up;
            _squashVel += 0.05f * JellyOmega;
            _twistVel += new Vector3(UnityEngine.Random.Range(-1f, 1f), 0f, UnityEngine.Random.value < 0.5f ? -1f : 1f) * (4f * JellyOmega);
            if (g.sfx) Sfx.Play(g.sfx.rattle, Center, 0.28f, 1.15f);
        }

        // ---------------- распад ----------------

        /// <summary>Стадия распада: бумага тускнеет, с пятой пиньята сама вздрагивает, будто дышит.</summary>
        public void SetCorruption(int stage)
        {
            Init();
            _corruption = stage;
            _nextTwitch = Time.time + UnityEngine.Random.Range(3f, 7f);
            ApplyFlash();
        }

        void TwitchAlone()
        {
            if (_corruption < 5 || _lowering || Time.time < _nextTwitch) return;
            _nextTwitch = Time.time + UnityEngine.Random.Range(2.5f, 6f) * (_corruption >= 6 ? 0.6f : 1f);
            // Судорожный вдох: сжатие и маленький рывок на верёвке без всякого удара.
            _squashAxis = Vector3.up;
            _squashVel -= 0.1f * JellyOmega;
            _tiltVel += UnityEngine.Random.insideUnitCircle * 0.25f;
            _yawVel += UnityEngine.Random.Range(-30f, 30f);
            if (UnityEngine.Random.value < 0.5f) Soundscape.I?.Breath(Center, 0.25f);
        }

        /// <summary>Толкнуть без урона (удар в финале).</summary>
        public void Kick(Vector3 dir, float strength)
        {
            dir = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
            _tiltVel += new Vector2(dir.x, dir.z) * strength;
            _yawVel += UnityEngine.Random.Range(-60f, 60f) * strength;
            KickJelly(dir, Center, strength);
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
            if (!g || !g.player || !_hook) return;
            Vector3 d = Vector3.ProjectOnPlane(g.player.transform.position - transform.position, Vector3.up);
            if (d.sqrMagnitude < 1e-4f) return;
            _faceYaw = _yaw = Quaternion.LookRotation(-d).eulerAngles.y;
            _yawVel = 0f;
            _tilt = _tiltVel = Vector2.zero;
            ApplyPose();
        }

        public void OnBatHit(BatHit hit)
        {
            if (Broken || _lowering) return;
            var g = Game.I;
            var b = g ? g.balance : null;

            Vector3 push = Vector3.ProjectOnPlane(hit.direction, Vector3.up);
            if (push.sqrMagnitude < 0.01f) push = Vector3.ProjectOnPlane(Center - hit.point, Vector3.up);
            push.Normalize();
            Vector2 push2 = new(push.x, push.z);
            float L = Mathf.Max(0.4f, _rope + 0.3f);

            // Встречный удар: пиньята летит на кулак. Бьёт сильнее.
            float approach = -Vector2.Dot(_tiltVel, push2) * L;
            bool counter = approach > (b ? b.counterSpeed : 1.1f);
            Hp -= hit.damage * (counter && g ? g.CounterDamage : 1f);
            g?.OnPinataHit(this);
            if (g && g.unraveling) g.unraveling.OnHit(this);

            float combo01 = Mathf.Clamp01((hit.combo - 1) / 6f);
            float power = 0.7f + 0.2f * combo01 + (hit.heavy ? 0.35f : 0f) + (counter ? 0.3f : 0f) + (hit.bat ? 0.15f : 0f);
            float mass = 1f / Mathf.Sqrt(weight);

            // Летящую навстречу пиньяту удар сначала останавливает, потом толкает: скорость не «съедается».
            if (approach > 0f) _tiltVel += push2 * (approach / L);
            _tiltVel += push2 * ((b ? b.knockSpeed : 1.6f) * power * mass / L);
            float side = Vector3.Dot(Vector3.Cross(push, Vector3.up), hit.point - Center);
            _yawVel += (Mathf.Clamp(side * 8f, -1f, 1f) * spinKick + UnityEngine.Random.Range(-20f, 20f)) * power * mass;
            KickJelly(push, hit.point, power * Mathf.Lerp(1f, mass, 0.6f));
            _flash = 0.42f;
            _ropeWaveDir = Vector3.Cross(Vector3.up, push);
            _ropeWave = Mathf.Min(0.07f, _ropeWave + 0.045f * power);

            CameraShake.Kick(-0.9f * power, hit.side * -0.8f * power, hit.side * 1.1f * power, -2f * power);
            if (g && g.Hud) g.Hud.HitPulse(power, counter);

            if (Hp <= 0.001f)
            {
                Hp = 0;
                _routine = StartCoroutine(BreakRoutine(hit));
                return;
            }

            HitSounds(g, hit, power, combo01, counter);
            if (b)
            {
                HitStop.Do(b.hitStop * Mathf.Lerp(0.8f, 1.7f, Mathf.InverseLerp(0.7f, 1.7f, power)));
                CameraShake.Add(b.hitShake * power);
            }
            Fx.Impact(hit.point, hit.direction, power, hit.bat);
            // Во время ударов летит только бумага: конфеты — награда за разбитую пиньяту.
            if (counter || hit.heavy) Fx.TearOff(hit.point, -hit.direction, 3);
            UpdateStage(hit);
        }

        /// <summary>Удар слоями: контакт, низ, конфеты внутри, верёвка. С серией тон чуть выше.</summary>
        void HitSounds(Game g, BatHit hit, float power, float combo01, bool counter)
        {
            if (!g || !g.sfx) return;
            var a = g.sfx;
            float pitch = 0.95f + 0.14f * combo01 + 0.06f * (1f - HpFraction);
            var contact = hit.bat && a.hitBat != null && a.hitBat.Length > 0 ? a.hitBat : a.hit;
            // Громкости слоёв подобраны так, чтобы сумма пиков не перегружала выход.
            bool strong = hit.heavy || counter;
            Sfx.Play(contact, hit.point, strong ? 0.42f : 0.72f, pitch, 0.05f);
            if (strong) Sfx.Play(a.hitHeavy, hit.point, 0.58f, pitch, 0.05f);
            Sfx.Play(a.thump, hit.point, 0.34f * power, 1f, 0.05f);
            // Чем сильнее разбита пиньята, тем громче в ней гремит.
            Sfx.PlayDelayed(a.rattle, Center, 0.045f, Mathf.Lerp(0.22f, 0.45f, 1f - HpFraction), 1f, 0.08f);
            if (Time.time >= _nextStrain)
            {
                _nextStrain = Time.time + 0.9f;
                Sfx.PlayDelayed(a.ropeStrain, _hook.position, 0.16f, 0.18f, 1f, 0.1f);
            }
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
                Fx.TearOff(hit.point, -hit.direction, 7);
                if (g && g.sfx) Sfx.Play(g.sfx.crunch, hit.point, 0.4f, 1f + 0.05f * _stage);
            }
        }

        IEnumerator BreakRoutine(BatHit hit)
        {
            Broken = true;
            var g = Game.I;
            var b = g ? g.balance : null;
            float big = Mathf.Lerp(1f, 1.9f, Mathf.InverseLerp(1f, 4f, weight));
            if (g && g.sfx)
            {
                var a = g.sfx;
                Sfx.Duck(0.6f, 0.5f, 0.8f);
                Sfx.Play(hit.bat && a.hitBat != null && a.hitBat.Length > 0 ? a.hitBat : a.hitHeavy, hit.point, 0.28f, 1f, 0.04f);
                Sfx.Play(a.breakBurst, Center, 0.65f, 1f, 0.05f);
                Sfx.Play(a.breakBoom, Center, 0.8f, big > 1f ? 0.85f : 1f, 0.05f);
                Sfx.Play(a.thump, Center, 0.45f, 0.85f);
                Sfx.Play(a.crunch, Center, 0.32f, 0.85f);
                Sfx.PlayDelayed(a.candySpill, Center, 0.22f, 0.8f, 1f, 0.05f);
            }
            // Стоп-кадр, потом замедленный разлёт.
            HitStop.Do(b ? b.breakHitStop : 0.1f, b ? b.breakSlow : 0.3f, b ? b.breakSlowTime : 0.45f);
            CameraShake.Add(b ? b.breakShake : 0.6f);
            CameraShake.Kick(-1.6f, 0f, hit.side * 1.4f, 5f);
            Vector3 c0 = Center;
            Fx.Burst(c0, hit.direction, big);
            ResetJelly();
            _snap = 0f;

            if (whole) whole.SetActive(false);
            foreach (var s in damageStages) if (s) s.SetActive(false);
            SetColliders(false);
            foreach (var rb in pieces)
            {
                rb.gameObject.SetActive(true);
                rb.isKinematic = false;
                Vector3 away = (rb.worldCenterOfMass - c0).normalized + Vector3.up * 0.65f + hit.direction * 0.7f;
                rb.linearVelocity = away * UnityEngine.Random.Range(3f, 5.5f);
                rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 16f;
            }
            // Award the entire reward once at destruction, before the first yield.
            // The day may end in this frame and cancel the visual cleanup coroutine.
            if (g)
            {
                g.candy.Burst(c0, g.ScaleCandy(_candyBase), g.balance.maxCandyObjects, 4.2f, hit.direction * 0.2f);
                if (UnityEngine.Random.value < g.GoldBonusChance)
                    g.candy.DropGold(c0, g.balance.goldBonusCandy, 4.2f, hit.direction * 0.2f);
                g.OnPinataBroken(this, c0);
            }
            _candyBase = 0;
            BrokeApart?.Invoke(this);

            yield return new WaitForSeconds(2.4f * (g ? g.RespawnFactor : 1f));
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
    }
}

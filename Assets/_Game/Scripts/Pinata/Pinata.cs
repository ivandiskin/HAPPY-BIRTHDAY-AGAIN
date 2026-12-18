using System;
using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Логика пиньяты: прочность, стадии, раскачка на верёвке, поломка.
    /// Висит на корне префаба; всё видимое — в дочернем Visual (см. PinataVisual).</summary>
    public class Pinata : MonoBehaviour, IHittable
    {
        public PinataVisual visual;
        [Tooltip("Насколько сильно пиньята вращается вокруг верёвки от удара.")]
        public float spinKick = 90f;
        public float swingDamping = 0.9f;

        public PinataData Data { get; private set; }
        public int Index { get; private set; }
        public float Health { get; private set; }
        public bool Broken { get; private set; }
        public float HealthFraction => Data ? Health / Data.maxHealth : 1f;
        public Vector3 Center => visual.candyPoint ? visual.candyPoint.position : transform.position;

        public event Action<Pinata> BrokeApart;
        /// <summary>Куски убраны, можно вешать снова.</summary>
        public event Action<Pinata> Cleared;

        Transform _hook;
        float _rope;        // текущая длина верёвки (анимируется при подвешивании)
        float _ropeTarget;
        Vector2 _tilt, _tiltVel; // отклонение маятника, радианы
        float _yaw, _yawVel;
        float _squash;
        int _stage;
        CandyPool _candy;
        int _spillLeft;
        Vector3 _visualScale;
        Pose[] _pieceRest;
        Vector3[] _pieceScale;
        Coroutine _routine;

        void Awake()
        {
            _visualScale = visual.transform.localScale;
            int n = visual.pieces.Length;
            _pieceRest = new Pose[n];
            _pieceScale = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var t = visual.pieces[i].transform;
                _pieceRest[i] = new Pose(t.localPosition, t.localRotation);
                _pieceScale[i] = t.localScale;
            }
        }

        /// <summary>Повесить заново: полная прочность, целая модель, спуск с потолка.</summary>
        public void Hang(PinataData data, int index, Transform hook, float ropeLength, CandyPool candy)
        {
            if (_routine != null) StopCoroutine(_routine);
            Data = data;
            Index = index;
            _hook = hook;
            _candy = candy;
            _ropeTarget = ropeLength;
            _rope = 0.15f;
            Health = data.maxHealth;
            Broken = false;
            _stage = 0;
            _tilt = new Vector2(0.25f, 0.1f);
            _tiltVel = Vector2.zero;
            _yaw = 180f + UnityEngine.Random.Range(-30f, 30f); // перёд модели (+Z) к игроку
            _yawVel = 40f;
            float mult = Game.I ? Game.I.CandyMultiplier : 1f;
            int total = Mathf.RoundToInt(data.candyReward * mult);
            _spillLeft = total;
            _total = total;
            _trickle = 0f;
            if (data.isFinale) _spillLeft = 0; // финальная всё отдаёт по ходу боя
            ResetVisual();
            gameObject.SetActive(true);
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic) c.enabled = true;
            if (Game.I && Game.I.style) Sfx.Play(Game.I.style.creak, hook.position, 0.6f);
        }

        int _total;
        float _trickle; // финальная: накопленные, но ещё не высыпанные конфеты

        void ResetVisual()
        {
            visual.transform.localScale = _visualScale;
            if (visual.whole) visual.whole.SetActive(true);
            foreach (var s in visual.damageStages) if (s) s.SetActive(false);
            for (int i = 0; i < visual.pieces.Length; i++)
            {
                var rb = visual.pieces[i];
                rb.isKinematic = true;
                var t = rb.transform;
                t.localPosition = _pieceRest[i].position;
                t.localRotation = _pieceRest[i].rotation;
                t.localScale = _pieceScale[i];
                rb.gameObject.SetActive(false);
            }
        }

        /// <summary>Убрать вверх и спрятать (когда игрок выбрал другую на полке).</summary>
        public void LiftAway()
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(LiftRoutine());
        }

        IEnumerator LiftRoutine()
        {
            Broken = true;
            float start = _rope;
            for (float t = 0; t < 0.4f; t += Time.deltaTime)
            {
                _ropeTarget = _rope = Mathf.Lerp(start, 0.05f, Ease.InOutCubic(t / 0.4f));
                yield return null;
            }
            gameObject.SetActive(false);
        }

        /// <summary>Лёгкое покачивание со скрипом — мягкая подсказка "ударь меня".</summary>
        public void Nudge()
        {
            if (Broken) return;
            _tiltVel += new Vector2(0.7f, 0.25f);
            if (Game.I && Game.I.style) Sfx.Play(Game.I.style.creak, transform.position, 0.8f);
        }

        void Update()
        {
            if (_hook == null) return;
            float dt = Time.deltaTime;
            _rope = Mathf.Lerp(_rope, _ropeTarget, 1f - Mathf.Exp(-9f * dt));

            if (!Broken)
            {
                // маятник: θ'' = -(g/L)θ - cθ'
                float L = Mathf.Max(0.4f, _rope + 0.3f);
                _tiltVel += (-(9.81f / L) * _tilt - swingDamping * _tiltVel) * dt;
                _tilt += _tiltVel * dt;
                _tilt = Vector2.ClampMagnitude(_tilt, 1.1f);
                // верёвка слабо закручивает пиньяту обратно лицом к игроку
                _yawVel += Mathf.DeltaAngle(_yaw, 180f) * 1.2f * dt;
                _yawVel -= _yawVel * 1.6f * dt;
                _yaw += _yawVel * dt;
            }

            Vector3 dir = new Vector3(_tilt.x, 0, _tilt.y);
            float ang = dir.magnitude;
            Vector3 hang = ang > 1e-4f ? Vector3.down * Mathf.Cos(ang) + dir / ang * Mathf.Sin(ang) : Vector3.down;
            Quaternion tiltRot = Quaternion.FromToRotation(Vector3.down, hang);
            transform.SetPositionAndRotation(_hook.position + hang * _rope, tiltRot * Quaternion.Euler(0, _yaw, 0));

            // сжатие от удара пружинит обратно
            _squash = Mathf.Lerp(_squash, 0, 1f - Mathf.Exp(-14f * dt));
            if (!Broken)
                visual.transform.localScale = Vector3.Scale(_visualScale, new Vector3(1 + _squash, 1 - _squash * 1.2f, 1 + _squash));
        }

        public Vector3 HookPosition => _hook ? _hook.position : transform.position;

        public void OnBatHit(BatHit hit)
        {
            if (Broken || Data == null) return;
            var st = Game.I ? Game.I.style : null;
            float dealt = Mathf.Min(hit.damage, Mathf.Max(0f, Health));
            Health -= hit.damage;
            // финальная сыплет конфеты понемногу с каждым ударом, по текущей «набивке»:
            // так покупки идут весь бой, а не раз в стадию
            if (Data.isFinale && _candy && Game.I && Health > 0f)
            {
                _trickle += Data.candyReward * Game.I.CandyMultiplier * dealt / Data.maxHealth;
                if (_trickle >= 3f)
                {
                    int n = Mathf.FloorToInt(_trickle);
                    _trickle -= n;
                    _candy.Burst(Center, n, 3, 2.2f, -hit.direction * 0.5f);
                }
            }
            if (!hit.fromGuest) Game.I?.RegisterHit();

            // отлёт от точки удара
            Vector3 push = Vector3.ProjectOnPlane(hit.direction, Vector3.up);
            if (push.sqrMagnitude < 0.01f) push = Vector3.ProjectOnPlane(Center - hit.point, Vector3.up);
            push.Normalize();
            float strength = Mathf.Lerp(0.5f, 1.2f, Mathf.Clamp01(hit.damage / Data.maxHealth * 6f)) * (hit.fromGuest ? 0.4f : 1f) * (hit.heavy ? 1.4f : 1f);
            float k = (st ? st.knockback : 70f) * Mathf.Deg2Rad * strength;
            _tiltVel += new Vector2(push.x, push.z) * k;
            // удар сбоку от центра закручивает
            float side = Vector3.Dot(Vector3.Cross(push, Vector3.up), hit.point - Center);
            _yawVel += Mathf.Clamp(side * 8f, -1f, 1f) * spinKick * strength + UnityEngine.Random.Range(-20f, 20f);
            _squash = 0.12f * strength;

            if (Health <= 0)
            {
                Health = 0;
                _routine = StartCoroutine(BreakRoutine(hit));
                return;
            }

            if (st)
            {
                float pitch = Mathf.Lerp(0.92f, 1.25f, 1f - HealthFraction);
                Sfx.Play(hit.heavy ? st.hitHeavy : st.hit, hit.point, hit.fromGuest ? 0.35f : (hit.heavy ? 1f : 0.85f), pitch, 0.07f);
                if (!hit.fromGuest)
                {
                    HitStop.Do(hit.heavy ? st.hitStopTime * 1.6f : st.hitStopTime);
                    CameraShake.Add(hit.heavy ? st.hitTrauma * 1.5f : st.hitTrauma);
                }
                Fx.Scraps(hit.point, -hit.direction + Vector3.up * 0.3f, hit.fromGuest ? st.scrapsPerHit / 3 : (hit.heavy ? st.scrapsPerHit * 2 : st.scrapsPerHit));
            }
            UpdateStage(hit);
        }

        void UpdateStage(BatHit hit)
        {
            int stages = visual.damageStages.Length;
            if (stages == 0) return;
            // стадии на 75%, 50%, 25% прочности (для трёх стадий)
            int want = Mathf.Clamp(Mathf.FloorToInt((1f - HealthFraction) * (stages + 1)), 0, stages);
            while (_stage < want)
            {
                if (visual.damageStages[_stage]) visual.damageStages[_stage].SetActive(true);
                _stage++;
                var st = Game.I ? Game.I.style : null;
                if (st) Sfx.Play(st.crunch, hit.point, 0.7f);
                // часть конфет высыпается из дыр по ходу дела
                if (_candy && Game.I && !Data.isFinale)
                {
                    float share = Game.I.balance.spillShare;
                    int spill = Mathf.RoundToInt(_total * share / stages);
                    spill = Mathf.Min(spill, _spillLeft);
                    _spillLeft -= spill;
                    _candy.Burst(Center, spill, 8, 2.5f, -hit.direction * 0.5f);
                }
            }
        }

        IEnumerator BreakRoutine(BatHit hit)
        {
            Broken = true;
            var st = Game.I ? Game.I.style : null;
            // миг тишины и замершего кадра перед хрустом
            HitStop.Do(st ? st.breakHitStopTime : 0.1f);
            yield return new WaitForSecondsRealtime(st ? st.breakSilence : 0.08f);

            if (st)
            {
                Sfx.Play(st.breakBurst, Center, 1f, 1f, 0.05f);
                Sfx.Play(st.crunch, Center, 0.9f, 0.8f);
                CameraShake.Add(st.breakTrauma);
                Fx.Scraps(Center, Vector3.up, st.scrapsOnBreak);
                Fx.Confetti(Center, 40);
            }

            if (visual.whole) visual.whole.SetActive(false);
            foreach (var s in visual.damageStages) if (s) s.SetActive(false);
            foreach (var c in GetComponentsInChildren<Collider>())
                if (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic) c.enabled = false;

            Vector3 c0 = Center;
            foreach (var rb in visual.pieces)
            {
                rb.gameObject.SetActive(true);
                rb.isKinematic = false;
                Vector3 away = (rb.worldCenterOfMass - c0).normalized + Vector3.up * 0.4f + hit.direction * 0.6f;
                rb.linearVelocity = away * UnityEngine.Random.Range(2.5f, 4.5f);
                rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
            }

            if (_candy && Game.I && _spillLeft > 0)
                _candy.Burst(c0, _spillLeft, Game.I.balance.maxCandyObjectsPerBurst, 3.8f, hit.direction * 0.3f);
            _spillLeft = 0;

            BrokeApart?.Invoke(this);

            // куски лежат, потом сжимаются и возвращаются в пул (свою пиньяту)
            yield return new WaitForSeconds(2.6f);
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float s = 1f - t / 0.5f;
                for (int i = 0; i < visual.pieces.Length; i++) visual.pieces[i].transform.localScale = _pieceScale[i] * s;
                yield return null;
            }
            ResetVisual();
            gameObject.SetActive(false);
            _routine = null;
            Cleared?.Invoke(this);
        }

        void OnDisable()
        {
            // если объект спрятали посреди поломки — вернуть куски на место
            if (_pieceRest != null && Broken) ResetVisual();
        }
    }
}

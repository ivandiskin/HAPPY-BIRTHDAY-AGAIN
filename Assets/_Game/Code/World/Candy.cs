using UnityEngine;

namespace HBA
{
    /// <summary>Одна конфета: вылетает, падает и ждёт на земле.
    /// Днём собирается сама, когда игрок рядом (<see cref="Game.CandyAutoRadius"/>), или клавишей E издалека.
    /// Подбор один и тот же: подскок, оборот и сжатие на месте. Ночью конфета остаётся в мире, но недоступна.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Candy : Interactable
    {
        public int Value { get; private set; }
        public bool IsGold { get; private set; }
        public override string Prompt => IsRemnant ? "взять… это" : IsGold ? "взять золотую конфету" : "взять конфету";
        /// <summary>Только что вылетевшую не хватаем: пусть россыпь сначала будет видно.</summary>
        public override bool CanInteract => Game.I && Game.I.Phase == Phase.Day && !_flying && !_nightLocked && _age > 0.25f;
        /// <summary>Подбор: за сколько секунд конфета сжимается и на сколько метров подскакивает.</summary>
        const float PopTime = 0.26f, PopHeight = 0.3f, AutoDelay = 0.55f;
        float _focus, _popTime;
        Vector3 _popFrom, _popAxis;

        public override void Interact()
        {
            if (CanInteract) BeginPickup();
        }

        MeshFilter _visualMesh;
        MeshRenderer _visualRenderer;
        float _nextSpark;
        Rigidbody _rb;
        Collider[] _colliders;
        bool[] _colliderDefaults;
        CharacterController _playerController;
        CandyPool _pool;
        float _age, _organTime, _organDelay;
        bool _flying, _nightLocked, _landed, _organSwapped;
        int _variant, _organKind = -1;
        public bool IsNightLocked => _nightLocked;
        public bool IsOrgan => _organSwapped;
        const float MorphDuration = .48f;
        static float _lastLandAt;
        public const float BaseSizeMultiplier = 1.25f;
        Vector3 _scale, _launchScale;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            // Replace old visuals on pooled instances without touching the stored prefabs.
            var originalRenderers = GetComponentsInChildren<Renderer>(true);
            var art = CandyVisual.CreatePreview(transform, 0);
            if (art)
            {
                foreach (var r in originalRenderers) if (r) r.enabled = false;
                _visualMesh = art.GetComponent<MeshFilter>();
                _visualRenderer = art.GetComponent<MeshRenderer>();
                // A rounded capsule along the wrappers' X axis fits all six new models.
                // Copy the existing bouncy physics material and keep old colliders disabled.
                var old = GetComponentsInChildren<Collider>(true);
                var body = gameObject.AddComponent<CapsuleCollider>();
                if (old.Length > 0) body.sharedMaterial = old[0].sharedMaterial;
                body.direction = 0;
                body.height = .305f;
                body.radius = .069f;
                foreach (var col in old) if (col) col.enabled = false;
            }
            _colliders = GetComponentsInChildren<Collider>(true);
            _colliderDefaults = new bool[_colliders.Length];
            for (int i = 0; i < _colliders.Length; i++) _colliderDefaults[i] = _colliders[i].enabled;
            _scale = transform.localScale;
        }

        /// <summary>Выглядит не как конфета (зуб, пластырь, моль). Стоит столько же.</summary>
        public bool IsRemnant { get; private set; }

        public void ShowRemnant(GameObject model)
        {
            if (!_visualMesh || !_visualRenderer || !model) return;
            CandyVisual.SetRemnant(_visualMesh, _visualRenderer, model);
            IsRemnant = true;
        }

        public void Launch(CandyPool pool, Vector3 pos, Vector3 velocity, int value, bool gold = false)
        {
            _pool = pool;
            Value = value;
            IsGold = gold;
            _nextSpark = .3f;
            IsRemnant = false;
            _variant = IsGold ? CandyVisual.GoldIndex : Random.Range(0, CandyVisual.NormalCount);
            if (_visualMesh && _visualRenderer)
            {
                CandyVisual.SetVariant(_visualMesh, _visualRenderer, _variant);
                _visualMesh.transform.localScale = Vector3.one;
            }
            _age = 0;
            _flying = _nightLocked = _landed = _organSwapped = false;
            _organKind = -1;
            _focus = 0f;
            _popTime = 0f;
            _launchScale = _scale * BaseSizeMultiplier * Mathf.Lerp(1f, 1.35f, Mathf.Clamp01((value - 1) / 6f)) * (IsGold ? 1.17f : 1f);
            transform.localScale = _launchScale;
            transform.SetPositionAndRotation(pos, Random.rotation);
            gameObject.SetActive(true);

            // Pooled candy must restore collisions after a previous homing/night lock.
            _rb.detectCollisions = true;
            for (int i = 0; i < _colliders.Length; i++)
                if (_colliders[i]) _colliders[i].enabled = _colliderDefaults[i];
            _playerController = null;
            IgnorePlayerCollision();
            _rb.isKinematic = false;
            _rb.linearVelocity = velocity;
            _rb.angularVelocity = Random.insideUnitSphere * 12f;
            if (IsGold && (!Game.I || Game.I.Phase == Phase.Day)) Fx.Sparks(pos, 5);
        }

        public void IgnorePlayerCollision()
        {
            var g = Game.I;
            if (!_playerController)
            {
                if (!g || !g.player) return;
                _playerController = g.player.GetComponent<CharacterController>();
            }
            if (!_playerController || !_playerController.enabled || !_playerController.gameObject.activeInHierarchy) return;

            // Only ignore the player's controller, not the floor or other level geometry.
            // Reapply on Launch and when PlayerMotor.SetPose re-enables its controller.
            foreach (var col in _colliders)
                if (col && col.enabled && col.gameObject.activeInHierarchy &&
                    !Physics.GetIgnoreCollision(col, _playerController))
                    Physics.IgnoreCollision(col, _playerController, true);
        }

        /// <summary>Первое касание земли — еле слышный стук, один на всю россыпь раз в 60 мс.</summary>
        void OnCollisionEnter(Collision c)
        {
            if (_landed || _flying || c.rigidbody || c.contactCount == 0 || c.GetContact(0).normal.y < 0.5f) return;
            _landed = true;
            float now = Time.unscaledTime, speed = c.relativeVelocity.magnitude;
            if (speed < 1f || Mathf.Abs(now - _lastLandAt) < 0.06f) return;
            _lastLandAt = now;
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.thud, transform.position, Mathf.Lerp(0.05f, 0.12f, speed / 6f), 1.8f, 0.15f);
        }

        void DisablePhysicsForAnimation()
        {
            _rb.detectCollisions = false;
            _rb.isKinematic = true;
            // The hand-directed animation is visual only: it can never push the player.
            foreach (var col in _colliders) if (col) col.enabled = false;
        }

        /// <summary>Начало подбора: лёгкий «чпок», конфета отрывается от земли.</summary>
        void BeginPickup()
        {
            if (_nightLocked || _flying) return;
            _flying = true;
            _popTime = 0f;
            _popFrom = transform.position;
            _popAxis = Vector3.Slerp(Vector3.up, Random.onUnitSphere, 0.35f);
            DisablePhysicsForAnimation();
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.nudge, _popFrom, 0.16f, 1.5f, 0.12f);
            Fx.Sparks(_popFrom, IsGold ? 6 : 2);
        }

        /// <summary>Подскок с оборотом и сжатие в точку. Конфеты начисляются, когда она исчезла.</summary>
        void StepPickup(Game g, float dt)
        {
            _popTime += dt;
            float t = Mathf.Clamp01(_popTime / PopTime);
            transform.position = _popFrom + Vector3.up * (PopHeight * Ease.OutCubic(t));
            transform.Rotate(_popAxis, 900f * dt, Space.World);
            // Сначала чуть раздувается, потом быстро сжимается.
            float size = t < 0.3f ? Mathf.Lerp(1f, 1.28f, t / 0.3f) : Mathf.Lerp(1.28f, 0f, Ease.InCubic((t - 0.3f) / 0.7f));
            transform.localScale = _launchScale * size;
            if (t >= 1f) Collect(g);
        }

        /// <summary>Ночью конфета остаётся на месте. В полёте сначала нормально падает и
        /// затем замирает; большая часть остаётся обычной, некоторые меняют только внешний вид.</summary>
        public void BeginNight(int organKind = -1)
        {
            if (_nightLocked) return;
            _nightLocked = true;
            _organKind = IsGold ? -1 : organKind;
            _organTime = 0f;
            _organDelay = Random.Range(.45f, 1.35f);
            _organSwapped = false;
            _focus = 0;
            transform.localScale = _launchScale;
            if (_flying)
            {
                // An interrupted grab never grants money; let the dropped candy settle again.
                _flying = false;
                RestorePhysics();
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
        }

        void RestorePhysics()
        {
            _rb.detectCollisions = true;
            for (int i = 0; i < _colliders.Length; i++)
                if (_colliders[i]) _colliders[i].enabled = _colliderDefaults[i];
            IgnorePlayerCollision();
            _rb.isKinematic = false;
        }

        void UpdateNight(float dt)
        {
            if (!_rb.isKinematic)
            {
                // No teleporting through the floor; let Unity finish airborne/bouncing motion.
                if (_rb.IsSleeping() || (_landed && _rb.linearVelocity.sqrMagnitude < .0144f
                    && _rb.angularVelocity.sqrMagnitude < .09f))
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                    _rb.isKinematic = true;
                }
            }
            if (_organKind < 0 || !_visualMesh || !_visualRenderer ||
                (_organSwapped && _organTime >= _organDelay + MorphDuration)) return;
            _organTime += dt;
            float t = (_organTime - _organDelay) / MorphDuration;
            if (t < 0f) return;
            if (t >= .5f && !_organSwapped)
            {
                CandyVisual.SetOrgan(_visualMesh, _visualRenderer, _organKind);
                _organSwapped = true;
            }
            // A tiny pulse/squeeze hides the mesh swap. Scale art, not the physical body.
            if (t < 1f)
            {
                float scale = Mathf.Lerp(1f, .18f, Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI));
                _visualMesh.transform.localScale = Vector3.one * scale;
            }
            else _visualMesh.transform.localScale = Vector3.one;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_nightLocked)
            {
                UpdateNight(dt);
                return;
            }
            if (!Game.I || Game.I.Phase != Phase.Day) return;
            _age += dt;
            if (IsGold && _age >= _nextSpark)
            {
                _nextSpark = _age + .85f;
                Fx.Sparks(transform.position, 1);
            }
            var g = Game.I;
            if (g == null || !g.player) return;
            // Под прицелом конфета чуть подрастает — видно, какую возьмёшь.
            float focus = Mathf.MoveTowards(_focus, g.player.Focused == this ? 1f : 0f, dt * 8f);
            if (!_flying && focus != _focus) transform.localScale = _launchScale * (1f + 0.35f * focus);
            _focus = focus;
            // Вернуть упавшую за край конфету на землю рядом с игроком, но не начислять награду.
            if (!_flying && transform.position.y < -5f && g.player.transform.position.y > -4f)
            {
                _rb.position = g.player.transform.position + Vector3.up * 0.4f;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                return;
            }
            if (_flying) StepPickup(g, dt);
            else if (_age >= AutoDelay && InAutoRange(g)) BeginPickup();
        }

        /// <summary>Рядом с ногами игрока. Высоту почти не учитываем: важен круг на земле.</summary>
        bool InAutoRange(Game g)
        {
            Vector3 d = transform.position - g.player.transform.position;
            float r = g.CandyAutoRadius;
            return Mathf.Abs(d.y) < 1.6f && d.x * d.x + d.z * d.z < r * r;
        }

        void Collect(Game g)
        {
            if (_nightLocked || !g || g.Phase != Phase.Day) return;
            Progress.AddCandy(Value);
            if (IsGold) Fx.Sparks(transform.position, 8);
            _pool.NoteCollected();
            if (g.sfx) Sfx.PlayCandyPickup(g.sfx, IsGold, _pool.Combo);
            g.OnCandyCollected(Value, IsGold);
            if (g.echo) g.echo.Emit(transform.position, 0.6f);
            _pool.Return(this);
        }
    }
}

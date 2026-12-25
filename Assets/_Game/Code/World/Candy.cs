using UnityEngine;

namespace HBA
{
    /// <summary>Одна конфета: вылетает, падает и остаётся на земле до ручного взаимодействия.
    /// В любое время её можно взять только клавишей E, наведя прицел.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Candy : Interactable
    {
        public int Value { get; private set; }
        public bool IsGold { get; private set; }
        public override string Prompt => IsRemnant ? "взять… это" : IsGold ? "взять золотую конфету" : "взять конфету";
        /// <summary>Только что вылетевшую не хватаем: пусть россыпь сначала будет видно.</summary>
        public override bool CanInteract => !_frozen && Game.I && Game.I.Phase == Phase.Day && !_flying && !_sinking && _age > 0.25f;
        const float GrabSpeed = 7f;
        float _focus;

        /// <summary>[E] — конфета прыгает к игроку, дальше обычный сбор.</summary>
        public override void Interact()
        {
            if (!CanInteract) return;
            BeginPickup();
            _flySpeed = GrabSpeed;
            Fx.Sparks(transform.position, IsGold ? 6 : 3);
        }

        MeshFilter _visualMesh;
        MeshRenderer _visualRenderer;
        float _nextSpark;
        Rigidbody _rb;
        Collider[] _colliders;
        bool[] _colliderDefaults;
        CharacterController _playerController;
        CandyPool _pool;
        float _age, _sinkT;
        bool _flying, _sinking, _landed;
        bool _frozen, _wasKinematic;
        Vector3 _frozenVelocity, _frozenAngularVelocity;
        static float _lastLandAt;
        float _flySpeed;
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
            if (_visualMesh && _visualRenderer)
                CandyVisual.SetVariant(_visualMesh, _visualRenderer,
                    IsGold ? CandyVisual.GoldIndex : Random.Range(0, CandyVisual.NormalCount));
            _age = 0;
            _flying = _sinking = _landed = _frozen = false;
            _focus = 0f;
            _flySpeed = 2f;
            _launchScale = _scale * BaseSizeMultiplier * Mathf.Lerp(1f, 1.35f, Mathf.Clamp01((value - 1) / 6f)) * (IsGold ? 1.17f : 1f);
            transform.localScale = _launchScale;
            transform.SetPositionAndRotation(pos, Random.rotation);
            gameObject.SetActive(true);

            // Pooled candy must restore collisions after a previous homing/sink animation.
            _rb.detectCollisions = true;
            for (int i = 0; i < _colliders.Length; i++)
                if (_colliders[i]) _colliders[i].enabled = _colliderDefaults[i];
            _playerController = null;
            IgnorePlayerCollision();
            _rb.isKinematic = false;
            _rb.linearVelocity = velocity;
            _rb.angularVelocity = Random.insideUnitSphere * 12f;
            if (Game.I && Game.I.Phase != Phase.Day) SetFrozen(true);
            if (IsGold && !_frozen) Fx.Sparks(pos, 5);
        }

        // Pause both rigidbody physics and scripted motion exactly at the day boundary.
        // Store velocities only for dynamic bodies; homing/sink animations resume separately.
        public void SetFrozen(bool frozen)
        {
            if (_frozen == frozen) return;
            _frozen = frozen;
            if (frozen)
            {
                _wasKinematic = _rb.isKinematic;
                if (!_wasKinematic)
                {
                    _frozenVelocity = _rb.linearVelocity;
                    _frozenAngularVelocity = _rb.angularVelocity;
                    _rb.isKinematic = true;
                }
            }
            else if (!_wasKinematic)
            {
                _rb.isKinematic = false;
                _rb.linearVelocity = _frozenVelocity;
                _rb.angularVelocity = _frozenAngularVelocity;
                IgnorePlayerCollision();
            }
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
            if (_frozen || _landed || _flying || _sinking || c.rigidbody || c.contactCount == 0 || c.GetContact(0).normal.y < 0.5f) return;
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

        /// <summary>Анимация начинается только после ручного взаимодействия [E].</summary>
        void BeginPickup()
        {
            if (_sinking || _flying) return;
            _flying = true;
            DisablePhysicsForAnimation();
        }

        /// <summary>Убрать без награды (не используется в цикле, оставлено для отладки).</summary>
        public void Sink()
        {
            if (_flying || _sinking) return;
            _sinking = true;
            _sinkT = 0;
            DisablePhysicsForAnimation();
        }

        void Update()
        {
            if (_frozen || !Game.I || Game.I.Phase != Phase.Day) return;
            float dt = Time.deltaTime;
            _age += dt;
            if (_sinking)
            {
                _sinkT += dt;
                transform.position += Vector3.down * dt * 0.25f;
                transform.localScale = _launchScale * Mathf.Max(0, 1f - _sinkT / 0.8f);
                if (_sinkT > 0.8f) _pool.Return(this);
                return;
            }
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
            if (_flying)
            {
                Vector3 d = g.player.transform.position + Vector3.up * 0.9f - transform.position;
                float dist = d.magnitude;
                _flySpeed += dt * 22f;
                transform.position += d.normalized * Mathf.Min(dist, _flySpeed * dt);
                transform.Rotate(400f * dt, 300f * dt, 0);
                if (dist < 0.4f) Collect(g);
            }
        }

        void Collect(Game g)
        {
            if (_frozen || !g || g.Phase != Phase.Day) return;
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

using UnityEngine;

namespace HBA
{
    /// <summary>Одна конфета: вылетает, падает и остаётся на земле до ручного взаимодействия.
    /// Днём её можно взять клавишей E; ночью она медленно уходит под землю.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Candy : Interactable
    {
        public int Value { get; private set; }
        public bool IsGold { get; private set; }
        public override string Prompt => IsRemnant ? "взять… это" : IsGold ? "взять золотую конфету" : "взять конфету";
        /// <summary>Только что вылетевшую не хватаем: пусть россыпь сначала будет видно.</summary>
        public override bool CanInteract => Game.I && Game.I.Phase == Phase.Day && !_flying && !_sinking && _age > 0.25f;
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
        public bool IsSinking => _sinking;
        const float NightDescentSpeed = .85f, NightSinkDuration = 2.4f;
        static readonly RaycastHit[] SinkHits = new RaycastHit[24];
        float _sinkSurfaceY, _sinkDepth;
        Vector3 _sinkScale;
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
            _flying = _sinking = _landed = false;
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
            if (_landed || _flying || _sinking || c.rigidbody || c.contactCount == 0 || c.GetContact(0).normal.y < 0.5f) return;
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

        /// <summary>Ночью убрать без награды, медленно погружая под землю.</summary>
        public void Sink()
        {
            if (_sinking) return;
            // Even a candy already flying to the player is lost at night; no currency.
            _flying = false;
            _sinking = true;
            _sinkT = 0;
            _sinkScale = transform.localScale;
            Vector3 p = transform.position;
            Bounds visual = _visualRenderer ? _visualRenderer.bounds : new Bounds(p, Vector3.one * .2f);
            float bottom = Mathf.Max(0f, p.y - visual.min.y);
            _sinkDepth = Mathf.Max(.15f, visual.size.y + .05f);
            DisablePhysicsForAnimation();

            // Once per candy at dusk: find a walkable surface beneath it. No moving
            // bodies, characters or triggers; horizontal candy position stays fixed.
            float surface = float.NegativeInfinity;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * .25f, Vector3.down, SinkHits,
                100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var g = Game.I;
            for (int i = 0; i < n; i++)
            {
                var hit = SinkHits[i];
                if (hit.rigidbody || hit.normal.y < .35f ||
                    (g && g.player && hit.collider.transform.IsChildOf(g.player.transform))) continue;
                surface = Mathf.Max(surface, hit.point.y);
            }
            // If a candy escaped the yard, the spawn marks ground height.
            if (float.IsNegativeInfinity(surface))
                surface = g && g.spawn ? g.spawn.position.y : p.y - bottom;
            _sinkSurfaceY = Mathf.Min(p.y, surface + bottom);
        }

        void UpdateSink(float dt)
        {
            Vector3 p = transform.position;
            if (_sinkT <= 0f && p.y > _sinkSurfaceY + .001f)
            {
                p.y = Mathf.MoveTowards(p.y, _sinkSurfaceY, NightDescentSpeed * dt);
                transform.position = p;
                if (p.y > _sinkSurfaceY + .001f) return;
            }

            _sinkT += dt;
            float progress = Mathf.Clamp01(_sinkT / NightSinkDuration);
            p.y = _sinkSurfaceY - _sinkDepth * Mathf.SmoothStep(0f, 1f, progress);
            transform.position = p;
            // Ground naturally occludes most of the model; taper last visible scraps.
            transform.localScale = _sinkScale * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, progress)));
            if (progress >= 1f) _pool.Return(this);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_sinking)
            {
                UpdateSink(dt);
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
            if (_sinking || !g || g.Phase != Phase.Day) return;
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

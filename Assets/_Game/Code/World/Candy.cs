using UnityEngine;

namespace HBA
{
    /// <summary>Одна конфета: вылетает, падает, потом сама летит к игроку, если он рядом (радиус растёт с желанием «Липкие руки»).</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Candy : MonoBehaviour
    {
        public int Value { get; private set; }
        Rigidbody _rb;
        CandyPool _pool;
        float _age, _sinkT;
        bool _flying, _sinking;
        float _flySpeed;
        public const float BaseSizeMultiplier = 1.25f;
        Vector3 _scale, _launchScale;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _scale = transform.localScale;
        }

        public void Launch(CandyPool pool, Vector3 pos, Vector3 velocity, int value)
        {
            _pool = pool;
            Value = value;
            _age = 0;
            _flying = _sinking = false;
            _flySpeed = 2f;
            _launchScale = _scale * BaseSizeMultiplier * Mathf.Lerp(1f, 1.6f, Mathf.Clamp01((value - 1) / 6f));
            transform.localScale = _launchScale;
            transform.SetPositionAndRotation(pos, Random.rotation);
            gameObject.SetActive(true);
            _rb.isKinematic = false;
            _rb.linearVelocity = velocity;
            _rb.angularVelocity = Random.insideUnitSphere * 12f;
        }

        /// <summary>Конец дня: несобранные конфеты сами летят к игроку — собранное не теряется.</summary>
        public void FlyHome()
        {
            if (_sinking) return;
            _flying = true;
            _rb.isKinematic = true;
        }

        /// <summary>Убрать без награды (не используется в цикле, оставлено для отладки).</summary>
        public void Sink()
        {
            if (_flying) return;
            _sinking = true;
            _sinkT = 0;
            _rb.isKinematic = true;
        }

        void Update()
        {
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
            var g = Game.I;
            if (g == null) return;
            bool collecting = g.Phase is Phase.Day or Phase.Morning;
            Vector3 target = g.player.transform.position + Vector3.up * 0.9f;
            Vector3 d = target - transform.position;
            float dist = d.magnitude;
            if (!_flying && collecting && _age > 0.45f && dist < g.MagnetRadius)
            {
                _flying = true;
                _rb.isKinematic = true;
            }
            if (_flying)
            {
                _flySpeed += dt * 22f;
                transform.position += d.normalized * Mathf.Min(dist, _flySpeed * dt);
                transform.Rotate(400f * dt, 300f * dt, 0);
                if (dist < 0.4f) Collect(g);
            }
            if (transform.position.y < -5f) _pool.Return(this);
        }

        void Collect(Game g)
        {
            Progress.AddCandy(Value);
            if (g.sfx) Sfx.Play(g.sfx.pickup, transform.position, 0.45f, 1f + Mathf.Min(0.4f, _pool.Combo * 0.03f), 0.05f);
            _pool.NoteCollected();
            g.OnCandyCollected(Value);
            if (g.echo) g.echo.Emit(transform.position, 0.6f);
            _pool.Return(this);
        }
    }
}

using UnityEngine;

namespace HBA
{
    /// <summary>Конфета из пула. Падает физикой, потом сама летит к игроку.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Candy : MonoBehaviour
    {
        public int Value { get; private set; }

        Rigidbody _rb;
        Collider _col;
        CandyPool _pool;
        Transform _target;
        float _age;
        bool _flying;
        float _flySpeed;
        Vector3 _baseScale;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<Collider>();
            _baseScale = transform.localScale;
        }

        public void Launch(CandyPool pool, Transform target, int value, Vector3 pos, Vector3 velocity)
        {
            _pool = pool;
            _target = target;
            Value = value;
            _age = 0;
            _flying = false;
            transform.SetPositionAndRotation(pos, Random.rotation);
            transform.localScale = _baseScale;
            gameObject.SetActive(true);
            _col.enabled = true;
            _rb.isKinematic = false;
            _rb.linearVelocity = velocity;
            _rb.angularVelocity = Random.insideUnitSphere * 12f;
        }

        void Update()
        {
            _age += Time.deltaTime;
            if (_target == null) return;
            Vector3 to = _target.position - transform.position;
            float dist = to.magnitude;

            // защита от застревания: провалилась, укатилась или лежит долго — сама летит к игроку
            bool stuck = transform.position.y < -1f || _age > _pool.autoCollectAfter;
            if (!_flying && _age > 0.45f && (dist < _pool.magnetRadius || stuck))
            {
                _flying = true;
                _flySpeed = 2f;
                _rb.isKinematic = true;
                _col.enabled = false;
            }
            if (!_flying) return;

            _flySpeed += 22f * Time.deltaTime;
            transform.position += to.normalized * Mathf.Min(dist, _flySpeed * Time.deltaTime);
            transform.localScale = _baseScale * Mathf.Clamp(dist / 1.2f, 0.4f, 1f);
            if (dist < 0.35f) _pool.Collect(this);
        }
    }
}

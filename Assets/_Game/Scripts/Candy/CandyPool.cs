using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    public class CandyPool : MonoBehaviour
    {
        [Tooltip("Префабы конфет разных видов. Берутся по кругу.")]
        public Candy[] prefabs;
        public int prewarm = 160;
        public float magnetRadius = 3.2f;
        [Tooltip("Через сколько секунд конфета летит к игроку, даже если он далеко.")]
        public float autoCollectAfter = 6f;
        [Tooltip("Куда летят конфеты (точка у груди игрока).")]
        public Transform collector;

        readonly Stack<Candy> _free = new();
        int _kind;
        float _lastPickupSound;

        void Awake()
        {
            for (int i = 0; i < prewarm; i++) _free.Push(Create());
        }

        Candy Create()
        {
            var c = Instantiate(prefabs[_kind++ % prefabs.Length], transform);
            c.gameObject.SetActive(false);
            return c;
        }

        /// <summary>Выбросить конфеты на общую сумму value, не больше maxObjects штук.</summary>
        public void Burst(Vector3 pos, int value, int maxObjects, float force, Vector3 bias)
        {
            if (value <= 0) return;
            int count = Mathf.Clamp(value, 1, Mathf.Max(1, maxObjects));
            int each = value / count, extra = value % count;
            for (int i = 0; i < count; i++)
            {
                var c = _free.Count > 0 ? _free.Pop() : Create();
                Vector3 v = (Random.insideUnitSphere + Vector3.up * 0.8f + bias).normalized * force * Random.Range(0.5f, 1.1f);
                c.Launch(this, collector, each + (i < extra ? 1 : 0), pos + Random.insideUnitSphere * 0.1f, v);
            }
        }

        public void Collect(Candy c)
        {
            Game.I?.AddCandy(c.Value);
            var st = Game.I ? Game.I.style : null;
            // много конфет сразу — не тарахтим каждой, а чуть поднимаем тон
            if (st && Time.unscaledTime - _lastPickupSound > 0.045f)
            {
                _lastPickupSound = Time.unscaledTime;
                Sfx.Play(st.candyPickup, collector.position, 0.35f, 1f + Random.Range(0f, 0.25f));
            }
            c.gameObject.SetActive(false);
            _free.Push(c);
        }
    }
}

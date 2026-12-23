using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Большой торт во дворе — таймер дня. Свечи горят одновременно, но укорачиваются по очереди.
    /// Никаких делений и цифр на экране: время читается только по торту.</summary>
    public class BigCake : MonoBehaviour
    {
        [System.Serializable]
        public class Candle
        {
            public Transform root;   // ставится в CandleSlot_NN
            public Transform wax;    // масштабируется по высоте
            public Transform flame;  // огонёк (на кончике фитиля)
            public float height = 0.45f;
        }

        public List<Candle> candles = new();
        public GameObject balloon;
        public Light glow;
        public float glowPerCandle = 0.5f;

        public int Count { get; private set; }
        public int Burned { get; private set; }
        public bool Burning { get; private set; }
        public bool BurnedOut => Burning && Burned >= Count;
        public bool OnLastCandle => Burning && Burned == Count - 1;

        float _secondsEach, _t;
        readonly List<float> _left = new();
        Vector3[] _flameBase;

        void Awake()
        {
            // гнёзда идут по кругу подряд: первые свечи стояли бы кучкой и прятали друг друга.
            // Переставляем так, чтобы любые первые N были разнесены по торту.
            if (candles.Count == 12)
            {
                int[] order = { 0, 6, 3, 9, 1, 7, 4, 10, 2, 8, 5, 11 };
                var spread = new List<Candle>();
                foreach (int i in order) spread.Add(candles[i]);
                candles = spread;
            }
            _flameBase = new Vector3[candles.Count];
            for (int i = 0; i < candles.Count; i++)
                if (candles[i].flame) _flameBase[i] = candles[i].flame.localScale;
        }

        void Start()
        {
            if (!GetComponent<CakeTimeHint>()) gameObject.AddComponent<CakeTimeHint>();
        }

        public void Setup(int count, bool balloonOn)
        {
            Count = Mathf.Clamp(count, 1, candles.Count);
            Burned = 0;
            Burning = false;
            _left.Clear();
            for (int i = 0; i < candles.Count; i++)
            {
                bool on = i < Count;
                var c = candles[i];
                if (c.root) c.root.gameObject.SetActive(on);
                SetLeft(i, 1f);
                if (c.flame) c.flame.gameObject.SetActive(on);
                _left.Add(1f);
            }
            if (balloon) balloon.SetActive(balloonOn);
            UpdateGlow();
        }

        public void StartBurning(float secondsEach)
        {
            _secondsEach = Mathf.Max(1f, secondsEach);
            _t = 0;
            Burning = true;
        }

        /// <summary>Админ-режим: сжечь все свечи сразу.</summary>
        public void Extinguish()
        {
            if (!Burning) Burning = true;
            for (int i = Burned; i < Count && i < candles.Count; i++)
            {
                SetLeft(i, 0f);
                if (candles[i].flame) candles[i].flame.gameObject.SetActive(false);
            }
            Burned = Count;
            UpdateGlow();
        }

        /// <summary>Финал: свечи стоят, но их никто не зажигал.</summary>
        public void Unlit()
        {
            Burning = false;
            foreach (var c in candles) if (c.flame) c.flame.gameObject.SetActive(false);
            if (glow) glow.enabled = false;
        }

        void SetLeft(int i, float left)
        {
            var c = candles[i];
            if (c.wax) c.wax.localScale = new Vector3(c.wax.localScale.x, Mathf.Max(0.08f, left), c.wax.localScale.z);
            if (c.flame && c.wax)
            {
                // огонёк сидит на верхушке укорачивающейся свечи
                var p = c.flame.localPosition;
                p.y = c.height * Mathf.Max(0.08f, left) + 0.02f;
                c.flame.localPosition = p;
            }
        }

        void Update()
        {
            float time = Time.time;
            for (int i = 0; i < Count && i < candles.Count; i++)
            {
                var f = candles[i].flame;
                if (!f || !f.gameObject.activeSelf) continue;
                float k = 1f + Mathf.Sin(time * 17f + i * 2.1f) * 0.12f + Mathf.Sin(time * 31f + i) * 0.06f;
                f.localScale = new Vector3(_flameBase[i].x * (2f - k), _flameBase[i].y * k, _flameBase[i].z * (2f - k));
            }
            if (!Burning || Burned >= Count) return;
            _t += Time.deltaTime;
            float left = 1f - _t / _secondsEach;
            SetLeft(Burned, Mathf.Max(0f, left));
            if (left <= 0)
            {
                var c = candles[Burned];
                if (c.flame)
                {
                    c.flame.gameObject.SetActive(false);
                    Fx.Smoke(c.flame.position, 6, 0.4f);
                }
                Burned++;
                _t = 0;
                UpdateGlow();
            }
        }

        void UpdateGlow()
        {
            if (!glow) return;
            int lit = Count - Burned;
            glow.intensity = glowPerCandle * lit;
            glow.enabled = lit > 0;
        }
    }
}

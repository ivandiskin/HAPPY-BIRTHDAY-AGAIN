using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Точки, где висят пиньяты. На старте одна — ветка дерева перед домом.
    /// Расширение двора открывает вторую (второе дерево), арка — большую пиньяту на поляне.
    /// После разрушения на той же точке через небольшую паузу появляется новая.</summary>
    public class PinataSpots : MonoBehaviour
    {
        [System.Serializable]
        public class Spot
        {
            public string name;
            public Transform hook;
            public Pinata pinata;
            [Tooltip("Какое желание открывает точку (None — всегда).")]
            public bool always = true;
            public WishKind unlock;
            [Tooltip("Высота центра пиньяты над землёй (живот на уровне кулаков).")]
            public float centerHeight = 1.25f;
            public bool big;
            [System.NonSerialized] public bool active;
            [System.NonSerialized] public float centerOffset;
        }

        public List<Spot> spots = new();
        [Tooltip("Где появляется ночная лама (обычно — под дневной веткой).")]
        public Transform nightStart;

        public Vector3 NightStart => nightStart ? nightStart.position : Vector3.zero;
        public IEnumerable<Pinata> Hanging
        {
            get { foreach (var s in spots) if (s.active && s.pinata && s.pinata.Hanging) yield return s.pinata; }
        }

        bool _day;
        /// <summary>День «маленького роста»: пиньяты висят ниже, на уровне детских кулаков.</summary>
        public static float HeightMul = 1f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => HeightMul = 1f;

        void Awake()
        {
            foreach (var s in spots)
            {
                if (!s.pinata) continue;
                // насколько центр (точка конфет) ниже точки верёвки
                var p = s.pinata;
                s.centerOffset = p.candyPoint ? p.transform.InverseTransformPoint(p.candyPoint.position).y : -0.5f;
                p.Cleared += OnCleared;
                p.gameObject.SetActive(false);
            }
        }

        public void Prepare()
        {
            _day = false;
            StopAllCoroutines(); // лама, которая ждала своей очереди, в новое утро не нужна
            foreach (var s in spots)
            {
                s.active = s.always || Progress.Level(s.unlock) > 0;
                if (s.pinata) s.pinata.gameObject.SetActive(false);
            }
        }

        /// <summary>Стена сломана посреди дня: новая точка сразу спускает свою пиньяту.</summary>
        public void OpenUnlocked()
        {
            foreach (var s in spots)
            {
                if (s.active || s.always || Progress.Level(s.unlock) <= 0) continue;
                s.active = true;
                if (_day) Hang(s);
            }
        }

        public void HangAll()
        {
            _day = true;
            foreach (var s in spots) if (s.active) Hang(s);
        }

        void Hang(Spot s, bool plain = false)
        {
            var g = Game.I;
            if (!s.pinata || !s.hook || g == null) return;
            float rope = Mathf.Max(0.15f, s.hook.position.y - s.centerHeight * HeightMul + s.centerOffset);
            float hp = g.balance.baseHits;          // вес пиньяты домножает прочность и конфеты
            int candy = g.balance.RollCandy();
            bool festive = !plain && Random.value < g.FestiveChance;
            if (festive) candy = Mathf.RoundToInt(candy * g.balance.festiveCandy);
            s.pinata.Hang(s.hook, rope, hp, candy, "", 180f + s.hook.eulerAngles.y, festive);
        }

        void OnCleared(Pinata p)
        {
            if (!_day) return;
            foreach (var s in spots)
                if (s.pinata == p && s.active) StartCoroutine(Respawn(s));
        }

        IEnumerator Respawn(Spot s)
        {
            var g = Game.I;
            yield return new WaitForSeconds(g ? g.balance.respawnDelay * g.RespawnFactor : 1.5f);
            if (_day && s.active && g && (g.Phase == Phase.Day || g.Phase == Phase.Morning)) Hang(s);
        }

        /// <summary>Финал: одна обычная лама на ветке, никаких новых.</summary>
        public Pinata HangFinale()
        {
            _day = false;
            if (spots.Count == 0) return null;
            var s = spots[0];
            s.active = true;
            Hang(s, true);
            return s.pinata;
        }

        /// <summary>Конец дня: пиньяты уезжают вверх, ветка остаётся пустой.</summary>
        public void EndDay()
        {
            _day = false;
            StopAllCoroutines();
            foreach (var s in spots) if (s.pinata && s.pinata.gameObject.activeSelf) s.pinata.LiftAway();
        }
    }
}

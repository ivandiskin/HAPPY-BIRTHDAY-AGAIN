using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Пул конфет. Награда делится на ограниченное число объектов: крупная награда — крупные конфеты.</summary>
    public class CandyPool : MonoBehaviour
    {
        public Candy[] prefabs;
        public int prewarm = 60;
        [Tooltip("То, что выпадает из пиньяты вместо конфет на поздних стадиях (зуб, пластырь, моль). Неактивные объекты сцены.")]
        public GameObject[] remnants;
        public const float GoldChance = .05f;

        readonly Stack<Candy> _free = new();
        readonly List<Candy> _live = new();
        float _lastCollect;
        public int Combo { get; private set; }
        public int LiveCount => _live.Count;
        public IReadOnlyList<Candy> Live => _live;

        void Awake()
        {
            CandyVisual.PrewarmOrgans(); // build shared night models before the first dusk
            for (int i = 0; i < prewarm; i++) _free.Push(Make(i));
        }

        Candy Make(int i)
        {
            var c = Instantiate(prefabs[i % prefabs.Length], transform);
            c.gameObject.SetActive(false);
            return c;
        }

        Candy Get()
        {
            var c = _free.Count > 0 ? _free.Pop() : Make(Random.Range(0, prefabs.Length));
            _live.Add(c);
            return c;
        }

        public void Return(Candy c)
        {
            if (!c.gameObject.activeSelf) return;
            c.gameObject.SetActive(false);
            _live.Remove(c);
            _free.Push(c);
        }

        /// <summary>Высыпать total конфет (в штуках счёта) не больше чем maxObjects объектами.</summary>
        public void Burst(Vector3 pos, int total, int maxObjects, float speed, Vector3 bias)
        {
            if (total <= 0) return;
            int n = Mathf.Clamp(total, 1, Mathf.Max(1, maxObjects));
            // Gold is a rare consolidated part of the same reward, never bonus currency.
            bool dropGold = total >= 5 && n >= 2 && Random.value < GoldChance;
            int goldValue = dropGold
                ? Mathf.Min(total - 1, Mathf.Max(total >= 9 ? 3 : 2, Mathf.CeilToInt((float)total / n) + 1))
                : 0;
            int regularTotal = total - goldValue;
            int regularCount = Mathf.Min(regularTotal, n - (dropGold ? 1 : 0));
            int per = regularTotal / regularCount, extra = regularTotal % regularCount;
            for (int i = 0; i < regularCount; i++)
                Spawn(pos, speed, bias, per + (i < extra ? 1 : 0), false);
            if (dropGold) Spawn(pos, speed, bias, goldValue, true);
        }

        /// <summary>Одна золотая конфета сверх награды (навык «Золотая обёртка»).</summary>
        public void DropGold(Vector3 pos, int value, float speed, Vector3 bias)
        {
            if (value > 0) Spawn(pos, speed, bias, value, true);
        }

        void Spawn(Vector3 pos, float speed, Vector3 bias, int value, bool gold)
        {
            Vector3 v = (Random.insideUnitSphere + Vector3.up * 1.1f + bias).normalized * speed * Random.Range(0.6f, 1.15f);
            var c = Get();
            c.Launch(this, pos + Random.insideUnitSphere * 0.1f, v, value, gold);
            // Стоимость та же: считается как конфета, выглядит как то, что осталось после.
            if (!gold && remnants != null && remnants.Length > 0 && Random.value < Dread.RemnantShare(Dread.Stage))
                c.ShowRemnant(remnants[Random.Range(0, remnants.Length)]);
            if (Game.I && Game.I.Phase is Phase.Night or Phase.Bedtime or Phase.Wishing)
                c.BeginNight(!gold && Random.value < NightOrganShare ? Random.Range(0, CandyVisual.OrganCount) : -1);
        }

        public const float NightOrganShare = .25f;

        public void EndNight()
        {
            // The new day still starts with a clean yard, as before. Nothing sinks at night.
            for (int i = _live.Count - 1; i >= 0; i--)
                if (_live[i].IsNightLocked) Return(_live[i]);
        }

        public void NoteCollected()
        {
            Combo = Time.time - _lastCollect < 0.35f ? Combo + 1 : 0;
            _lastCollect = Time.time;
        }

        /// <summary>Убрать всё с земли без награды (прыжок по дням из F1).</summary>
        public void Clear()
        {
            for (int i = _live.Count - 1; i >= 0; i--) Return(_live[i]);
        }

        public void BeginNight()
        {
            // Choose a fixed minority of the remaining ordinary candies uniformly.
            // With two or more, always change at least one and always leave one intact.
            int remaining = 0;
            foreach (var c in _live)
                if (!c.IsGold && !c.IsNightLocked) remaining++;
            int selected = remaining <= 1 ? (Random.value < NightOrganShare ? remaining : 0)
                : Mathf.Clamp(Mathf.RoundToInt(remaining * NightOrganShare), 1, remaining - 1);
            foreach (var c in _live)
            {
                if (c.IsGold || c.IsNightLocked)
                {
                    c.BeginNight();
                    continue;
                }
                bool organ = Random.Range(0, remaining) < selected;
                if (organ) selected--;
                remaining--;
                c.BeginNight(organ ? Random.Range(0, CandyVisual.OrganCount) : -1);
            }
        }
    }
}

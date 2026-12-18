using System;
using UnityEngine;

namespace HBA
{
    /// <summary>Крюк под потолком. Вешает пиньяты, рисует верёвку, решает, какую вешать после поломки.</summary>
    public class PinataHanger : MonoBehaviour
    {
        public Transform hook;
        public LineRenderer rope;
        public CandyPool candy;
        [Tooltip("На какой высоте должен висеть центр пиньяты.")]
        public float centerHeight = 1.35f;

        public Pinata Current { get; private set; }
        public event Action<Pinata> Hung;

        Pinata[] _instances;

        void Start()
        {
            var g = Game.I;
            _instances = new Pinata[g.balance.pinatas.Length];
            int pick = FirstToHang();
            if (pick >= 0) Hang(pick);
        }

        /// <summary>Самая старшая открытая и ещё не побеждённая; если все побеждены — никакая (ждёт финал).</summary>
        int FirstToHang()
        {
            var g = Game.I;
            for (int i = 0; i < g.balance.pinatas.Length; i++)
                if (!g.IsDefeated(i)) return i;
            return -1;
        }

        public bool IsBusy => Current != null && Current.Broken && Current.gameObject.activeSelf;

        public void Hang(int index)
        {
            var g = Game.I;
            var data = g.balance.pinatas[index];
            if (_instances[index] == null)
            {
                _instances[index] = Instantiate(data.prefab, transform);
                _instances[index].Cleared += OnCleared;
                _instances[index].BrokeApart += x => Game.I.MarkDefeated(x.Index);
                _instances[index].gameObject.SetActive(false);
            }
            var p = _instances[index];
            if (Current != null && Current != p && Current.gameObject.activeSelf && !Current.Broken) Current.LiftAway();
            Current = p;

            // длина верёвки: центр пиньяты на нужной высоте
            p.transform.rotation = Quaternion.identity;
            p.transform.localScale = Vector3.one;
            float topToCenter = p.visual.candyPoint ? (p.transform.position - p.visual.candyPoint.position).y : 0.3f;
            if (!p.gameObject.activeSelf)
            {
                // у неактивного объекта позиции детей тоже верные, но на всякий случай считаем в локальных
                topToCenter = p.visual.candyPoint ? -p.transform.InverseTransformPoint(p.visual.candyPoint.position).y * p.transform.lossyScale.y : 0.3f;
            }
            float ropeLength = Mathf.Max(0.2f, hook.position.y - (centerHeight + topToCenter));
            p.Hang(data, index, hook, ropeLength, candy);
            Hung?.Invoke(p);
        }

        void OnCleared(Pinata p)
        {
            if (p != Current) return;
            var g = Game.I;
            int next = p.Index;
            // первая победа открывает следующую — вешаем её сразу; иначе повторяем ту же ради конфет
            if (g.IsDefeated(p.Index) && p.Index + 1 < g.balance.pinatas.Length && !g.IsDefeated(p.Index + 1))
                next = p.Index + 1;
            if (g.balance.pinatas[p.Index].isFinale) { Current = null; return; } // финал: дальше торт
            Hang(next);
        }

        void LateUpdate()
        {
            if (rope == null) return;
            bool show = Current != null && Current.gameObject.activeSelf;
            rope.enabled = show;
            if (!show) return;
            rope.SetPosition(0, hook.position);
            rope.SetPosition(1, Current.transform.position);
        }

        /// <summary>Повесить пиньяту для финальной сцены (маленькую, без логики прогресса).</summary>
        public Pinata HangForEpilogue(int index, float scale)
        {
            Hang(index);
            Current.transform.localScale = Vector3.one * scale;
            return Current;
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Место на столе улучшений: предмет, ценник на ниточке, лампочка.
    /// Когда хватает конфет — оживает: свет, звук, ценник качается.</summary>
    public class UpgradeStand : Interactable
    {
        public UpgradeKind kind;
        public Text priceText;
        public Transform priceTag;     // качается
        public Light spot;
        public Transform item;         // подпрыгивает при покупке
        public float spotOnIntensity = 2.2f;

        bool _affordable;
        float _swing, _swingVel;
        float _alive; // 0..1

        Game G => Game.I;

        public override string Prompt
        {
            get
            {
                var u = G.Upgrade(kind);
                int lvl = G.Level(kind);
                if (u.IsMaxed(lvl)) return "Это всё. Дальше некуда";
                int need = u.CostForNext(lvl) - G.Data.candy;
                return need > 0 ? $"Не хватает {need} {Words.Candies(need)}" : "E – купить";
            }
        }

        void Start()
        {
            G.CandyChanged += Refresh;
            G.UpgradeBought += _ => Refresh();
            Refresh();
            _affordable = G.CanBuy(kind);
        }

        void Refresh()
        {
            var u = G.Upgrade(kind);
            int lvl = G.Level(kind);
            priceText.text = u.IsMaxed(lvl) ? $"{u.NameForNext(lvl)}\n<size=70%>(всё куплено)</size>" : $"{u.NameForNext(lvl)}\n{u.CostForNext(lvl)} {Words.Candies(u.CostForNext(lvl))}";
            bool now = G.CanBuy(kind);
            if (now && !_affordable)
            {
                Sfx.Play(G.style.tableReady, transform.position, 0.8f);
                _swingVel += 260f;
            }
            _affordable = now;
        }

        public override void Interact(PlayerController player)
        {
            if (!G.TryBuy(kind))
            {
                Sfx.Play(G.style.thud, transform.position, 0.4f, 1.6f);
                _swingVel += 80f;
                return;
            }
            Sfx.Play2D(G.style.buy, 0.9f);
            Fx.Confetti(item ? item.position : transform.position, 18);
            _swingVel += 200f;
            if (item) StartCoroutine(Pop(item));
        }

        System.Collections.IEnumerator Pop(Transform t)
        {
            Vector3 s0 = t.localScale;
            for (float k = 0; k < 0.35f; k += Time.deltaTime)
            {
                t.localScale = s0 * (1f + 0.35f * Mathf.Sin(k / 0.35f * Mathf.PI) * (1f - k / 0.35f));
                yield return null;
            }
            t.localScale = s0;
        }

        /// <summary>Подсказка, когда игрок долго не покупает: ценник дёргается, звенит.</summary>
        public void Nudge()
        {
            _swingVel += 220f;
            Sfx.Play(G.style.tableReady, transform.position, 0.5f);
        }

        void Update()
        {
            _alive = Mathf.MoveTowards(_alive, _affordable ? 1f : 0f, Time.deltaTime * 3f);
            if (spot) spot.intensity = spotOnIntensity * _alive;
            // ценник: пружина + лёгкое постоянное покачивание, когда стол "живой"
            _swingVel += (-40f * _swing - 3f * _swingVel) * Time.deltaTime;
            _swing += _swingVel * Time.deltaTime;
            float idle = _alive * 6f * Mathf.Sin(Time.time * 3.1f + (int)kind);
            if (priceTag) priceTag.localRotation = Quaternion.Euler(0, 0, _swing + idle);
        }
    }

    public static class Words
    {
        /// <summary>1 конфета, 2 конфеты, 5 конфет.</summary>
        public static string Candies(int n)
        {
            int a = Mathf.Abs(n) % 100, b = a % 10;
            if (a is > 10 and < 20) return "конфет";
            return b == 1 ? "конфета" : (b is >= 2 and <= 4 ? "конфеты" : "конфет");
        }
    }
}

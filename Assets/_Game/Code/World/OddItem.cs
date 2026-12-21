using UnityEngine;

namespace HBA
{
    /// <summary>Странный предмет из пиньяты — вещь с прошлого дня рождения. Подходишь — читаешь, что это.</summary>
    public class OddItem : MonoBehaviour
    {
        public string caption;
        float _age;

        void Update()
        {
            _age += Time.deltaTime;
            var g = Game.I;
            if (g == null || _age < 0.9f) return;
            if (g.Phase != Phase.Day) { Destroy(gameObject); return; }
            Vector3 d = g.player.transform.position - transform.position;
            d.y = 0;
            if (d.magnitude < 1.3f)
            {
                Progress.D.oddFound++;
                g.Hud.Toast(caption, 5f);
                if (g.sfx) Sfx.Play(g.sfx.nudge, transform.position, 0.8f, 0.7f);
                Destroy(gameObject);
            }
        }

        public static string CaptionFor(string model, int age, string guest)
        {
            int prev = Mathf.Max(1, age - 1 - Random.Range(0, 3));
            if (model.Contains("Card")) return $"Открытка: «С {prev}-летием! Прости, что не пришёл. {guest}»";
            if (model.Contains("PartyHat")) return $"Колпак. Внутри фломастером: «{prev} лет. Снова».";
            if (model.Contains("BalloonDeflated")) return $"Сдутый шарик. На нём цифра {prev}.";
            if (model.Contains("PartyHorn")) return "Дудка. Кто-то уже дул в неё. В прошлом году.";
            if (model.Contains("PictureFrame")) return $"Фото с праздника. На нём только ты. Тебе {prev}.";
            if (model.Contains("CandyBag")) return "Пустой пакет из-под конфет. Подписан твоим почерком.";
            return "Что-то с прошлого дня рождения.";
        }
    }
}

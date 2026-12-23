using System;
using UnityEngine;

namespace HBA
{
    /// <summary>Направления желаний (концепт-док, вкладка «Прогрессия и экономика»).</summary>
    public enum WishKind
    {
        Candle,     // Время: +1 свеча на большом торте (+20 с)
        Strength,   // Сила: меньше ударов на пиньяту
        Reward,     // Награда: больше конфет
        Reach,      // Сбор: радиус подбора
        YardRight,  // Масштаб: правая стена отъезжает, второе дерево со второй ламой
        Arch,       // Масштаб: радужная арка и поляна с большой пиньятой
        SleepMask,  // Способ игры: маска сна
        // Новые — только в конец: номера старых лежат в ассетах и сохранении.
        Speed,      // Руки: короче пауза между ударами
        Heavy,      // Руки: каждый четвёртый удар серии бьёт сильнее
        Counter,    // Руки: сильнее встречный удар
        GoldWrap,   // Конфеты: шанс на лишнюю золотую конфету
        Wax,        // Время: каждая свеча горит дольше
        ExtraTime,  // Время: разбитая лама возвращает секунды
        Respawn,    // Двор: новая лама появляется быстрее
        Festive,    // Двор: шанс на праздничную ламу с тройной наградой
    }

    [Serializable]
    public class ProgressData
    {
        public int day = 1;
        public int candy;
        public int[] wish = new int[Progress.WishSlots];
        /// <summary>Ночи, в которые было куплено хоть одно желание (стадии превращения героя).</summary>
        public int wishNights;
        public int broken;
        public bool balloonGiven;
    }

    /// <summary>Сохранение между запусками (PlayerPrefs).</summary>
    public static class Progress
    {
        public const int WishSlots = 24;
        const string Key = "hba_yard_save_v2";
        public static ProgressData D = new();
        public static event Action Changed;

        public static int Level(WishKind k) => D.wish[(int)k];
        public static bool HasSave => PlayerPrefs.HasKey(Key);

        /// <summary>Стадия превращения рук: 0 — обычные, 1 — два обрывка, 2 — ряд бахромы, 3 — бахрома по предплечьям.
        /// Считаем ночи с покупками, чтобы несколько покупок за вечер не пропускали стадии.</summary>
        public static int FringeStage => D.wishNights >= 5 ? 3 : D.wishNights >= 3 ? 2 : D.wishNights >= 1 ? 1 : 0;

        public static void AddCandy(int n)
        {
            D.candy += n;
            Changed?.Invoke();
        }

        public static bool Spend(int n)
        {
            if (D.candy < n) return false;
            D.candy -= n;
            Changed?.Invoke();
            return true;
        }

        public static void LevelUp(WishKind k)
        {
            D.wish[(int)k]++;
            Changed?.Invoke();
        }

        public static void Load()
        {
            D = new ProgressData();
            if (!PlayerPrefs.HasKey(Key)) return;
            try
            {
                var d = JsonUtility.FromJson<ProgressData>(PlayerPrefs.GetString(Key));
                if (d != null)
                {
                    if (d.wish == null || d.wish.Length < WishSlots) Array.Resize(ref d.wish, WishSlots);
                    d.day = Mathf.Max(1, d.day);
                    D = d;
                }
            }
            catch (Exception e) { Debug.LogWarning("[HBA] сохранение не прочиталось: " + e.Message); }
        }

        public static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(D));
            PlayerPrefs.Save();
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            D = new ProgressData();
            Changed?.Invoke();
        }
    }

    /// <summary>Фразы мамы. Каждый день одни и те же, слово в слово. Коротко: длинных диалогов нет.</summary>
    public static class Lines
    {
        public const string Tutorial = "Бей пиньяту! Собирай конфеты, пока горят свечи!";
        public const string Morning = "С днём рождения!";
        public const string GoodMorning = "Доброе утро";
        public const string Wish = "Загадай желание!";
        public const string BedPrompt = "Лечь спать";
    }

    public static class Ease
    {
        public static float InOutCubic(float t) { t = Mathf.Clamp01(t); return t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2; }
        public static float OutCubic(float t) { t = Mathf.Clamp01(t); return 1 - Mathf.Pow(1 - t, 3); }
        public static float InCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float OutBack(float t) { t = Mathf.Clamp01(t); const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2); }
    }
}

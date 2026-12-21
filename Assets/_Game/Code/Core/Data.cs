using System;
using UnityEngine;

namespace HBA
{
    public enum WishKind { Damage, SwingSpeed, CandyMore, Magnet, SleepMask, MorePinatas, LongerCandles }

    [Serializable]
    public class ProgressData
    {
        public int day = 1;
        public int candy;
        public int[] wish = new int[8];
        public int broken;
        public int oddFound;
    }

    /// <summary>Сохранение между запусками (PlayerPrefs).</summary>
    public static class Progress
    {
        const string Key = "hba_cycle_save_v1";
        public static ProgressData D = new();
        public static event Action Changed;

        public static int Level(WishKind k) => D.wish[(int)k];
        public static bool HasSave => PlayerPrefs.HasKey(Key);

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
                    if (d.wish == null || d.wish.Length < 8) Array.Resize(ref d.wish, 8);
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

    /// <summary>Фразы мамы. Каждый день одни и те же, слово в слово.</summary>
    public static class Lines
    {
        public const string Morning = "С днём рождения, солнышко! Все уже ждут тебя во дворе.";
        public const string Tutorial = "Бей пиньяту, это же так весело!";
        public const string FirstBreak = "Умница! Конфетки — твои. Собери их все.";
        public const string HalfCandles = "Свечи не ждут, солнышко.";
        public const string LastCandle = "Последняя свечка. Скоро торт!";
        public const string Night = "Задуй свечи и загадай желание.";
        public const string AfterWish = "Вот и умница. А теперь — в кроватку.";
        public const string NotYet = "Сначала свечи, солнышко.";
        public const string Sleep = "Спокойной ночи. Завтра снова праздник.";
        public static readonly string[] TutorialSteps = { "Бей пиньяту.", "Собирай конфеты.", "Повторяй, пока не догорят свечи." };
        public static readonly string[] Guests = { "Гоша", "Маша", "Дима", "Лиза", "Соня", "Артём", "Бабушка", "Тётя Оля", "Кира", "Папа" };
    }

    public static class Ease
    {
        public static float InOutCubic(float t) { t = Mathf.Clamp01(t); return t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2; }
        public static float OutCubic(float t) { t = Mathf.Clamp01(t); return 1 - Mathf.Pow(1 - t, 3); }
        public static float InCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float OutBack(float t) { t = Mathf.Clamp01(t); const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2); }
        public static float OutBounce(float t)
        {
            t = Mathf.Clamp01(t);
            const float n1 = 7.5625f, d1 = 2.75f;
            if (t < 1 / d1) return n1 * t * t;
            if (t < 2 / d1) return n1 * (t -= 1.5f / d1) * t + 0.75f;
            if (t < 2.5 / d1) return n1 * (t -= 2.25f / d1) * t + 0.9375f;
            return n1 * (t -= 2.625f / d1) * t + 0.984375f;
        }
    }
}

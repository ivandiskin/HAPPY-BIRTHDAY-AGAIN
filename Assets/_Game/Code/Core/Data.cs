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
        Bat = 16, // Separate gift; legacy wish slot 15 is reserved.
        LastWish = 15, // Не улучшение: появляется в конце и запускает финал
    }

    /// <summary>Однократные события: показываются один раз за прохождение.</summary>
    public enum Seen
    {
        Silence = 0,     // мир замер, мама обернулась
        SmallDay = 1,    // день, когда игрок снова маленький
        MirrorTurn = 2,  // фигура в зеркале не повторяет движение
        EyeCaught = 3,   // поймал взглядом глаз в потолке
        Ending = 4,      // видел финал хотя бы раз
    }

    [Serializable]
    public class ProgressData
    {
        /// <summary>Версия формата. 0 — сохранения до объединения веток (поля ещё не было).</summary>
        public int version = Progress.Version;
        public int day = 1;
        public int candy;
        public int[] wish = new int[Progress.WishSlots];
        /// <summary>Ночи, в которые было куплено хоть одно желание (стадии превращения героя).</summary>
        public int wishNights;
        public int broken;
        public bool balloonGiven;
        /// <summary>Стадия распада (0..6). Поднимается утром не больше чем на одну, см. <see cref="Dread"/>.</summary>
        public int stage;
        /// <summary>Найденные воспоминания (битовая маска MemoryKind).</summary>
        public int fragments;
        /// <summary>Однократные события (битовая маска Seen).</summary>
        public int seen;
        /// <summary>Куплено последнее желание: этой ночью начнётся финал.</summary>
        public bool finaleQueued;
        /// <summary>Сломанные стены (битовая маска BreakableWall.id), удары по каждой и место первого удара (x, y).</summary>
        public int walls;
        public int[] wallHits = new int[4];
        public float[] wallAt = new float[8];
        /// <summary>Подобрана дуделка; замок на сарае открыт.</summary>
        public bool horn, shedOpen;
        /// <summary>Сколько раз всё начиналось заново после финала («снова»).</summary>
        public int loops;
    }

    /// <summary>Сохранение между запусками (PlayerPrefs).</summary>
    public static class Progress
    {
        public const int WishSlots = 24;
        public const int Version = 3;
        /// <summary>Общий ключ двух старых веток. Только читаем: старая сборка откроет своё сохранение как раньше.</summary>
        const string LegacyKey = "hba_yard_save_v2";
#if UNITY_EDITOR
        // Play Mode has its own checkpoints. Never overwrite a build or legacy save.
        const string MainKey = "hba_prototype_a_v2_v1_editor";
        const string TestKey = "hba_prototype_a_v2_v1_editor_test";
#else
        const string MainKey = "hba_prototype_a_v2_v1";
        const string TestKey = "hba_prototype_a_v2_v1_test";
#endif

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void BeginEditorPlay()
        {
            // Once per Play session, including when domain reload is disabled.
            TestSave = false;
            D = new ProgressData();
            Game.SkipTitle = false;
            PlayerPrefs.DeleteKey(MainKey);
            PlayerPrefs.DeleteKey(TestKey);
            PlayerPrefs.Save();
        }
#endif

        /// <summary>Тестовое сохранение: бот и кнопки проверки в F1 не трогают настоящий прогресс.</summary>
        public static bool TestSave { get; private set; }
        static string Key => TestSave ? TestKey : MainKey;
        /// <summary>Дальше читать и писать тестовое сохранение. Прогресс в памяти остаётся как есть.</summary>
        public static void UseTestSave() => TestSave = true;
        public static void UseMainSave() => TestSave = false;

        public static ProgressData D = new();
        public static event Action Changed;

        public static int Level(WishKind k) => D.wish[(int)k];
        // Prototype A never imports the horror build's legacy or current saves.
        static bool HasLegacySave => false;
        public static bool HasSave => PlayerPrefs.HasKey(Key) || HasLegacySave;

        /// <summary>Стадия превращения рук: 0 — обычные, 1 — два обрывка, 2 — ряд бахромы, 3 — бахрома по предплечьям.
        /// Считаем ночи с покупками, чтобы несколько покупок за вечер не пропускали стадии.</summary>
        public static int FringeStage => D.wishNights >= 5 ? 3 : D.wishNights >= 3 ? 2 : D.wishNights >= 1 ? 1 : 0;

        public static bool HasSeen(Seen s) => (D.seen & (1 << (int)s)) != 0;
        public static void MarkSeen(Seen s) => D.seen |= 1 << (int)s;
        /// <summary>Сколько разных воспоминаний найдено.</summary>
        public static int Memories { get { int n = 0; for (int m = D.fragments; m != 0; m &= m - 1) n++; return n; } }
        /// <summary>Сколько всего уровней улучшений куплено (последнее желание не считается).</summary>
        public static int WishLevels { get { int n = 0; for (int i = 0; i < (int)WishKind.LastWish; i++) n += D.wish[i]; return n + Level(WishKind.Bat); } }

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
            D = Stored();
        }

        /// <summary>То, что лежит на диске (обычно — последнее утро), а не то, что сейчас в игре.</summary>
        public static ProgressData Stored()
        {
            string json = PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetString(Key)
                : HasLegacySave ? PlayerPrefs.GetString(LegacyKey) : null;
            if (string.IsNullOrEmpty(json)) return new ProgressData();
            try { return Parse(json); }
            catch (Exception e)
            {
                // следующее утро запишется поверх, поэтому нечитаемое откладываем в сторону
                PlayerPrefs.SetString(Key + "_broken", json);
                Debug.LogWarning("[HBA] сохранение не прочиталось, копия в " + Key + "_broken: " + e.Message);
                return new ProgressData();
            }
        }

        /// <summary>Найденная вещь записывается сразу, но только она: конфеты и желания этого дня сохранит утро,
        /// иначе день можно переигрывать с уже собранными конфетами.</summary>
        public static void FindMemory(MemoryKind kind)
        {
            D.fragments |= 1 << (int)kind;
            var saved = Stored();
            if ((saved.fragments | D.fragments) == saved.fragments) return;
            saved.fragments |= D.fragments;
            Write(saved);
        }

        /// <summary>Прочитать сохранение любой версии и привести к текущей.</summary>
        public static ProgressData Parse(string json)
        {
            var d = new ProgressData { version = 0 }; // нет поля в JSON — значит старый формат
            JsonUtility.FromJsonOverwrite(json, d);
            d.wish ??= new int[WishSlots];
            if (d.wish.Length < WishSlots) Array.Resize(ref d.wish, WishSlots);
            if (d.wallHits == null || d.wallHits.Length < 4) d.wallHits = new int[4];
            if (d.wallAt == null || d.wallAt.Length < 8) d.wallAt = new float[8];
            d.day = Mathf.Max(1, d.day);
            if (d.version < Version)
            {
                // Обе ветки писали под одним ключом, но слот 7 значил разное: «Быстрые руки» или последнее желание.
                // Отличаем по полю finaleQueued: JsonUtility пишет все поля, а было оно только в хоррор-ветке.
                if (json.Contains("\"finaleQueued\""))
                {
                    d.wish[(int)WishKind.LastWish] = d.finaleQueued ? 1 : 0;
                    d.wish[(int)WishKind.Speed] = 0;
                }
                d.version = Version;
            }
            // Keep narrative state inert, even if an old checkpoint is manually imported.
            d.stage = 0;
            d.fragments = 0;
            d.seen = 0;
            d.finaleQueued = false;
            d.loops = 0;
            d.wish[(int)WishKind.LastWish] = 0;
            return d;
        }

        public static void Save() => Write(D);

        static void Write(ProgressData d)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(d));
            PlayerPrefs.Save();
        }

        /// <summary>Убрать за собой тестовое сохранение (бот).</summary>
        public static void DeleteTestSave() => PlayerPrefs.DeleteKey(TestKey);

        /// <summary>Начать заново. Пустое сохранение записываем, а не удаляем: иначе снова подхватится старый формат.</summary>
        public static void Reset()
        {
            D = new ProgressData();
            Save();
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

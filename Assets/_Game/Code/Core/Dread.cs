using UnityEngine;

namespace HBA
{
    /// <summary>Насколько память уже «протекла». Одна шкала на весь проект: мир, звук, интерфейс, желания и мама
    /// читают её отсюда, поэтому всё портится согласованно.
    /// 0 — первый, чистый день рождения. 6 — всё прогнило. Финал — отдельный флаг (последнее желание).
    ///
    /// Правда, к которой ведёт игра (нигде не произносится): двор — это коробка из-под обуви, которую ребёнок
    /// склеил под кроватью. На каждый день рождения высокий взрослый бил ребёнка, а потом дарил конфеты.
    /// Мама улыбалась и говорила «Загадай желание». Пиньята — это ребёнок. Бахрома — костюм из коробки.
    /// Игрок, разбивающий пиньяту ради конфет, всё это время повторял чужие удары.</summary>
    public static class Dread
    {
        public const int Max = 6;

        /// <summary>Стадия хранится в сохранении и меняется только утром (<see cref="Advance"/>): посреди дня мир не прыгает.</summary>
        public static int Stage => Mathf.Clamp(Override >= 0 ? Override : Progress.D.stage, 0, Max);

        /// <summary>F1 и тесты: принудительная стадия (-1 — по прогрессу).</summary>
        public static int Override = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Override = -1;

        // Что нужно для стадии N: очки прогресса и самый ранний день. Очки = уровни желаний + по два за каждое воспоминание,
        // поэтому темп задаёт то, что игрок сделал, а день только не даёт проскочить спокойное начало.
        static readonly int[] NeedScore = { 0, 3, 7, 12, 17, 23, 30 };
        static readonly int[] NeedDay = { 1, 3, 4, 6, 7, 9, 10 };

        public static int Score => Progress.WishLevels + Progress.Memories * 2;

        /// <summary>Утро: подняться не больше чем на одну стадию. Назад мир не чинится.</summary>
        public static void Advance()
        {
            var d = Progress.D;
            int s = Mathf.Clamp(d.stage, 0, Max);
            if (s < Max && d.day >= NeedDay[s + 1] && Score >= NeedScore[s + 1]) s++;
            // после финала невозможно «разузнать» обратно: следующий праздник начинается уже треснувшим
            if (d.loops > 0) s = Mathf.Max(s, 2);
            d.stage = s;
        }

        /// <summary>0..1 для плавных величин.</summary>
        public static float T => Stage / (float)Max;

        // ---------------- последнее желание ----------------

        /// <summary>Звезда видна в дереве, когда уже не остаётся сомнений…</summary>
        public static bool LastWishVisible => Stage >= 5;
        public const int LastWishMemories = 3;
        static readonly WishKind[] LastWishRoots = { WishKind.Strength, WishKind.Reward, WishKind.Candle, WishKind.YardRight };

        /// <summary>…но загадать его можно только на последней стадии, когда начаты все четыре ветки и найдено достаточно воспоминаний.</summary>
        public static bool LastWishReady => LastWishVisible && string.IsNullOrEmpty(LastWishHint);

        /// <summary>Чего не хватает для последнего желания. Пусто — можно загадывать.</summary>
        public static string LastWishHint
        {
            get
            {
                foreach (var k in LastWishRoots) if (Progress.Level(k) == 0) return "Сначала загадай хоть что-то в каждой ветке";
                int left = LastWishMemories - Progress.Memories;
                if (left > 0) return $"Сначала вспомни. Осталось найти: {left}";
                return Stage < Max ? "Ещё не сейчас. Праздник не кончился" : "";
            }
        }

        // ---------------- мама ----------------

        public static string MomMorning(int stage, bool firstDay)
        {
            if (firstDay) return Lines.Tutorial;
            return stage switch
            {
                0 or 1 => Lines.Morning,
                2 => "С днём рождения, солнышко!",
                3 => "Бей сильнее.",
                4 => "Ну что ты стоишь?",
                5 => "Не плачь. Сегодня праздник.",
                _ => "",
            };
        }

        public static string GoodMorning(int stage) => stage switch
        {
            <= 3 => Lines.GoodMorning,
            4 => "Доброе утро.",
            5 => "Утро",
            _ => "Снова утро",
        };

        public static string MomWish(int stage) => stage switch
        {
            <= 2 => Lines.Wish,
            3 => "Загадай желание. Только никому не говори.",
            4 => "Загадай. Он больше не будет.",
            5 => "Загадай…",
            _ => "",
        };

        /// <summary>Подпись в субтитрах: сначала «Мама», потом всё меньше.</summary>
        public static string MomName(int stage) => stage switch
        {
            <= 2 => "Мама",
            3 or 4 => "мама",
            5 => "м…",
            _ => "",
        };

        // ---------------- желания: тот же текст, другой смысл ----------------

        public static string WishTitle(WishData w, int stage)
        {
            if (stage < 4 || w.kind == WishKind.LastWish) return w.title;
            return w.kind switch
            {
                WishKind.Strength => "Чтобы быстрее закончилось",
                WishKind.Speed => "Чтобы не думать",
                WishKind.Heavy => "Чтобы как он",
                WishKind.Counter => "Чтобы не уклонялась",
                WishKind.Reward => "Чтобы потом было слаще",
                WishKind.Reach => "Чтобы всё досталось мне",
                WishKind.GoldWrap => "Чтобы блестело",
                WishKind.SleepMask => "Чтобы не смотреть",
                WishKind.Candle => "Чтобы праздник не кончался",
                WishKind.Wax => "Чтобы горело дольше",
                WishKind.ExtraTime => "Чтобы ещё чуть-чуть",
                WishKind.YardRight => "Чтобы было куда отойти",
                WishKind.Respawn => "Чтобы ветка не пустовала",
                WishKind.Festive => "Чтобы все смотрели",
                WishKind.Arch => "Чтобы был выход",
                _ => w.title,
            };
        }

        /// <summary>Описание меняет тон, но всегда честно говорит, что даёт навык: точные числа рядом, в «Сейчас» и «Станет».</summary>
        public static string WishText(WishData w, int stage)
        {
            if (w.kind == WishKind.LastWish)
                return stage >= 6 ? "Чтобы это закончилось." : "Чтобы это закончилось. Утром всё будет хорошо.";
            if (stage < 3) return w.description;
            if (stage == 3) return w.description + " Он обещал.";
            return w.kind switch
            {
                WishKind.Strength => "Ударов нужно меньше. Всё закончится быстрее.",
                WishKind.Speed => "Бьёшь чаще. Между ударами не остаётся места для мыслей.",
                WishKind.Heavy => "Каждый четвёртый удар серии — в полную силу. Ты видел, как это делают.",
                WishKind.Counter => "Когда она летит на тебя, бей сильнее. Она сама виновата.",
                WishKind.Reward => "После всего всегда дают конфеты. Их станет больше.",
                WishKind.Reach => "Ты сможешь взять их издалека [E]. Даже если захочешь спрятаться.",
                WishKind.GoldWrap => "Иногда достанется золотая. За то, что никому не сказал.",
                WishKind.SleepMask => "Закрой глаза [Q]. Конфет вдвое больше. Удары всё равно слышно.",
                WishKind.Candle => "Свечей станет больше. Он подождёт, пока догорят.",
                WishKind.Wax => "Свечи горят дольше. Праздник тоже.",
                WishKind.ExtraTime => "Каждая разбитая вернёт немного времени. Не больше одной свечи.",
                WishKind.YardRight => "Стена отодвинется. Там тоже кто-то висит.",
                WishKind.Respawn => "Новая появится быстрее. Они никогда не кончаются.",
                WishKind.Festive => "Иногда приходит нарядная. В ней втрое больше конфет.",
                WishKind.Arch => "Нарисованная дверь. За ней кто-то большой.",
                _ => w.description,
            };
        }

        public static string WishHeader(int stage) => stage switch
        {
            <= 2 => "Загадай желание",
            3 or 4 => "Загадай желание. Никому не говори",
            _ => "Загадай",
        };

        // ---------------- что стало с конфетами ----------------

        /// <summary>Доля конфет, которые на самом деле не конфеты (зубы, пластыри, моль).</summary>
        public static float RemnantShare(int stage) => stage switch
        {
            0 => 0f,
            1 => 0.06f,
            2 => 0.12f,
            3 => 0.25f,
            4 => 0.38f,
            5 => 0.55f,
            _ => 0.75f,
        };
    }
}

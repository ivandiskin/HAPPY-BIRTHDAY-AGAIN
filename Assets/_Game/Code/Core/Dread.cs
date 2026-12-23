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

        /// <summary>Стадия: растёт с каждым днём. Покупки ускоряют распад (купленное «желание» тоже что-то стоит).</summary>
        public static int Stage
        {
            get
            {
                if (Override >= 0) return Override;
                var d = Progress.D;
                int s = d.day - 1;
                if (d.wishNights >= 4) s++;
                // после финала невозможно «разузнать» обратно: следующий праздник начинается уже треснувшим
                if (d.loops > 0) s = Mathf.Max(s + 1, 2);
                return Mathf.Clamp(s, 0, Max);
            }
        }

        /// <summary>F1: принудительная стадия (-1 — по прогрессу).</summary>
        public static int Override = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Override = -1;

        /// <summary>0..1 для плавных величин.</summary>
        public static float T => Stage / (float)Max;

        public static bool FinaleQueued => Progress.D.finaleQueued;

        /// <summary>Последнее желание появляется в торте-дереве, когда уже не остаётся сомнений.</summary>
        public static bool LastWishVisible => Stage >= 5;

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
            if (w.kind == WishKind.LastWish) return "Последнее желание";
            if (stage < 4) return w.title;
            return w.kind switch
            {
                WishKind.Candle => "Чтобы праздник был длиннее",
                WishKind.Strength => "Чтобы быстрее закончилось",
                WishKind.Reach => "Чтобы всё досталось мне",
                WishKind.Reward => "Чтобы потом было слаще",
                WishKind.YardRight => "Чтобы было куда отойти",
                WishKind.SleepMask => "Чтобы не смотреть",
                WishKind.Arch => "Чтобы был выход",
                _ => w.title,
            };
        }

        public static string WishText(WishData w, int stage)
        {
            if (w.kind == WishKind.LastWish)
                return stage >= 6 ? "Чтобы это закончилось." : "Чтобы это закончилось. Утром всё будет хорошо.";
            if (stage < 3) return w.description;
            if (stage == 3) return w.description + " Он обещал.";
            return w.kind switch
            {
                WishKind.Candle => "Свечей станет больше. Он подождёт, пока догорят.",
                WishKind.Strength => "Бить будет удобнее. Всё закончится быстрее.",
                WishKind.Reach => "Конфеты сами найдут тебя. Даже если ты спрячешься.",
                WishKind.Reward => "После всего всегда дают конфеты. Их станет больше.",
                WishKind.YardRight => "Стена отодвинется. Там тоже будет праздник.",
                WishKind.SleepMask => "Закрой глаза [Q]. Так легче. Удары всё равно слышно.",
                WishKind.Arch => "Нарисованная дверь. За ней тоже кто-то висит.",
                _ => w.description,
            };
        }

        public static string WishHeader(int stage) => stage switch
        {
            <= 2 => "Загадай желание",
            3 or 4 => "Загадай желание. Никому не говори",
            5 => "Загадай",
            _ => "Загадай, чтобы закончилось",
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

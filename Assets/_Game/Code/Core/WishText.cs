using UnityEngine;

namespace HBA
{
    /// <summary>Что даёт навык на данном уровне — одной короткой строкой. Числа берутся из Balance.</summary>
    public static class WishText
    {
        public static string Branch(WishBranch b) => b switch
        {
            WishBranch.Hands => "Руки",
            WishBranch.Candy => "Конфеты",
            WishBranch.Time => "Время",
            _ => "Двор",
        };

        public static string Value(WishKind kind, int level, Balance b)
        {
            switch (kind)
            {
                case WishKind.Strength:
                    int hits = b.FistHits(level);
                    return $"{hits} {Plural(hits, "удар", "удара", "ударов")} на ламу";
                case WishKind.Bat:
                    if (level == 0) return "Кулаки";
                    int batHits = b.HitsFor(Mathf.Max(3, Progress.Level(WishKind.Strength)), level);
                    return $"{batHits} {Plural(batHits, "удар", "удара", "ударов")} на ламу";
                case WishKind.Speed: return level == 0 ? "обычный темп" : $"пауза короче на {Pct(b.speedPerLevel * level)}";
                case WishKind.Heavy: return level == 0 ? "обычный урон" : $"урон ×{Num(1f + b.heavyPerLevel * level)}";
                case WishKind.Counter: return $"урон ×{Num(b.counterDamage + b.counterPerLevel * level)}";
                case WishKind.Reward: return level == 0 ? "обычная награда" : $"+{Pct(b.rewardPerLevel * level)} конфет";
                case WishKind.Reach:
                    return level >= b.autoPickupLevel ? "со всего двора [E]" : $"с {Num(Mathf.Max(b.pickupRadius, Game.I && Game.I.player ? Game.I.player.interactDistance : 2.8f) * (1f + b.reachPerLevel * level))} м [E]";
                case WishKind.GoldWrap: return level == 0 ? "нет" : $"шанс {Pct(b.goldChancePerLevel * level)}";
                case WishKind.SleepMask: return level == 0 ? "нет" : $"конфет ×{Num(b.maskMultiplier)}";
                case WishKind.Candle:
                    int n = b.startCandles + level;
                    return $"{n} {Plural(n, "свеча", "свечи", "свечей")}";
                case WishKind.Wax: return $"{Num(b.secondsPerCandle + b.waxPerLevel * level)} с на свечу";
                case WishKind.ExtraTime: return level == 0 ? "нет" : $"+{Num(b.timePerBreak * level)} с за ламу";
                case WishKind.YardRight: return level == 0 ? "одна лама" : "две ламы";
                case WishKind.Respawn: return level == 0 ? "обычная пауза" : $"пауза короче на {Pct(b.respawnPerLevel * level)}";
                case WishKind.Festive: return level == 0 ? "нет" : $"шанс {Pct(b.festivePerLevel * level)}";
                case WishKind.LastWish: return level == 0 ? "праздник повторяется" : "тихо";
                case WishKind.Arch: return level == 0 ? "глухая стена" : "большая пиньята";
                default: return $"уровень {level}";
            }
        }

        static string Num(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

        static string Plural(int n, string one, string few, string many)
        {
            int d = n % 10, h = n % 100;
            if (d == 1 && h != 11) return one;
            return d >= 2 && d <= 4 && (h < 12 || h > 14) ? few : many;
        }
    }
}

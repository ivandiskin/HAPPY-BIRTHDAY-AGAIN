using UnityEngine;

namespace HBA
{
    /// <summary>Все числа игры: Assets/_Game/Data/Balance.asset. Гипотеза баланса v0.1 из концепт-дока.</summary>
    [CreateAssetMenu(menuName = "HBA/Balance")]
    public class Balance : ScriptableObject
    {
        [Header("Время (большой торт)")]
        [Tooltip("Свечей на торте в первый день.")]
        public int startCandles = 1;
        [Tooltip("Секунд на одну свечу. 1 свеча × 20 с = 20 с первого дня.")]
        public float secondsPerCandle = 20f;
        [Tooltip("Отсчёт начинается с первого удара. Если игрок не бьёт — всё равно начнётся через столько секунд.")]
        public float startTimerAfter = 12f;

        [Header("Пиньяты")]
        [Tooltip("Ударов кулаком на базовую ламу без улучшений.")]
        public int baseHits = 8;
        /// <summary>Normal hits (not combo/counter bonuses). Strength alone never equips a bat.</summary>
        public int FistHits(int strength) => Mathf.Max(1, baseHits - Mathf.Max(0, strength));
        /// <summary>First gift: three hits at default health, then two and one with further upgrades.</summary>
        public int HitsFor(int strength, int batLevel) => batLevel <= 0 ? FistHits(strength)
            : Mathf.Max(1, (FistHits(strength) * 3 + 4) / 5 - (batLevel - 1));
        [Tooltip("Minimum candies before reward upgrades.")] public int candyPerPinata = 5;
        [Min(0)] public int candyVariance = 3;
        [Tooltip("Пауза перед тем, как на ветке появится новая лама.")]
        public float respawnDelay = 1.5f;
        [Tooltip("Большая пиньята за аркой: во сколько раз крепче и богаче.")]
        public float bigPinataWeight = 4f;
        public int maxCandyObjects = 16;

        [Header("Игрок")]
        public float walkSpeed = 3.6f;
        public float punchInterval = 0.48f;
        public float punchReach = 1.55f;
        public float pickupRadius = 1.4f;

        [Header("Желания")]
        [Tooltip("Сбор: +доля радиуса за уровень.")]
        public float reachPerLevel = 0.3f;
        [Tooltip("Награда: +доля конфет за уровень.")]
        public float rewardPerLevel = 0.2f;
        [Tooltip("С какого уровня «Сбора» можно вручную брать конфеты со всей поляны [E].")]
        public int autoPickupLevel = 4;

        [Tooltip("Быстрые руки: на какую долю короче пауза между ударами за уровень.")]
        public float speedPerLevel = 0.08f;
        [Tooltip("Тяжёлая рука: прибавка к урону каждого тяжёлого удара серии за уровень.")]
        public float heavyPerLevel = 0.5f;
        [Tooltip("Навстречу: прибавка к урону встречного удара за уровень.")]
        public float counterPerLevel = 0.35f;
        [Tooltip("Золотая обёртка: шанс лишней золотой конфеты из ламы за уровень.")]
        public float goldChancePerLevel = 0.15f;
        [Tooltip("Сколько стоит лишняя золотая конфета.")]
        public int goldBonusCandy = 5;
        [Tooltip("Толстый воск: секунд к каждой свече за уровень.")]
        public float waxPerLevel = 3f;
        [Tooltip("Ещё чуть-чуть: секунд за каждую разбитую ламу за уровень. За день — не больше одной свечи.")]
        public float timePerBreak = 1f;
        [Tooltip("Ламы торопятся: на какую долю короче ожидание новой ламы за уровень.")]
        public float respawnPerLevel = 0.25f;
        [Tooltip("Праздничная лама: шанс за уровень.")]
        public float festivePerLevel = 0.08f;
        [Tooltip("Во сколько раз больше конфет в праздничной ламе.")]
        public int festiveCandy = 3;

        [Header("Маска сна")]
        public float maskMultiplier = 2f;
        public float echoSpeed = 9f;
        public float echoLife = 1.7f;
        public float stepEchoDistance = 1.2f;

        [Header("Ночная лама")]
        public float stalkerDistance = 2.6f;
        public float stalkerSpeed = 0.6f;

        [Header("Сочность удара")]
        public float hitStop = 0.05f;
        public float breakHitStop = 0.1f;
        [Tooltip("После разлома: с какой скорости и за сколько секунд время возвращается к обычному.")]
        [Range(0.1f, 1f)] public float breakSlow = 0.3f;
        public float breakSlowTime = 0.45f;
        public float hitShake = 0.22f;
        public float breakShake = 0.6f;
        [Tooltip("Скорость, которую удар даёт пиньяте, м/с.")]
        public float knockSpeed = 1.6f;

        [Header("Серия и встречный удар")]
        [Tooltip("Сколько секунд живёт серия без нового попадания.")]
        public float comboWindow = 1.7f;
        [Tooltip("За сколько попаданий подряд темп дорастает до максимума.")]
        public int comboFull = 6;
        [Tooltip("Пауза между ударами на полной серии (доля обычной).")]
        [Range(0.5f, 1f)] public float comboInterval = 0.74f;
        [Tooltip("Каждый такой удар серии — тяжёлый (только ощущение, урон тот же).")]
        public int heavyEvery = 4;
        [Tooltip("Встречный удар: пиньята летит навстречу быстрее этого, м/с.")]
        public float counterSpeed = 1.1f;
        [Tooltip("Урон встречного удара.")]
        public float counterDamage = 1.25f;

        /// <summary>Roll once per pinata, inclusive on both ends. Zero base disables candy.</summary>
        public int RollCandy() => RollCandyReward(candyPerPinata, candyVariance);

        public static int RollCandyReward(int baseAmount, int variance = 3)
        {
            if (baseAmount <= 0) return 0;
            variance = Mathf.Max(0, variance);
            return Random.Range(baseAmount, baseAmount + variance + 1);
        }
    }
}

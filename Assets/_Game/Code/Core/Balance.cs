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
        [Tooltip("С какого уровня «Сбора» конфеты притягиваются со всей поляны.")]
        public int autoPickupLevel = 4;

        [Header("Маска сна")]
        public float maskMultiplier = 2f;
        public float echoSpeed = 9f;
        public float echoLife = 1.7f;
        public float stepEchoDistance = 1.2f;

        [Header("Ночная лама")]
        public float stalkerDistance = 2.6f;
        public float stalkerSpeed = 1.1f;

        [Header("Сочность удара")]
        public float hitStop = 0.04f;
        public float breakHitStop = 0.1f;
        public float hitShake = 0.16f;
        public float breakShake = 0.4f;
        public float knockback = 60f;
        public int scrapsPerHit = 10;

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

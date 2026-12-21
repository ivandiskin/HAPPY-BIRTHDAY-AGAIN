using System;
using UnityEngine;

namespace HBA
{
    /// <summary>Все числа игры в одном ассете: Assets/_Game/Data/Balance.asset.</summary>
    [CreateAssetMenu(menuName = "HBA/Balance")]
    public class Balance : ScriptableObject
    {
        [Header("Возраст и свечи")]
        [Tooltip("Сколько лет исполняется в первый день. Свечей на торте столько же.")]
        public int firstAge = 7;
        [Tooltip("Сколько секунд горит одна свеча. День = свечи × это число.")]
        public float secondsPerCandle = 9f;
        [Tooltip("Желание «Свечи подольше»: + секунд на свечу за уровень.")]
        public float longerCandlesBonus = 1.5f;

        [Header("Двор")]
        public float yardRadius = 12f;
        public float yardGrowthPerDay = 2f;
        public float yardMaxRadius = 26f;
        [Tooltip("Пиньят одновременно в первый день.")]
        public int basePinatas = 2;
        [Tooltip("Прибавка пиньят за каждый новый день рождения (дробная копится).")]
        public float pinatasPerDay = 0.5f;
        public int maxPinatas = 16;
        public float respawnDelay = 2.2f;

        [Header("Пиньяты")]
        public float pinataHp = 6f;
        public float hpGrowthPerDay = 1.2f;
        public int candyPerPinata = 6;
        public float candyGrowthPerDay = 1.18f;
        [Tooltip("Доля конфет, которая высыпается из дыр до поломки.")]
        [Range(0, 1)] public float spillShare = 0.35f;
        public int maxCandyObjects = 24;
        [Tooltip("С какого дня в пиньятах находятся странные предметы.")]
        public int oddItemsFromDay = 2;
        [Range(0, 1)] public float oddItemChance = 0.3f;

        [Header("Игрок")]
        public float walkSpeed = 4.2f;
        public float nightSpeedMul = 0.42f;
        public float swingInterval = 0.42f;
        [Tooltip("Желание «Быстрее замах»: доля, на которую сокращается перерыв за уровень.")]
        public float swingSpeedPerLevel = 0.1f;
        public float baseDamage = 1f;
        public float damagePerLevel = 0.6f;
        public float pickupRadius = 1.6f;
        public float magnetPerLevel = 1.3f;
        public float candyBonusPerLevel = 0.35f;

        [Header("Маска для сна")]
        public float maskMultiplier = 2f;
        public float echoSpeed = 9f;
        public float echoLife = 1.7f;
        public float stepEchoDistance = 1.2f;

        [Header("Сочность удара")]
        public float hitStop = 0.05f;
        public float breakHitStop = 0.12f;
        public float hitShake = 0.22f;
        public float breakShake = 0.5f;
        public float knockback = 70f;
        public int scrapsPerHit = 10;
    }
}

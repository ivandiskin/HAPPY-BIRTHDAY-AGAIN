using UnityEngine;

namespace HBA
{
    public enum UpgradeKind { Bat, Filling, Guest }

    [CreateAssetMenu(menuName = "HBA/Upgrade Data")]
    public class UpgradeData : ScriptableObject
    {
        public UpgradeKind kind;
        [Tooltip("Уровень, с которого начинается игра (бита начинается с 1, остальные с 0).")]
        public int startLevel;
        public int maxLevel = 10;
        public int firstCost = 10;
        public float costGrowth = 1.6f;
        [Tooltip("Бита/набивка: множитель за уровень. Гость: ударов в секунду за уровень.")]
        public float valuePerLevel = 1.45f;
        [Tooltip("Надпись на ценнике для каждого уровня, который можно купить. [0] — следующий после стартового.")]
        [TextArea] public string[] levelNames;

        public bool IsMaxed(int level) => level >= maxLevel;

        public int CostForNext(int level)
        {
            int bought = level - startLevel;
            return Mathf.RoundToInt(firstCost * Mathf.Pow(costGrowth, bought));
        }

        public string NameForNext(int level)
        {
            int i = level - startLevel;
            if (levelNames == null || levelNames.Length == 0) return name;
            return levelNames[Mathf.Clamp(i, 0, levelNames.Length - 1)];
        }
    }
}

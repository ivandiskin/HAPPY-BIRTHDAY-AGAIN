using System;
using UnityEngine;

namespace HBA
{
    /// <summary>Одно желание (улучшение) в дереве желаний.</summary>
    [CreateAssetMenu(menuName = "HBA/Wish")]
    public class WishData : ScriptableObject
    {
        public WishKind kind;
        public string title;
        [TextArea] public string description;
        public int baseCost = 10;
        public float costGrowth = 1.6f;
        public int maxLevel = 5;
        [Tooltip("Желание, без которого это не открыть.")]
        public WishData requires;
        public int requiresLevel = 1;
        [Tooltip("Место в дереве: x — ветка (0..2), y — ярус (0 сверху).")]
        public Vector2 treePos;

        public int CostAt(int level) => Mathf.RoundToInt(baseCost * Mathf.Pow(costGrowth, level));
    }
}

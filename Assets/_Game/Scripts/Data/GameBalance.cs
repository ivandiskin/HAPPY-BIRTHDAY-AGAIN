using UnityEngine;

namespace HBA
{
    [CreateAssetMenu(menuName = "HBA/Game Balance")]
    public class GameBalance : ScriptableObject
    {
        [Tooltip("По порядку: первая победа над каждой зажигает следующую свечу. Последняя — финальная.")]
        public PinataData[] pinatas;
        public UpgradeData bat;
        public UpgradeData filling;
        public UpgradeData guest;

        [Header("Удар")]
        public float baseDamage = 1f;
        public float swingInterval = 0.45f;

        [Header("Конфеты")]
        [Tooltip("Доля конфет, которая высыпается на стадиях повреждений, остальное — при поломке.")]
        [Range(0, 1)] public float spillShare = 0.25f;
        [Tooltip("Больше объектов конфет за раз не создаём: значение делится между ними.")]
        public int maxCandyObjectsPerBurst = 40;
    }
}

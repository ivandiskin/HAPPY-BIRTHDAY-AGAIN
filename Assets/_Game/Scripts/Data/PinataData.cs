using UnityEngine;

namespace HBA
{
    [CreateAssetMenu(menuName = "HBA/Pinata Data")]
    public class PinataData : ScriptableObject
    {
        public string displayName = "Звёздочка";
        [Min(1)] public float maxHealth = 6;
        [Tooltip("Конфет за поломку до множителя набивки. Финальная высыпает их по ходу боя, на стадиях повреждений.")]
        [Min(0)] public int candyReward = 8;
        public bool isFinale;
        [Tooltip("Префаб: на корне Pinata, модель в дочернем Visual.")]
        public Pinata prefab;
    }
}

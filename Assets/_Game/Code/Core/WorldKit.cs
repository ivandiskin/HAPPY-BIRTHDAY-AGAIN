using System;
using UnityEngine;

namespace HBA
{
    /// <summary>Материалы и модели, из которых код собирает то, что меняется по ходу игры.</summary>
    [CreateAssetMenu(menuName = "HBA/World Kit")]
    public class WorldKit : ScriptableObject
    {
        public Font font;
        public Material wood, rope, hedge, hedgeDark, wax, flame, smoke, skin, sleeve, ink, white, grass;
        [Tooltip("Префабы пиньят (корень с компонентом Pinata).")]
        public Pinata[] pinatas;
        [Tooltip("Большая пиньята, появляется с 4-го дня.")]
        public Pinata bigPinata;
        public Candy[] candies;
        [Tooltip("Странные предметы из прошлых дней рождения.")]
        public GameObject[] oddItems;
        public Color[] candleColors = { new(1f, 0.55f, 0.7f), new(0.45f, 0.8f, 0.95f), new(1f, 0.85f, 0.35f), new(0.6f, 0.9f, 0.55f) };
    }
}

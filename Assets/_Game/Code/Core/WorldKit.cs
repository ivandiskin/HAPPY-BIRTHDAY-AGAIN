using UnityEngine;

namespace HBA
{
    /// <summary>Модели и материалы, из которых код собирает то, что меняется по ходу игры.</summary>
    [CreateAssetMenu(menuName = "HBA/World Kit")]
    public class WorldKit : ScriptableObject
    {
        public Font font;
        public Material rope, flame, smoke, ink;
        [Tooltip("Лама на ветке (корень с компонентом Pinata).")]
        public Pinata llama;
        [Tooltip("Большая пиньята за радужной аркой.")]
        public Pinata bigPinata;
        public Candy[] candies;
        [Tooltip("Painted yard backdrop for the wish diorama.")] public Texture2D wishMural;
        [Tooltip("Цвета бумажной бахромы по порядку: на ламе, на руках и в зеркале одинаковые.")]
        public Color[] fringe =
        {
            new(1f, 0.31f, 0.64f), new(1f, 0.54f, 0.17f), new(1f, 0.82f, 0.25f),
            new(0.37f, 0.82f, 0.42f), new(0.25f, 0.72f, 0.94f), new(0.61f, 0.36f, 0.9f),
        };
    }
}

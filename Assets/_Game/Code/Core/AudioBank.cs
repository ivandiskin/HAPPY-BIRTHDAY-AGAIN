using System;
using UnityEngine;

namespace HBA
{
    /// <summary>Звуки. В массив можно класть сколько угодно вариантов.</summary>
    [CreateAssetMenu(menuName = "HBA/Audio Bank")]
    public class AudioBank : ScriptableObject
    {
        public AudioClip[] hit, hitHeavy, miss, crunch, breakBurst, candy, pickup, creak, blow, candleLight, thud, squeak, buy, nudge, pop, horn;
        public AudioClip nightTone;

        [Header("Удары: слои")]
        [Tooltip("Взмах кулаком и битой — в начале удара.")]
        public AudioClip[] swingFist, swingBat;
        [Tooltip("Контакт деревянной биты с картоном.")]
        public AudioClip[] hitBat;
        [Tooltip("Низкий «бум» под контактом — вес удара.")]
        public AudioClip[] thump;
        [Tooltip("Конфеты гремят внутри пиньяты.")]
        public AudioClip[] rattle;
        [Tooltip("Верёвка скрипит от раскачки.")]
        public AudioClip[] ropeStrain;

        [Header("Разлом пиньяты: слои")]
        public AudioClip[] breakBoom, candySpill, cheer;

        [Header("Мир и интерфейс")]
        public AudioClip[] stepGrass, stepWood, uiHover, uiClick, candleOut, tick;
        [Tooltip("Дневной фон двора: птицы, листья. Зациклен.")]
        public AudioClip dayTone;

        [Header("Распад")]
        [Tooltip("Запись музыкальной шкатулки. Пусто — слышен только завод пружины.")]
        public AudioClip musicBox;
    }
}

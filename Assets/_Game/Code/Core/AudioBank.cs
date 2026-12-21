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
    }
}

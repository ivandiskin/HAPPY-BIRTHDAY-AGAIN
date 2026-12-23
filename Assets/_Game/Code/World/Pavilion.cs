using UnityEngine;

namespace HBA
{
    /// <summary>Двор-павильон: стены с нарисованными холмами, потолок-небо, искусственная трава.
    /// Расширения включаются покупками, а не днями (вкладка «Двор и визуальный стиль»):
    /// «Шире двор» — правая стена отъезжает на 4 м, на шве газона — тонкая полоска, там где была нарисована крона, стоит объёмное дерево со второй ламой;
    /// «Радужная арка» — в дальней стене появляется арка, за ней поляна с большой пиньятой.</summary>
    public class Pavilion : MonoBehaviour
    {
        public GameObject[] smallYardOnly;   // старая правая стена, нарисованное дерево
        public GameObject[] wideYardOnly;    // новая правая стена, продолжение стен, шов, второе дерево
        public GameObject[] noArchOnly;      // сплошная дальняя стена
        public GameObject[] archOnly;        // стена с аркой, поляна

        public void Apply()
        {
            bool wide = Progress.Level(WishKind.YardRight) > 0;
            bool arch = Progress.Level(WishKind.Arch) > 0;
            Set(smallYardOnly, !wide);
            Set(wideYardOnly, wide);
            Set(noArchOnly, !arch);
            Set(archOnly, arch);
        }

        /// <summary>Финал: двор снова маленький, каким его склеили с самого начала.</summary>
        public void ApplyFinale()
        {
            Set(smallYardOnly, true);
            Set(wideYardOnly, false);
            Set(noArchOnly, true);
            Set(archOnly, false);
        }

        static void Set(GameObject[] arr, bool on)
        {
            if (arr == null) return;
            foreach (var g in arr) if (g) g.SetActive(on);
        }
    }
}

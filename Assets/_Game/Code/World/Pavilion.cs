using UnityEngine;

namespace HBA
{
    /// <summary>Двор-павильон: стены с нарисованными холмами, потолок-небо, искусственная трава.
    /// Новые дворы не покупаются: игрок проламывает картонные стены (<see cref="BreakableWall"/>).
    /// Списки ниже остались от старых расширений и в сцене с дворами пустые.</summary>
    public class Pavilion : MonoBehaviour
    {
        public GameObject[] smallYardOnly;   // старая правая стена, нарисованное дерево
        public GameObject[] wideYardOnly;    // новая правая стена, продолжение стен, шов, второе дерево
        public GameObject[] noArchOnly;      // сплошная дальняя стена
        public GameObject[] archOnly;        // стена с аркой, поляна
        public BreakableWall[] walls;
        public Breakable[] props;

        public void Apply()
        {
            bool wide = Progress.Level(WishKind.YardRight) > 0;
            bool arch = Progress.Level(WishKind.Arch) > 0;
            Set(smallYardOnly, !wide);
            Set(wideYardOnly, wide);
            Set(noArchOnly, !arch);
            Set(archOnly, arch);
            if (walls != null) foreach (var w in walls) if (w) w.Restore();
            if (props != null) foreach (var p in props) if (p) p.Restore();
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

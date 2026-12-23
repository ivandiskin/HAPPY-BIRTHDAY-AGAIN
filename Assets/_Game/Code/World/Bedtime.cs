using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Короткий кадр со стороны: герой сидит на кровати, мама с маленьким тортом улыбается,
    /// «Загадай желание!» — герой сам задувает красную свечу. Никаких нажатий.</summary>
    public class Bedtime : MonoBehaviour
    {
        public Camera sideCam;
        public Transform hero;          // Hero_Sit
        public Transform heroHead;      // куда смотрит мама
        public GameObject[] fringeA, fringeB, fringeC;
        public Transform flame;         // огонёк красной свечи (у мамы в торте)
        public Camera playerCam;

        public bool Active { get; private set; }

        void Awake() => End();

        public void Begin(int stage)
        {
            Active = true;
            if (hero) hero.gameObject.SetActive(true);
            Set(fringeA, stage >= 1);
            Set(fringeB, stage >= 3);
            Set(fringeC, stage >= 2);
            if (sideCam) sideCam.enabled = true;
            if (playerCam) playerCam.enabled = false;
            if (flame) flame.gameObject.SetActive(true);
            // красную свечу зажигают, пока экран выходит из темноты
            var g = Game.I;
            if (g && g.sfx && flame) Sfx.PlayDelayed(g.sfx.candleLight, flame.position, 0.35f, 0.6f, 0.95f);
        }

        public void End()
        {
            Active = false;
            if (hero) hero.gameObject.SetActive(false);
            if (sideCam) sideCam.enabled = false;
            if (playerCam) playerCam.enabled = true;
        }

        static void Set(GameObject[] arr, bool on)
        {
            if (arr == null) return;
            foreach (var g in arr) if (g) g.SetActive(on);
        }

        /// <summary>Герой наклоняется и дует: огонёк дрожит, гаснет, дымок.</summary>
        public IEnumerator Blow()
        {
            var g = Game.I;
            Quaternion r0 = hero ? hero.localRotation : Quaternion.identity;
            Vector3 s0 = flame ? flame.localScale : Vector3.one;
            if (g && g.sfx) Sfx.Play2D(g.sfx.blow, 0.5f); // выдох — вместе с наклоном
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                if (hero) hero.localRotation = r0 * Quaternion.Euler(Mathf.Sin(t / 0.45f * Mathf.PI) * 7f, 0, 0);
                if (flame) flame.localScale = s0 * (1f - t / 0.45f * 0.7f) * (1f + Mathf.Sin(t * 70f) * 0.25f);
                yield return null;
            }
            if (hero) hero.localRotation = r0;
            if (flame)
            {
                flame.gameObject.SetActive(false);
                flame.localScale = s0;
                Fx.Smoke(flame.position, 10, 0.35f);
            }
            if (g && g.sfx) Sfx.Play2D(g.sfx.candleOut, 0.75f, 0.9f); // и шипение фитиля следом
        }
    }
}

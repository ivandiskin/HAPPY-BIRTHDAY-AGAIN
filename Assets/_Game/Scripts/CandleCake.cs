using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Торт с пятью свечами — цель, которая всегда видна. Когда горят все — E, задуть.</summary>
    public class CandleCake : Interactable
    {
        [Tooltip("Огоньки свечей по порядку (с точечным светом внутри или рядом).")]
        public GameObject[] flames;
        public Light[] flameLights;
        public Light cakeLight;
        public Finale finale;

        bool _blown;
        Game G => Game.I;

        public override string Prompt => !_blown && G.CandlesLit >= flames.Length ? "E – задуть свечи" : "";
        public override bool CanInteract => !_blown && G.CandlesLit >= flames.Length;

        void Start()
        {
            int lit = G.CandlesLit;
            for (int i = 0; i < flames.Length; i++) flames[i].SetActive(i < lit);
            G.CandleLit += n => StartCoroutine(LightUp(n - 1));
        }

        IEnumerator LightUp(int i)
        {
            if (i < 0 || i >= flames.Length) yield break;
            yield return new WaitForSeconds(0.6f); // пусть сначала отыграет поломка
            var f = flames[i];
            f.SetActive(true);
            Sfx.Play(G.style.candleLight, f.transform.position, 1f, 1f + i * 0.06f, 0f);
            Fx.Sparks(f.transform.position, 30);
            Fx.Confetti(f.transform.position + Vector3.up * 0.2f, 35);
            Vector3 s0 = f.transform.localScale;
            var l = i < flameLights.Length ? flameLights[i] : null;
            float l0 = l ? l.intensity : 0;
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                float k = t / 0.8f;
                f.transform.localScale = s0 * (1f + 1.5f * (1f - k) * Mathf.Abs(Mathf.Sin(k * 12f)));
                if (l) l.intensity = l0 * (1f + 4f * (1f - k));
                if (cakeLight) cakeLight.intensity = Mathf.Lerp(cakeLight.intensity, 1.2f + 0.4f * G.CandlesLit, 0.1f);
                yield return null;
            }
            f.transform.localScale = s0;
            if (l) l.intensity = l0;
        }

        void Update()
        {
            // огоньки дрожат
            for (int i = 0; i < flames.Length; i++)
            {
                if (!flames[i].activeSelf) continue;
                float n = Mathf.PerlinNoise(Time.time * 6f, i * 3.7f);
                if (i < flameLights.Length && flameLights[i]) flameLights[i].intensity = 0.5f + n * 0.5f;
            }
        }

        public override void Interact(PlayerController player)
        {
            if (!CanInteract) return;
            _blown = true;
            finale.Begin(this);
        }

        public void Extinguish()
        {
            foreach (var f in flames) f.SetActive(false);
            if (cakeLight) cakeLight.intensity = 0.6f;
        }

        public void ResetCandles()
        {
            _blown = false;
            Extinguish();
        }
    }
}

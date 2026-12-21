using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace HBA
{
    /// <summary>День ↔ ночь одним числом T (0 — яркий день, 1 — ночь): солнце, небо, туман, цветокор, фонари.</summary>
    public class Atmosphere : MonoBehaviour
    {
        public Light sun;
        public Camera cam;
        [Tooltip("Ночной цветокор (насыщенность, виньетка). Вес = T.")]
        public Volume nightVolume;
        public Light[] nightLamps;
        public Renderer[] lampBulbs;
        public Material bulbOn, bulbOff;

        [Header("День")]
        public Color sunDay = new(1f, 0.93f, 0.8f);
        public float sunDayIntensity = 1.4f;
        public Vector3 sunDayEuler = new(50, -30, 0);
        public Color skyDay = new(0.55f, 0.79f, 0.98f);
        public Color ambSkyDay = new(0.75f, 0.85f, 1f), ambEqDay = new(0.7f, 0.72f, 0.66f), ambGroundDay = new(0.42f, 0.45f, 0.32f);
        public float fogDay = 0.006f;

        [Header("Ночь")]
        public Color sunNight = new(0.35f, 0.42f, 0.85f);
        public float sunNightIntensity = 0.12f;
        public Vector3 sunNightEuler = new(18, -150, 0);
        public Color skyNight = new(0.025f, 0.03f, 0.07f);
        public Color ambSkyNight = new(0.17f, 0.17f, 0.3f), ambEqNight = new(0.1f, 0.09f, 0.14f), ambGroundNight = new(0.05f, 0.05f, 0.06f);
        public float fogNight = 0.06f;
        public float lampIntensity = 3.5f;

        public float T { get; private set; }

        void Awake() => Set(0);

        public void Set(float t)
        {
            T = Mathf.Clamp01(t);
            float e = T;
            if (sun)
            {
                sun.color = Color.Lerp(sunDay, sunNight, e);
                sun.intensity = Mathf.Lerp(sunDayIntensity, sunNightIntensity, e);
                sun.transform.rotation = Quaternion.Slerp(Quaternion.Euler(sunDayEuler), Quaternion.Euler(sunNightEuler), e);
            }
            Color sky = Color.Lerp(skyDay, skyNight, e);
            if (cam) cam.backgroundColor = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(ambSkyDay, ambSkyNight, e);
            RenderSettings.ambientEquatorColor = Color.Lerp(ambEqDay, ambEqNight, e);
            RenderSettings.ambientGroundColor = Color.Lerp(ambGroundDay, ambGroundNight, e);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = sky;
            RenderSettings.fogDensity = Mathf.Lerp(fogDay, fogNight, e);
            if (nightVolume) nightVolume.weight = e;
            float lamp = Mathf.InverseLerp(0.4f, 1f, e);
            if (nightLamps != null)
                foreach (var l in nightLamps) if (l) { l.intensity = lampIntensity * lamp; l.enabled = lamp > 0.01f; }
            if (lampBulbs != null && bulbOn && bulbOff)
                foreach (var r in lampBulbs) if (r) r.sharedMaterial = lamp > 0.3f ? bulbOn : bulbOff;
        }

        public IEnumerator Fade(float to, float duration)
        {
            float from = T;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                Set(Mathf.Lerp(from, to, Ease.InOutCubic(t / duration)));
                yield return null;
            }
            Set(to);
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace HBA
{
    /// <summary>Свет павильона. День: верхний свет (солнца нигде нет, но трава залита светом).
    /// Ночь: верхний свет гаснет, тот же рисунок неба остаётся синим в тени. t: 0 — день, 1 — ночь.</summary>
    public class Atmosphere : MonoBehaviour
    {
        public Light top;                 // мягкий направленный свет сверху
        public Light gladeLight;          // Day-only light in the unlockable garden behind the rainbow arch.
        public Light[] panelLights;       // светильники в потолке
        public Renderer[] panels;         // их плафоны
        public Material panelOn, panelOff;
        public Camera cam;
        public Volume nightVolume;

        public Color topDay = new(1f, 0.97f, 0.9f);
        public float topDayIntensity = 1.25f;
        public Color topNight = new(0.35f, 0.45f, 0.9f);
        public float topNightIntensity = 0.06f;
        public float panelIntensity = 3f;
        public Color ambSkyDay = new(0.86f, 0.9f, 1f), ambEqDay = new(0.78f, 0.82f, 0.8f), ambGroundDay = new(0.5f, 0.62f, 0.42f);
        public Color ambSkyNight = new(0.09f, 0.12f, 0.28f), ambEqNight = new(0.05f, 0.07f, 0.17f), ambGroundNight = new(0.02f, 0.03f, 0.06f);
        public Color bgDay = new(0.55f, 0.75f, 0.95f), bgNight = new(0.01f, 0.012f, 0.03f);
        public Color dayFogColor = new(0.88f, 0.86f, 0.96f);
        [Tooltip("0 — днём тумана нет. Густеет только с распадом, это делает Unraveling.")]
        public float dayFogDensity = 0f;

        public float T { get; private set; }

        float _gladeDayIntensity;
        bool _gladeWasEnabled;

        void Awake()
        {
            if (gladeLight)
            {
                _gladeDayIntensity = gladeLight.intensity;
                _gladeWasEnabled = gladeLight.enabled;
            }
            Set(0);
        }

        public void Set(float t)
        {
            T = Mathf.Clamp01(t);
            float e = T;
            if (top)
            {
                top.color = Color.Lerp(topDay, new Color(0.58f, 0.68f, 0.95f), e);
                top.intensity = Mathf.Lerp(topDayIntensity, Mathf.Max(0.38f, topNightIntensity), e);
            }
            float panel = Mathf.Lerp(1f, 0.16f, Mathf.SmoothStep(0f, 1f, e));
            if (gladeLight)
            {
                // The arch can be unlocked while its light is inactive; keep its
                // original intensity and synchronize it even when the parent is hidden.
                gladeLight.intensity = _gladeDayIntensity * panel;
                gladeLight.enabled = _gladeWasEnabled && panel > 0.01f;
            }
            if (panelLights != null)
                foreach (var l in panelLights) if (l) { l.intensity = panelIntensity * panel; l.enabled = panel > 0.01f; }
            if (panels != null && panelOn && panelOff)
                foreach (var r in panels) if (r) r.sharedMaterial = WorldStyle.Resolve(panel > 0.5f ? panelOn : panelOff);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(ambSkyDay, new Color(0.26f, 0.33f, 0.48f), e);
            RenderSettings.ambientEquatorColor = Color.Lerp(ambEqDay, new Color(0.20f, 0.26f, 0.37f), e);
            RenderSettings.ambientGroundColor = Color.Lerp(ambGroundDay, new Color(0.15f, 0.20f, 0.29f), e);
            // ночью — тёмный туман; днём он появляется только вместе с распадом
            RenderSettings.fog = dayFogDensity > 0.0005f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = dayFogDensity > 0.0005f ? Color.Lerp(dayFogColor, bgNight, Mathf.InverseLerp(0.1f, 0.7f, e)) : bgNight;
            RenderSettings.fogDensity = dayFogDensity;
            if (cam) cam.backgroundColor = Color.Lerp(bgDay, new Color(0.12f, 0.18f, 0.32f), e);
            if (nightVolume) nightVolume.weight = Mathf.InverseLerp(0.2f, 1f, e) * 0.25f;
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

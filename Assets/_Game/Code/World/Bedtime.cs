using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HBA
{
    /// <summary>The wish is made from the edge of the bed, through the gameplay camera.</summary>
    public class Bedtime : MonoBehaviour
    {
        // Retained scene references also let older serialized scenes use the new choreography.
        public Camera sideCam;
        public Transform hero, heroHead;
        public GameObject[] fringeA, fringeB, fringeC;
        public Transform flame;
        public Camera playerCam;

        public bool Active { get; private set; }
        public bool AwaitingBlow { get; private set; }

        Transform _mom, _plate;
        Vector3 _eye, _toward, _camLocal, _momStart, _momEnd, _plateLocal;
        Quaternion _camRot, _momRot, _flameRot;
        Vector3 _flameSize, _flameLocal;
        Light _light;
        float _lightPower;
        int _cameraMask;

        void Awake()
        {
            if (hero) hero.gameObject.SetActive(false);
            if (sideCam) sideCam.enabled = false;
            if (flame)
            {
                _flameSize = flame.localScale;
                _flameLocal = flame.localPosition;
                _flameRot = flame.localRotation;
                _light = flame.GetComponentInChildren<Light>(true);

            }
        }

        void Begin(Game g)
        {
            Active = true;
            if (hero) hero.gameObject.SetActive(false);
            if (sideCam) sideCam.enabled = false;
            _camLocal = playerCam.transform.localPosition;
            _camRot = playerCam.transform.localRotation;
            _cameraMask = playerCam.cullingMask;
            playerCam.cullingMask &= ~((1 << Mirror.FirstPersonLayer) | (1 << Mirror.ReflectionLayer));
            _eye = heroHead ? heroHead.position + Vector3.up * .065f :
                hero ? hero.position + Vector3.up * 1.33f : playerCam.transform.position;
            _mom = g.mom.transform;
            _plate = g.mom.smallCake.transform;
            _momStart = _mom.position;
            _momRot = _mom.rotation;
            _plateLocal = _plate.localPosition;
            Vector3 horizontal = Vector3.ProjectOnPlane(_eye - _momStart, Vector3.up);
            _toward = horizontal.sqrMagnitude > .001f ? horizontal.normalized : _mom.forward;
            _momEnd = _momStart + _toward * Mathf.Clamp(horizontal.magnitude - 1.20f, 0f, .20f);
            _mom.rotation = Quaternion.LookRotation(_toward);
            g.mom.RestoreCandleLight();
            if (_light) _lightPower = _light.intensity;
            flame.gameObject.SetActive(true);
            Present(0f);
        }

        void Present(float t)
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            // Mom takes one short step; her tray follows the same step instead of floating towards us.
            _mom.position = Vector3.Lerp(_momStart, _momEnd, s) + Vector3.up * (.013f * Mathf.Sin(s * Mathf.PI));
            _plate.position = _mom.TransformPoint(new Vector3(0f, Mathf.Lerp(1.04f, 1.105f, s), Mathf.Lerp(.42f, .48f, s)));
            var eye = _eye + Vector3.up * Mathf.Lerp(.095f, 0f, s) - _toward * (.035f * s);
            Look(eye, flame.position + Vector3.up * Mathf.Lerp(.16f, -.065f, s));
        }

        void Look(Vector3 eye, Vector3 focus)
        {
            playerCam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye, Vector3.up));
        }

        public void End()
        {
            AwaitingBlow = false;
            if (hero) hero.gameObject.SetActive(false);
            if (sideCam) sideCam.enabled = false;
            if (!Active) return;
            Active = false;
            if (playerCam)
            {
                playerCam.transform.SetLocalPositionAndRotation(_camLocal, _camRot);
                playerCam.cullingMask = _cameraMask;
            }
            if (_mom) _mom.SetPositionAndRotation(_momStart, _momRot);
            if (_plate) _plate.localPosition = _plateLocal;
            if (flame)
            {
                flame.SetLocalPositionAndRotation(_flameLocal, _flameRot);
                flame.localScale = _flameSize;
            }
            if (_light) _light.intensity = _lightPower;
        }

        // Fresh key-down only: the E used to sit down (even if held) is never reused.
        void Update()
        {
            if (AwaitingBlow && Game.I && Game.I.Phase == Phase.Bedtime && !Game.I.UiBlocksInput &&
                !HitStop.Paused && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                AwaitingBlow = false;
        }

        public IEnumerator Ritual(Game g)
        {
            yield return g.Hud.FadeTo(1f, .20f);
            // Keep the real camera, listener, renderer and PSX stack. Never activate Hero_Sit.
            Begin(g);
            g.mom.Say(Dread.MomWish(Dread.Stage), .84f);
            const float offer = .92f;
            for (float t = 0f; t < offer; t += Time.deltaTime)
            {
                Present(t / offer);
                g.Hud.SetFade(1f - Mathf.SmoothStep(0f, 1f, t / .29f));
                yield return null;
            }
            Present(1f);
            g.Hud.SetFade(0f);
            AwaitingBlow = true;
            while (AwaitingBlow) yield return null;

            Vector3 rest = playerCam.transform.position;
            Vector3 dir = Vector3.ProjectOnPlane(flame.position - rest, Vector3.up).normalized;
            Quaternion baseRot = flame.rotation;
            Vector3 wick = flame.position - Vector3.up * .015f;
            if (g.sfx) Sfx.Play2D(g.sfx.blow, .45f);
            const float outTime = .53f;
            for (float t = 0f; t < outTime; t += Time.deltaTime)
            {
                float u = t / outTime;
                float breath = Mathf.SmoothStep(0f, 1f, u);
                float tilt = Mathf.SmoothStep(0f, 1f, (u - .13f) / .70f);
                Vector3 eye = rest + dir * (.085f * breath) - Vector3.up * (.024f * breath);
                Quaternion bend = Quaternion.AngleAxis(48f * tilt, Vector3.Cross(Vector3.up, dir));
                flame.rotation = bend * baseRot;
                float size = 1f - Mathf.SmoothStep(0f, 1f, (u - .38f) / .62f);
                flame.localScale = _flameSize * size;
                flame.position = wick + bend * Vector3.up * (.015f * size);
                if (_light) _light.intensity = _lightPower * size;
                Look(eye, wick - Vector3.up * .050f);
                yield return null;
            }
            flame.gameObject.SetActive(false);
            if (_light) _light.intensity = 0f;
            if (g.sfx) Sfx.Play2D(g.sfx.candleOut, .38f, .96f);

            // A rising thread, not the large cloud used for debris. The black transition
            // comes after the wick has gone dark, so the unfurling smoke is still visible.
            int emitted = 0;
            for (float t = 0; t < .81f; t += Time.deltaTime)
            {
                while (emitted < 7 && t >= emitted * .052f)
                    Fx.WickSmoke(wick, dir, emitted++);
                g.Hud.SetFade(Mathf.SmoothStep(0f, 1f, (t - .25f) / .56f));
                yield return null;
            }
            g.Hud.SetFade(1f);
        }
    }
}

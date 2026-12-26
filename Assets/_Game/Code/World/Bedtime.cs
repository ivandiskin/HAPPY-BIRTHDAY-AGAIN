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
        Light[] _roomLights;
        float[] _roomPowers;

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
            _roomLights = g.house ? g.house.nightLights : null;
            if (_roomLights != null)
            {
                if (_roomPowers == null || _roomPowers.Length != _roomLights.Length)
                    _roomPowers = new float[_roomLights.Length];
                for (int i = 0; i < _roomLights.Length; i++)
                    _roomPowers[i] = _roomLights[i] ? _roomLights[i].intensity : 0f;
            }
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

        void RoomLight(float factor)
        {
            if (_roomLights == null || _roomPowers == null) return;
            for (int i = 0; i < _roomLights.Length; i++)
                if (_roomLights[i]) _roomLights[i].intensity = _roomPowers[i] * factor;
        }

        // Rotate about the wick, not the flame's centre. Thin flame, bowed tip,
        // and width are independent so a breath visibly stretches before it dies.
        void FlameAt(Vector3 wick, Quaternion upright, Vector3 breath, float bend, float sideways,
            float height, float width, float light)
        {
            Quaternion lean = Quaternion.AngleAxis(bend, Vector3.Cross(Vector3.up, breath)) *
                Quaternion.AngleAxis(sideways, breath);
            flame.SetPositionAndRotation(wick + lean * Vector3.up * (.015f * height), lean * upright);
            flame.localScale = Vector3.Scale(_flameSize, new Vector3(width, height, width));
            if (_light) _light.intensity = _lightPower * light;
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
            RoomLight(1f);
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
            Vector3 rest = playerCam.transform.position;
            Vector3 dir = Vector3.ProjectOnPlane(flame.position - rest, Vector3.up).normalized;
            Quaternion baseRot = flame.rotation;
            Vector3 wick = flame.position - Vector3.up * .015f;
            Vector3 restFocus = wick - Vector3.up * .050f;
            AwaitingBlow = true;
            float flicker = 0f;
            while (AwaitingBlow)
            {
                // Tiny irregular living flame while the player makes a wish.
                float dance = Mathf.Sin(flicker * 7.4f) + .42f * Mathf.Sin(flicker * 13.1f + 1.7f);
                FlameAt(wick, baseRot, dir, 4f + dance * 4f, 3f * Mathf.Sin(flicker * 5.3f),
                    1f + dance * .055f, 1f - dance * .035f, .93f + dance * .045f);
                flicker += Time.deltaTime;
                yield return null;
            }

            // E -> a quick intake of air. The head pulls back a touch, without camera shake.
            const float inhaleTime = .15f;
            for (float t = 0f; t < inhaleTime; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / inhaleTime);
                Look(rest - dir * (.038f * u) + Vector3.up * (.014f * u), restFocus);
                FlameAt(wick, baseRot, dir, 4f, 0f, 1f, 1f, 1f);
                yield return null;
            }

            // The sampled breath peaks in its first 150ms. Synchronize the forward
            // movement and the pronounced flicker with that gust, not its quiet tail.
            if (g.sfx)
            {
                Sfx.Duck(.30f, .5f, .36f);
                Sfx.Play2D(g.sfx.blow, .74f, .98f, 0f);
            }
            const float outTime = .40f;
            for (float t = 0f; t < outTime; t += Time.deltaTime)
            {
                float u = t / outTime;
                float lean = Mathf.SmoothStep(0f, 1f, u / .48f);
                float attack = Mathf.SmoothStep(0f, 1f, u / .29f);
                float fade = Mathf.SmoothStep(0f, 1f, (u - .49f) / .51f);
                float gust = attack * (1f - .28f * fade);
                float flick = Mathf.Sin(u * 32f) * gust;
                float length = (1f + .46f * gust + .10f * flick) * (1f - fade);
                float width = (1f - .34f * gust) * (1f - fade * .83f);
                FlameAt(wick, baseRot, dir, gust * (65f + 9f * flick), 10f * flick,
                    length, width, (1f - fade) * (1f - .66f * gust + .13f * flick));
                Look(rest + dir * Mathf.Lerp(-.038f, .10f, lean) +
                    Vector3.up * Mathf.Lerp(.014f, -.038f, lean), restFocus - Vector3.up * (.018f * lean));
                RoomLight(1f - .13f * fade);
                yield return null;
            }
            flame.gameObject.SetActive(false);
            if (_light) _light.intensity = 0f;
            if (g.sfx) Sfx.Play(g.sfx.candleOut, wick, .50f, .98f, .025f);
            Fx.WickEmber(wick, dir);

            // A wisp curls up in the room's residual warmth while the child settles.
            // Only after the puff is readable does the rest of the room darken.
            int emitted = 0;
            const float tail = .79f;
            for (float t = 0f; t < tail; t += Time.deltaTime)
            {
                while (emitted < 9 && t >= emitted * .037f)
                    Fx.WickSmoke(wick, dir, emitted++);
                float settle = Mathf.SmoothStep(0f, 1f, t / .55f);
                Look(rest + dir * Mathf.Lerp(.10f, .032f, settle) -
                    Vector3.up * Mathf.Lerp(.038f, .012f, settle), restFocus);
                RoomLight(Mathf.Lerp(.87f, .20f, Mathf.SmoothStep(0f, 1f, t / .60f)));
                g.Hud.SetFade(Mathf.SmoothStep(0f, 1f, (t - .25f) / .54f));
                yield return null;
            }
            RoomLight(.20f);
            g.Hud.SetFade(1f);
        }
    }
}

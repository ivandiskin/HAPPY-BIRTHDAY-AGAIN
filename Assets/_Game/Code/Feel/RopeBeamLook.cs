using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HBA
{
    /// <summary>Assign dedicated procedural fiber and translucent dust materials without rebaking scenes.</summary>
    public sealed class RopeBeamLook : MonoBehaviour
    {
        Material _rope, _beam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHook() => SceneManager.sceneLoaded -= OnSceneLoaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Install(SceneManager.GetActiveScene());
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install(scene);

        static void Install(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponent<RopeBeamLook>()) return;

            var go = new GameObject("Rope and night beam look");
            SceneManager.MoveGameObjectToScene(go,scene);
            var look = go.AddComponent<RopeBeamLook>();
            look.Apply(scene);
        }

        void Apply(Scene scene)
        {
            var rs = Resources.Load<Shader>("RopeFiber");
            var bs = Resources.Load<Shader>("NightBeam");
            if (rs && rs.isSupported) _rope = new Material(rs) { hideFlags = HideFlags.DontSave };
            if (bs && bs.isSupported) _beam = new Material(bs) { hideFlags = HideFlags.DontSave };
            foreach(var root in scene.GetRootGameObjects())
            {
                foreach (var p in root.GetComponentsInChildren<Pinata>(true)) SetRope(p.rope);
                foreach (var n in root.GetComponentsInChildren<NightLlama>(true))
                {
                    SetRope(n.rope);
                    if (_beam && n.beam)
                    {
                        var renderer = n.beam.GetComponent<Renderer>();
                        if (renderer) renderer.sharedMaterial = _beam;
                    }
                    if (n.spot)
                    {
                        n.spot.intensity *= 0.77f;
                        n.spot.spotAngle = 29f;
                        n.spot.innerSpotAngle = 10f;
                        n.spot.shadows = LightShadows.None;
                    }
                }
            }
        }

        void SetRope(LineRenderer line)
        {
            if (!line || !_rope) return;
            line.sharedMaterial = _rope;
            line.startColor = line.endColor = Color.white;
            line.textureMode = LineTextureMode.Tile;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        void OnDestroy()
        {
            if (_rope) Destroy(_rope);
            if (_beam) Destroy(_beam);
        }
    }
}

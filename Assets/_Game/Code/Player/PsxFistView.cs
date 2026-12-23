using UnityEngine;

namespace HBA
{
    /// <summary>Visual-only first-person PSX model. Fists remains the owner of input, timing and hit resolution.</summary>
    public sealed class PsxFistView : MonoBehaviour
    {
        public GameObject rig;
        public AnimationClip guardIdle, jabLeft, jabRight;
        public GameObject[] fringe1, fringe2, fringe3;
        public Vector3 rigOffset = new Vector3(0f, -1.4544f, 0.21f);
        public float rigScale = 0.8f;
        [Range(0.3f, 0.8f)] public float contactSample = 0.52f;
        float idleClock, bobClock;

        public bool IsReady => rig && guardIdle && jabLeft && jabRight;

        public void SetFringe(int stage)
        {
            Toggle(fringe1, stage >= 1);
            Toggle(fringe2, stage >= 2);
            Toggle(fringe3, stage >= 3);
        }
        static void Toggle(GameObject[] arr, bool on)
        {
            if (arr == null) return;
            foreach (var item in arr) if (item) item.SetActive(on);
        }

        public void RenderPose(int activeSide, float attackPhase, float outTime, float backTime,
            float visibility, bool moving, float dt)
        {
            if (!IsReady) return;
            if (visibility <= 0.01f)
            {
                rig.SetActive(false);
                return;
            }
            if (!rig.activeSelf) rig.SetActive(true);

            idleClock += dt;
            bobClock += dt * (moving ? 9f : 1.6f);
            bool punching = activeSide >= 0 && attackPhase < 1f;
            if (punching)
            {
                var clip = activeSide == 0 ? jabLeft : jabRight;
                float elapsed = attackPhase * (outTime + backTime);
                float normalized = elapsed < outTime
                    ? Mathf.Lerp(0f, contactSample, Mathf.Clamp01(elapsed / Mathf.Max(outTime, 0.001f)))
                    : Mathf.Lerp(contactSample, 1f, Mathf.Clamp01((elapsed - outTime) / Mathf.Max(backTime, 0.001f)));
                clip.SampleAnimation(rig, normalized * clip.length);
                // The guard clips begin and end in the same stance, so recovery returns to a stable idle.
                idleClock = 0f;
            }
            else
                guardIdle.SampleAnimation(rig, Mathf.Repeat(idleClock, guardIdle.length));

            // Importer's Blender armature is authored in metres at camera height 1.743.
            // Centre it relative to the actual player's camera, independent of the clip's camera bone.
            rig.transform.SetLocalPositionAndRotation(rigOffset, Quaternion.identity);
            rig.transform.localScale = Vector3.one * rigScale;
            float amount = moving ? 0.012f : 0.003f;
            var bob = new Vector3(Mathf.Sin(bobClock) * amount,
                -Mathf.Abs(Mathf.Sin(bobClock)) * amount, 0f);
            transform.localPosition = Vector3.Lerp(new Vector3(0f, -0.65f, 0f), bob,
                Ease.OutCubic(Mathf.Clamp01(visibility)));
        }
    }
}

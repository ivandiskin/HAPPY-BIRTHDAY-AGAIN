using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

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

        [Header("Night wrist binding")]
        [Tooltip("Target midpoint of the tied wrists, in the first-person view's coordinates.")]
        public Vector3 nightWristCenter = new Vector3(0f, -0.245f, 0.53f);
        [Range(0.15f,0.22f)] public float nightWristSpacing = 0.168f;
        [Range(1f,8f)] public float bindTransitionSpeed = 3.4f;

        float idleClock, bobClock, boundWeight;
        WoodenBatView batView;
        GameObject cachedRig, rope, leftWrap, rightWrap, bridge;
        Animator poseAnimator;
        Transform[] authoredBones;
        Vector3[] authoredPositions, authoredScales;
        Quaternion[] authoredRotations;
        AnimationClip sampledClip;

        // SampleAnimation is not a full pose reset: compressed clips may omit
        // constant channels. Restore the authored skeleton on clip changes,
        // and undo our own IK overrides before sampling the next frame.
        Transform[] overrideBones;
        Quaternion[] overrideRotations;
        bool hasOverrides;

        void RestoreOverrides()
        {
            if (!hasOverrides) return;
            for (int i = 0; i < overrideBones.Length; i++)
                if (overrideBones[i]) overrideBones[i].localRotation = overrideRotations[i];
            hasOverrides = false;
        }

        void SampleAuthored(AnimationClip clip, float time)
        {
            RestoreOverrides();
            if (authoredBones == null)
            {
                var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
                authoredBones = skin ? skin.bones : System.Array.Empty<Transform>();
                authoredPositions = new Vector3[authoredBones.Length];
                authoredScales = new Vector3[authoredBones.Length];
                authoredRotations = new Quaternion[authoredBones.Length];
                for (int i = 0; i < authoredBones.Length; i++)
                {
                    var bone = authoredBones[i];
                    if (!bone) continue;
                    authoredPositions[i] = bone.localPosition;
                    authoredScales[i] = bone.localScale;
                    authoredRotations[i] = bone.localRotation;
                }
            }
            if (sampledClip != clip)
            {
                for (int i = 0; i < authoredBones.Length; i++)
                {
                    var bone = authoredBones[i];
                    if (!bone) continue;
                    bone.localPosition = authoredPositions[i];
                    bone.localRotation = authoredRotations[i];
                    bone.localScale = authoredScales[i];
                }
                sampledClip = clip;
            }
            clip.SampleAnimation(rig, time);
        }

        void SaveOverrides()
        {
            if (overrideBones == null || overrideBones.Length != 6 + (batGripBones?.Length ?? 0))
            {
                overrideBones = new Transform[6 + (batGripBones?.Length ?? 0)];
                overrideRotations = new Quaternion[overrideBones.Length];
                overrideBones[0] = leftUpper; overrideBones[1] = leftFore; overrideBones[2] = leftHand;
                overrideBones[3] = rightUpper; overrideBones[4] = rightFore; overrideBones[5] = rightHand;
                if (batGripBones != null) System.Array.Copy(batGripBones, 0, overrideBones, 6, batGripBones.Length);
            }
            for (int i = 0; i < overrideBones.Length; i++)
                if (overrideBones[i]) overrideRotations[i] = overrideBones[i].localRotation;
            hasOverrides = true;
        }
        Mesh cuffMesh, bridgeMesh;
        Material fallbackRopeMaterial;
        Transform leftUpper, leftFore, leftHand, rightUpper, rightFore, rightHand;

        // Отдача: пружина двигает весь вид от первого лица. Реальное время — руки дрожат и в стоп-кадре.
        const float KickOmega = 30f, KickZeta = 0.5f, KickImpulse = KickOmega / 0.546f;
        Vector3 kickPos, kickPosVel, kickRot, kickRotVel;

        /// <summary>Толкнуть руки: смещение в метрах и поворот в градусах в пике.</summary>
        public void Kick(Vector3 offset, Vector3 euler)
        {
            kickPosVel += offset * KickImpulse;
            kickRotVel += euler * KickImpulse;
        }

        void StepKick()
        {
            if (HitStop.Paused) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                kickPosVel += (-KickOmega * KickOmega * kickPos - 2f * KickZeta * KickOmega * kickPosVel) * h;
                kickPos += kickPosVel * h;
                kickRotVel += (-KickOmega * KickOmega * kickRot - 2f * KickZeta * KickOmega * kickRotVel) * h;
                kickRot += kickRotVel * h;
            }
        }

        // Prepared in Blender on the existing PSX topology and animation skeleton.
        // The imported child mesh uses exactly the native bind poses; this is one renderer
        // and one shared material. No duplicate skeleton or per-frame mesh work.
        bool childSkin;
        Vector3 leftPalmScale, rightPalmScale;
        void Awake()
        {
            if (!rig) return;
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var mesh = Resources.Load<Mesh>("ChildArms/BirthdayHands");
            var mat = Resources.Load<Material>("ChildArms/BirthdayPaint");
            if (!skin || !mesh || !mat || !FindArmBones()) return;
            leftPalmScale = leftHand.localScale * .98f;
            rightPalmScale = rightHand.localScale * .98f;
            skin.sharedMesh = mesh;
            skin.sharedMaterial = WorldStyle.Resolve(mat);
            childSkin = true;
        }

        public bool IsReady => rig && guardIdle && jabLeft && jabRight;
        public bool NightBound => rope && rope.activeSelf && boundWeight > .90f;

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
            float visibility, bool moving, float dt, bool batEquipped = false)
        {
            if (!IsReady) { HideRope(); HideBat(); return; }
            bool night = Game.I && Game.I.Phase == Phase.Night;
            if (visibility <= 0.01f)
            {
                RestoreOverrides();
                sampledClip = null;
                kickPos = kickPosVel = kickRot = kickRotVel = Vector3.zero;
                rig.SetActive(false);
                boundWeight = 0f;
                HideRope();HideBat();
                return;
            }
            if (!rig.activeSelf) rig.SetActive(true);
            EnsurePoseAnimator();

            idleClock += dt;
            bobClock += dt * (moving ? 9f : 1.6f);
            boundWeight = Mathf.MoveTowards(boundWeight, night ? 1f : 0f, Mathf.Max(0, dt) * bindTransitionSpeed);
            bool useBat = !night && batEquipped && EnsureBat();
            bool punching = !night && !useBat && activeSide >= 0 && attackPhase < 1f;
            if (punching)
            {
                var clip = activeSide == 0 ? jabLeft : jabRight;
                float elapsed = attackPhase * (outTime + backTime);
                float normalized = elapsed < outTime
                    ? Mathf.Lerp(0f, contactSample, Mathf.Pow(Mathf.Clamp01(elapsed / Mathf.Max(outTime, 0.001f)), 1.5f))
                    : Mathf.Lerp(contactSample, 1f, Mathf.Pow(Mathf.Clamp01((elapsed - outTime) / Mathf.Max(backTime, 0.001f)), 1.25f));
                SampleAuthored(clip, normalized * clip.length);
                // The guard clips begin and end in the same stance, so recovery returns to a stable idle.
                idleClock = 0f;
            }
            else
                SampleAuthored(guardIdle, Mathf.Repeat(idleClock, Mathf.Max(.001f, guardIdle.length)));

            // Importer's Blender armature is authored in metres at camera height 1.743.
            // Centre it relative to the actual player's camera, independent of the clip's camera bone.
            // Shorter little arms, scaled about the authored eye height rather than world origin.
            float reachScale = childSkin ? .92f : 1f;
            Vector3 childOffset = rigOffset + Vector3.up * (1.743f * rigScale * (1f - reachScale));
            rig.transform.SetLocalPositionAndRotation(childOffset, Quaternion.identity);
            rig.transform.localScale = Vector3.one * (rigScale * reachScale);
            if (childSkin) { leftHand.localScale=leftPalmScale; rightHand.localScale=rightPalmScale; }
            float amount = moving ? 0.012f : 0.003f;
            var bob = new Vector3(Mathf.Sin(bobClock) * amount,
                -Mathf.Abs(Mathf.Sin(bobClock)) * amount, 0f);
            StepKick();
            transform.localPosition = Vector3.Lerp(new Vector3(0f, -0.65f, 0f), bob,
                Ease.OutCubic(Mathf.Clamp01(visibility))) + kickPos;
            transform.localRotation = Quaternion.Euler(kickRot);

            // A late visual override of the original guard pose moves the *actual* wrist bones.
            // Sampling the guard/jabs every frame restores the unmodified authored rig in daylight.
            if (boundWeight > .001f && !punching && FindArmBones())
            {
                SaveOverrides(); ApplyBindingPose();
                if (night && boundWeight > .74f) FollowWrists();
                else HideRope();
            }
            else HideRope();
            if(useBat && boundWeight < .001f && FindArmBones())
            {
                LoadBatGripPose();
                SaveOverrides();
                ApplyFreeHandPose(attackPhase);
                ApplyBatPose(attackPhase,outTime,backTime);
            }
            else HideBat();
        }

        // Imported generic clips need an Animator on the exact sampling root in a player build.
        // No controller means Unity cannot overwrite the manually selected pose or bat IK.
        void EnsurePoseAnimator()
        {
            if (poseAnimator && poseAnimator.gameObject == rig) return;
            poseAnimator = rig.GetComponent<Animator>();
            if (!poseAnimator) poseAnimator = rig.AddComponent<Animator>();
            poseAnimator.runtimeAnimatorController = null;
            poseAnimator.applyRootMotion = false;
            poseAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            poseAnimator.enabled = true;
        }

        bool EnsureBat()
        {
            if(!batView)
            {
                var go=new GameObject("Wooden Bat View");go.layer=gameObject.layer;
                go.transform.SetParent(transform,false);
                batView=go.AddComponent<WoodenBatView>();
            }
            return batView.Load();
        }
        Vector3 batElbowLocal, batFingersLocal;
        bool trackingBatPose;
        // The FBX bone +Y points down the length of the palm; +Z crosses the knuckles
        // toward index/thumb; +X faces into the curled fingers of the right hand.
        // Centers the shaft in that pocket, not just a point in front of the wrist.
        [System.Serializable] sealed class BatGripJoint
        {
            public string bone;
            public float x,y,z,w;
        }
        [System.Serializable] sealed class BatGripData
        {
            public float pocketX,pocketY,pocketZ,handleRadius;
            public BatGripJoint[] joints;
        }
        // Authored on the actual child skeleton in Blender, with the real handle.
        // No additional rig, Animator, or per-frame resource lookups.
        Vector3 batGripPocket = new Vector3(.00055f,.00095f,0);
        Transform[] batGripBones;
        Quaternion[] batGripRotations;
        bool gripPoseLoaded;
        void LoadBatGripPose()
        {
            if(gripPoseLoaded) return;
            gripPoseLoaded=true;
            var asset=Resources.Load<TextAsset>("ChildArms/BatGripPose");
            if(!asset || !rig) return;
            var data=JsonUtility.FromJson<BatGripData>(asset.text);
            if(data==null || data.joints==null || data.joints.Length!=19) return;
            var byName=new Dictionary<string,Transform>();
            foreach(var t in rig.GetComponentsInChildren<Transform>(true)) byName[t.name]=t;
            batGripBones=new Transform[data.joints.Length];
            batGripRotations=new Quaternion[data.joints.Length];
            for(int i=0;i<data.joints.Length;i++)
            {
                var joint=data.joints[i];
                if(!byName.TryGetValue(joint.bone,out batGripBones[i]))
                {
                    batGripBones=null;batGripRotations=null;return;
                }
                batGripRotations[i]=new Quaternion(joint.x,joint.y,joint.z,joint.w).normalized;
            }
            batGripPocket=new Vector3(data.pocketX,data.pocketY,data.pocketZ);
        }
        const float MaxBatWristFlex = 26f;

        void HideBat()
        {
            if (batView) batView.Hide();
            trackingBatPose = false;
        }

        // With the bat equipped the empty hand is relaxed rather than frozen in
        // its fighting guard. It counterbalances the swing and settles at rest.
        void ApplyFreeHandPose(float phase)
        {
            float swing = phase < 1f ? Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI) : 0f;
            Vector3 original = leftHand.position - leftFore.position;
            Quaternion rotation = leftHand.rotation;
            Vector3 offset = new Vector3(-.025f - .022f * swing, -.065f + .02f * swing, -.035f + .05f * swing);
            SolveArm(leftUpper, leftFore, leftHand, leftHand.position + transform.TransformVector(offset), -1f);
            Vector3 resolved = leftHand.position - leftFore.position;
            if (original.sqrMagnitude > .000001f && resolved.sqrMagnitude > .000001f)
                leftHand.rotation = Quaternion.FromToRotation(original, resolved) * rotation;
        }

        void ApplyBatPose(float phase,float outTime,float backTime)
        {
            LoadBatGripPose();
            var p=batView.Sample(phase,outTime,backTime);
            Vector3 axis=transform.TransformDirection(p.axis).normalized;
            Vector3 side=transform.TransformDirection(p.side).normalized;
            Vector3 center=transform.TransformPoint(p.grip);
            Vector3 shoulder=rightUpper.position, originalElbow=rightFore.position;
            float upperLength=Vector3.Distance(shoulder,originalElbow);
            float foreLength=Vector3.Distance(originalElbow,rightHand.position);
            if(upperLength<.001f || foreLength<.001f) return;

            // Keep the elbow on a continuous bending plane during the entire swing.
            // The previous *local* pole survives camera motion; a preferred outward pose
            // on equip prevents the elbow from flipping inward across the chest.
            Vector3 naturalPole=transform.TransformDirection(new Vector3(.82f,-1.02f,-.16f)).normalized;
            Vector3 preferred=trackingBatPose ? transform.TransformDirection(batElbowLocal) : naturalPole;
            float swingGuide=phase<1f ? Mathf.Sin(Mathf.Clamp01(phase)*Mathf.PI) : 0f;
            float shaftGuide=Mathf.Lerp(.50f,.84f,swingGuide);
            Vector3 previousFingers=transform.TransformDirection(trackingBatPose
                ? batFingersLocal : new Vector3(-.32f,.13f,1f)).normalized;
            float turn=trackingBatPose ? Mathf.Max(.5f, 980f * Mathf.Min(Time.unscaledDeltaTime,.05f)) : 180f;

            // Unity's imported skeleton is in centimetre local units under a scaled root.
            // Preserve the child scale and find the true center of the curled hand.
            Vector3 pocket=Vector3.Scale(batGripPocket,rightHand.lossyScale);
            Quaternion estimate=GripRotation(previousFingers,axis,out _);
            Vector3 target=center-estimate*pocket;
            Vector3 elbow=originalElbow,wrist=rightHand.position,pole=preferred;
            Quaternion handPose=estimate;
            Vector3 shaft=axis;
            // A second position refinement keeps the authored swing path close to the
            // solved moving hand without forcing wrist hyperextension.
            for(int pass=0;pass<2;pass++)
            {
                BatElbow(shoulder,upperLength,foreLength,target,axis,preferred,naturalPole,shaftGuide,turn,out elbow,out wrist,out pole);
                handPose=GripRotation((wrist-elbow).normalized,axis,out shaft);
                if(pass==0) target=Vector3.Lerp(target,center-handPose*pocket,.62f);
            }

            Vector3 upperBefore=rightFore.position-shoulder;
            if(upperBefore.sqrMagnitude>1e-6f)
                rightUpper.rotation=Quaternion.FromToRotation(upperBefore,elbow-shoulder)*rightUpper.rotation;
            Vector3 foreDirection=(wrist-elbow).normalized;
            // Rotate the forearm's roll with its hand as well: without this the sleeve
            // and wrist twist in opposite directions even if their long axes agree.
            Vector3 foreThumb=Vector3.ProjectOnPlane(shaft,foreDirection).normalized;
            if(foreThumb.sqrMagnitude>.0001f)
                rightFore.rotation=Quaternion.LookRotation(foreThumb,foreDirection);
            else
                rightFore.rotation=Quaternion.FromToRotation(rightHand.position-rightFore.position,foreDirection)*rightFore.rotation;
            rightHand.rotation=handPose;
            if(batGripBones!=null)
                for(int i=0;i<batGripBones.Length;i++)
                    batGripBones[i].localRotation=batGripRotations[i];

            batElbowLocal=transform.InverseTransformDirection(pole);
            batFingersLocal=transform.InverseTransformDirection(handPose*Vector3.up);
            trackingBatPose=true;
            // The handle runs through the palm at all times, including strike and recovery.
            batView.Show(rightHand,batGripPocket,shaft,side,p.flex,phase>.23f&&phase<.67f);
        }

        static Quaternion GripRotation(Vector3 foreDirection,Vector3 axis,out Vector3 shaft)
        {
            Vector3 neutral=foreDirection.normalized;
            Vector3 want=Vector3.ProjectOnPlane(neutral,axis);
            if(want.sqrMagnitude<.00001f) want=Vector3.ProjectOnPlane(Vector3.right,axis);
            if(want.sqrMagnitude<.00001f) want=Vector3.ProjectOnPlane(Vector3.up,axis);
            Vector3 fingers=Vector3.RotateTowards(neutral,want.normalized,MaxBatWristFlex*Mathf.Deg2Rad,0).normalized;
            // Preserve the authored shaft except where it would exceed the natural wrist
            // limit. Any slight remaining angle is absorbed by the weapon, not by skin.
            shaft=Vector3.ProjectOnPlane(axis,fingers).normalized;
            if(shaft.sqrMagnitude<.00001f) shaft=Vector3.ProjectOnPlane(Vector3.up,fingers).normalized;
            return Quaternion.LookRotation(shaft,fingers);
        }

        static void BatElbow(Vector3 shoulder,float a,float b,Vector3 desired,Vector3 axis,
            Vector3 preferred,Vector3 naturalPole,float shaftGuide,float turn,out Vector3 elbow,out Vector3 wrist,out Vector3 pole)
        {
            Vector3 d=desired-shoulder;
            if(d.sqrMagnitude<.000001f) d=Vector3.forward*.01f;
            float distance=Mathf.Clamp(d.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            d.Normalize();
            wrist=shoulder+d*distance;
            float projection=(a*a+distance*distance-b*b)/(2f*distance);
            float height=Mathf.Sqrt(Mathf.Max(0,a*a-projection*projection));
            pole=Vector3.ProjectOnPlane(preferred,d).normalized;
            if(pole.sqrMagnitude<.0001f) pole=Vector3.ProjectOnPlane(Vector3.down,d).normalized;
            Vector3 planeAxis=Vector3.ProjectOnPlane(axis,d);
            float magnitude=planeAxis.magnitude;
            if(magnitude>.0001f && height>.0001f)
            {
                planeAxis/=magnitude;
                // On the elbow circle, choose the tangent nearest the previous pose
                // that makes wrist-elbow perpendicular to the intended handle.
                float k=Mathf.Clamp((distance-projection)*Vector3.Dot(d,axis)/(height*magnitude),-.999f,.999f);
                Vector3 cross=Vector3.Cross(d,planeAxis).normalized;
                Vector3 u=planeAxis*k;
                Vector3 v=cross*Mathf.Sqrt(1f-k*k);
                Vector3 best=Vector3.Dot(u+v,pole) > Vector3.Dot(u-v,pole) ? u+v : u-v;
                float blend=Mathf.InverseLerp(.03f,.20f,magnitude)*shaftGuide;
                Vector3 neutralPole=Vector3.ProjectOnPlane(naturalPole,d).normalized;
                if(neutralPole.sqrMagnitude<.0001f) neutralPole=pole;
                Vector3 goal=Vector3.Slerp(neutralPole,best,blend).normalized;
                pole=Vector3.RotateTowards(pole,goal,turn*Mathf.Deg2Rad,0).normalized;
            }
            elbow=shoulder+d*projection+pole*height;
        }

        bool FindArmBones()
        {
            if(cachedRig != rig)
            {
                cachedRig = rig;
                leftUpper = leftFore = leftHand = rightUpper = rightFore = rightHand = null;
                foreach(var bone in rig.GetComponentsInChildren<Transform>(true))
                {
                    switch(bone.name)
                    {
                        case "upper_arm.L": leftUpper = bone; break;
                        case "forearm.L": leftFore = bone; break;
                        case "hand.L": leftHand = bone; break;
                        case "upper_arm.R": rightUpper = bone; break;
                        case "forearm.R": rightFore = bone; break;
                        case "hand.R": rightHand = bone; break;
                    }
                }
            }
            return leftUpper && leftFore && leftHand && rightUpper && rightFore && rightHand;
        }

        void ApplyBindingPose()
        {
            float blend = Mathf.SmoothStep(0f, 1f, boundWeight);
            // Shared small movement is much less than the wrist spacing; the restraint cannot stretch.
            var sway = new Vector3(Mathf.Sin(idleClock * 1.9f) * .0035f,
                Mathf.Sin(idleClock * 2.7f) * .003f, Mathf.Cos(idleClock * 2.1f) * .0025f);
            Vector3 mid = new Vector3(nightWristCenter.x, Mathf.Min(nightWristCenter.y,-.245f), Mathf.Max(nightWristCenter.z,.53f)) + sway;
            float spacing = Mathf.Max(.168f, nightWristSpacing);
            Vector3 a = mid + new Vector3(-spacing * .5f, -.003f, 0f);
            Vector3 b = mid + new Vector3(spacing * .5f, .003f, .004f);
            Vector3 leftTarget = Vector3.Lerp(leftHand.position, transform.TransformPoint(a), blend);
            Vector3 rightTarget = Vector3.Lerp(rightHand.position, transform.TransformPoint(b), blend);
            SolveArm(leftUpper, leftFore, leftHand, leftTarget, -1f);
            SolveArm(rightUpper, rightFore, rightHand, rightTarget, 1f);
        }

        // Analytic two-bone solve preserves bone lengths. Only joints are rotated: the skinned mesh,
        // fingers and stage-1..3 paper fringe still follow their original skeleton and materials.
        void SolveArm(Transform upper, Transform fore, Transform hand, Vector3 desiredTarget, float side)
        {
            Vector3 shoulder = upper.position;
            Vector3 originalElbow = fore.position;
            float len1 = Vector3.Distance(shoulder,originalElbow);
            float len2 = Vector3.Distance(originalElbow,hand.position);
            if(len1 < .001f || len2 < .001f) return;
            var delta = desiredTarget - shoulder;
            if(delta.sqrMagnitude < .000001f) return;
            Vector3 dir = delta.normalized;
            float maxReach = len1+len2-.001f;
            float minReach = Mathf.Abs(len1-len2)+.001f;
            if(maxReach <= minReach) return;
            float dist = Mathf.Clamp(delta.magnitude,minReach,maxReach);
            Vector3 target = shoulder + dir * dist;

            // Blend the currently authored elbow plane toward an outward/downward pole.
            // Avoid an inside elbow flip as the wrists approach one another.
            Vector3 pole = Vector3.ProjectOnPlane(originalElbow-shoulder,dir);
            Vector3 preferred = Vector3.ProjectOnPlane(transform.TransformDirection(new Vector3(side*.80f,-.72f,-.18f)),dir);
            Vector3 normalPole = pole.sqrMagnitude > .000001f ? pole.normalized : preferred.normalized;
            if(preferred.sqrMagnitude > .000001f)
            {
                preferred.Normalize();
                Vector3 blended = Vector3.Lerp(normalPole,preferred,.62f * boundWeight);
                if(blended.sqrMagnitude > .000001f) normalPole = blended.normalized;
            }
            if(normalPole.sqrMagnitude < .000001f) normalPole = Vector3.ProjectOnPlane(transform.up,dir).normalized;
            if(normalPole.sqrMagnitude < .000001f) return;
            float projection = (len1*len1 + dist*dist - len2*len2)/(2f*dist);
            float height = Mathf.Sqrt(Mathf.Max(0f,len1*len1-projection*projection));
            Vector3 elbow = shoulder + dir*projection + normalPole*height;

            // Preserve the natural guard fist roll as much as possible; inherit primary flexion
            // through the rig and ease some twist back toward the authored camera-facing pose.
            Quaternion handGuard = hand.rotation;
            Vector3 upperBefore = fore.position-shoulder;
            if(upperBefore.sqrMagnitude > .000001f)
                upper.rotation = Quaternion.FromToRotation(upperBefore,elbow-shoulder) * upper.rotation;
            Vector3 foreBefore = hand.position-fore.position;
            Vector3 foreTarget = target-fore.position;
            if(foreBefore.sqrMagnitude > .000001f && foreTarget.sqrMagnitude > .000001f)
                fore.rotation = Quaternion.FromToRotation(foreBefore,foreTarget) * fore.rotation;
            // The PSX hand bone local +Y points toward its fingertips. In guard, these axes converge.
            // Aim both along near-parallel relaxed directions, slightly outward, preserving authored roll.
            Vector3 fingerDirection=transform.TransformDirection(new Vector3(side*.09f,.46f,.88f)).normalized;
            Quaternion relaxed=Quaternion.FromToRotation(handGuard*Vector3.up,fingerDirection)*handGuard;
            hand.rotation=Quaternion.Slerp(handGuard,relaxed,Mathf.SmoothStep(0,1,boundWeight));
        }

        void FollowWrists()
        {
            if(!rope&&!CreateRope())return;
            Vector3 ld=(leftHand.position-leftFore.position).normalized;
            Vector3 rd=(rightHand.position-rightFore.position).normalized;
            if(ld.sqrMagnitude<.001f||rd.sqrMagnitude<.001f){HideRope();return;}
            // Independent cuffs follow each real wrist. Their axes are not stretched across the gap.
            float wristBack = childSkin ? .017f : .022f;
            Vector3 lc=leftHand.position-ld*wristBack;
            Vector3 rc=rightHand.position-rd*wristBack;
            leftWrap.transform.SetPositionAndRotation(lc,CuffRotation(ld));
            rightWrap.transform.SetPositionAndRotation(rc,CuffRotation(rd));
            Vector3 across=rc-lc;
            float span=across.magnitude;
            if(span<.08f){HideRope();return;}
            across/=span;
            Vector3 axis=Vector3.ProjectOnPlane(ld+rd,across);
            if(axis.sqrMagnitude<.00001f)axis=Vector3.ProjectOnPlane(transform.forward,across);
            if(axis.sqrMagnitude<.00001f){HideRope();return;}
            axis.Normalize();
            if(Vector3.Dot(axis,transform.forward)<0)axis=-axis;
            Vector3 up=Vector3.Cross(axis,across).normalized;
            // The bridge begins on the inner edge of each cuff, not on the knuckles.
            // Only its length changes with movement; the small cuffs remain round.
            bridge.transform.SetPositionAndRotation((lc+rc)*.5f+up*.004f,Quaternion.LookRotation(axis,up));
            bridge.transform.localScale=new Vector3(Mathf.Max(.04f,span-(childSkin ? .045f : .052f))/.108f,1,1);
            if(!rope.activeSelf)rope.SetActive(true);
        }

        Quaternion CuffRotation(Vector3 axis)
        {
            Vector3 up=Vector3.ProjectOnPlane(transform.up,axis);
            if(up.sqrMagnitude<.0001f)up=Vector3.ProjectOnPlane(transform.forward,axis);
            return Quaternion.LookRotation(axis,up.normalized);
        }

        bool CreateRope()
        {
            var g=Game.I;
            Material template=g&&g.kit?g.kit.rope:null;
            if(template)fallbackRopeMaterial=new Material(template);
            else
            {
                Shader shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!shader)shader=Shader.Find("Standard");
                if(!shader)return false;
                fallbackRopeMaterial=new Material(shader);
            }
            var mat=fallbackRopeMaterial;mat.name="Night Wrist Twisted Hemp";mat.hideFlags=HideFlags.DontSave;
            Color hemp=new Color(.60f,.43f,.27f);
            if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",hemp);
            else if(mat.HasProperty("_Color"))mat.SetColor("_Color",hemp);
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.05f);
            if(mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",new Color(.055f,.035f,.018f));
            }
            rope=new GameObject("Night Wrist Binding");rope.layer=gameObject.layer;
            rope.transform.SetParent(transform,false);
            cuffMesh=BuildCuffMesh();bridgeMesh=BuildBridgeMesh();
            leftWrap=RopePart("Left Wrist Cuff",cuffMesh,mat);
            rightWrap=RopePart("Right Wrist Cuff",cuffMesh,mat);
            bridge=RopePart("Crossed Ties",bridgeMesh,mat);
            if (childSkin) {
                leftWrap.transform.localScale = rightWrap.transform.localScale = new Vector3(.90f,.90f,.96f);
            }
            rope.SetActive(false);
            return true;
        }

        GameObject RopePart(string name,Mesh mesh,Material mat)
        {
            var part=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            part.layer=gameObject.layer;part.transform.SetParent(rope.transform,false);
            part.GetComponent<MeshFilter>().sharedMesh=mesh;
            var mr=part.GetComponent<MeshRenderer>();mr.sharedMaterial=mat;
            mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
            return part;
        }

        void HideRope()
        {
            if(rope&&rope.activeSelf)rope.SetActive(false);
        }

        static Mesh BuildCuffMesh()
        {
            var vertices=new List<Vector3>(1800);var tris=new List<int>(7200);
            // Two and a half turns of genuinely round, paired rope strands on one wrist.
            // The diameter is ~58mm while the rope itself is only ~7mm thick.
            const int sections=100;
            var path=new Vector3[sections+1];
            for(int i=0;i<=sections;i++)
            {
                float t=i/(float)sections;float a=t*Mathf.PI*5f;
                path[i]=new Vector3(Mathf.Cos(a)*.029f,Mathf.Sin(a)*.0255f,
                    Mathf.Lerp(-.0105f,.0105f,t)+Mathf.Sin(a*2)*.0005f);
            }
            AddTwistedCord(vertices,tris,path,28);
            return MakeRopeMesh("Single helical hemp cuff",vertices,tris);
        }

        static Mesh BuildBridgeMesh()
        {
            var vertices=new List<Vector3>(1100);var tris=new List<int>(4400);
            // Two short joining cords cross between the inner sides of the tied wrists.
            var a=new Vector3[]{new(-.054f,.005f,-.007f),new(-.032f,.009f,-.005f),
                new(-.011f,.009f,.003f),new(.012f,.009f,.009f),new(.033f,.003f,.005f),new(.054f,-.004f,.006f)};
            var b=new Vector3[]{new(-.054f,-.004f,.007f),new(-.032f,.002f,.006f),
                new(-.010f,.005f,.004f),new(.011f,.015f,-.003f),new(.033f,.009f,-.005f),new(.054f,.005f,-.007f)};
            AddTwistedCord(vertices,tris,Subdivide(a,6),9);
            AddTwistedCord(vertices,tris,Subdivide(b,6),9);
            // Compact knot atop the crossover, no large flat belt in front of the hands.
            var loop=new Vector3[]{new(-.018f,.008f,-.004f),new(-.007f,.023f,-.012f),
                new(.010f,.024f,-.006f),new(.016f,.016f,.008f),new(.004f,.006f,.013f),new(-.012f,.011f,.006f)};
            AddTwistedCord(vertices,tris,Subdivide(loop,4),7);
            AddTwistedCord(vertices,tris,Subdivide(new Vector3[]{new(-.008f,.016f,-.003f),new(-.024f,.009f,-.014f),
                new(-.034f,-.008f,-.019f)},5),4);
            AddTwistedCord(vertices,tris,Subdivide(new Vector3[]{new(.007f,.016f,.004f),new(.024f,.007f,-.009f),
                new(.030f,-.006f,-.017f)},5),4);
            return MakeRopeMesh("Short crossed hemp tie and knot",vertices,tris);
        }

        static Vector3[] Subdivide(Vector3[] path,int steps)
        {
            var list=new List<Vector3>();
            for(int i=0;i<path.Length-1;i++)for(int j=0;j<steps;j++)list.Add(Vector3.Lerp(path[i],path[i+1],j/(float)steps));
            list.Add(path[path.Length-1]);return list.ToArray();
        }

        static void AddTwistedCord(List<Vector3> verts,List<int> tris,Vector3[] center,int turns)
        {
            // Paired raised strands give the cord a visible twisted silhouette even on the low-res view.
            for(int strand=0;strand<2;strand++)
            {
                var pts=new Vector3[center.Length];
                for(int i=0;i<center.Length;i++)
                {
                    Vector3 tangent=(center[Mathf.Min(center.Length-1,i+1)]-center[Mathf.Max(0,i-1)]).normalized;
                    Vector3 n=Vector3.Cross(tangent,Vector3.forward).normalized;
                    if(n.sqrMagnitude<.001f)n=Vector3.Cross(tangent,Vector3.up).normalized;
                    Vector3 bt=Vector3.Cross(tangent,n).normalized;
                    float a=i/(float)(center.Length-1)*Mathf.PI*2*turns+strand*Mathf.PI;
                    pts[i]=center[i]+(n*Mathf.Cos(a)+bt*Mathf.Sin(a))*.00165f;
                }
                AddTube(verts,tris,pts,.0024f,6,false);
            }
        }

        static Mesh MakeRopeMesh(string name,List<Vector3> verts,List<int> tris)
        {
            var mesh=new Mesh{name=name};
            mesh.SetVertices(verts);mesh.SetTriangles(tris,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        // Generate a clean low-sided tube around each polyline. The fixed mesh is
        // built only on first use (no frame allocations and no colliders touching player traces).
        static void AddTube(List<Vector3> verts,List<int> tris,Vector3[] points,float radius,int sides,bool closed)
        {
            int start=verts.Count;
            int n=points.Length;
            for(int i=0;i<n;i++)
            {
                Vector3 prev=closed&&i==0?points[n-2]:points[Mathf.Max(0,i-1)];
                Vector3 next=closed&&i==n-1?points[1]:points[Mathf.Min(n-1,i+1)];
                Vector3 tangent=(next-prev).normalized;
                if(tangent.sqrMagnitude<.000001f)tangent=Vector3.forward;
                Vector3 normal=Vector3.Cross(tangent,Vector3.forward).normalized;
                if(normal.sqrMagnitude<.000001f)normal=Vector3.Cross(tangent,Vector3.up).normalized;
                Vector3 bitangent=Vector3.Cross(tangent,normal).normalized;
                for(int j=0;j<sides;j++)
                {
                    float a=j*Mathf.PI*2f/sides;
                    verts.Add(points[i]+(normal*Mathf.Cos(a)+bitangent*Mathf.Sin(a))*radius);
                }
            }
            for(int i=0;i<n-1;i++)for(int j=0;j<sides;j++)
            {
                int a=start+i*sides+j,b=start+i*sides+(j+1)%sides,c=a+sides,d=b+sides;
                tris.Add(a);tris.Add(b);tris.Add(c);tris.Add(b);tris.Add(d);tris.Add(c);
            }
            if(!closed)
            {
                int cap=verts.Count;verts.Add(points[0]);
                int tail=verts.Count;verts.Add(points[n-1]);
                for(int j=0;j<sides;j++)
                {
                    int a=start+j,b=start+(j+1)%sides;
                    tris.Add(cap);tris.Add(b);tris.Add(a);
                    a+=sides*(n-1);b+=sides*(n-1);
                    tris.Add(tail);tris.Add(a);tris.Add(b);
                }
            }
        }

        void OnDestroy()
        {
            if(cuffMesh)Destroy(cuffMesh);
            if(bridgeMesh)Destroy(bridgeMesh);
            if(fallbackRopeMaterial)Destroy(fallbackRopeMaterial);
        }
    }
}

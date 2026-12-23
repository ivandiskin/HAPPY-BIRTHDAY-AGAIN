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
        [Range(0.065f,0.15f)] public float nightWristSpacing = 0.112f;
        [Range(1f,8f)] public float bindTransitionSpeed = 3.4f;

        float idleClock, bobClock, boundWeight;
        GameObject cachedRig, rope;
        Mesh ropeMesh;
        Material fallbackRopeMaterial;
        Transform leftUpper, leftFore, leftHand, rightUpper, rightFore, rightHand;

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
            float visibility, bool moving, float dt)
        {
            if (!IsReady) { HideRope(); return; }
            bool night = Game.I && Game.I.Phase == Phase.Night;
            if (visibility <= 0.01f)
            {
                rig.SetActive(false);
                boundWeight = 0f;
                HideRope();
                return;
            }
            if (!rig.activeSelf) rig.SetActive(true);

            idleClock += dt;
            bobClock += dt * (moving ? 9f : 1.6f);
            boundWeight = Mathf.MoveTowards(boundWeight, night ? 1f : 0f, Mathf.Max(0, dt) * bindTransitionSpeed);
            bool punching = !night && activeSide >= 0 && attackPhase < 1f;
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

            // A late visual override of the original guard pose moves the *actual* wrist bones.
            // Sampling the guard/jabs every frame restores the unmodified authored rig in daylight.
            if (boundWeight > .001f && !punching && FindArmBones())
            {
                ApplyBindingPose();
                if (night && boundWeight > .74f) FollowWrists();
                else HideRope();
            }
            else HideRope();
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
            float spacing = Mathf.Max(.112f, nightWristSpacing);
            Vector3 a = mid + new Vector3(-spacing * .5f, -.004f, 0f);
            Vector3 b = mid + new Vector3(spacing * .5f, .004f, .006f);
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
            hand.rotation = Quaternion.Slerp(hand.rotation,handGuard,.88f*boundWeight);
        }

        void FollowWrists()
        {
            if(!rope && !CreateRope()) return;
            Transform l=leftHand,r=rightHand;
            Vector3 across=r.position-l.position;
            float span=across.magnitude;
            if(span < .015f){HideRope();return;}
            across/=span;
            Vector3 lDir=(l.position-leftFore.position).normalized;
            Vector3 rDir=(r.position-rightFore.position).normalized;
            Vector3 axis=Vector3.ProjectOnPlane(lDir+rDir,across);
            if(axis.sqrMagnitude<.000001f)axis=Vector3.ProjectOnPlane(transform.forward,across);
            if(axis.sqrMagnitude<.000001f){HideRope();return;}
            axis.Normalize();
            if(Vector3.Dot(axis,transform.forward)<0)axis=-axis;
            Vector3 up=Vector3.Cross(axis,across).normalized;
            if(up.sqrMagnitude<.000001f){HideRope();return;}
            Vector3 center=(l.position+r.position)*.5f;
            // Wrap behind the fist joints, round both wrists rather than around the knuckles.
            center-=axis*.021f;
            rope.transform.SetPositionAndRotation(center,Quaternion.LookRotation(axis,up));
            // Width follows the actual wrist separation even if the IK distance is reach-limited.
            rope.transform.localScale=new Vector3((span*.5f+.044f)/.092f,1f,1f);
            if(!rope.activeSelf)rope.SetActive(true);
        }

        bool CreateRope()
        {
            var g=Game.I;
            Material mat=g&&g.kit ? g.kit.rope : null;
            if(!mat)
            {
                Shader shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!shader)shader=Shader.Find("Standard");
                if(!shader)return false;
                fallbackRopeMaterial=new Material(shader){name="Night Wrist Hemp"};
                fallbackRopeMaterial.color=new Color(.86f,.71f,.49f);
                mat=fallbackRopeMaterial;
            }
            // A dedicated hemp tint keeps the wraps readable in the dark without lighting the yard.
            if (mat != fallbackRopeMaterial)
            {
                fallbackRopeMaterial = new Material(mat) { name="Night Wrist Hemp", hideFlags=HideFlags.DontSave };
                mat = fallbackRopeMaterial;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(.67f,.49f,.30f));
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",new Color(.045f,.030f,.016f));
            }
            rope=new GameObject("Night Wrist Binding",typeof(MeshFilter),typeof(MeshRenderer));
            rope.layer=gameObject.layer;
            rope.transform.SetParent(transform,false);
            ropeMesh=BuildRopeMesh();
            rope.GetComponent<MeshFilter>().sharedMesh=ropeMesh;
            var mr=rope.GetComponent<MeshRenderer>();
            mr.sharedMaterial=mat;
            mr.shadowCastingMode=ShadowCastingMode.Off;
            mr.receiveShadows=false;
            rope.SetActive(false);
            return true;
        }

        void HideRope()
        {
            if(rope&&rope.activeSelf)rope.SetActive(false);
        }

        static Mesh BuildRopeMesh()
        {
            var verts=new List<Vector3>(530);
            var triangles=new List<int>(2500);
            // Three chunky elliptical turns encircle the two wrists together.
            const int count=24;
            for(int turn=-1;turn<=1;turn++)
            {
                var ring=new Vector3[count+1];
                for(int i=0;i<=count;i++)
                {
                    float a=Mathf.PI*2f*i/count;
                    float uneven=Mathf.Sin(a*3f+turn*.6f)*.0012f;
                    ring[i]=new Vector3(Mathf.Cos(a)*(.092f+uneven),Mathf.Sin(a)*(.042f+uneven),
                        turn*.0145f+Mathf.Sin(a)*.0020f);
                }
                AddTube(verts,triangles,ring,.0070f,6,true);
            }
            // A raised overhand knot faces the player, with crossed loops and dangling ends.
            AddTube(verts,triangles,new[]{
                new Vector3(-.022f,.043f,-.017f),new Vector3(-.008f,.058f,-.027f),
                new Vector3(.013f,.060f,-.028f),new Vector3(.026f,.045f,-.022f),
                new Vector3(.012f,.027f,-.031f),new Vector3(-.008f,.032f,-.028f),
                new Vector3(-.022f,.043f,-.017f)},.009f,7,true);
            AddTube(verts,triangles,new[]{
                new Vector3(.016f,.046f,-.034f),new Vector3(-.006f,.047f,-.039f),
                new Vector3(-.031f,.036f,-.035f),new Vector3(-.048f,.007f,-.030f),
                new Vector3(-.055f,-.013f,-.024f)},.0068f,6,false);
            AddTube(verts,triangles,new[]{
                new Vector3(-.008f,.048f,-.035f),new Vector3(.014f,.040f,-.042f),
                new Vector3(.039f,.024f,-.037f),new Vector3(.057f,-.007f,-.026f),
                new Vector3(.064f,-.028f,-.017f)},.0068f,6,false);
            var mesh=new Mesh{name="Low-poly tied wrist rope"};
            mesh.SetVertices(verts);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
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
            if(ropeMesh)Destroy(ropeMesh);
            if(fallbackRopeMaterial)Destroy(fallbackRopeMaterial);
        }
    }
}

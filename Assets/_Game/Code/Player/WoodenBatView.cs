using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HBA
{
    /// <summary>The exact Blender-authored motion samples and FBX model, loaded only when unlocked.
    /// The pose is camera-relative. Fists continues to own damage, cooldown and hit detection.</summary>
    public sealed class WoodenBatView : MonoBehaviour
    {
        [Serializable] public sealed class Motion
        {
            public float duration, contact;
            public Frame[] frames;
        }
        [Serializable] public struct Frame
        {
            public float px,py,pz,dx,dy,dz,sx,sy,sz,flex;
            public Vector3 P=>new Vector3(px,py,pz);
            public Vector3 D=>new Vector3(dx,dy,dz);
            public Vector3 S=>new Vector3(sx,sy,sz);
        }
        public struct Pose
        {
            public Vector3 grip,axis,side;
            public float flex;
        }
        Motion motion;
        Transform model;
        Material wood, trailMaterial;
        SkinnedMeshRenderer[] flexRenderers;
        int[] leftShape,rightShape;
        TrailRenderer trail;
        bool attempted;
        public bool Ready=>motion!=null&&motion.frames!=null&&motion.frames.Length>1&&model;

        public bool Load()
        {
            if(attempted)return Ready;attempted=true;
            var prefab=Resources.Load<GameObject>("HBA/WoodenBat");
            var data=Resources.Load<TextAsset>("HBA/WoodenBatMotion");
            if(!prefab||!data)return false;
            motion=JsonUtility.FromJson<Motion>(data.text);
            if(motion==null||motion.frames==null||motion.frames.Length<2)return false;
            model=Instantiate(prefab,transform,false).transform;
            model.name="Blender Wooden Bat";
            foreach(var a in model.GetComponentsInChildren<Animator>(true))a.enabled=false;
            foreach(var c in model.GetComponentsInChildren<Collider>(true))c.enabled=false;
            foreach(var t in model.GetComponentsInChildren<Transform>(true))t.gameObject.layer=gameObject.layer;

            // FBX exporters differ on root axis and unit scale. Detect the long axis of the imported
            // mesh instead of silently relying on the importer. The longest side leads to the barrel.
            var bounds=new Bounds(Vector3.zero,Vector3.zero);bool have=false;
            void AddBounds(Transform t,Bounds b)
            {
                for(int k=0;k<8;k++)
                {
                    Vector3 c=b.center+Vector3.Scale(b.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1));
                    c=transform.InverseTransformPoint(t.TransformPoint(c));
                    if(!have){bounds=new Bounds(c,Vector3.zero);have=true;}else bounds.Encapsulate(c);
                }
            }
            foreach(var f in model.GetComponentsInChildren<MeshFilter>(true))if(f.sharedMesh)AddBounds(f.transform,f.sharedMesh.bounds);
            foreach(var sk in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))if(sk.sharedMesh)AddBounds(sk.transform,sk.sharedMesh.bounds);
            if(!have){Destroy(model.gameObject);model=null;return false;}
            Vector3 z=bounds.size;
            int idx=z.x>z.y?(z.x>z.z?0:2):(z.y>z.z?1:2);
            float length=z[idx];
            if(length<.00001f){Destroy(model.gameObject);model=null;return false;}
            Vector3 aAxis=Vector3.zero;aAxis[idx]=Mathf.Abs(bounds.min[idx])>Mathf.Abs(bounds.max[idx])?-1f:1f;
            float min=Vector3.Dot(bounds.center,aAxis)-length*.5f;
            // A point 7.5cm from the bottom is the origin of the grip in the Blender model.
            Vector3 gripCenter=bounds.center-Vector3.Dot(bounds.center,aAxis)*aAxis+aAxis*(min+length*(.075f/.638f));
            Quaternion normalize=Quaternion.FromToRotation(aAxis,Vector3.up);
            float factor=.638f/length;
            model.localRotation=normalize*model.localRotation;model.localScale*=factor;
            model.localPosition=normalize*(model.localPosition-gripCenter)*factor;

            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)shader=Shader.Find("Standard");
            if(shader)
            {
                wood=new Material(shader){name="PSX Wooden Bat"};
                var texture=Resources.Load<Texture2D>("HBA/WoodenBatWood");
                if(wood.HasProperty("_BaseColor"))wood.SetColor("_BaseColor",texture?Color.white:new Color(.68f,.39f,.16f));
                else wood.color=texture?Color.white:new Color(.68f,.39f,.16f);
                if(texture){texture.filterMode=FilterMode.Point;if(wood.HasProperty("_BaseMap"))wood.SetTexture("_BaseMap",texture);else wood.mainTexture=texture;}
                if(wood.HasProperty("_Smoothness"))wood.SetFloat("_Smoothness",.07f);
                if(wood.HasProperty("_Metallic"))wood.SetFloat("_Metallic",0);
            }
            foreach(var mr in model.GetComponentsInChildren<Renderer>(true))
            {
                mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
                if(wood){var materials=mr.sharedMaterials;for(int i=0;i<materials.Length;i++)materials[i]=wood;mr.sharedMaterials=materials;}
            }
            flexRenderers=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            leftShape=new int[flexRenderers.Length];rightShape=new int[flexRenderers.Length];
            for(int i=0;i<flexRenderers.Length;i++)
            {
                var r=flexRenderers[i];r.updateWhenOffscreen=true;leftShape[i]=rightShape[i]=-1;
                if(!r.sharedMesh)continue;
                for(int k=0;k<r.sharedMesh.blendShapeCount;k++)
                {
                    string name=r.sharedMesh.GetBlendShapeName(k);
                    if(name.EndsWith("FlexLeft",StringComparison.Ordinal))leftShape[i]=k;
                    if(name.EndsWith("FlexRight",StringComparison.Ordinal))rightShape[i]=k;
                }
            }
            var tip=new GameObject("Warm Swing Trace");tip.layer=gameObject.layer;tip.transform.SetParent(transform,false);
            tip.transform.localPosition=new Vector3(0,.535f,0);
            trail=tip.AddComponent<TrailRenderer>();
            trail.time=.1f;trail.minVertexDistance=.02f;trail.startWidth=.075f;trail.endWidth=.005f;
            trail.numCapVertices=2;trail.numCornerVertices=2;trail.emitting=false;
            trail.startColor=new Color(1,.92f,.75f,.42f);trail.endColor=new Color(1,.88f,.67f,0);
            var ts=Shader.Find("Sprites/Default");if(ts){trailMaterial=new Material(ts);trail.sharedMaterial=trailMaterial;}
            else trail.enabled=false;
            model.gameObject.SetActive(false);
            return Ready;
        }

        public Pose Sample(float attackPhase,float outTime,float backTime)
        {
            float normalized=0f;
            if(attackPhase<1f)
            {
                float elapsed=attackPhase*(outTime+backTime);
                normalized=elapsed<outTime
                    ? Mathf.Lerp(0,motion.contact,Mathf.Clamp01(elapsed/Mathf.Max(.001f,outTime)))
                    : Mathf.Lerp(motion.contact,1,Mathf.Clamp01((elapsed-outTime)/Mathf.Max(.001f,backTime)));
            }
            float index=normalized*(motion.frames.Length-1);
            int i=Mathf.Clamp(Mathf.FloorToInt(index),0,motion.frames.Length-1);
            int j=Mathf.Min(i+1,motion.frames.Length-1);float k=index-i;
            var a=motion.frames[i];var b=motion.frames[j];
            return new Pose{grip=Vector3.Lerp(a.P,b.P,k),axis=Vector3.Slerp(a.D,b.D,k).normalized,
                side=Vector3.Slerp(a.S,b.S,k).normalized,flex=Mathf.Lerp(a.flex,b.flex,k)};
        }

        public void Show(Transform wrist,Vector3 localGrip,Vector3 worldAxis,Vector3 worldSide,float flex,bool swinging)
        {
            if(!Ready)return;
            Vector3 up=worldAxis.normalized;
            Vector3 side=Vector3.ProjectOnPlane(worldSide,up).normalized;
            if(side.sqrMagnitude<.001f)side=Vector3.ProjectOnPlane(Vector3.right,up).normalized;
            Vector3 forward=Vector3.Cross(side,up).normalized;
            // Root +Y is the bat length and +X is the bend direction authored in Blender.
            // The mesh must follow the actual animated bone, including any late
            // animator/skin update after the visual pose is sampled. Cancel the
            // imported centimetre rig's uniform scale so weapon length is unchanged.
            if(transform.parent!=wrist)transform.SetParent(wrist,false);
            Vector3 boneScale=wrist.lossyScale;
            transform.localScale=new Vector3(1f/Mathf.Max(.0001f,Mathf.Abs(boneScale.x)),
                1f/Mathf.Max(.0001f,Mathf.Abs(boneScale.y)),1f/Mathf.Max(.0001f,Mathf.Abs(boneScale.z)));
            transform.SetLocalPositionAndRotation(localGrip,
                Quaternion.Inverse(wrist.rotation)*Quaternion.LookRotation(forward,up));
            if(!model.gameObject.activeSelf)model.gameObject.SetActive(true);
            for(int i=0;i<flexRenderers.Length;i++)
            {
                if(leftShape[i]>=0)flexRenderers[i].SetBlendShapeWeight(leftShape[i],Mathf.Max(-flex,0)*100);
                if(rightShape[i]>=0)flexRenderers[i].SetBlendShapeWeight(rightShape[i],Mathf.Max(flex,0)*100);
            }
            if(trail)
            {
                trail.transform.localPosition=new Vector3(flex*.032f,.535f,0);
                if(swinging&&!trail.emitting)trail.Clear();
                trail.emitting=swinging;
            }
        }

        public void Hide()
        {
            if(model&&model.gameObject.activeSelf)model.gameObject.SetActive(false);
            if(trail){trail.emitting=false;trail.Clear();}
        }
        void OnDestroy(){if(wood)Destroy(wood);if(trailMaterial)Destroy(trailMaterial);}
    }
}

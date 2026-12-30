using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HBA
{
    /// <summary>Бита в руке: модель и ключевые позы удара в координатах камеры, загружаются только после находки.
    /// Урон, перезарядка и попадания остаются за Fists.</summary>
    public sealed class WoodenBatView : MonoBehaviour
    {
        /// <summary>Поза руки с битой: точка хвата, куда идёт предплечье (локоть → кисть), куда смотрят пальцы и бита.</summary>
        public struct Pose
        {
            public Vector3 grip,forearm,shaft,fingers;
            public float flex;
        }
        sealed class Key
        {
            public readonly float t,flex;
            public readonly Vector3 grip,forearm;
            public Quaternion hand;
            /// <param name="palm">куда смотрит ладонь</param>
            public Key(float t,Vector3 grip,Vector3 forearm,Vector3 shaft,Vector3 palm,float flex)
            {
                this.t=t;this.grip=grip;this.forearm=forearm.normalized;this.flex=flex;
                hand=Quaternion.LookRotation(shaft,Vector3.Cross(shaft,palm));
            }
        }
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        /// <summary>Доля удара, на которой бита касается цели.</summary>
        const float Contact=.36f;
        // Замах за плечо → хлёсткий мах справа налево вниз → рука уходит под кадр → снизу поднимается в покой.
        static Key[] keys=
        {
            new Key(0f,  V(.27f,-.24f,.45f), V(-.25f,.30f,.92f), V(-.15f,.93f,.33f), V(-.76f,-.05f,-.19f),0f),
            new Key(.17f,V(.36f,-.14f,.40f), V(.02f,.62f,.78f),  V(.52f,.74f,-.40f), V(-.82f,.45f,-.30f), -.10f),
            new Key(.27f,V(.28f,-.19f,.47f), V(-.45f,.38f,.80f), V(.28f,.70f,.65f),  V(-.36f,.50f,-.41f), -.35f),
            new Key(Contact,V(.10f,-.225f,.51f),V(-.72f,.42f,.55f),V(-.24f,.43f,.87f), V(-.05f,.92f,-.34f), -.25f),
            new Key(.45f,V(-.10f,-.36f,.45f),V(-.72f,.40f,.56f), V(-.84f,-.08f,.53f),V(.05f,.98f,.18f),   .30f),
            new Key(.58f,V(-.02f,-.54f,.38f),V(-.45f,.55f,.70f), V(-.66f,.25f,.70f), V(-.25f,.85f,-.40f), .08f),
            new Key(.74f,V(.21f,-.42f,.41f), V(-.28f,.48f,.83f), V(-.32f,.80f,.50f), V(-.72f,.25f,-.60f), -.06f),
            new Key(.90f,V(.278f,-.232f,.448f),V(-.24f,.31f,.92f),V(-.12f,.94f,.31f),V(-.76f,-.03f,-.21f),0f),
            new Key(1f,  V(.27f,-.24f,.45f), V(-.25f,.30f,.92f), V(-.15f,.93f,.33f), V(-.76f,-.05f,-.19f),0f),
        };
        Transform model;
        Material wood, trailMaterial;
        SkinnedMeshRenderer[] flexRenderers;
        int[] leftShape,rightShape;
        TrailRenderer trail;
        bool attempted;
        public bool Ready=>model;

        public bool Load()
        {
            if(attempted)return Ready;attempted=true;
            var prefab=Resources.Load<GameObject>("HBA/WoodenBat");
            if(!prefab)return false;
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
                if(texture){if(wood.HasProperty("_BaseMap"))wood.SetTexture("_BaseMap",texture);else wood.mainTexture=texture;}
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
            float t=0f;
            if(attackPhase<1f)
            {
                float elapsed=attackPhase*(outTime+backTime);
                t=elapsed<outTime
                    ? Mathf.Lerp(0,Contact,Mathf.Clamp01(elapsed/Mathf.Max(.001f,outTime)))
                    : Mathf.Lerp(Contact,1,Mathf.Clamp01((elapsed-outTime)/Mathf.Max(.001f,backTime)));
            }
            int n=keys.Length,i=0;
            while(i<n-2&&t>=keys[i+1].t)i++;
            Key a=keys[i],b=keys[i+1],before=keys[Mathf.Max(0,i-1)],after=keys[Mathf.Min(n-1,i+2)];
            float k=(t-a.t)/(b.t-a.t),span=b.t-a.t;
            // Наклоны по соседним ключам; в покое и на концах скорость нулевая.
            float ma=i==0?0f:span/(b.t-before.t),mb=i==n-2?0f:span/(after.t-a.t);
            float k2=k*k,k3=k2*k;
            float h0=2*k3-3*k2+1,h1=k3-2*k2+k,h2=3*k2-2*k3,h3=k3-k2;
            // Вес каждого из четырёх ключей.
            float wBefore=-h1*ma,wa=h0-h3*mb,wb=h2+h1*ma,wAfter=h3*mb;
            Vector4 qa=Q(a.hand),q=qa*wa+Near(b.hand,qa)*wb+Near(before.hand,qa)*wBefore+Near(after.hand,qa)*wAfter;
            q.Normalize();
            var hand=new Quaternion(q.x,q.y,q.z,q.w);
            return new Pose
            {
                grip=a.grip*wa+b.grip*wb+before.grip*wBefore+after.grip*wAfter,
                forearm=(a.forearm*wa+b.forearm*wb+before.forearm*wBefore+after.forearm*wAfter).normalized,
                shaft=hand*Vector3.forward,fingers=hand*Vector3.up,
                flex=Mathf.Lerp(a.flex,b.flex,k)
            };
        }
        static Vector4 Q(Quaternion q)=>new Vector4(q.x,q.y,q.z,q.w);
        static Vector4 Near(Quaternion q,Vector4 to){var v=Q(q);return Vector4.Dot(v,to)<0f?-v:v;}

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

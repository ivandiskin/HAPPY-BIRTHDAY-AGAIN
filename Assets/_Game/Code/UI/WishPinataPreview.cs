using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>A render-only diorama. No copy of Pinata, Candy, game scripts or rigidbodies is instantiated.</summary>
    sealed class WishPinataPreview : MonoBehaviour
    {
        const int Layer = 30, MaxZones = 16;
        const float ModelHeight = 2.76f;
        static readonly Vector3 Origin = new Vector3(0, 6000, 0);
        static readonly Color[] Palette = {
            new Color(.98f,.72f,.22f), new Color(.98f,.42f,.46f), new Color(.94f,.36f,.71f),
            new Color(.33f,.78f,.94f), new Color(.46f,.85f,.47f), new Color(.70f,.49f,.98f)
        };
        sealed class Charm
        {
            public WishData wish;
            public Transform root;
            public Material mat;
            public MeshRenderer renderer;
            public Vector3 anchor, normal;
            public float size, actual, goal, bounce, scale = 1;
            public Color color;
            public bool visible;
        }
        struct Sample
        {
            public Vector3 p,n;
            public Vector2 uv;
        }
        readonly List<Charm> _charms = new();
        readonly List<Material> _materials = new();
        readonly List<Material> _paper = new();
        readonly Vector4[] _zones = new Vector4[MaxZones];
        Game _game;
        RawImage _image;
        Camera _camera;
        RenderTexture _rt;
        Transform _turn, _mesh, _wall;
        LineRenderer _thread;
        MeshCollider _surface;
        Material _mural;
        Bounds _bounds;
        Shader _shader;
        bool _longX, _open, _drag;
        float _yaw, _targetYaw, _pitch, _targetPitch, _baseYaw;
        float _zoom=1f, _targetZoom=1f;
        WishData _selected;
        Action<WishData> _select;
        Func<WishData, WishScreen.NodeState> _state;
        int _stage;
        int _lastWidth, _lastHeight;
        public static WishPinataPreview Create(Game game, RawImage image, Action<WishData> select, Func<WishData, WishScreen.NodeState> state)
        {
            if (!game || !game.kit || !game.kit.llama || !game.kit.llama.whole || !game.kit.wishMural) return null;
            var source = game.kit.llama.whole.GetComponentInChildren<MeshFilter>(true);
            if (!source || !source.sharedMesh || !source.GetComponent<MeshRenderer>()) return null;
            var shader = Resources.Load<Shader>("WishPinataPreview");
            if (!shader || !shader.isSupported) return null;
            var root = new GameObject("Wish diorama (isolated)");
            root.transform.position = Origin;
            var p = root.AddComponent<WishPinataPreview>();
            p._game=game; p._image=image; p._select=select; p._state=state; p._shader=shader;
            try { p.Build(source); return p; }
            catch (Exception e) { Debug.LogWarning("[HBA] Wish preview unavailable: "+e.Message); Destroy(root); return null; }
        }
        GameObject Part(string name,Transform parent)
        {
            var go=new GameObject(name); go.layer=Layer; go.transform.SetParent(parent,false); return go;
        }
        Material Make(string name,Material from=null)
        {
            var m=new Material(_shader){name=name,hideFlags=HideFlags.DontSave}; _materials.Add(m);
            if (from)
            {
                if(from.HasProperty("_BaseColor")) m.SetColor("_BaseColor",from.GetColor("_BaseColor"));
                else if(from.HasProperty("_Color")) m.SetColor("_BaseColor",from.GetColor("_Color"));
                if(from.HasProperty("_BaseMap") && from.GetTexture("_BaseMap"))
                {
                    m.SetTexture("_BaseMap",from.GetTexture("_BaseMap"));
                    m.SetTextureScale("_BaseMap",from.GetTextureScale("_BaseMap"));m.SetTextureOffset("_BaseMap",from.GetTextureOffset("_BaseMap"));
                }
                else if(from.HasProperty("_MainTex") && from.GetTexture("_MainTex")) m.SetTexture("_BaseMap",from.GetTexture("_MainTex"));
            }
            return m;
        }
        void Build(MeshFilter source)
        {
            _turn=Part("Orbit pivot",transform).transform; _turn.localPosition=new Vector3(0,.35f,0);
            _bounds=source.sharedMesh.bounds;
            _longX=_bounds.size.x>=_bounds.size.z;
            _baseYaw=_longX?0:90;
            _mesh=Part("Intact paper model",_turn).transform;
            float k=ModelHeight/Mathf.Max(.001f,_bounds.size.y);
            _mesh.localScale=Vector3.one*k; _mesh.localPosition=-_bounds.center*k;
            _mesh.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            var art=_mesh.gameObject.AddComponent<MeshRenderer>(); art.shadowCastingMode=ShadowCastingMode.Off;art.receiveShadows=false;
            var originals=source.GetComponent<MeshRenderer>().sharedMaterials;
            var mats=new Material[originals.Length];
            for(int i=0;i<mats.Length;i++)
            {
                mats[i]=Make("Wish paper "+i,originals[i]); mats[i].SetFloat("_Mode",1);
                mats[i].SetVector("_BoundsCenter",_bounds.center);
                mats[i].SetVector("_BoundsInvSize",new Vector4(1/Mathf.Max(.001f,_bounds.size.x),1/Mathf.Max(.001f,_bounds.size.y),1/Mathf.Max(.001f,_bounds.size.z),0));
                _paper.Add(mats[i]);
            }
            art.sharedMaterials=mats;
            // This static collider is only used for sampling the paper and rejecting occluded charms.
            _surface=_mesh.gameObject.AddComponent<MeshCollider>();_surface.sharedMesh=source.sharedMesh;
            Physics.SyncTransforms();
            BuildCharms();
            // The paper model hangs from an unobtrusive thread which does not rotate with the body.
            var rope=Part("Thread",transform).AddComponent<LineRenderer>();
            _thread=rope;rope.useWorldSpace=false;rope.positionCount=2;
            UpdateThread();
            rope.startWidth=.012f;rope.endWidth=.012f;rope.numCapVertices=2;
            var ropeMat=Make("Wish thread");ropeMat.SetColor("_BaseColor",new Color(.8f,.70f,.55f));rope.sharedMaterial=ropeMat;
            var wall=GameObject.CreatePrimitive(PrimitiveType.Quad);wall.name="Actual painted yard wall";wall.layer=Layer;
            wall.transform.SetParent(transform,false);Destroy(wall.GetComponent<Collider>());
            _wall=wall.transform;_wall.localPosition=new Vector3(0,0,3.4f);
            _mural=Make("Painted wall");_mural.SetFloat("_Mode",2);_mural.SetTexture("_BaseMap",_game.kit.wishMural);wall.GetComponent<MeshRenderer>().sharedMaterial=_mural;
            _camera=Part("Wish camera",transform).AddComponent<Camera>();
            _camera.enabled=false;_camera.transform.localPosition=new Vector3(0,0,-7);_camera.transform.localRotation=Quaternion.identity;
            _camera.orthographic=true;_camera.orthographicSize=2.25f;_camera.nearClipPlane=.1f;_camera.farClipPlane=20;
            _camera.clearFlags=CameraClearFlags.SolidColor;_camera.backgroundColor=new Color(.19f,.25f,.41f);
            _camera.cullingMask=1<<Layer;_camera.useOcclusionCulling=false;_camera.allowHDR=false;_camera.allowMSAA=true;
            _camera.depth=-20;
            var data=_camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=false;data.renderShadows=false;
            // Both quality pipelines have renderer 1 reserved for this clean, forward-only preview.
            if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset && asset.rendererDataList.Length>1) data.SetRenderer(1);
            _yaw=_targetYaw=_baseYaw+9;_pitch=_targetPitch=0;
            _turn.localRotation=Quaternion.Euler(0,_yaw,0);UpdateThread();
            ApplyZones(true);
            gameObject.SetActive(false);
        }
        // Sample the real fringe mesh from either flank. Farthest-point separation gives real, non-overlapping placements.
        List<Sample> FindSamples(int side)
        {
            var samples=new List<Sample>();
            Vector3 lateral=_longX?Vector3.right:Vector3.forward;
            Vector3 outward=(_longX?Vector3.forward:Vector3.right)*side;
            float width=_longX?_bounds.size.x:_bounds.size.z, depth=_longX?_bounds.size.z:_bounds.size.x;
            for(int yi=0;yi<17;yi++) for(int xi=0;xi<19;xi++)
            {
                float u=Mathf.Lerp(-.46f,.46f,xi/18f),v=Mathf.Lerp(-.38f,.31f,yi/16f);
                Vector3 local=_bounds.center+lateral*(u*width)+Vector3.up*(v*_bounds.size.y)+outward*(depth*1.9f);
                Vector3 direction=_mesh.TransformDirection(-outward);
                if(!_surface.Raycast(new Ray(_mesh.TransformPoint(local),direction),out RaycastHit hit,10f))continue;
                Vector3 n=_mesh.InverseTransformDirection(hit.normal).normalized;
                // Avoid tiny edges and the thin, rear-facing sides of fringe strips.
                if(Vector3.Dot(n,outward)<.28f)continue;
                Vector3 point=_mesh.InverseTransformPoint(hit.point);
                // The two built-in suspension ropes run down the model centreline. Never attach a wish to them.
                if(Vector3.Dot(point-_bounds.center,outward)<depth*.095f)continue;
                samples.Add(new Sample{p=point,n=n,uv=new Vector2(u,v)});
            }
            return samples;
        }
        Sample Pick(List<Sample> samples,List<Sample> used,Vector2 preferred,int side)
        {
            int best=-1;float score=-10000;
            for(int i=0;i<samples.Count;i++)
            {
                float min=1;
                foreach(var s in used)min=Mathf.Min(min,Vector2.Distance(s.uv,samples[i].uv));
                float q=-Vector2.Distance(preferred,samples[i].uv)*.65f+Mathf.Min(.27f,min);
                if(min<.16f)q-=1.1f;
                if(q>score){score=q;best=i;}
            }
            if(best>=0){var result=samples[best];samples.RemoveAt(best);used.Add(result);return result;}
            // If the imported collider lacks a readable surface, fall back to the body bounds.
            Vector3 lat=_longX?Vector3.right:Vector3.forward, nrm=(_longX?Vector3.forward:Vector3.right)*side;
            float width=_longX?_bounds.size.x:_bounds.size.z,dep=_longX?_bounds.size.z:_bounds.size.x;
            return new Sample{p=_bounds.center+lat*(preferred.x*width)+Vector3.up*(preferred.y*_bounds.size.y)+nrm*(.40f*dep),n=nrm,uv=preferred};
        }
        void BuildCharms()
        {
            // First four root wishes on the starting flank; deeper wishes arranged on both flanks.
            WishKind[] order={WishKind.Candle,WishKind.Strength,WishKind.Reward,WishKind.Reach,WishKind.YardRight,WishKind.Speed,WishKind.GoldWrap,WishKind.Wax,
              WishKind.Heavy,WishKind.Counter,WishKind.SleepMask,WishKind.Arch,WishKind.ExtraTime,WishKind.Respawn,WishKind.Festive,WishKind.LastWish};
            Vector2[] layout={new(0,-.01f),new(-.25f,.01f),new(.27f,.015f),new(.02f,-.20f),new(-.27f,-.32f),new(.29f,-.31f),new(-.30f,.24f),new(.22f,.15f)};
            // Camera is on -Z. With +90 yaw, local +X points toward it.
            int front=_longX?-1:1;
            List<Sample> a=FindSamples(front),b=FindSamples(-front),ua=new(),ub=new();
            for(int i=0;i<order.Length;i++)
            {
                WishData wish=Array.Find(_game.wishes,w=>w && w.kind==order[i]); if(!wish)continue;
                bool face=i<8;int side=face?front:-front;
                Sample sample=Pick(face?a:b,face?ua:ub,layout[i%8],side);
                Transform root=Part("Candy wish: "+wish.kind,_turn).transform;
                Vector3 anchor=_turn.InverseTransformPoint(_mesh.TransformPoint(sample.p));
                Vector3 outward=_turn.InverseTransformDirection(_mesh.TransformDirection(sample.n)).normalized;
                // A candy is pinned into the fringe by its flat back, and is not a pickup.
                root.localPosition=anchor+outward*.055f;
                root.localRotation=Quaternion.FromToRotation(Vector3.back,outward)*Quaternion.Euler(0,0,(i%3-1)*13);
                int variant=i==0?5:(i+1)%CandyVisual.NormalCount;
                var candy=CandyVisual.CreatePreview(root,variant);if(!candy)continue;
                var render=candy.GetComponent<MeshRenderer>();var mesh=candy.GetComponent<MeshFilter>().sharedMesh;
                if(!mesh || !render)continue;
                // Strip the pickup halo; this preview has its own material and colour states.
                foreach(Transform child in candy.transform)child.gameObject.SetActive(false);
                float desired=i==0?.43f:wish.maxLevel<=1?.36f:.33f;
                float size=desired/Mathf.Max(.001f,Mathf.Max(mesh.bounds.size.x,Mathf.Max(mesh.bounds.size.y,mesh.bounds.size.z)));
                candy.transform.localScale=Vector3.one*size;
                candy.transform.localPosition=-mesh.bounds.center*size;
                var mat=Make("Candy jewel "+wish.kind,render.sharedMaterial);mat.SetFloat("_Mode",0);render.sharedMaterial=mat;
                // A clicked charm is picked using its visible projected mesh bounds; no extra scene colliders.
                var c=new Charm{wish=wish,root=root,renderer=render,mat=mat,anchor=sample.p,normal=outward,size=desired,color=Palette[i%Palette.Length],visible=true};
                _charms.Add(c);
            }
            if(_charms.Count==0)throw new InvalidOperationException("No wish charms");
            _surface.enabled=false; // re-enabled only while preview is open
        }
        public void Open(WishData selection,int stage)
        {
            _open=true;_selected=selection;_stage=stage;gameObject.SetActive(true);_surface.enabled=true;
            _yaw=_targetYaw=_baseYaw+9;_pitch=_targetPitch=0;_drag=false; _zoom=_targetZoom=1;
            _turn.localScale=Vector3.one; _turn.localPosition=new Vector3(0,.35f,0);
            var initial=_charms.Find(c=>c.wish==selection);
            if(initial!=null && Vector3.Dot(Quaternion.Euler(0,_yaw,0)*initial.normal,Vector3.back)<-.1f)_yaw=_targetYaw=_yaw+180;
            _turn.localRotation=Quaternion.Euler(0,_yaw,0);UpdateThread();
            SizeTarget();_camera.enabled=true;Refresh(selection,stage,true);
        }
        public void Hide()
        {
            _open=false;_drag=false;
            if(_camera)_camera.enabled=false;
            if(_surface)_surface.enabled=false;
            gameObject.SetActive(false);
            if(_rt){_image.texture=null;_camera.targetTexture=null;_rt.Release();Destroy(_rt);_rt=null;}
        }
        void UpdateThread()
        {
            if(!_thread||!_mesh)return;
            // The source intact FBX already contains two suspension strings; their top meets at local X/Z = 0.
            var apex=_mesh.TransformPoint(new Vector3(0,_bounds.max.y,0));
            var start=transform.InverseTransformPoint(apex);
            _thread.SetPosition(0,start);
            _thread.SetPosition(1,new Vector3(start.x,3.1f,start.z));
        }
        void SizeTarget()
        {
            int w=Mathf.Max(1,Screen.width),h=Mathf.Max(1,Screen.height);
            if(_rt && w==_lastWidth && h==_lastHeight)return;
            _lastWidth=w;_lastHeight=h;
            float aspect=(float)w/h;int rh=Mathf.Min(900,h),rw=Mathf.Max(1,Mathf.RoundToInt(rh*aspect));
            if(rw>1600){rh=Mathf.Max(1,Mathf.RoundToInt(rh*1600f/rw));rw=1600;}
            if(_rt){_rt.Release();Destroy(_rt);}
            _rt=new RenderTexture(rw,rh,24,RenderTextureFormat.ARGB32){name="Wish screen render",antiAliasing=1,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontSave};
            _rt.Create();_camera.targetTexture=_rt;_camera.aspect=aspect;_image.texture=_rt;
            // Landscape main target. Fit width too, without cropping on other window sizes.
            _camera.orthographicSize=Mathf.Max(2.25f,2.8f/aspect);
            float height=2*_camera.orthographicSize;
            _wall.localScale=new Vector3(height*aspect*1.01f,height*1.01f,1);
        }
        public void Refresh(WishData selected,int stage,bool instant=false)
        {
            _selected=selected;_stage=stage;
            if(_mural)_mural.SetFloat("_Dread",Mathf.Clamp01((stage-2)/4f));
            foreach(var c in _charms)
            {
                c.visible=c.wish.kind!=WishKind.LastWish||Dread.LastWishVisible||Progress.Level(WishKind.LastWish)>0;
                c.root.gameObject.SetActive(c.visible);
                int level=Progress.Level(c.wish.kind);
                c.goal=level<=0?0:Mathf.Lerp(.56f,1,level/(float)Mathf.Max(1,c.wish.maxLevel));
                if(instant)c.actual=c.goal;
                var state=_state(c.wish);
                var locked=state==WishScreen.NodeState.Locked;var maxed=state==WishScreen.NodeState.Maxed;
                Color tint=locked?new Color(.49f,.45f,.53f):state==WishScreen.NodeState.TooExpensive?Color.Lerp(c.color,new Color(.69f,.65f,.72f),.5f):c.color;
                c.mat.SetColor("_Tint",tint);c.mat.SetFloat("_Desaturate",locked?.86f:state==WishScreen.NodeState.TooExpensive?.42f:0);
                c.mat.SetFloat("_Selected",c.wish==selected?1:0);c.mat.SetFloat("_Bought",maxed?1:level>0?.5f:0);
            }
            ApplyZones(true);
        }
        public void Purchased(WishData w){foreach(var c in _charms)if(c.wish==w)c.bounce=1;}
        void ApplyZones(bool force)
        {
            bool dirty=force;
            float dt=Time.unscaledDeltaTime;
            for(int i=0;i<_charms.Count;i++)
            {
                var c=_charms[i];float prev=c.actual;c.actual=Mathf.MoveTowards(c.actual,c.goal,dt*1.25f);dirty|=Mathf.Abs(prev-c.actual)>.0001f;
                Vector3 pos=c.anchor-_bounds.center;
                _zones[i]=new Vector4(pos.x/Mathf.Max(.001f,_bounds.size.x),pos.y/Mathf.Max(.001f,_bounds.size.y),pos.z/Mathf.Max(.001f,_bounds.size.z),c.visible?c.actual:0);
            }
            if(!dirty)return;
            foreach(var m in _paper){m.SetInt("_ZoneCount",_charms.Count);m.SetVectorArray("_Zones",_zones);}
        }
        public void Tick(bool inputAllowed)
        {
            if(!_open)return;SizeTarget();
            float dt=Time.unscaledDeltaTime;
            var mouse=Mouse.current;var key=Keyboard.current;
            if(inputAllowed && key!=null)
            {
                _targetYaw+=((key.dKey.isPressed?1:0)-(key.aKey.isPressed?1:0))*100*dt;
                _targetPitch+=((key.sKey.isPressed?1:0)-(key.wKey.isPressed?1:0))*65*dt;
            }
            if(inputAllowed && mouse!=null)
            {
                if(mouse.rightButton.wasPressedThisFrame)_drag=true;
                if(!mouse.rightButton.isPressed)_drag=false;
                if(_drag){var d=mouse.delta.ReadValue();_targetYaw-=d.x*.24f;_targetPitch+=d.y*.20f;}
                float scroll=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(scroll)>.001f)
                {
                    // Windows devices can report either detents or 120 units per detent.
                    float steps=Mathf.Abs(scroll)>8?scroll/120f:scroll;
                    _targetZoom=Mathf.Clamp(_targetZoom*Mathf.Exp(Mathf.Clamp(steps,-4,4)*.105f),.58f,1.20f);
                }
            }
            else _drag=false;
            _targetPitch=Mathf.Clamp(_targetPitch,-24,24);
            _yaw=Mathf.LerpAngle(_yaw,_targetYaw,1-Mathf.Exp(-dt*14));_pitch=Mathf.Lerp(_pitch,_targetPitch,1-Mathf.Exp(-dt*14));
            // Keep angle bounded so very long rotations do not accumulate float error.
            if(Mathf.Abs(_targetYaw)>720)_targetYaw=Mathf.Repeat(_targetYaw,360);
            _zoom=Mathf.Lerp(_zoom,_targetZoom,1-Mathf.Exp(-dt*13));
            _turn.localScale=Vector3.one*_zoom;
            // Lift slightly when close so the model never covers the purchase interface.
            _turn.localPosition=new Vector3(0,.35f+Mathf.Max(0,_zoom-1)*.62f,0);
            _turn.localRotation=Quaternion.Euler(_pitch,_yaw,0);UpdateThread();
            foreach(var c in _charms)
            {
                c.bounce=Mathf.MoveTowards(c.bounce,0,dt*2.25f);
                float target=(c.wish==_selected?1.17f:1f)*(1+Mathf.Sin(c.bounce*Mathf.PI)*.24f);
                c.scale=Mathf.Lerp(c.scale,target,1-Mathf.Exp(-dt*18));
                c.root.localScale=Vector3.one*c.scale;
            }
            ApplyZones(false);
            if(inputAllowed && mouse!=null && !_drag && mouse.leftButton.wasPressedThisFrame)
            {
                // Lower area belongs to UI buttons; clicks never purchase anything here.
                Vector2 mousePos=mouse.position.ReadValue();
                if(mousePos.y>Screen.height*.24f)SelectAt(mousePos);
            }
        }
        void SelectAt(Vector2 screen)
        {
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(_image.rectTransform,screen,null,out var pt))return;
            Rect r=_image.rectTransform.rect;
            Vector2 uv=new Vector2(Mathf.InverseLerp(r.xMin,r.xMax,pt.x),Mathf.InverseLerp(r.yMin,r.yMax,pt.y));
            Ray ray=_camera.ViewportPointToRay(uv);
            Physics.SyncTransforms();
            bool hasBody=_surface.Raycast(ray,out RaycastHit bodyHit,20);
            Charm best=null;float nearest=float.MaxValue;
            foreach(var c in _charms)
            {
                if(!c.visible)continue;
                Vector3 center=c.renderer.bounds.center;
                float depth=Vector3.Dot(center-ray.origin,ray.direction);
                if(depth<0||hasBody&&depth>bodyHit.distance+.10f*_zoom)continue;
                float distance=Vector3.Distance(ray.origin+ray.direction*depth,center);
                float radius=c.size*.52f*c.scale*_zoom;
                if(distance>radius)continue;
                float rank=distance/radius+depth*.012f;
                if(rank<nearest){nearest=rank;best=c;}
            }
            if(best!=null)_select(best.wish);
        }
        void OnDestroy()
        {
            if(_rt){_rt.Release();Destroy(_rt);}
            foreach(var m in _materials)if(m)Destroy(m);
        }
    }
}

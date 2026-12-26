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
            public Vector3 anchor, normal;
            public float size, actual, goal, bounce;
            public int side, state;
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
        readonly Vector4[] _marks = new Vector4[MaxZones], _markStyle = new Vector4[MaxZones], _markInfo = new Vector4[MaxZones];
        Texture2D _glyphAtlas; float _paperScale;
        Game _game;
        RawImage _image;
        Camera _camera;
        RenderTexture _rt;
        Transform _turn, _mesh, _wall;
        WishRope _rope;
        Mesh _previewMesh;
        bool _replacedEmbeddedRope;
        MeshCollider _surface;
        Material _mural;
        Bounds _bounds;
        Shader _shader;
        bool _longX, _open, _drag;
        // Render-only tether: a single damped spring, no extra simulation objects.
        bool _grabCandidate, _grabActive;
        Vector2 _grabScreen, _grabStart, _tether, _tetherVelocity, _pullTarget;
        Vector3 _grabPoint;
        const float PullLimitX=.54f, PullDown=.28f, PullUp=.34f;
        float _yaw, _targetYaw, _pitch, _targetPitch, _baseYaw, _pitchVelocity;
        float _zoom=1f, _targetZoom=1f;
        float _idlePhase, _idleWeight;
        const float DropFall=.54f, DropSettle=.37f, DropDuration=DropFall+DropSettle;
        float _entryElapsed=DropDuration, _entryHeight, _entryOffset, _ceilingY=3.1f;
        WishData _selected;
        Action<WishData> _select;
        Func<WishData, WishScreen.NodeState> _state;
        int _stage;
        int _availableBeforePurchase, _cueIndex=-1;
        float _cueUntil;
        static readonly int WishCueId=Shader.PropertyToID("_WishCue");
        int _lastWidth, _lastHeight;
        public static WishPinataPreview Create(Game game, RawImage image, Action<WishData> select, Func<WishData, WishScreen.NodeState> state, Func<WishKind,float,float,float> glyph)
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
            try { p._glyphAtlas=p.BuildAtlas(glyph); p.Build(source); return p; }
            catch (Exception e) { Debug.LogWarning("[HBA] Wish preview unavailable: "+e.Message); Destroy(root); return null; }
        }
        // A single 4x4 mask atlas, using the same handmade semantic drawings as the original UI.
        Texture2D BuildAtlas(Func<WishKind,float,float,float> glyph)
        {
            const int tile=80,n=tile*4;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false,true)
                {name="Paper wish print masks",hideFlags=HideFlags.DontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[n*n];
            for(int k=0;k<MaxZones;k++)
                for(int y=0;y<tile;y++)for(int x=0;x<tile;x++)
                {
                    float u=(x+.5f)/tile*2-1,v=(y+.5f)/tile*2-1;
                    byte m=(byte)Mathf.RoundToInt(Mathf.Clamp01(glyph(k==15?WishKind.Bat:(WishKind)k,u,v))*255);
                    px[(k%4*tile+x)+(k/4*tile+y)*n]=new Color32(m,m,m,255);
                }
            tex.SetPixels32(px);tex.Apply(false,true);return tex;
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
            float k=ModelHeight/Mathf.Max(.001f,_bounds.size.y);_paperScale=k;
            _mesh.localScale=Vector3.one*k; _mesh.localPosition=-_bounds.center*k;
            var originals=source.GetComponent<MeshRenderer>().sharedMaterials;
            // The original FBX is intentionally not CPU-readable in builds.
            // Prefer its pre-cut, preview-only mesh; the source prefab is never changed.
            Mesh bakedBody=FindBakedBody(source.sharedMesh,originals);
            if(!bakedBody)_previewMesh=RemoveEmbeddedRope(source.sharedMesh,originals);
            _replacedEmbeddedRope=bakedBody!=null||_previewMesh!=null;
            Mesh renderMesh=bakedBody?bakedBody:(_previewMesh?_previewMesh:source.sharedMesh);
            // Runtime triangle cooking requires CPU-readable geometry. If a future
            // model swap lacks a matching readable bake, use the accessible 2D wish tree.
            if(!renderMesh.isReadable)throw new InvalidOperationException("Wish model needs a readable collider mesh");
            _mesh.gameObject.AddComponent<MeshFilter>().sharedMesh=renderMesh;
            var art=_mesh.gameObject.AddComponent<MeshRenderer>(); art.shadowCastingMode=ShadowCastingMode.Off;art.receiveShadows=false;
            var mats=new Material[originals.Length];
            for(int i=0;i<mats.Length;i++)
            {
                mats[i]=Make("Wish paper "+i,originals[i]); mats[i].SetFloat("_Mode",1); mats[i].SetTexture("_WishAtlas",_glyphAtlas);
                mats[i].SetFloat("_PaperScale",_paperScale);mats[i].SetFloat("_LongX",_longX?1:0);
                mats[i].SetVector("_BoundsCenter",_bounds.center);
                mats[i].SetVector("_BoundsInvSize",new Vector4(1/Mathf.Max(.001f,_bounds.size.x),1/Mathf.Max(.001f,_bounds.size.y),1/Mathf.Max(.001f,_bounds.size.z),0));
                _paper.Add(mats[i]);
            }
            art.sharedMaterials=mats;
            // This static collider is only used for sampling the paper and rejecting occluded charms.
            _surface=_mesh.gameObject.AddComponent<MeshCollider>();_surface.sharedMesh=renderMesh;
            Physics.SyncTransforms();
            BuildCharms();
            // One braided suspension mesh, including a small wrapped knot and
            // both lower strings. All sections share a single material.
            Shader cord=Resources.Load<Shader>("WishPreviewRope");
            Material ropeMat=cord&&cord.isSupported?new Material(cord){name="Natural hemp (wish)"}:Make("Natural hemp (wish)");
            if(!_materials.Contains(ropeMat))_materials.Add(ropeMat);
            ropeMat.hideFlags=HideFlags.DontSave;
            if(ropeMat.shader==_shader)ropeMat.SetColor("_BaseColor",new Color(.83f,.66f,.45f));
            _rope=new WishRope(Part("Braided suspension",transform),ropeMat,_replacedEmbeddedRope);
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
            ApplyTetherPose();
            ApplyZones(true);
            gameObject.AddComponent<WishDreamPost>().Bind(_image);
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
                int support=0;
                foreach(var other in samples)
                {
                    Vector2 delta=other.uv-samples[i].uv;
                    if(Mathf.Abs(delta.x)<.077f&&Mathf.Abs(delta.y)<.077f)support++;
                }
                // Prefer centres of broad paper surfaces over the silhouette or thin ears/legs.
                float q=-Vector2.Distance(preferred,samples[i].uv)*.85f+Mathf.Min(.26f,min)+.025f*Mathf.Min(9,support);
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
              WishKind.Heavy,WishKind.Counter,WishKind.SleepMask,WishKind.Arch,WishKind.ExtraTime,WishKind.Respawn,WishKind.Festive,WishKind.Bat};
            Vector2[] layout={new(0,.015f),new(-.17f,.015f),new(.25f,.025f),new(-.10f,-.20f),new(-.21f,-.32f),new(.29f,-.30f),new(-.30f,.24f),new(.16f,-.105f)};
            // Camera is on -Z. With +90 yaw, local +X points toward it.
            int front=_longX?-1:1;
            List<Sample> a=FindSamples(front),b=FindSamples(-front),ua=new(),ub=new();
            for(int i=0;i<order.Length;i++)
            {
                WishData wish=Array.Find(_game.wishes,w=>w && w.kind==order[i]); if(!wish)continue;
                bool face=i<8;int side=face?front:-front;
                Sample sample=Pick(face?a:b,face?ua:ub,layout[i%8],side);
                // The wish is a projected ink/paper motif on the original fringe mesh.
                // No floating models, sprites, pick-up objects, or decoration colliders.
                Vector3 outward=(_longX?Vector3.forward:Vector3.right)*side;
                int slot=i%8; float desired=i==0?.49f:(slot==3||slot==4||slot==5||slot==6)?.32f:slot==2?.43f:.37f;
                var c=new Charm{wish=wish,anchor=sample.p,normal=outward,side=side,size=desired,color=Palette[i%Palette.Length],visible=true,state=1};
                _charms.Add(c);
            }
            if(_charms.Count==0)throw new InvalidOperationException("No wish charms");
            _surface.enabled=false; // re-enabled only while preview is open
        }
        public void Open(WishData selection,int stage)
        {
            _open=true;_selected=selection;_stage=stage;gameObject.SetActive(true);_surface.enabled=true;
            SetWishCue(-1,0);
            _yaw=_targetYaw=_baseYaw+9;_pitch=_targetPitch=_pitchVelocity=0;_drag=false; _zoom=_targetZoom=1; _idlePhase=_idleWeight=0;
            ResetTether();

            var initial=_charms.Find(c=>c.wish==selection);
            if(initial!=null && Vector3.Dot(Quaternion.Euler(0,_yaw,0)*initial.normal,Vector3.back)<-.1f)_yaw=_targetYaw=_yaw+180;
            SizeTarget();
            // Begin just beyond the visible top edge, including non-landscape
            // viewports. The suspension anchor is fixed above this entire path.
            _entryElapsed=0;
            _entryHeight=_camera.orthographicSize+ModelHeight*.5f-.35f+.10f;
            _entryOffset=_entryHeight;
            _ceilingY=Mathf.Max(3.1f,_entryHeight+.35f+ModelHeight*.5f+.20f);
            ApplyTetherPose();
            _camera.enabled=true;Refresh(selection,stage,true);
        }
        public void Hide()
        {
            _open=false;_drag=false;ResetTether();_entryElapsed=DropDuration;_entryOffset=0;
            if(_camera)_camera.enabled=false;
            if(_surface)_surface.enabled=false;
            gameObject.SetActive(false);
            if(_rt){_image.texture=null;_camera.targetTexture=null;_rt.Release();Destroy(_rt);_rt=null;}
        }
        // Importer-verified source coordinates of the cream rope component.
        static readonly Vector3 LegacyRopeApex=new Vector3(0,-.006f,0);
        static readonly Vector3 RopeFront=new Vector3(-.060f,-.319f,0);
        static readonly Vector3 RopeRear=new Vector3(.130f,-.327f,0);
        // Centre the new V exactly between the real front and rear attachment
        // points; the fallback must still meet the old baked apex.
        static readonly Vector3 BalancedRopeApex=new Vector3(.035f,-.006f,0);
        Vector3 RopeApex=>_replacedEmbeddedRope?BalancedRopeApex:LegacyRopeApex;
        static bool IsEmbeddedCordVertex(Vector3 p) =>
            p.x>=-.065f && p.x<=.135f && p.y>=-.330f && p.y<=-.001f && Mathf.Abs(p.z)<=.0042f;
        static Mesh FindBakedBody(Mesh source,Material[] mats)
        {
            // Only the expected intact llama is paired with the baked variant.
            if(source.name!="Whole"||source.subMeshCount!=8||mats.Length!=8)return null;
            int cream=Array.FindIndex(mats,m=>m&&m.name.StartsWith("M_Cream",StringComparison.Ordinal));
            if(cream!=4)return null;
            Mesh baked=Resources.Load<Mesh>("WishPinataBody");
            if(!baked||baked.vertexCount!=source.vertexCount||baked.subMeshCount!=source.subMeshCount)return null;
            Bounds a=source.bounds,b=baked.bounds;
            if((a.center-b.center).sqrMagnitude>1e-6f||(a.size-b.size).sqrMagnitude>1e-6f)return null;
            // Index counts are available without readable vertex/index buffers.
            // All original submeshes must be identical in size except the 26 removed cord faces.
            for(int i=0;i<source.subMeshCount;i++)
            {
                uint n=source.GetIndexCount(i);
                if(i==cream){if(n<78||baked.GetIndexCount(i)!=n-78)return null;}
                else if(baked.GetIndexCount(i)!=n)return null;
            }
            return baked;
        }
        static Mesh RemoveEmbeddedRope(Mesh source,Material[] mats)
        {
            if(!source.isReadable)return null;
            int cream=Array.FindIndex(mats,m=>m&&m.name.StartsWith("M_Cream",StringComparison.Ordinal));
            if(cream<0 || cream>=source.subMeshCount)return null;
            var v=source.vertices;var tris=source.GetTriangles(cream);
            var keep=new List<int>(tris.Length);
            int removed=0;float minY=1,maxY=-1;
            for(int i=0;i<tris.Length;i+=3)
            {
                int a=tris[i],b=tris[i+1],c=tris[i+2];
                if(IsEmbeddedCordVertex(v[a])&&IsEmbeddedCordVertex(v[b])&&IsEmbeddedCordVertex(v[c]))
                {
                    removed+=3;
                    minY=Mathf.Min(minY,Mathf.Min(v[a].y,Mathf.Min(v[b].y,v[c].y)));
                    maxY=Mathf.Max(maxY,Mathf.Max(v[a].y,Mathf.Max(v[b].y,v[c].y)));
                }
                else {keep.Add(a);keep.Add(b);keep.Add(c);}
            }
            // A future remodel must never silently lose part of its paper geometry.
            if(removed!=78||minY>-.32f||maxY<-.004f)return null;
            Mesh copy=Instantiate(source);
            copy.name="Wish model (embedded cord removed)";
            copy.hideFlags=HideFlags.DontSave;
            copy.SetTriangles(keep,cream,false);
            return copy;
        }
        void UpdateThread()
        {
            if(_rope==null||!_mesh)return;
            // All three lower ends are model-space anchors, so orbit, zoom and
            // spring motion cannot disconnect them from the paper or knot.
            Vector3 start=transform.InverseTransformPoint(_mesh.TransformPoint(RopeApex));
            Vector3 front=transform.InverseTransformPoint(_mesh.TransformPoint(RopeFront));
            Vector3 rear=transform.InverseTransformPoint(_mesh.TransformPoint(RopeRear));
            Vector3 ceiling=new Vector3(0,_ceilingY,0);
            float slack=Mathf.Max(0,_tether.y)*.29f*(_tether.x<=0?1:-1);
            _rope.SetPose(start,ceiling,front,rear,slack);
        }
        // Compact, reusable tubular geometry, shaded as twisted hemp. No rope
        // solver, skinning, fixed updates, or per-frame managed allocations.
        sealed class WishRope
        {
            const int Sides=8, MainRings=8, BranchRings=3, KnotRings=25;
            readonly bool _branches;
            readonly Mesh _geometry;
            readonly Vector3[] _vertices,_normals,_path=new Vector3[KnotRings];
            readonly Vector2[] _uv;
            Vector3 _front,_rear;
            float _bow;bool _ready;
            public Vector3 UpperStart{get;private set;}
            public Vector3 UpperEnd{get;private set;}
            public WishRope(GameObject host,Material material,bool branches)
            {
                _branches=branches;
                int rings=MainRings+KnotRings+(branches?BranchRings*2:0);
                int spans=MainRings-1+KnotRings-1+(branches?(BranchRings-1)*2:0);
                _vertices=new Vector3[rings*(Sides+1)];_normals=new Vector3[_vertices.Length];_uv=new Vector2[_vertices.Length];
                var indices=new int[spans*Sides*6];int k=0,start=0;
                AddIndices(MainRings,indices,ref k,ref start);
                if(branches){AddIndices(BranchRings,indices,ref k,ref start);AddIndices(BranchRings,indices,ref k,ref start);}
                AddIndices(KnotRings,indices,ref k,ref start);
                _geometry=new Mesh{name="Wish suspension: dynamic tubes",hideFlags=HideFlags.DontSave};
                _geometry.MarkDynamic();_geometry.vertices=_vertices;_geometry.triangles=indices;
                host.AddComponent<MeshFilter>().sharedMesh=_geometry;
                var rend=host.AddComponent<MeshRenderer>();rend.sharedMaterial=material;
                rend.shadowCastingMode=ShadowCastingMode.Off;rend.receiveShadows=false;
            }
            static void AddIndices(int rings,int[] indices,ref int k,ref int start)
            {
                for(int i=0;i<rings-1;i++)for(int j=0;j<Sides;j++)
                {
                    int a=start+i*(Sides+1)+j,b=a+1,c=a+Sides+1,d=c+1;
                    indices[k++]=a;indices[k++]=b;indices[k++]=c;
                    indices[k++]=b;indices[k++]=d;indices[k++]=c;
                }
                start+=rings*(Sides+1);
            }
            void Straight(Vector3 a,Vector3 b,int rings,float bow=0)
            {
                for(int i=0;i<rings;i++)
                {
                    float t=i/(float)(rings-1);
                    _path[i]=Vector3.Lerp(a,b,t)+Vector3.right*(Mathf.Sin(t*Mathf.PI)*bow);
                }
            }
            static Vector3 TubeNormal(Vector3 tangent)
            {
                Vector3 reference=Mathf.Abs(Vector3.Dot(tangent,Vector3.forward))<.95f?Vector3.forward:Vector3.right;
                return Vector3.Cross(tangent,reference).normalized;
            }
            void FillTube(int rings,float radius,ref int start)
            {
                float distance=0;
                for(int i=0;i<rings;i++)
                {
                    if(i>0)distance+=Vector3.Distance(_path[i],_path[i-1]);
                    Vector3 tangent=(_path[Mathf.Min(i+1,rings-1)]-_path[Mathf.Max(i-1,0)]).normalized;
                    Vector3 normal=TubeNormal(tangent),bitangent=Vector3.Cross(tangent,normal);
                    for(int j=0;j<=Sides;j++)
                    {
                        float u=j/(float)Sides,angle=u*2f*Mathf.PI;
                        Vector3 n=normal*Mathf.Cos(angle)+bitangent*Mathf.Sin(angle);
                        int k=start+i*(Sides+1)+j;
                        _vertices[k]=_path[i]+n*radius;_normals[k]=n;_uv[k]=new Vector2(distance,u);
                    }
                }
                start+=rings*(Sides+1);
            }
            public void SetPose(Vector3 junction,Vector3 ceiling,Vector3 front,Vector3 rear,float bow)
            {
                if(_ready&&(junction-UpperStart).sqrMagnitude<.0000001f&&(ceiling-UpperEnd).sqrMagnitude<.0000001f
                    &&(front-_front).sqrMagnitude<.0000001f&&(rear-_rear).sqrMagnitude<.0000001f&&Mathf.Abs(bow-_bow)<.0001f)return;
                _ready=true;UpperStart=junction;UpperEnd=ceiling;_front=front;_rear=rear;_bow=bow;
                int cursor=0;
                Straight(junction,ceiling,MainRings,bow);FillTube(MainRings,.022f,ref cursor);
                if(_branches)
                {
                    Straight(front,junction,BranchRings);FillTube(BranchRings,.016f,ref cursor);
                    Straight(rear,junction,BranchRings);FillTube(BranchRings,.016f,ref cursor);
                }
                // A short helical winding hugs the upper/lower cord junction,
                // rather than a floating sphere or decorative metal fastener.
                Vector3 axis=(ceiling-junction).normalized;
                Vector3 n=TubeNormal(axis),b=Vector3.Cross(axis,n);
                for(int i=0;i<KnotRings;i++)
                {
                    float t=i/(float)(KnotRings-1),a=t*Mathf.PI*4.6f;
                    float radius=.027f*(.83f+.17f*Mathf.Sin(t*Mathf.PI));
                    _path[i]=junction+axis*Mathf.Lerp(-.026f,.047f,t)+(n*Mathf.Cos(a)+b*Mathf.Sin(a))*radius;
                }
                FillTube(KnotRings,.012f,ref cursor);
                _geometry.vertices=_vertices;_geometry.normals=_normals;_geometry.uv=_uv;
                _geometry.bounds=new Bounds(new Vector3(0,(ceiling.y-1.5f)*.5f,0),new Vector3(5,ceiling.y+1.9f,5));
            }
            public void Dispose(){if(_geometry)Destroy(_geometry);}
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

                int level=Progress.Level(c.wish.kind);
                c.goal=level<=0?0:Mathf.Lerp(.56f,1,level/(float)Mathf.Max(1,c.wish.maxLevel));
                if(instant)c.actual=c.goal;
                var state=_state(c.wish);
                c.state=!c.visible?0:state==WishScreen.NodeState.Locked?1:state==WishScreen.NodeState.TooExpensive?2:state==WishScreen.NodeState.Maxed?4:3;
            }
            ApplyZones(true);
        }
        public void BeginPurchase()
        {
            _availableBeforePurchase=0;
            for(int i=0;i<_charms.Count;i++)
                if(_charms[i].visible && _state(_charms[i].wish)==WishScreen.NodeState.Affordable)
                    _availableBeforePurchase|=1<<i;
        }
        public void Purchased(WishData w)
        {
            int best=-1, bestScore=-1;
            for(int i=0;i<_charms.Count;i++)
            {
                var c=_charms[i];
                if(c.wish==w){c.bounce=1;continue;}
                if(!c.visible||_state(c.wish)!=WishScreen.NodeState.Affordable)continue;
                // Prefer a new unlock, then one on the visible side.
                int score=(_availableBeforePurchase&(1<<i))==0?4:0;
                if(Vector3.Dot(_turn.localRotation*c.normal,Vector3.back)>0)score+=2;
                if(score>bestScore){best=i;bestScore=score;}
            }
            _cueUntil=Time.unscaledTime+1.8f;
            SetWishCue(best,best>=0?1:0);
            _tetherVelocity.y=Mathf.Clamp(_tetherVelocity.y+.30f,-2.8f,2.8f);
        }
        void SetWishCue(int index,float strength)
        {
            _cueIndex=index;
            var cue=new Vector4(index,strength,0,0);
            foreach(var m in _paper)m.SetVector(WishCueId,cue);
        }
        void TickWishCue()
        {
            if(_cueIndex<0)return;
            float left=_cueUntil-Time.unscaledTime;
            if(left<=0||_state(_charms[_cueIndex].wish)!=WishScreen.NodeState.Affordable)
            {SetWishCue(-1,0);return;}
            float wave=.55f+.45f*Mathf.Cos((1.8f-left)*7.3f);
            SetWishCue(_cueIndex,wave*Mathf.Clamp01(left/.45f));
        }
        void ApplyZones(bool force)
        {
            bool dirty=force;
            float dt=Time.unscaledDeltaTime;
            for(int i=0;i<_charms.Count;i++)
            {
                var c=_charms[i];float prev=c.actual;c.actual=Mathf.MoveTowards(c.actual,c.goal,dt*1.25f);dirty|=Mathf.Abs(prev-c.actual)>.0001f;
                Vector3 pos=c.anchor-_bounds.center;
                _zones[i]=new Vector4(pos.x/Mathf.Max(.001f,_bounds.size.x),pos.y/Mathf.Max(.001f,_bounds.size.y),pos.z/Mathf.Max(.001f,_bounds.size.z),c.visible?c.actual:0);
                float previousBounce=c.bounce;c.bounce=Mathf.MoveTowards(c.bounce,0,dt*2.25f);dirty|=Mathf.Abs(previousBounce-c.bounce)>.0001f;
                _marks[i]=new Vector4(c.anchor.x,c.anchor.y,c.anchor.z,c.size*.5f);
                Color tint=QualitySettings.activeColorSpace==ColorSpace.Linear?c.color.linear:c.color;
                _markStyle[i]=new Vector4(tint.r,tint.g,tint.b,c.state);
                _markInfo[i]=new Vector4(c.side,(c.wish.kind==WishKind.Bat?15:(int)c.wish.kind),c.wish==_selected?1:0,c.bounce);
            }
            if(!dirty)return;
            foreach(var m in _paper){m.SetInt("_ZoneCount",_charms.Count);m.SetVectorArray("_Zones",_zones);m.SetVectorArray("_Marks",_marks);m.SetVectorArray("_MarkStyle",_markStyle);m.SetVectorArray("_MarkInfo",_markInfo);}
        }
        void ResetTether()
        {
            _grabCandidate=_grabActive=false;
            _tether=_tetherVelocity=_pullTarget=_grabScreen=_grabStart=Vector2.zero;
            _grabPoint=Vector3.zero;
        }
        void StepTether(float dt)
        {
            // Exact underdamped spring solution, stable at variable frame times.
            if(!_grabActive && _tether==Vector2.zero && _tetherVelocity==Vector2.zero)return;
            float w=_grabActive?17f:8.5f, ratio=_grabActive?.82f:.34f;
            float damping=ratio*w, wd=w*Mathf.Sqrt(1-ratio*ratio);
            float phase=wd*dt, k=Mathf.Exp(-damping*dt);
            float sine=Mathf.Sin(phase), cosine=Mathf.Cos(phase);
            Vector2 target=_grabActive?_pullTarget:Vector2.zero;
            Vector2 a=_tether-target, b=(_tetherVelocity+a*damping)/wd;
            Vector2 wave=a*cosine+b*sine;
            _tether=target+wave*k;
            _tetherVelocity=(-a*wd*sine+b*wd*cosine-wave*damping)*k;
            // Bound even abrupt flings and dissipate energy at the limits.
            float x=Mathf.Clamp(_tether.x,-PullLimitX,PullLimitX), y=Mathf.Clamp(_tether.y,-PullDown,PullUp);
            if(x!=_tether.x)_tetherVelocity.x*=-.22f;
            if(y!=_tether.y)_tetherVelocity.y*=-.22f;
            _tether=new Vector2(x,y);
            if(!_grabActive && _tether.sqrMagnitude<.000001f && _tetherVelocity.sqrMagnitude<.00001f)
                _tether=_tetherVelocity=Vector2.zero;
        }
        void UpdateGrab(Mouse mouse,bool inputAllowed)
        {
            if(!inputAllowed||mouse==null||_drag)
            {
                _grabCandidate=_grabActive=false;_pullTarget=Vector2.zero;return;
            }
            Vector2 screen=mouse.position.ReadValue();
            if(mouse.leftButton.wasPressedThisFrame)
            {
                _grabActive=false;_grabScreen=screen;_grabStart=_tether;
                _grabCandidate=screen.y>Screen.height*.26f && TryBodyPoint(screen,out _grabPoint);
            }
            if(!_grabCandidate)return;
            Vector2 delta=screen-_grabScreen;
            float threshold=Mathf.Max(6,Screen.height*.008f);
            if(mouse.leftButton.isPressed)
            {
                if(!_grabActive && delta.sqrMagnitude>=threshold*threshold)_grabActive=true;
                if(_grabActive)
                {
                    // Normalize by viewport height, independent of scroll zoom.
                    float scale=2.3f/Mathf.Max(1,Screen.height);
                    Vector2 pull=_grabStart+delta*scale;
                    _pullTarget=new Vector2(Mathf.Clamp(pull.x,-PullLimitX,PullLimitX),
                                            Mathf.Clamp(pull.y,-PullDown,PullUp));
                }
            }
            else
            {
                // A gesture never changes selection. A click selects the original
                // paper motif pressed, even if the model was still moving.
                if(!_grabActive && delta.sqrMagnitude<threshold*threshold && mouse.leftButton.wasReleasedThisFrame)
                    SelectPoint(_grabPoint);
                _grabCandidate=_grabActive=false;
                _pullTarget=Vector2.zero;
            }
        }
        void StepEntrance(float dt)
        {
            if(_entryElapsed>=DropDuration)return;
            // Keep the entrance visible even if first-render/shader warm-up stalls.
            _entryElapsed=Mathf.Min(DropDuration,_entryElapsed+Mathf.Min(dt,.10f));
            if(_entryElapsed<DropFall)
            {
                float t=_entryElapsed/DropFall;
                // Ballistic acceleration as the cord pays out, followed by a
                // small elastic catch once the llama reaches the resting length.
                _entryOffset=_entryHeight*(1-t*t);
            }
            else if(_entryElapsed<DropDuration)
            {
                float t=(_entryElapsed-DropFall)/DropSettle;
                float decay=1-t;
                _entryOffset=-.24f*Mathf.Sin(t*2*Mathf.PI)*decay*decay;
            }
            else _entryOffset=0;
        }
        public void Tick(bool inputAllowed)
        {
            if(!_open)return;SizeTarget();
            float dt=Time.unscaledDeltaTime;
            StepEntrance(dt);
            bool entering=_entryElapsed<DropDuration;
            // Prevent a pointer press from starting a grab on a moving model;
            // UI buttons are independent and remain immediately usable.
            inputAllowed &= _entryElapsed>=DropFall;
            var mouse=Mouse.current;var key=Keyboard.current;
            bool pitchHeld=false;
            if(inputAllowed && key!=null)
            {
                _targetYaw+=((key.dKey.isPressed?1:0)-(key.aKey.isPressed?1:0))*100*dt;
                pitchHeld=key.sKey.isPressed||key.wKey.isPressed;
                _targetPitch+=((key.sKey.isPressed?1:0)-(key.wKey.isPressed?1:0))*65*dt;
            }
            if(inputAllowed && mouse!=null)
            {
                if(mouse.rightButton.wasPressedThisFrame)_drag=true;
                if(!mouse.rightButton.isPressed)_drag=false;
                if(_drag){var d=mouse.delta.ReadValue();_targetYaw-=d.x*.24f;_targetPitch+=d.y*.20f;pitchHeld=true;}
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
            _yaw=Mathf.LerpAngle(_yaw,_targetYaw,1-Mathf.Exp(-dt*14));
            // Only vertical tilt returns to its natural hanging position. Keep
            // horizontal orbit exactly where the player chose to inspect.
            if(pitchHeld)
            {
                _pitch=Mathf.Lerp(_pitch,_targetPitch,1-Mathf.Exp(-dt*14));
                _pitchVelocity=0;
            }
            else
            {
                _targetPitch=0;
                _pitch=Mathf.SmoothDamp(_pitch,0,ref _pitchVelocity,.23f,Mathf.Infinity,dt);
                if(Mathf.Abs(_pitch)<.015f&&Mathf.Abs(_pitchVelocity)<.08f)_pitch=_pitchVelocity=0;
            }
            // Keep angle bounded so very long rotations do not accumulate float error.
            if(Mathf.Abs(_targetYaw)>720)_targetYaw=Mathf.Repeat(_targetYaw,360);
            _zoom=Mathf.Lerp(_zoom,_targetZoom,1-Mathf.Exp(-dt*13));
            UpdateGrab(mouse,inputAllowed);
            StepTether(Mathf.Min(dt,.1f));
            // A slow visual-only drift; fade it out during interaction and
            // spring recovery. It shares the existing pivot and suspension.
            bool orbitHeld=_drag||(inputAllowed&&key!=null&&(key.aKey.isPressed||key.dKey.isPressed));
            bool idle=!entering&&!pitchHeld&&!orbitHeld&&!_grabCandidate&&!_grabActive
                && Mathf.Abs(_pitch)<.2f && Mathf.Abs(Mathf.DeltaAngle(_yaw,_targetYaw))<.2f
                && Mathf.Abs(_zoom-_targetZoom)<.005f && _tether.sqrMagnitude<.0001f && _tetherVelocity.sqrMagnitude<.0004f;
            _idleWeight=Mathf.MoveTowards(_idleWeight,idle?1:0,dt*(idle?.45f:4f));
            _idlePhase=Mathf.Repeat(_idlePhase+dt*.85f,2*Mathf.PI);
            ApplyTetherPose();
            ApplyZones(false);
            TickWishCue();
        }
        void ApplyTetherPose()
        {
            Vector3 scale=Vector3.one*_zoom;
            if(_turn.localScale!=scale)_turn.localScale=scale;
            Quaternion orbit=Quaternion.Euler(_pitch,_yaw,0);
            // Sway about the knot, not the model bounds: the centring below
            // compensates for this roll, so the ceiling and rope stay aligned.
            if(_idleWeight>0)orbit=Quaternion.AngleAxis(Mathf.Sin(_idlePhase)*.65f*_idleWeight,Vector3.forward)*orbit;
            // The model is normalized around its bounds, which are not centred
            // on its knot. Offset the neutral orbit so the knot sits vertically
            // beneath the fixed ceiling point at any pitch, yaw or zoom.
            Vector3 localKnot=_mesh.localPosition+_mesh.localRotation*Vector3.Scale(RopeApex,_mesh.localScale);
            Vector3 neutralKnot=orbit*Vector3.Scale(localKnot,_turn.localScale);
            float arc=_tether.x*_tether.x*.32f;
            Vector3 position=new Vector3(_tether.x-neutralKnot.x,.35f+_entryOffset+Mathf.Max(0,_zoom-1)*.62f+_tether.y+arc,-neutralKnot.z);
            if(_turn.localPosition!=position)_turn.localPosition=position;
            // Roll and rock in camera space; do not subtract the live swing, so
            // a pull still visibly stretches and tilts the upper cord.
            Quaternion swing=Quaternion.Euler(_tether.y*9f,0,_tether.x*24f);
            Quaternion pose=swing*orbit;
            if(!_turn.localRotation.Equals(pose))_turn.localRotation=pose;
            UpdateThread();
        }
        bool TryBodyPoint(Vector2 screen,out Vector3 point)
        {
            point=default;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(_image.rectTransform,screen,null,out var pt))return false;
            Rect r=_image.rectTransform.rect;
            if(!r.Contains(pt))return false;
            Vector2 uv=new Vector2(Mathf.InverseLerp(r.xMin,r.xMax,pt.x),Mathf.InverseLerp(r.yMin,r.yMax,pt.y));
            Ray ray=_camera.ViewportPointToRay(uv);
            // Sync only on pointer-down, not each rendered frame of the spring.
            Physics.SyncTransforms();
            if(!_surface.Raycast(ray,out RaycastHit bodyHit,20))return false;
            point=_mesh.InverseTransformPoint(bodyHit.point);return true;
        }
        void SelectAt(Vector2 screen)
        {
            if(TryBodyPoint(screen,out var point))SelectPoint(point);
        }
        void SelectPoint(Vector3 point)
        {
            Charm best=null;float nearest=float.MaxValue;
            foreach(var c in _charms)
            {
                if(!c.visible)continue;
                float side=( _longX?point.z-_bounds.center.z:point.x-_bounds.center.x)*c.side;
                if(side<0)continue;
                Vector3 d=(point-c.anchor)*_paperScale;
                float perpendicular=Mathf.Abs(_longX?d.z:d.x);
                float distance=new Vector2(_longX?d.x:d.z,d.y).magnitude;
                float radius=c.size*.56f;
                if(distance>radius||perpendicular>.23f)continue;
                float rank=distance/radius+perpendicular*.25f;
                if(rank<nearest){nearest=rank;best=c;}
            }
            if(best!=null)_select(best.wish);
        }
        void OnDestroy()
        {
            if(_rt){_rt.Release();Destroy(_rt);}
            _rope?.Dispose();if(_previewMesh)Destroy(_previewMesh);
            foreach(var m in _materials)if(m)Destroy(m); if(_glyphAtlas)Destroy(_glyphAtlas);
        }
    }
}

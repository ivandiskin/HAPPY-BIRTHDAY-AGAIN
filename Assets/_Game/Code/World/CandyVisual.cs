using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HBA
{
    /// <summary>Six shared low-poly candy models and a little hand-painted wrapper atlas.
    /// Each pooled candy uses one mesh renderer. No colliders or per-instance materials here.</summary>
    public static class CandyVisual
    {
        public const int NormalCount = 5, GoldIndex = 5, VariantCount = 6;
        const int Tile = 128, Columns = 8, Width = Columns * Tile, Height = 2 * Tile;
        static Mesh[] _models;
        static Material _normal, _gold, _halo;
        static Mesh _haloQuad;
        static Texture2D _atlas;

        public static readonly string[] Names = { "Cherry twist", "Blueberry pillow", "Lime barrel", "Orange bonbon", "Grape stripe", "Golden caramel" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _models = null; _normal = _gold = _halo = null; _haloQuad = null; _atlas = null;
            _remnants.Clear();
        }

        /// <summary>Visual-only model, useful for preview/testing without spawning a collectible.</summary>
        public static GameObject CreatePreview(Transform parent, int variant)
        {
            if (!Ensure()) return null;
            var go = new GameObject("CandyVisual");
            go.transform.SetParent(parent, false);
            if (parent) go.layer = parent.gameObject.layer;
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            SetVariant(filter, renderer, variant);
            return go;
        }

        public static void SetVariant(MeshFilter filter, MeshRenderer renderer, int variant)
        {
            if (!filter || !renderer || !Ensure()) return;
            int index = Mathf.Clamp(variant, 0, VariantCount - 1);
            filter.sharedMesh = _models[index];
            renderer.sharedMaterials = new[] { index == GoldIndex ? _gold : WorldStyle.Resolve(_normal) };
            SetHalo(filter.transform, index == GoldIndex);
        }

        static readonly Dictionary<GameObject, (Mesh mesh, Material[] mats)> _remnants = new();

        /// <summary>Подменить вид конфеты на модель (все её части сливаются в один меш с подмешами, размер — как у конфеты).</summary>
        public static void SetRemnant(MeshFilter filter, MeshRenderer renderer, GameObject model)
        {
            if (!filter || !renderer || !model) return;
            if (!_remnants.TryGetValue(model, out var r) || !r.mesh)
            {
                var parts = model.GetComponentsInChildren<MeshFilter>(true);
                var combine = new List<CombineInstance>();
                var mats = new List<Material>();
                var root = model.transform.worldToLocalMatrix;
                var b = new Bounds();
                bool init = false;
                foreach (var mf in parts)
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (!mf.sharedMesh || !mr) continue;
                    for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                    {
                        combine.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = root * mf.transform.localToWorldMatrix });
                        mats.Add(WorldStyle.Resolve(mr.sharedMaterials[Mathf.Min(s, mr.sharedMaterials.Length - 1)]));
                    }
                }
                var mesh = new Mesh { name = model.name + " remnant", hideFlags = HideFlags.DontSave };
                mesh.CombineMeshes(combine.ToArray(), false, true);
                // вписать в размер конфеты (~0,2 м по длинной стороне) и поставить центр в ноль
                b = mesh.bounds;
                float k = 0.2f / Mathf.Max(0.001f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
                var verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++) verts[i] = (verts[i] - b.center) * k;
                mesh.vertices = verts;
                mesh.RecalculateBounds();
                r = (mesh, mats.ToArray());
                _remnants[model] = r;
            }
            filter.sharedMesh = r.mesh;
            renderer.sharedMaterials = r.mats;
            SetHalo(filter.transform, false);
        }

        static void SetHalo(Transform candy, bool visible)
        {
            // Lazy, pooled glow: no light sources, no Update, one shared material/quad.
            var existing = candy.Find("GoldenAura");
            if (existing) { existing.gameObject.SetActive(visible); return; }
            if (!visible) return;
            if (!_halo)
            {
                var shader = Resources.Load<Shader>("GoldenCandyHalo");
                if (!shader || !shader.isSupported) return;
                _halo = new Material(shader) { name = "Soft gold aura", hideFlags = HideFlags.DontSave };
                const float radius = .255f;
                _haloQuad = new Mesh
                {
                    name = "Gold aura camera-facing quad", hideFlags = HideFlags.DontSave,
                    vertices = new[] { new Vector3(-radius,-radius,0), new Vector3(radius,-radius,0), new Vector3(radius,radius,0), new Vector3(-radius,radius,0) },
                    uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
                    triangles = new[] { 0,1,2,0,2,3 }
                };
                // Geometry is billboarded in the vertex shader: conservative spherical culling bounds.
                _haloQuad.bounds = new Bounds(Vector3.zero,Vector3.one*.78f);
                _haloQuad.UploadMeshData(true);
            }
            var child = new GameObject("GoldenAura");
            child.transform.SetParent(candy,false);
            child.layer = candy.gameObject.layer;
            child.AddComponent<MeshFilter>().sharedMesh = _haloQuad;
            var haloRenderer = child.AddComponent<MeshRenderer>();
            haloRenderer.sharedMaterial = _halo;
            haloRenderer.shadowCastingMode = ShadowCastingMode.Off;
            haloRenderer.receiveShadows = false;
        }

        static bool Ensure()
        {
            if (_models != null && _normal && _gold) return true;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (!shader) return false;
            _atlas = MakeAtlas();
            _normal = MakeMaterial(shader, false);
            var goldShader = Resources.Load<Shader>("GoldenCandyFoil");
            _gold = MakeMaterial(goldShader && goldShader.isSupported ? goldShader : shader, true);
            _models = new Mesh[VariantCount];
            for (int i = 0; i < VariantCount; i++) _models[i] = MakeModel(i);
            return true;
        }

        static Material MakeMaterial(Shader shader, bool gold)
        {
            var m = new Material(shader)
            {
                name = gold ? "Golden candy wrapper" : "Colourful candy wrappers",
                hideFlags = HideFlags.DontSave
            };
            m.SetTexture("_BaseMap", _atlas);
            m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gold ? .65f : .42f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", gold ? .18f : 0f);
            if (gold && m.HasProperty("_EmissionColor"))
            {
                m.SetTexture("_EmissionMap", _atlas);
                m.SetColor("_EmissionColor", new Color(.7f,.52f,.025f));
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return m;
        }

        static Texture2D MakeAtlas()
        {
            Color32[] baseColors =
            {
                new(235,39,61,255), new(26,131,231,255), new(86,196,68,255),
                new(242,124,28,255), new(157,71,221,255), new(255,224,65,255)
            };
            Color32[] dots =
            {
                new(255,185,191,255), new(224,247,255,255), new(235,255,159,255),
                new(255,240,178,255), new(252,211,255,255), new(255,253,215,255)
            };
            var pixels = new Color32[Width * Height];
            for (int tile = 0; tile < 16; tile++)
            for (int y = 0; y < Tile; y++)
            for (int x = 0; x < Tile; x++)
            {
                int variant = tile < 8 ? tile : tile-8;
                variant = Mathf.Clamp(variant,0,GoldIndex);
                bool tail = tile >= 8;
                bool gold = variant == GoldIndex;
                float u = Mathf.Clamp01((x-5f)/(Tile-11f)), v = Mathf.Clamp01((y-5f)/(Tile-11f));
                Color c = baseColors[variant];
                if (tail)
                {
                    // Alternating narrow metallic/crinkled folds around the twisted paper.
                    float pleat = Mathf.Cos((v * 8f + u * .25f) * Mathf.PI * 2f);
                    float fine = Mathf.Cos((v * 16f - u * .7f) * Mathf.PI * 2f);
                    float shine = Mathf.Pow(Mathf.Max(0f,pleat),9f);
                    c *= gold ? .95f + .075f * pleat + .02f * fine : .82f + .12f * pleat + .027f * fine;
                    c = Color.Lerp(c, dots[variant], shine * (gold ? .95f : .42f));
                    // The actual neck has a compressed twist ring and the tip has a narrow crimp.
                    c *= 1f-(gold ? .08f : .17f)*Mathf.Exp(-Mathf.Pow((u-.52f)*16f,2f));
                }
                else
                {
                    if (variant == 1 || variant == 2 || variant == 3)
                    {
                        // Staggered and seam-continuous large cream polka dots.
                        float row = Mathf.Floor(v*4f);
                        float du = Mathf.Repeat(u*3f + (row % 2f)*.5f,1f)-.5f;
                        float dv = Mathf.Repeat(v*4f,1f)-.5f;
                        float r = Mathf.Sqrt(du*du+dv*dv);
                        float mask = 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.235f,.27f,r));
                        c = Color.Lerp(c, dots[variant], mask*.94f);
                    }
                    if (variant == 4)
                    {
                        float stripe = Mathf.Cos((u*4.2f+v*4f)*Mathf.PI*2f);
                        c = Color.Lerp(c,dots[variant],Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.25f,.65f,stripe))*.88f);
                    }
                    if (gold)
                    {
                        // Two cream-gold bands and a broad warm amber centre.
                        float bands = Mathf.Max(Mathf.Exp(-Mathf.Pow((u-.17f)*36f,2f)),
                                                Mathf.Exp(-Mathf.Pow((u-.83f)*36f,2f)));
                        c = Color.Lerp(c,dots[variant],bands*.96f);
                        // Additional diagonal creases repeat around the whole wrapper.
                        float foil = Mathf.Pow(Mathf.Max(0f,Mathf.Cos((v*4f+u*.48f)*Mathf.PI*2f)),10f);
                        c = Color.Lerp(c,dots[variant],foil*.68f);
                        c *= 1.02f + .065f*Mathf.Cos((v-.26f)*Mathf.PI*2f);
                    }
                    // Painted specular swash makes the wrapping glossy even in WorldStyle's flat mode.
                    float lu = (u-.40f)*2.45f, lv = Mathf.DeltaAngle(v*360f,72f)/360f*10f;
                    float sheen = Mathf.Exp(-(lu*lu*2.2f+lv*lv*7f));
                    float thin = Mathf.Exp(-Mathf.Pow((u-.54f)*6f,2f)-Mathf.Pow(Mathf.DeltaAngle(v*360f,82f)/360f*32f,2f));
                    c = Color.Lerp(c, dots[variant], Mathf.Clamp01(sheen*(gold ? .69f : .48f)+thin*.28f));
                    c *= gold ? 1f : .92f + .08f*Mathf.Cos((v-.1f)*Mathf.PI*2f);
                }
                c.a = 1f;
                pixels[(tile/Columns*Tile+y)*Width+(tile%Columns*Tile+x)] = c;
            }
            var atlas = new Texture2D(Width, Height, TextureFormat.RGBA32, true, false)
            {
                name = "Candy wrapper painted atlas", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            return atlas;
        }

        static Vector2 UV(int tile, float u, float v) =>
            new((tile%Columns*Tile+5.5f+u*(Tile-11f))/Width, (tile/Columns*Tile+5.5f+v*(Tile-11f))/Height);

        struct Ring
        {
            public float x, y, z, roll, corrugation, power;
            public Ring(float x, float y, float z, float roll=0f, float corrugation=0f, float power=1f)
            { this.x=x; this.y=y; this.z=z; this.roll=roll; this.corrugation=corrugation; this.power=power; }
            public Vector3 Point(int i,int segments)
            {
                float a = i*Mathf.PI*2f/segments;
                float cy=Mathf.Cos(a), sz=Mathf.Sin(a);
                float pY=Mathf.Sign(cy)*Mathf.Pow(Mathf.Abs(cy),power)*y;
                float pZ=Mathf.Sign(sz)*Mathf.Pow(Mathf.Abs(sz),power)*z;
                float fold=i%2==0?1f:-1f;
                pY *= 1f + corrugation * fold; pZ *= 1f + corrugation * fold;
                float cr=Mathf.Cos(roll), sr=Mathf.Sin(roll);
                return new Vector3(x + corrugation*fold*.009f,pY*cr-pZ*sr,pY*sr+pZ*cr);
            }
        }

        sealed class MeshMaker
        {
            readonly List<Vector3> v = new();
            readonly List<Vector2> uv = new();
            readonly List<int> tri = new();
            void Vertex(Vector3 p, Vector2 tex) { v.Add(p); uv.Add(tex); }

            // Rings are ordered left to right along X. Winding gives outward-facing normals.
            public void Surface(Ring[] rings,int segments,int tile)
            {
                for (int r=0;r<rings.Length-1;r++)
                for (int i=0;i<segments;i++)
                {
                    int f=v.Count;
                    float u0=(float)r/(rings.Length-1),u1=(float)(r+1)/(rings.Length-1);
                    float t0=(float)i/segments,t1=(float)(i+1)/segments;
                    Vertex(rings[r].Point(i,segments), UV(tile,u0,t0));
                    Vertex(rings[r].Point(i+1,segments), UV(tile,u0,t1));
                    Vertex(rings[r+1].Point(i+1,segments), UV(tile,u1,t1));
                    Vertex(rings[r+1].Point(i,segments), UV(tile,u1,t0));
                    tri.Add(f);tri.Add(f+1);tri.Add(f+2);tri.Add(f);tri.Add(f+2);tri.Add(f+3);
                }
            }

            public void Cap(Ring ring,int segments,int tile,bool right)
            {
                for (int i=0;i<segments;i++)
                {
                    int f=v.Count;
                    float t0=(float)i/segments,t1=(float)(i+1)/segments;
                    Vertex(new Vector3(ring.x+(right?-.005f:.005f),0,0),UV(tile,.5f,(t0+t1)*.5f));
                    Vertex(ring.Point(i,segments),UV(tile, right?1f:0f,t0));
                    Vertex(ring.Point(i+1,segments),UV(tile,right?1f:0f,t1));
                    tri.Add(f);tri.Add(f+(right?1:2));tri.Add(f+(right?2:1));
                }
            }

            public Mesh Finish(string name)
            {
                var m=new Mesh { name=name,hideFlags=HideFlags.DontSave };
                m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(tri,0);
                m.RecalculateNormals();m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }

        static Mesh MakeModel(int kind)
        {
            // Cross-section, length, flattening and shape differ, not only the wrapper colour.
            float[] lengths={.099f,.093f,.105f,.088f,.095f,.100f};
            float[] rY={.063f,.059f,.069f,.054f,.064f,.069f};
            float[] rZ={.058f,.068f,.062f,.077f,.063f,.062f};
            float[] powers={1f,.48f,1f,.78f,.57f,.82f};
            float length=lengths[kind], y=rY[kind], z=rZ[kind], p=powers[kind];
            float shoulder=kind==2?.83f:kind==1?.89f:.69f;
            int n=kind==GoldIndex?10:12;
            var model = new MeshMaker();
            Ring[] body =
            {
                new(-length,y*.30f,z*.30f,0f,0f,p),
                new(-length*shoulder,y*.72f,z*.72f,0f,0f,p),
                new(-length*.36f,y,z,0f,0f,p),
                new(length*.36f,y,z,0f,0f,p),
                new(length*shoulder,y*.72f,z*.72f,0f,0f,p),
                new(length,y*.30f,z*.30f,0f,0f,p)
            };
            model.Surface(body,n,kind);
            model.Cap(body[0],n,kind,false);
            model.Cap(body[body.Length-1],n,kind,true);
            // Pleated fan tails narrow at the twist, spread at the end and turn in opposite directions.
            float tip=length+.073f, twist=length+.025f;
            float spread=kind==3?.064f:kind==4?.051f:.058f;
            float roll=kind==1?.38f:kind==2?-.29f:.16f;
            Ring[] left =
            {
                new(-tip,spread,.031f,-roll,.26f),
                new(-tip+.015f,spread*.73f,.028f,-roll-.25f,.17f),
                new(-twist,.019f,.018f,-roll-.71f,.10f),
                new(-length+.009f,.021f,.022f,0f,.07f)
            };
            Ring[] right =
            {
                new(length-.009f,.021f,.022f,0f,.07f),
                new(twist,.019f,.018f,roll+.71f,.10f),
                new(tip-.015f,spread*.73f,.028f,roll+.25f,.17f),
                new(tip,spread,.031f,roll,.26f)
            };
            model.Surface(left,n,kind+8);model.Surface(right,n,kind+8);
            model.Cap(left[0],n,kind+8,false);model.Cap(right[right.Length-1],n,kind+8,true);
            return model.Finish(Names[kind]+" mesh");
        }
    }
}

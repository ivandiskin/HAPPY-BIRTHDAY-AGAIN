using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HBA
{
    // Birthday wishes are a constellation of stars; all economy remains in Progress/WishData.
    public class WishScreen : MonoBehaviour
    {
        static Color C(uint rgb) => new Color32((byte)(rgb >> 16),(byte)(rgb >> 8),(byte)rgb,255);
        static readonly Color Ink=C(0x392642), Cream=C(0xFFF5DF), Gold=C(0xFFC65D),
            Pink=C(0xFF7FB8), Mint=C(0xB6F0C3), Lilac=C(0xDCCAF4);
        static readonly Color[] Accents={C(0xFFD479),C(0xFF9E99),C(0x94DEEA),C(0xF7A4DF),C(0xA5E1A6),C(0xB6AAF8),C(0xF9B37F)};
        sealed class Card
        {
            public RectTransform root, illustration;
            public Button button;
            public Image rim, paper, icon, badge, glow, sparkle;
            public Image[] pips;

            public Color accent;
            public float pulse;
        }

        Game _g;
        Canvas _canvas;
        GameObject _root;
        Text _candy,_infoBody,_buyText;
        Image _buyFace,_buyIcon;
        Button _buy;
        readonly Dictionary<WishData,Card> _nodes=new();
        readonly Dictionary<WishKind,Sprite> _icons=new();
        readonly List<Object> _generated=new();
        WishData _hover;
        Sprite _round,_candyIcon,_lockIcon,_checkIcon,_star,_halo,_spark,_dot;
        bool _subscribed;
        public bool IsOpen{get;private set;}

        public static WishScreen Create(Game g)
        {
            var c=Ui.Canvas("Wishes",20,g.transform);
            c.GetComponent<CanvasScaler>().screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var s=c.gameObject.AddComponent<WishScreen>();
            s._canvas=c;s._g=g;s.Build();
            Progress.Changed+=s.OnProgress;s._subscribed=true;
            return s;
        }
        void OnDestroy()
        {
            if(_subscribed)Progress.Changed-=OnProgress;
            foreach(var obj in _generated)if(obj)Destroy(obj);
        }
        void OnProgress(){if(IsOpen&&_root&&_candy)Refresh();}

        void Build()
        {
            if(!FindFirstObjectByType<EventSystem>())
            {
                var es=new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
                es.transform.SetParent(_g.transform,false);
            }
            _root=new GameObject("Root",typeof(RectTransform));
            _root.transform.SetParent(_canvas.transform,false);
            Ui.Stretch((RectTransform)_root.transform,0);
            _root.SetActive(false);
            _round=RoundSprite();
            _star=StarSprite();_halo=MaskIcon("StarGlow",(x,y)=>Mathf.Pow(Mathf.Clamp01(1-Mathf.Sqrt(x*x+y*y)),2f));
            _spark=MaskIcon("Twinkle",(x,y)=>Mathf.Clamp01(1-(Mathf.Abs(x)+Mathf.Abs(y)+Mathf.Abs(x*y)*8)));
            _dot=MaskIcon("LevelDot",(x,y)=>Circle(x,y,0,0,.78f));
            _lockIcon=MaskIcon("Lock",(x,y)=>Mathf.Max(Box(x,y,0,-.22f,.46f,.38f),Ring(x,y,0,.22f,.38f,.12f)*(y>0?1:0)));
            _checkIcon=MaskIcon("Check",(x,y)=>Mathf.Max(Seg(x,y,-.56f,-.02f,-.14f,-.40f,.13f),Seg(x,y,-.14f,-.40f,.55f,.48f,.13f)));
            _candyIcon=Sticker(WishKind.Reward);
            foreach(WishKind k in System.Enum.GetValues(typeof(WishKind))) { WishKind captured=k;_icons[k]=MaskIcon("WishGlyph_"+k,(x,y)=>WishGlyph(captured,x,y)); }

            var bg=Ui.Box(_root.transform,Color.white,"BirthdayNight");
            bg.sprite=Backdrop();Ui.Stretch(bg.rectTransform,0);bg.raycastTarget=true;
            var frame=Ui.Rect("DesignFrame",_root.transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            Label(frame,"Загадай желание",58,TextAnchor.MiddleLeft,Cream,-850,456,1120,100,true,new Vector2(0,.5f));
            // No label or giant HUD plate: just the candy and its count.
            Icon(frame,_candyIcon,Color.white,697,456,75,75,"Candy");
            _candy=Label(frame,"",52,TextAnchor.MiddleRight,Cream,850,456,140,82,true,new Vector2(1,.5f));

            // Loose constellation arrangement instead of a rigid card grid or connecting rails.
            // All seven points stay inside the design frame on both 16:9 and wider windows.
            var skyMap=Ui.Rect("Constellation",frame,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            if(_g.wishes!=null)
            {
                int index=0;
                foreach(var w in _g.wishes)
                {
                    if(!w)continue;
                    var pos=NodePosition(w.kind,index);
                    BuildCard(skyMap,w,index,pos.x,pos.y);
                    index++;
                }
            }

            // Only the selected description, price, and separate completion button.
            var footer=Ui.Box(frame,C(0x16143C),"WishDetails");
            Place(footer.rectTransform,0,-400,1920,280);
            var border=Ui.Box(footer.transform,new Color(.78f,.56f,1f,.38f),"Horizon");
            Place(border.rectTransform,0,139,1920,2);
            _infoBody=Label(footer.transform,"",38,TextAnchor.MiddleCenter,Cream,0,65,1570,108,true);
            _buyFace=Rounded(footer.transform,"BuyWish",Gold,0,-62,282,94);
            _buy=MakeButton(_buyFace);
            _buyIcon=Icon(_buyFace.transform,_candyIcon,Color.white,-72,0,64,64,"CandyPrice");
            _buyText=Label(_buyFace.transform,"",41,TextAnchor.MiddleLeft,Ink,-23,0,175,74,true,new Vector2(0,.5f));
            _buy.onClick.AddListener(()=>{if(_hover)TryBuy(_hover);});
            var morning=Rounded(footer.transform,"GoodMorning",C(0x49458E),750,-62,310,85);
            Label(morning.transform,"Доброе утро  →",28,TextAnchor.MiddleCenter,Cream,0,0,290,74,true);
            MakeButton(morning).onClick.AddListener(Close);
        }

        static Vector2 NodePosition(WishKind kind,int index)
        {
            switch(kind)
            {
                case WishKind.Candle:return new Vector2(-665,208);
                case WishKind.Strength:return new Vector2(-352,34);
                case WishKind.Reach:return new Vector2(-674,-128);
                case WishKind.Reward:return new Vector2(-18,216);
                case WishKind.YardRight:return new Vector2(308,48);
                case WishKind.SleepMask:return new Vector2(38,-124);
                case WishKind.Arch:return new Vector2(683,208);
                default:return new Vector2(-700+index*220,12);
            }
        }

        void BuildCard(RectTransform frame,WishData w,int index,float x,float y)
        {
            var rt=Ui.Rect("Wish_"+w.kind,frame,new Vector2(.5f,.5f),new Vector2(x,y),new Vector2(235,235));
            var hit=rt.gameObject.AddComponent<Image>();hit.color=new Color(1,1,1,.001f);
            var button=rt.gameObject.AddComponent<Button>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;
            Color accent=Accents[index%Accents.Length];
            var glow=Icon(rt,_halo,new Color(.80f,.45f,1f,.92f),0,2,340,340,"StarBloom");
            var art=Ui.Rect("StarIllustration",rt,new Vector2(.5f,.5f),new Vector2(0,6),new Vector2(210,210));
            Icon(art,_star,C(0x18133D),0,-8,213,213,"StarShadow");
            var rim=Icon(art,_star,C(0x9F7DF1),0,0,210,210,"StarRim");
            var paper=Icon(art,_star,Cream,0,0,192,192,"StarFace");
            var icon=Icon(art,_icons.TryGetValue(w.kind,out var glyph)?glyph:_candyIcon,C(0x3B2869),0,-1,69,69,"WishGlyph");
            var sparkle=Icon(art,_spark,Cream,82,61,36,36,"SelectionSpark");
            // Tiny level lights rather than text or visible bars.
            int count=Mathf.Clamp(w.maxLevel,1,8);
            var pips=new Image[count];
            for(int i=0;i<count;i++)
                pips[i]=Icon(rt,_dot,C(0x6F64A6),(i-(count-1)*.5f)*18,-101,11,11,"LevelLight"+i);
            var badge=Icon(art,_lockIcon,C(0x332557),61,-60,32,32,"StatusBadge");
            var hover=rt.gameObject.AddComponent<WishHover>();
            hover.onEnter=()=>{if(_hover!=w){_hover=w;Refresh();}};
            button.onClick.AddListener(()=>{_hover=w;Refresh();});
            _nodes[w]=new Card{root=rt,illustration=art,button=button,rim=rim,paper=paper,icon=icon,glow=glow,sparkle=sparkle,badge=badge,pips=pips,accent=accent};
        }

        Button MakeButton(Image img)
        {
            img.raycastTarget=true;
            var b=img.gameObject.AddComponent<Button>();b.targetGraphic=img;
            var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(1,.96f,.86f);
            colors.pressedColor=new Color(.79f,.75f,.76f);colors.selectedColor=new Color(1,.96f,.88f);
            colors.disabledColor=new Color(.8f,.8f,.8f);b.colors=colors;return b;
        }
        Image Rounded(Transform p,string name,Color color,float x,float y,float width,float height)
        {
            var img=Ui.Box(p,color,name);img.sprite=_round;img.type=Image.Type.Sliced;
            Place(img.rectTransform,x,y,width,height);return img;
        }
        static Image Icon(Transform p,Sprite sprite,Color color,float x,float y,float width,float height,string name)
        {
            var img=Ui.Box(p,color,name);img.sprite=sprite;img.preserveAspect=true;
            Place(img.rectTransform,x,y,width,height);return img;
        }
        static Text Label(Transform p,string text,int size,TextAnchor align,Color color,float x,float y,float width,float height,bool bold=false,Vector2? pivot=null)
        {
            var t=Ui.Label(p,text,size,align,color);Place(t.rectTransform,x,y,width,height,pivot);
            t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;t.verticalOverflow=VerticalWrapMode.Truncate;
            t.resizeTextForBestFit=true;t.resizeTextMinSize=Mathf.Max(14,Mathf.RoundToInt(size*.70f));t.resizeTextMaxSize=size;
            return t;
        }
        static void Place(RectTransform rt,float x,float y,float w,float h,Vector2? pivot=null)
        {
            rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);rt.pivot=pivot??new Vector2(.5f,.5f);
            rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(w,h);
        }
        public enum NodeState {Locked,Maxed,Affordable,TooExpensive}
        public NodeState StateOf(WishData w)
        {
            int lvl=Progress.Level(w.kind);
            if(w.requires&&Progress.Level(w.requires.kind)<w.requiresLevel)return NodeState.Locked;
            if(lvl>=w.maxLevel)return NodeState.Maxed;
            return Progress.D.candy>=w.CostAt(lvl)?NodeState.Affordable:NodeState.TooExpensive;
        }
        public bool TryBuy(WishData w)
        {
            if(!w||StateOf(w)!=NodeState.Affordable)return false;
            int cost=w.CostAt(Progress.Level(w.kind));
            if(!Progress.Spend(cost))return false;
            Progress.LevelUp(w.kind);
            if(_g.sfx)Sfx.Play2D(_g.sfx.buy,.9f);
            if(_nodes.TryGetValue(w,out var card))card.pulse=1f;
            _g.OnWishBought(w);Refresh();return true;
        }
        public void Open()
        {
            IsOpen=true;_hover=null;
            foreach(var kv in _nodes)if(StateOf(kv.Key)==NodeState.Affordable){_hover=kv.Key;break;}
            if(!_hover)foreach(var kv in _nodes)if(StateOf(kv.Key)!=NodeState.Locked){_hover=kv.Key;break;}
            if(!_hover)foreach(var kv in _nodes){_hover=kv.Key;break;}
            _root.SetActive(true);PlayerMotor.LockCursor(false);Refresh();
            if(_hover&&_nodes.TryGetValue(_hover,out var n)&&EventSystem.current)EventSystem.current.SetSelectedGameObject(n.button.gameObject);
        }
        public void Close()
        {
            if(!IsOpen)return;IsOpen=false;
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            _root.SetActive(false);_g.OnWishesClosed();
        }
        void Update()
        {
            if(!IsOpen)return;
            float dt=Time.unscaledDeltaTime;
            foreach(var kv in _nodes)
            {
                var n=kv.Value;bool selected=kv.Key==_hover;
                n.pulse=Mathf.MoveTowards(n.pulse,0,dt*2.7f);
                float bounce=Mathf.Sin(n.pulse*Mathf.PI)*.13f;
                float scale=selected?1.10f:1f;
                n.root.localScale=Vector3.Lerp(n.root.localScale,Vector3.one*scale,1-Mathf.Exp(-dt*18));
                n.illustration.localScale=Vector3.one*(1+bounce);
                n.illustration.localEulerAngles=new Vector3(0,0,Mathf.Sin(n.pulse*Mathf.PI*2)*4);
                if(selected)
                {
                    float breath=.90f+.10f*Mathf.Sin(Time.unscaledTime*2.1f);
                    n.glow.color=new Color(.96f,.46f,1f,.94f*breath);
                }
            }
        }
        void Refresh()
        {
            if(!_candy)return;
            _candy.text=Progress.D.candy.ToString();
            foreach(var kv in _nodes)
            {
                var w=kv.Key;var n=kv.Value;int lvl=Progress.Level(w.kind);var state=StateOf(w);
                bool selected=w==_hover;
                // Even unaffordable and locked stars remain inviting; colors encode state.
                Color face=state==NodeState.Locked?C(0x6C69BD):state==NodeState.Maxed?C(0xFFCF72):
                    state==NodeState.Affordable?C(0xFFF3C8):C(0xC6BFF9);
                n.paper.color=selected&&state!=NodeState.Locked?Cream:face;
                n.rim.color=selected?C(0xFF94E6):state==NodeState.Maxed?C(0xEBAF4D):C(0x8580D8);
                n.icon.color=state==NodeState.Locked?C(0x35316B):C(0x392761);
                n.glow.color=selected?new Color(.96f,.46f,1f,.94f):
                    state==NodeState.Affordable?new Color(.96f,.76f,.45f,.54f):
                    state==NodeState.Maxed?new Color(.98f,.68f,.25f,.52f):new Color(.53f,.46f,1f,.33f);
                n.sparkle.gameObject.SetActive(selected);
                for(int i=0;i<n.pips.Length;i++)
                    n.pips[i].color=i<lvl?Gold:C(0x5C5A99);
                n.badge.gameObject.SetActive(state==NodeState.Locked||state==NodeState.Maxed);
                n.badge.sprite=state==NodeState.Maxed?_checkIcon:_lockIcon;
                n.badge.color=state==NodeState.Maxed?C(0x664529):C(0x25234E);
            }
            var h=_hover;
            if(!h)
            {
                _infoBody.text="Выбери желание";_buy.interactable=false;_buyFace.color=C(0x5C588F);
                _buyIcon.sprite=_lockIcon;_buyIcon.color=Cream;_buyText.text="";return;
            }
            int level=Progress.Level(h.kind);var current=StateOf(h);
            _infoBody.text=string.IsNullOrWhiteSpace(h.description)?h.title:h.description;
            bool affordable=current==NodeState.Affordable;
            _buy.interactable=affordable;
            _buyFace.color=affordable?Gold:current==NodeState.TooExpensive?C(0x6B5CA8):C(0x524D85);
            _buyText.color=affordable?Ink:Cream;
            _buyIcon.sprite=current==NodeState.Locked?_lockIcon:current==NodeState.Maxed?_checkIcon:_candyIcon;
            _buyIcon.color=current==NodeState.Locked||current==NodeState.Maxed?Cream:Color.white;
            _buyText.text=current==NodeState.Maxed?"":h.CostAt(level).ToString();
            Place(_buyIcon.rectTransform,current==NodeState.Maxed?0:-72,0,64,64);
        }

        Sprite StarSprite()
        {
            var polygon=new Vector2[10];
            for(int i=0;i<10;i++)
            {
                float ang=(90+i*36)*Mathf.Deg2Rad;
                float r=i%2==0?.94f:.50f;
                polygon[i]=new Vector2(Mathf.Cos(ang)*r,Mathf.Sin(ang)*r);
            }
            return MaskIcon("ConstellationStar",(x,y)=>
            {
                var p=new Vector2(x,y);bool inside=false;float dist=10;
                for(int i=0,j=9;i<10;j=i++)
                {
                    Vector2 a=polygon[i],b=polygon[j],d=b-a;
                    if((a.y>y)!=(b.y>y)&&x<(b.x-a.x)*(y-a.y)/(b.y-a.y)+a.x)inside=!inside;
                    dist=Mathf.Min(dist,(p-(a+d*Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude))).magnitude);
                }
                return Mathf.Clamp01(.5f+(inside?dist:-dist)*100);
            },192);
        }

        static float WishGlyph(WishKind kind,float x,float y)
        {
            float M(params float[] a){float result=0;foreach(float f in a)result=Mathf.Max(result,f);return result;}
            switch(kind)
            {
                case WishKind.Candle:
                    return M(Box(x,y,0,-.25f,.25f,.48f),Ell(x,y,0,.46f,.19f,.27f),Seg(x,y,0,.30f,0,.43f,.07f));
                case WishKind.Strength:
                    return M(Box(x,y,0,-.10f,.53f,.40f),Circle(x,y,-.39f,.30f,.18f),Circle(x,y,-.13f,.40f,.18f),
                        Circle(x,y,.13f,.40f,.18f),Circle(x,y,.40f,.28f,.18f),Box(x,y,0,-.59f,.34f,.17f));
                case WishKind.Reach:
                    return M(Seg(x,y,-.48f,.55f,-.48f,-.16f,.17f),Seg(x,y,-.48f,-.16f,-.23f,-.48f,.17f),
                        Seg(x,y,-.23f,-.48f,.23f,-.48f,.17f),Seg(x,y,.23f,-.48f,.48f,-.16f,.17f),Seg(x,y,.48f,-.16f,.48f,.55f,.17f));
                case WishKind.Reward:
                    float a=(x+y)*.707107f,b=(y-x)*.707107f;
                    float wrap=Mathf.Abs(a)>.26f&&Mathf.Abs(a)<.82f?Mathf.Clamp01((.15f+.24f*(Mathf.Abs(a)-.26f)/.56f-Mathf.Abs(b))*65):0;
                    return Mathf.Max(wrap,Circle(x,y,0,0,.38f));
                case WishKind.YardRight:
                    return M(Box(x,y,-.27f,-.42f,.10f,.29f),Box(x,y,.34f,-.43f,.08f,.23f),
                        Circle(x,y,-.27f,.16f,.38f),Circle(x,y,.34f,.13f,.27f));
                case WishKind.SleepMask:
                    return M(Ell(x,y,-.32f,.05f,.40f,.34f),Ell(x,y,.32f,.05f,.40f,.34f),Box(x,y,0,.10f,.35f,.22f))
                        *(1-M(Ell(x,y,-.30f,.05f,.15f,.075f),Ell(x,y,.30f,.05f,.15f,.075f)));
                case WishKind.Arch:
                    return M(Ring(x,y,0,-.07f,.58f,.12f)*(y>=-.07f?1:0),Box(x,y,-.58f,-.35f,.13f,.30f),Box(x,y,.58f,-.35f,.13f,.30f));
                default:return Circle(x,y,0,0,.5f);
            }
        }

        Sprite RoundSprite()
        {
            const int n=80;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);var px=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float qx=Mathf.Max(Mathf.Abs(x-39.5f)-24,0),qy=Mathf.Max(Mathf.Abs(y-39.5f)-24,0);
                byte a=(byte)Mathf.RoundToInt(Mathf.Clamp01(15.5f-Mathf.Sqrt(qx*qx+qy*qy))*255);
                px[y*n+x]=new Color32(255,255,255,a);
            }
            tex.SetPixels32(px);tex.Apply(false,true);tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
            var s=Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(20,20,20,20));
            _generated.Add(s);_generated.Add(tex);return s;
        }
        Sprite Backdrop()
        {
            const int w=960,h=540;var px=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float u=(x+.5f)/w,v=(y+.5f)/h;
                float nebula=Mathf.Exp(-7.5f*((u-.52f)*(u-.52f)+(v-.55f)*(v-.55f)));
                float soft=Mathf.PerlinNoise(u*5+7,v*4+2);
                Color c=Color.Lerp(C(0x17143E),C(0x403FBE),nebula*.78f+soft*.10f);
                float mist=Mathf.Exp(-18*(Mathf.Pow(u-.72f,2)+Mathf.Pow(v-.73f,2)));
                c=Color.Lerp(c,C(0x6E51AC),mist*.25f);
                float grain=(Mathf.PerlinNoise(u*170,v*120)-.5f)*.018f;
                c.r+=grain;c.g+=grain;c.b+=grain;
                // Sparse asymmetric pinpricks at different depths. No visible grid.
                int gx=x/31,gy=y/31;
                float hash=Mathf.Repeat(Mathf.Sin(gx*12.9898f+gy*78.233f)*43758.5453f,1f);
                float hash2=Mathf.Repeat(Mathf.Sin(gx*29.123f+gy*41.91f)*8792.873f,1f);
                if(hash>.77f&&v>.27f)
                {
                    float lx=x%31-(6+hash2*18),ly=y%31-(6+hash*18);
                    float radius=.38f+hash2*.8f;
                    float dot=Mathf.Clamp01(radius+1-Mathf.Sqrt(lx*lx+ly*ly));
                    c=Color.Lerp(c,C(0xCEC2FF),dot*(.16f+hash2*.36f));
                }
                px[y*w+x]=c;
            }
            return SpriteFrom("BirthdayConstellation",w,h,px);
        }
        Sprite SpriteFrom(string name,int w,int h,Color32[] px)
        {
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);tex.name=name;tex.SetPixels32(px);
            tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;tex.Apply(false,true);
            var s=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f));
            _generated.Add(s);_generated.Add(tex);return s;
        }
        Sprite MaskIcon(string name,System.Func<float,float,float> f,int n=72)
        {
            var p=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)p[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(Mathf.Clamp01(f((x+.5f)/n*2-1,(y+.5f)/n*2-1))*255));
            return SpriteFrom(name,n,n,p);
        }
        static float Circle(float x,float y,float cx,float cy,float r)=>Mathf.Clamp01((r-Vector2.Distance(new Vector2(x,y),new Vector2(cx,cy)))*65+.5f);
        static float Ell(float x,float y,float cx,float cy,float rx,float ry)=>Mathf.Clamp01((1-Mathf.Sqrt(Mathf.Pow((x-cx)/rx,2)+Mathf.Pow((y-cy)/ry,2)))*40+.5f);
        static float Box(float x,float y,float cx,float cy,float rx,float ry)=>Mathf.Clamp01(Mathf.Min(rx-Mathf.Abs(x-cx),ry-Mathf.Abs(y-cy))*65+.5f);
        static float Ring(float x,float y,float cx,float cy,float r,float width)=>Mathf.Clamp01((width-Mathf.Abs(Vector2.Distance(new Vector2(x,y),new Vector2(cx,cy))-r))*65+.5f);
        static float Seg(float x,float y,float x0,float y0,float x1,float y1,float width)
        {
            var a=new Vector2(x0,y0);var d=new Vector2(x1-x0,y1-y0);var p=new Vector2(x,y);
            return Mathf.Clamp01((width-(p-a-d*Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude)).magnitude)*65+.5f);
        }
        static void Paint(ref Color dst,Color src,float a)
        {
            a=Mathf.Clamp01(a);if(a<=0)return;
            float alpha=a+dst.a*(1-a);
            dst=new Color((src.r*a+dst.r*dst.a*(1-a))/alpha,(src.g*a+dst.g*dst.a*(1-a))/alpha,(src.b*a+dst.b*dst.a*(1-a))/alpha,alpha);
        }
        Sprite Sticker(WishKind kind)
        {
            const int n=160;var px=new Color32[n*n];
            for(int iy=0;iy<n;iy++)for(int ix=0;ix<n;ix++)
            {
                float x=(ix+.5f)/n*2-1,y=(iy+.5f)/n*2-1;
                Color c=Color.clear;
                // Flat hand-painted sticker shapes; layered warm highlights and rich contour.
                float E(float cx,float cy,float rx,float ry)=>Ell(x,y,cx,cy,rx,ry);
                float B(float cx,float cy,float rx,float ry)=>Box(x,y,cx,cy,rx,ry);
                float S(float x0,float y0,float x1,float y1,float w)=>Seg(x,y,x0,y0,x1,y1,w);
                void P(uint rgb,float mask)=>Paint(ref c,C(rgb),mask);
                void Stroke(uint rgb,float ax,float ay,float bx,float by,float width)
                {P(0x583D58,S(ax,ay,bx,by,width+.035f));P(rgb,S(ax,ay,bx,by,width));}
                switch(kind)
                {
                    case WishKind.Candle:
                        P(0x72505A,E(0,-.65f,.76f,.18f));P(0xFFB2A5,E(0,-.60f,.70f,.15f));
                        Stroke(0xFFF0C8,-.24f,-.52f,-.24f,.24f,.145f);Stroke(0xFFB2C7,.23f,-.52f,.23f,.35f,.145f);
                        for(int j=0;j<4;j++){
                            P(0xF395A9,S(-.37f,-.43f+j*.18f,-.10f,-.30f+j*.18f,.045f));
                            P(0xFDE4C5,S(.10f,-.43f+j*.20f,.36f,-.31f+j*.20f,.044f));}
                        Stroke(0x624752,-.24f,.37f,-.24f,.48f,.028f);Stroke(0x624752,.23f,.48f,.23f,.58f,.028f);
                        P(0xE47C44,E(-.24f,.59f,.15f,.23f));P(0xFFDC67,E(-.24f,.58f,.09f,.15f));
                        P(0xE47C44,E(.23f,.70f,.14f,.20f));P(0xFFE184,E(.23f,.69f,.09f,.14f));break;
                    case WishKind.Strength:
                        Stroke(0xEA896E,.03f,-.65f,.05f,-.22f,.28f);
                        P(0x583D58,E(0,-.06f,.57f,.47f));P(0xFFD2A3,E(0,-.06f,.52f,.42f));
                        for(int j=0;j<4;j++){float xx=-.40f+j*.25f;Stroke(0xFFCC9D,xx,.10f,xx,.39f+(j==1?.08f:0),.135f);}
                        Stroke(0xF5B183,-.48f,-.22f,-.13f,-.06f,.14f);
                        P(0xFFC059,S(.56f,.30f,.82f,.52f,.05f));P(0xFFC059,S(.60f,.09f,.87f,.17f,.04f));break;
                    case WishKind.Reach:
                        Stroke(0xF38A98,-.47f,.44f,-.47f,-.20f,.16f);Stroke(0xF38A98,-.47f,-.20f,0,-.53f,.16f);
                        Stroke(0xF38A98,0,-.53f,.47f,-.20f,.16f);Stroke(0xF38A98,.47f,-.20f,.47f,.44f,.16f);
                        P(0xFFE4D0,B(-.47f,.33f,.15f,.16f));P(0xFFE4D0,B(.47f,.33f,.15f,.16f));
                        P(0xF6CD73,S(-.22f,.45f,-.05f,.65f,.05f));P(0xF6CD73,S(.24f,.48f,.04f,.69f,.05f));break;
                    case WishKind.Reward:
                    {
                        float a=(x+y)*.7071068f,b=(y-x)*.7071068f;
                        float wrap=Mathf.Abs(a)>.28f&&Mathf.Abs(a)<.85f?Mathf.Clamp01((.15f+.24f*(Mathf.Abs(a)-.28f)/.57f-Mathf.Abs(b))*65):0;
                        P(0xD85588,wrap);P(0xFFB7DC,wrap*(.55f+.35f*Mathf.Sin(a*22)));
                        P(0x74405D,E(0,0,.43f,.43f));P(0xF2B45D,E(0,0,.38f,.38f));
                        P(0xFFF1BD,Ring(x,y,0,0,.23f,.075f));P(0xE88A4E,E(.06f,-.05f,.11f,.11f));
                        P(0xFFF5CB,E(-.18f,.21f,.09f,.045f));break;
                    }
                    case WishKind.YardRight:
                        Stroke(0xAA714A,-.32f,-.72f,-.32f,.24f,.12f);
                        Stroke(0xAA714A,.36f,-.65f,.36f,.18f,.10f);
                        P(0x487B58,E(-.34f,.28f,.48f,.45f));P(0x97D084,E(-.36f,.34f,.42f,.36f));
                        P(0x4E8659,E(.38f,.22f,.39f,.38f));P(0xC6E29B,E(.35f,.29f,.34f,.31f));
                        P(0xFAD07B,E(-.45f,.53f,.09f,.09f));P(0xF78397,E(.49f,.38f,.08f,.08f));break;
                    case WishKind.SleepMask:
                        Stroke(0xAD91DA,-.82f,.12f,.82f,.12f,.09f);
                        P(0x624F84,E(-.35f,0,.48f,.43f));P(0x624F84,E(.35f,0,.48f,.43f));
                        P(0xB9A0F2,E(-.35f,0,.42f,.36f));P(0xB9A0F2,E(.35f,0,.42f,.36f));P(0xB9A0F2,B(0,.12f,.36f,.22f));
                        P(0x665487,S(-.56f,.04f,-.35f,-.08f,.035f));P(0x665487,S(-.35f,-.08f,-.18f,.04f,.035f));
                        P(0x665487,S(.18f,.04f,.35f,-.08f,.035f));P(0x665487,S(.35f,-.08f,.56f,.04f,.035f));break;
                    case WishKind.Arch:
                        if(y>-.17f){P(0x795570,Ring(x,y,0,-.17f,.66f,.21f));P(0xF48B9D,Ring(x,y,0,-.17f,.78f,.07f));P(0xFFD778,Ring(x,y,0,-.17f,.64f,.07f));P(0x91D7CB,Ring(x,y,0,-.17f,.50f,.07f));}
                        Stroke(0xEFA9BD,-.66f,-.63f,-.66f,-.14f,.18f);Stroke(0xEFA9BD,.66f,-.63f,.66f,-.14f,.18f);
                        P(0xFFEFBC,B(-.66f,-.65f,.24f,.08f));P(0xFFEFBC,B(.66f,-.65f,.24f,.08f));break;
                    default:P(0xFFACB9,E(0,0,.65f,.65f));break;
                }
                if(c.a>0)
                {
                    float paper=(Mathf.PerlinNoise(ix*.21f,iy*.21f)-.5f)*.04f;
                    c.r=Mathf.Clamp01(c.r+paper);c.g=Mathf.Clamp01(c.g+paper);c.b=Mathf.Clamp01(c.b+paper);
                }
                px[iy*n+ix]=c;
            }
            return SpriteFrom("BirthdaySticker_"+kind,n,n,px);
        }
    }
}

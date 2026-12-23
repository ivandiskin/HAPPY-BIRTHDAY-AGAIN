using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HBA
{
    // A birthday sticker collection, not a graph. All economy remains in Progress/WishData.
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
            public Image rim, paper, icon, fill, badge;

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
        Sprite _round,_candyIcon,_lockIcon,_checkIcon;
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
            _lockIcon=MaskIcon("Lock",(x,y)=>Mathf.Max(Box(x,y,0,-.22f,.46f,.38f),Ring(x,y,0,.22f,.38f,.12f)*(y>0?1:0)));
            _checkIcon=MaskIcon("Check",(x,y)=>Mathf.Max(Seg(x,y,-.56f,-.02f,-.14f,-.40f,.13f),Seg(x,y,-.14f,-.40f,.55f,.48f,.13f)));
            _candyIcon=Sticker(WishKind.Reward);
            foreach(WishKind k in System.Enum.GetValues(typeof(WishKind))) _icons[k]=k==WishKind.Reward?_candyIcon:Sticker(k);

            var bg=Ui.Box(_root.transform,Color.white,"BirthdayNight");
            bg.sprite=Backdrop();Ui.Stretch(bg.rectTransform,0);bg.raycastTarget=true;
            var frame=Ui.Rect("DesignFrame",_root.transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            Label(frame,"Загадай желание",66,TextAnchor.MiddleLeft,Cream,-850,444,1020,100,true,new Vector2(0,.5f));

            var wallet=Rounded(frame,"CandyPouch",C(0x4B3561),705,447,342,98);
            Icon(wallet.transform,_candyIcon,Color.white,-113,0,80,80,"Candy");
            _candy=Label(wallet.transform,"",49,TextAnchor.MiddleLeft,Cream,-52,0,208,84,true,new Vector2(0,.5f));

            // 4 in the first row, 3 centered in the second. No dependency arrows or connectors.
            if(_g.wishes!=null)
            {
                int index=0;
                foreach(var w in _g.wishes)
                {
                    if(!w)continue;
                    int row=index<4?0:1,col=index<4?index:index-4;
                    float x=(col-(row==0?1.5f:1f))*420f;
                    BuildCard(frame,w,index,x,row==0?220f:-60f);
                    index++;
                }
            }

            // Minimal footer: description in the middle and nothing competing with the price.
            Rounded(frame,"FooterShadow",C(0x1A162A),0,-389,1772,234);
            var footer=Rounded(frame,"WishDetails",C(0x352947),0,-378,1772,234);
            _infoBody=Label(footer.transform,"",38,TextAnchor.MiddleCenter,Cream,0,48,1380,102,true);

            _buyFace=Rounded(footer.transform,"BuyWish",Gold,0,-57,296,88);
            _buy=MakeButton(_buyFace);
            _buyIcon=Icon(_buyFace.transform,_candyIcon,Color.white,-73,0,64,64,"CandyPrice");
            _buyText=Label(_buyFace.transform,"",38,TextAnchor.MiddleLeft,Ink,-24,0,180,72,true,new Vector2(0,.5f));
            _buy.onClick.AddListener(()=>{if(_hover)TryBuy(_hover);});

            var morning=Rounded(footer.transform,"GoodMorning",C(0x5A4775),680,-57,335,88);
            Label(morning.transform,"Доброе утро  →",28,TextAnchor.MiddleCenter,Cream,0,0,315,75,true);
            MakeButton(morning).onClick.AddListener(Close);
        }

        void BuildCard(RectTransform frame,WishData w,int index,float x,float y)
        {
            var rt=Ui.Rect("Wish_"+w.kind,frame,new Vector2(.5f,.5f),new Vector2(x,y),new Vector2(390,250));
            var hit=rt.gameObject.AddComponent<Image>();hit.color=new Color(1,1,1,.001f);
            var button=rt.gameObject.AddComponent<Button>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;
            Color accent=Accents[index%Accents.Length];
            Rounded(rt,"StickerShadow",C(0x20182F),0,-9,390,250);
            var rim=Rounded(rt,"SelectionRim",accent,0,0,390,250);
            var paper=Rounded(rt,"Paper",Cream,0,0,374,234);
            var art=Ui.Rect("Illustration",paper.transform,new Vector2(.5f,.5f),new Vector2(0,5),new Vector2(215,215));
            Rounded(art,"ColorSwatch",accent,0,0,215,195);
            var icon=Icon(art,_icons.TryGetValue(w.kind,out var sticker)?sticker:_candyIcon,Color.white,0,0,215,215,"StickerIcon");
            // Tiny, non-textual level indicator; no price, titles or copy on stickers.
            var track=Rounded(paper.transform,"LevelTrack",C(0xDDCCE2),0,-104,140,8);
            var fill=Rounded(track.transform,"LevelFill",accent,0,0,140,8);
            fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;
            fill.rectTransform.offsetMin=Vector2.zero;fill.rectTransform.offsetMax=Vector2.zero;
            fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;
            var badge=Icon(paper.transform,_lockIcon,Ink,151,83,38,38,"StatusBadge");
            var hover=rt.gameObject.AddComponent<WishHover>();
            hover.onEnter=()=>{if(_hover!=w){_hover=w;Refresh();}};
            button.onClick.AddListener(()=>{_hover=w;Refresh();});
            _nodes[w]=new Card{root=rt,illustration=art,button=button,rim=rim,paper=paper,icon=icon,fill=fill,badge=badge,accent=accent};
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
                var n=kv.Value;
                n.pulse=Mathf.MoveTowards(n.pulse,0,dt*2.7f);
                float bounce=Mathf.Sin(n.pulse*Mathf.PI)*.10f;
                float scale=kv.Key==_hover?1.028f:1f;
                n.root.localScale=Vector3.Lerp(n.root.localScale,Vector3.one*scale,1-Mathf.Exp(-dt*18));
                n.illustration.localScale=Vector3.one*(1+bounce);
                n.illustration.localEulerAngles=new Vector3(0,0,Mathf.Sin(n.pulse*Mathf.PI*2)*3);
            }
        }
        void Refresh()
        {
            if(!_candy)return;
            _candy.text=Progress.D.candy.ToString();
            foreach(var kv in _nodes)
            {
                var w=kv.Key;var n=kv.Value;int lvl=Progress.Level(w.kind);var state=StateOf(w);
                n.rim.color=w==_hover?Gold:C(0x725779);
                n.paper.color=state==NodeState.Locked?C(0xE8DDF0):Cream;
                n.icon.color=state==NodeState.Locked?new Color(.83f,.83f,.88f,1):Color.white;
                n.fill.fillAmount=w.maxLevel>0?Mathf.Clamp01((float)lvl/w.maxLevel):0;
                n.fill.color=state==NodeState.Maxed?C(0x78BD8A):C(0x9C78C2);
                n.badge.gameObject.SetActive(state==NodeState.Locked||state==NodeState.Maxed);
                n.badge.sprite=state==NodeState.Maxed?_checkIcon:_lockIcon;
            }
            var h=_hover;
            if(!h)
            {
                _infoBody.text="Выбери желание";_buy.interactable=false;_buyFace.color=C(0x806C99);
                _buyIcon.sprite=_lockIcon;_buyIcon.color=Cream;_buyText.text="";return;
            }
            int level=Progress.Level(h.kind);var current=StateOf(h);
            _infoBody.text=string.IsNullOrWhiteSpace(h.description)?h.title:h.description;
            bool affordable=current==NodeState.Affordable;
            _buy.interactable=affordable;_buyFace.color=affordable?Gold:current==NodeState.TooExpensive?C(0xA96985):C(0x806C99);
            _buyText.color=affordable?Ink:Cream;
            _buyIcon.sprite=current==NodeState.Locked?_lockIcon:current==NodeState.Maxed?_checkIcon:_candyIcon;
            _buyIcon.color=current==NodeState.Locked||current==NodeState.Maxed?Cream:Color.white;
            _buyText.text=current==NodeState.Maxed?"":h.CostAt(level).ToString();
            Place(_buyIcon.rectTransform,current==NodeState.Maxed?0:-73,0,64,64);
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
            const int w=768,h=432;var px=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float u=(x+.5f)/w,v=(y+.5f)/h;
                float rad=Mathf.Clamp01((u-.44f)*(u-.44f)*1.6f+(v-.57f)*(v-.57f)*1.6f);
                Color c=Color.Lerp(C(0x634879),C(0x292039),rad);
                float grain=(Mathf.PerlinNoise(u*89,v*73)-.5f)*.025f;
                c.r+=grain;c.g+=grain;c.b+=grain;
                // A restrained confetti print, away from text. No lines between stickers.
                int gx=x/48,gy=y/48;float lx=x%48-20-7*Mathf.Sin(gx*15+gy*4),ly=y%48-22-8*Mathf.Cos(gy*9+gx*2);
                if((gx+gy*2)%5==0&&u>.03f&&u<.97f&&v>.08f&&v<.96f)
                {
                    float dot=Mathf.Clamp01(2.3f-Mathf.Sqrt(lx*lx+ly*ly));
                    c=Color.Lerp(c,C(0xDBA7D5),dot*.42f);
                }
                px[y*w+x]=c;
            }
            return SpriteFrom("BirthdayNight",w,h,px);
        }
        Sprite SpriteFrom(string name,int w,int h,Color32[] px)
        {
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);tex.name=name;tex.SetPixels32(px);
            tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;tex.Apply(false,true);
            var s=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f));
            _generated.Add(s);_generated.Add(tex);return s;
        }
        Sprite MaskIcon(string name,System.Func<float,float,float> f)
        {
            const int n=72;var p=new Color32[n*n];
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

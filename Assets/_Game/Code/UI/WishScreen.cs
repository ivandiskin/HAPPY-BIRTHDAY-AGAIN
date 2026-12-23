using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Полноэкранная карта желаний: ветки, состояния узлов и единая нижняя карточка.</summary>
    public class WishScreen : MonoBehaviour
    {
        static readonly Color Night = new(0.035f, 0.025f, 0.18f);
        static readonly Color Ink = new(0.075f, 0.045f, 0.32f);
        static readonly Color White = new(1f, 0.97f, 0.99f);
        static readonly Color Pink = new(1f, 0.32f, 0.80f);
        static readonly Color Lavender = new(0.73f, 0.69f, 1f);
        static readonly Color Gold = new(1f, 0.79f, 0.25f);

        sealed class NodeView
        {
            public RectTransform root;
            public Button button;
            public Image star, glyph, halo;
            public Text title, level;
        }
        sealed class LinkView
        {
            public WishData target;
            public Image line;
        }

        Game _g;
        Canvas _canvas;
        GameObject _root;
        Text _candy, _infoTitle, _infoBody, _infoValue, _infoCost, _infoStatus;
        readonly Dictionary<WishData, NodeView> _nodes = new();
        readonly List<LinkView> _links = new();
        readonly List<Object> _generated = new();
        WishData _hover;
        Sprite _star, _halo, _pill, _lockIcon, _checkIcon, _candyIcon;
        readonly Dictionary<WishKind, Sprite> _icons = new();
        bool _subscribed;

        public bool IsOpen { get; private set; }

        public static WishScreen Create(Game g)
        {
            var c = Ui.Canvas("Wishes", 20, g.transform);
            // The art-directed composition stays within an invariant 16:9 design frame.
            // Ultrawide/narrow displays keep the backdrop but do not crop graph nodes.
            c.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var w = c.gameObject.AddComponent<WishScreen>();
            w._g = g;
            w._canvas = c;
            w.Build();
            Progress.Changed += w.OnProgress;
            w._subscribed = true;
            return w;
        }

        void OnDestroy()
        {
            if (_subscribed) Progress.Changed -= OnProgress;
            foreach (var resource in _generated) if (resource) Destroy(resource);
        }

        void OnProgress()
        {
            if (IsOpen && _root && _candy) Refresh();
        }

        void Build()
        {
            if (!FindFirstObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(_g.transform, false);
            }
            _root = new GameObject("Root", typeof(RectTransform));
            _root.SetActive(false);
            _root.transform.SetParent(_canvas.transform, false);
            Ui.Stretch((RectTransform)_root.transform, 0);

            _star = CreateStar();
            _halo = MakeSprite("WishHalo", 96, (x, y) => {
                float d = Mathf.Sqrt(x*x+y*y);
                float ring = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.035f, 0.13f, Mathf.Abs(d - 0.69f)));
                float glow = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.99f, d))) * 0.24f;
                return Mathf.Clamp01(ring * 0.76f + glow);
            });
            _pill = MakeSprite("WishButton", 96, (x, y) => {
                float qx = Mathf.Max(Mathf.Abs(x)-0.72f, 0f), qy = Mathf.Max(Mathf.Abs(y)-0.72f, 0f);
                return Mathf.Clamp01((0.24f-Mathf.Sqrt(qx*qx+qy*qy))*48f);
            });
            _lockIcon = MakeSprite("LockGlyph", 72, Lock);
            _checkIcon = MakeSprite("CheckGlyph", 72, (x,y)=>Mathf.Max(Segment(x,y,-0.52f,-0.02f,-0.12f,-0.42f,0.13f),Segment(x,y,-0.12f,-0.42f,0.57f,0.43f,0.13f)));
            _candyIcon = MakeSprite("CandyGlyph", 72, Candy);
            foreach (WishKind k in System.Enum.GetValues(typeof(WishKind)))
            {
                WishKind captured = k;
                _icons[k] = MakeSprite("Wish_"+k,96,(x,y)=>Glyph(captured,x,y));
            }

            var bg = Ui.Box(_root.transform, Color.white, "CobaltBackdrop");
            bg.sprite = Backdrop();
            bg.type = Image.Type.Simple;
            Ui.Stretch(bg.rectTransform, 0);
            bg.raycastTarget = true;

            var title = MakeText(_root.transform, "ЖЕЛАНИЯ  II", 72, TextAnchor.MiddleLeft, White,
                new Vector2(0,1), new Vector2(62,-28), new Vector2(930,110), new Vector2(0,1), true);
            var titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0.84f,0.10f,0.85f,0.8f);
            titleShadow.effectDistance = new Vector2(-6f,-3f);

            MakeText(_root.transform, "Загадай желание — следующий день изменится.", 27, TextAnchor.MiddleLeft, Lavender,
                new Vector2(0,1), new Vector2(68,-125), new Vector2(1060,58), new Vector2(0,1));

            // HUD balance, no prestige currency.
            var coin = Ui.Box(_root.transform, Gold, "CandyGlyph");
            coin.sprite = _candyIcon;
            Place(coin.rectTransform,new Vector2(1,1),new Vector2(-52,-64),new Vector2(54,54));
            _candy = MakeText(_root.transform, "", 36, TextAnchor.MiddleRight, White,
                new Vector2(1,1),new Vector2(-82,-28),new Vector2(510,74),new Vector2(1,1),true);

            var map = Ui.Rect("WishMap", _root.transform, new Vector2(0.5f,0.5f), new Vector2(0,36), new Vector2(1740,640));
            var hub = new Vector2(-75,4);
            // Root origin is decorative. It doesn't charge anything, grant a skill, or introduce
            // prerequisites. Only authored requires links show an actual lock relation.
            var hubHalo = Ui.Box(map, new Color(0.65f,0.54f,1f,0.36f), "DreamOriginHalo");
            hubHalo.sprite = _halo;
            Place(hubHalo.rectTransform,new Vector2(.5f,.5f),hub,new Vector2(142,142));
            var hubStar = Ui.Box(map,new Color(.62f,.59f,1f,.66f),"DreamOrigin");
            hubStar.sprite = _star;
            Place(hubStar.rectTransform,new Vector2(.5f,.5f),hub,new Vector2(66,66));

            if (_g.wishes != null)
            {
                // Draw lines behind all interactive icons.
                foreach (var w in _g.wishes)
                {
                    if (!w) continue;
                    Vector2 from = w.requires ? NodePos(w.requires) : hub;
                    Vector2 to = NodePos(w);
                    if ((from-to).sqrMagnitude < 10f) continue;
                    var link = Ui.Box(map, Lavender, "WishLink");
                    link.rectTransform.anchorMin = link.rectTransform.anchorMax = new Vector2(.5f,.5f);
                    link.rectTransform.pivot = new Vector2(.5f,.5f);
                    Vector2 d = to-from;
                    link.rectTransform.anchoredPosition = (to+from)/2;
                    link.rectTransform.sizeDelta = new Vector2(d.magnitude, w.requires ? 5f : 3f);
                    link.rectTransform.localEulerAngles = new Vector3(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
                    link.transform.SetAsFirstSibling();
                    _links.Add(new LinkView { target=w,line=link });
                }
                foreach (var w in _g.wishes) if (w) BuildNode(map,w);
            }

            // Footer stays anchored to window edges, while detailed text is readable in fixed
            // reference-width area. All graph clicks and Morning live above this dark strip.
            var footer = Ui.Box(_root.transform,new Color(.036f,.025f,.10f,.99f),"DetailsStrip");
            footer.rectTransform.anchorMin = new Vector2(0,0);
            footer.rectTransform.anchorMax = new Vector2(1,0);
            footer.rectTransform.pivot = new Vector2(.5f,0);
            footer.rectTransform.anchoredPosition = Vector2.zero;
            footer.rectTransform.sizeDelta = new Vector2(0,236);
            var edge = Ui.Box(footer.transform,new Color(.85f,.31f,.78f,.92f),"AccentLine");
            edge.rectTransform.anchorMin = new Vector2(0,1);
            edge.rectTransform.anchorMax = new Vector2(1,1);
            edge.rectTransform.pivot = new Vector2(.5f,1);
            edge.rectTransform.anchoredPosition = Vector2.zero;
            edge.rectTransform.sizeDelta = new Vector2(0,4);

            var panel = Ui.Rect("Info",footer.transform,new Vector2(.5f,0),new Vector2(0,0),new Vector2(1690,236),new Vector2(.5f,0));
            _infoTitle = MakeText(panel,"",52,TextAnchor.MiddleCenter,White,new Vector2(.5f,1),new Vector2(0,-6),new Vector2(1630,68),new Vector2(.5f,1),true);
            var glowText = _infoTitle.gameObject.AddComponent<Shadow>();
            glowText.effectColor = new Color(.70f,.07f,.52f,.75f);
            glowText.effectDistance = new Vector2(-3,-2);
            _infoBody = MakeText(panel,"",29,TextAnchor.MiddleCenter,Lavender,new Vector2(.5f,1),new Vector2(0,-76),new Vector2(1590,65),new Vector2(.5f,1));
            _infoValue = MakeText(panel,"",27,TextAnchor.MiddleLeft,White,new Vector2(0,0),new Vector2(26,18),new Vector2(540,63),new Vector2(0,0),true);
            _infoCost = MakeText(panel,"",40,TextAnchor.MiddleCenter,Gold,new Vector2(.5f,0),new Vector2(0,16),new Vector2(530,66),new Vector2(.5f,0),true);
            _infoStatus = MakeText(panel,"",24,TextAnchor.MiddleRight,Lavender,new Vector2(1,0),new Vector2(-26,18),new Vector2(510,63),new Vector2(1,0),true);

            var done = Ui.Rect("GoodMorning",_root.transform,new Vector2(1,0),new Vector2(-48,263),new Vector2(318,106),new Vector2(1,0));
            var face = done.gameObject.AddComponent<Image>();
            face.sprite = _pill;
            face.color = White;
            var faceShadow = done.gameObject.AddComponent<Shadow>();
            faceShadow.effectColor = new Color(.95f,.15f,.78f,.72f);
            faceShadow.effectDistance = new Vector2(-8,3);
            var doneLabel = MakeText(done,"ДОБРОЕ\nУТРО  >>",31,TextAnchor.MiddleCenter,new Color(.36f,.02f,.74f),
                new Vector2(.5f,.5f),Vector2.zero,new Vector2(290,93),null,true);
            doneLabel.raycastTarget = false;
            var doneButton = done.gameObject.AddComponent<Button>();
            doneButton.targetGraphic = face;
            var colors = doneButton.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f,.84f,.98f);
            colors.pressedColor = new Color(.87f,.64f,1f);
            colors.selectedColor = new Color(1f,.84f,.98f);
            doneButton.colors = colors;
            doneButton.onClick.AddListener(Close);
        }

        static Vector2 NodePos(WishData w)
        {
            switch(w.kind)
            {
                case WishKind.Candle: return new Vector2(-680,170);
                case WishKind.Strength: return new Vector2(-460,-12);
                case WishKind.Reach: return new Vector2(-640,-206);
                case WishKind.YardRight: return new Vector2(-105,210);
                case WishKind.Arch: return new Vector2(300,210);
                case WishKind.Reward: return new Vector2(245,-115);
                case WishKind.SleepMask: return new Vector2(650,35);
                default: return new Vector2(w.treePos.x*300f,w.treePos.y*180f);
            }
        }

        void BuildNode(RectTransform map, WishData w)
        {
            var rt = Ui.Rect("Wish_"+w.kind,map,new Vector2(.5f,.5f),NodePos(w),new Vector2(238,194));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(1f,1f,1f,0.001f);
            hit.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
            var halo = Ui.Box(rt, Pink, "SelectionHalo");
            halo.sprite = _halo;
            Place(halo.rectTransform,new Vector2(.5f,.5f),new Vector2(0,26),new Vector2(168,168));
            var star = Ui.Box(rt, White, "Star");
            star.sprite = _star;
            Place(star.rectTransform,new Vector2(.5f,.5f),new Vector2(0,26),new Vector2(130,130));
            var glyph = Ui.Box(rt, Ink,"WishIcon");
            glyph.sprite = _icons.TryGetValue(w.kind,out var icon)?icon:_candyIcon;
            Place(glyph.rectTransform,new Vector2(.5f,.5f),new Vector2(0,25),new Vector2(66,66));
            var label = MakeText(rt,w.title,25,TextAnchor.MiddleCenter,White,new Vector2(.5f,.5f),new Vector2(0,-60),new Vector2(230,42),null,true);
            var status = MakeText(rt,"",19,TextAnchor.MiddleCenter,Lavender,new Vector2(.5f,.5f),new Vector2(0,-91),new Vector2(220,28));
            var hover = rt.gameObject.AddComponent<WishHover>();
            hover.onEnter = () => { _hover = w; Refresh(); };
            b.onClick.AddListener(() => { _hover=w; TryBuy(w); Refresh(); });
            _nodes[w] = new NodeView{root=rt,button=b,star=star,glyph=glyph,halo=halo,title=label,level=status};
        }

        static Text MakeText(Transform parent,string text,int size,TextAnchor alignment,Color color,
            Vector2 anchor,Vector2 pos,Vector2 bounds,Vector2? pivot=null,bool bold=false)
        {
            var t=Ui.Label(parent,text,size,alignment,color);
            Place(t.rectTransform,anchor,pos,bounds,pivot);
            t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            t.verticalOverflow=VerticalWrapMode.Truncate;
            t.resizeTextForBestFit=true;
            t.resizeTextMinSize=Mathf.Max(15,Mathf.RoundToInt(size*0.70f));
            t.resizeTextMaxSize=size;
            return t;
        }

        static void Place(RectTransform t,Vector2 anchor,Vector2 pos,Vector2 size,Vector2? pivot=null)
        {
            t.anchorMin=t.anchorMax=anchor;
            t.pivot=pivot??new Vector2(.5f,.5f);
            t.anchoredPosition=pos;
            t.sizeDelta=size;
        }

        public enum NodeState { Locked, Maxed, Affordable, TooExpensive }

        public NodeState StateOf(WishData w)
        {
            int lvl = Progress.Level(w.kind);
            if (w.requires && Progress.Level(w.requires.kind) < w.requiresLevel) return NodeState.Locked;
            if (lvl >= w.maxLevel) return NodeState.Maxed;
            return Progress.D.candy >= w.CostAt(lvl) ? NodeState.Affordable : NodeState.TooExpensive;
        }

        public bool TryBuy(WishData w)
        {
            if (StateOf(w) != NodeState.Affordable) return false;
            int cost = w.CostAt(Progress.Level(w.kind));
            if (!Progress.Spend(cost)) return false;
            Progress.LevelUp(w.kind);
            if (_g.sfx) Sfx.Play2D(_g.sfx.buy, 0.9f);
            _g.OnWishBought(w);
            Refresh();
            return true;
        }

        public void Open()
        {
            IsOpen = true;
            _hover = null;
            foreach(var kv in _nodes) if(StateOf(kv.Key)==NodeState.Affordable){_hover=kv.Key;break;}
            if(!_hover) foreach(var kv in _nodes) if(StateOf(kv.Key)!=NodeState.Locked){_hover=kv.Key;break;}
            if(!_hover) foreach(var kv in _nodes){_hover=kv.Key;break;}
            _root.SetActive(true);
            PlayerMotor.LockCursor(false);
            Refresh();
            if(_hover && _nodes.TryGetValue(_hover,out var node) && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(node.button.gameObject);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            _root.SetActive(false);
            _g.OnWishesClosed();
        }

        void Refresh()
        {
            _candy.text=$"КОНФЕТЫ   {Progress.D.candy}";
            foreach (var kv in _nodes)
            {
                var w=kv.Key; var n=kv.Value;
                int lvl=Progress.Level(w.kind);
                bool selected=w==_hover;
                NodeState state=StateOf(w);
                n.halo.gameObject.SetActive(selected);
                n.halo.color=Pink;
                n.root.localScale=Vector3.one*(selected?1.05f:1f);
                n.glyph.sprite=state==NodeState.Locked?_lockIcon:state==NodeState.Maxed?_checkIcon:_icons.TryGetValue(w.kind,out var icon)?icon:_candyIcon;
                n.title.text=w.title;
                switch(state)
                {
                    case NodeState.Locked:
                        n.star.color=selected?new Color(.64f,.57f,.9f):new Color(.14f,.09f,.48f);
                        n.glyph.color=selected?Ink:new Color(.40f,.33f,.83f);
                        n.title.color=selected?White:new Color(.60f,.56f,.88f);
                        n.level.color=Lavender;
                        n.level.text="ЗАКРЫТО";
                        break;
                    case NodeState.Maxed:
                        n.star.color=Gold;
                        n.glyph.color=Ink;
                        n.title.color=White;
                        n.level.color=Gold;
                        n.level.text="СБЫЛОСЬ";
                        break;
                    case NodeState.Affordable:
                        n.star.color=selected?White:new Color(.86f,.82f,1f);
                        n.glyph.color=selected?new Color(.59f,.06f,.59f):Ink;
                        n.title.color=White;
                        n.level.color=Gold;
                        n.level.text=$"{lvl}/{w.maxLevel}  •  {w.CostAt(lvl)}";
                        break;
                    default:
                        n.star.color=selected?new Color(.79f,.74f,.98f):new Color(.39f,.31f,.78f);
                        n.glyph.color=Ink;
                        n.title.color=selected?White:Lavender;
                        n.level.color=Lavender;
                        n.level.text=$"{lvl}/{w.maxLevel}  •  {w.CostAt(lvl)}";
                        break;
                }
            }
            foreach(var link in _links)
            {
                var w=link.target;
                NodeState state=StateOf(w);
                bool bought=Progress.Level(w.kind)>0;
                link.line.color=bought?new Color(1f,.77f,.31f,.65f):
                    state==NodeState.Locked?new Color(.3f,.24f,.82f,.48f):
                    w==_hover?new Color(1f,.63f,.93f,.72f):new Color(.58f,.51f,.98f,.43f);
            }

            var h=_hover;
            if (!h)
            {
                _infoTitle.text="Выбери желание";
                _infoBody.text="Наведи на звезду, чтобы узнать о желании. Нажми, чтобы загадать.";
                _infoValue.text=_infoCost.text=_infoStatus.text="";
                return;
            }
            int level=Progress.Level(h.kind);
            NodeState current=StateOf(h);
            _infoTitle.text=h.title;
            _infoBody.text=h.description;
            _infoValue.text=ValueText(h,level);
            if(current==NodeState.Locked)
            {
                _infoCost.text=$"{h.CostAt(level)} конфет";
                _infoStatus.text=$"Нужно: {h.requires.title} {h.requiresLevel}";
                _infoCost.color=Lavender;
                _infoStatus.color=Lavender;
            }
            else if(current==NodeState.Maxed)
            {
                _infoCost.text="ЖЕЛАНИЕ СБЫЛОСЬ";
                _infoStatus.text="МАКС. УРОВЕНЬ";
                _infoCost.color=Gold;
                _infoStatus.color=Gold;
            }
            else
            {
                _infoCost.text=$"{h.CostAt(level)} конфет";
                _infoStatus.text=current==NodeState.Affordable?"НАЖМИ НА ЗВЕЗДУ":$"НЕ ХВАТАЕТ: {h.CostAt(level)-Progress.D.candy}";
                _infoCost.color=current==NodeState.Affordable?Gold:Lavender;
                _infoStatus.color=current==NodeState.Affordable?White:Pink;
            }
        }

        string ValueText(WishData w, int level)
        {
            var b=_g.balance;
            if (!b) return $"УРОВЕНЬ: {level}/{w.maxLevel}";
            int next=Mathf.Min(level+1,w.maxLevel);
            string a,bv;
            switch(w.kind)
            {
                case WishKind.Candle:
                    a=$"{(b.startCandles+level)*b.secondsPerCandle:0.#} с";
                    bv=$"{(b.startCandles+next)*b.secondsPerCandle:0.#} с (+{b.secondsPerCandle:0.#}с)";
                    break;
                case WishKind.Strength:
                    a=$"{Mathf.Max(1,b.baseHits-level)} удара";
                    bv=$"{Mathf.Max(1,b.baseHits-next)} удара";
                    break;
                case WishKind.Reach:
                    a=level>=b.autoPickupLevel?"Весь двор":$"{b.pickupRadius*(1+b.reachPerLevel*level):0.#}м";
                    bv=next>=b.autoPickupLevel?"Весь двор":$"{b.pickupRadius*(1+b.reachPerLevel*next):0.#}м";
                    break;
                case WishKind.Reward:
                    a=$"{(1+b.rewardPerLevel*level)*100:0}%";
                    bv=$"{(1+b.rewardPerLevel*next)*100:0}%";
                    break;
                case WishKind.YardRight: a=level==0?"1 дерево":"2 дерева";bv="2 дерева";break;
                case WishKind.Arch: a=level==0?"Закрыта":"Открыта";bv="Открыта";break;
                case WishKind.SleepMask: a=level==0?"Нет маски":"Доступна [Q]";bv="Доступна [Q]";break;
                default: a=level.ToString();bv=next.ToString();break;
            }
            return level>=w.maxLevel?$"СЕЙЧАС: {a}":$"{a}  →  {bv}";
        }

        // Texture generation is once per screen; no per-frame allocation or animation flash.
        Sprite Backdrop()
        {
            const int w=768,h=432;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
            tex.name="Wishes Cobalt Gradient";
            tex.filterMode=FilterMode.Bilinear;
            tex.wrapMode=TextureWrapMode.Clamp;
            Color32[] px=new Color32[w*h];
            for(int yy=0;yy<h;yy++)for(int xx=0;xx<w;xx++)
            {
                float u=(xx+.5f)/w,v=(yy+.5f)/h;
                float edge=Mathf.Clamp01((u-.52f)*(u-.52f)*1.8f+(v-.38f)*(v-.38f)*1.22f);
                Color c=Color.Lerp(new Color(.16f,.075f,.92f),new Color(.045f,.025f,.37f),edge);
                float scan=(yy%2==0)?.975f:1f;
                float mottle=(Mathf.PerlinNoise(u*12f,v*7f)-.5f)*.026f;
                c.r=Mathf.Clamp01(c.r*scan+mottle);
                c.g=Mathf.Clamp01(c.g*scan+mottle);
                c.b=Mathf.Clamp01(c.b*scan+mottle);
                px[yy*w+xx]=c;
            }
            tex.SetPixels32(px);tex.Apply(false,true);
            var sprite=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f));
            _generated.Add(sprite);_generated.Add(tex);return sprite;
        }

        Sprite CreateStar()
        {
            Vector2[] polygon=new Vector2[10];
            for(int i=0;i<10;i++)
            {
                float a=(90f+i*36f)*Mathf.Deg2Rad,r=i%2==0?.94f:.50f;
                polygon[i]=new Vector2(Mathf.Cos(a)*r,Mathf.Sin(a)*r);
            }
            return MakeSprite("WishStar",128,(x,y)=>{
                Vector2 p=new Vector2(x,y);
                bool inside=false;
                float dist=10;
                for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
                {
                    Vector2 a=polygon[i],b=polygon[j],d=b-a;
                    if((a.y>y)!=(b.y>y)&&x<(b.x-a.x)*(y-a.y)/(b.y-a.y)+a.x)inside=!inside;
                    dist=Mathf.Min(dist,(p-(a+d*Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude))).magnitude);
                }
                return Mathf.Clamp01(.5f+(inside?dist:-dist)*42f);
            });
        }

        Sprite MakeSprite(string name,int n,System.Func<float,float,float> draw)
        {
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
            tex.name=name;tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                pixels[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(Mathf.Clamp01(draw((x+.5f)/n*2f-1f,(y+.5f)/n*2f-1f))*255f));
            tex.SetPixels32(pixels);tex.Apply(false,true);
            var sprite=Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f));
            _generated.Add(sprite);_generated.Add(tex);return sprite;
        }

        static float Circle(float x,float y,float cx,float cy,float r)
            =>Mathf.Clamp01((r-Vector2.Distance(new Vector2(x,y),new Vector2(cx,cy)))*45f+.5f);
        static float Box(float x,float y,float cx,float cy,float rx,float ry)
            =>Mathf.Clamp01(Mathf.Min(rx-Mathf.Abs(x-cx),ry-Mathf.Abs(y-cy))*45f+.5f);
        static float Segment(float x,float y,float x0,float y0,float x1,float y1,float width)
        {
            Vector2 a=new Vector2(x0,y0),d=new Vector2(x1-x0,y1-y0),p=new Vector2(x,y);
            return Mathf.Clamp01((width-(p-a-d*Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude)).magnitude)*45f+.5f);
        }
        static float M(params float[] a){float n=0;foreach(float f in a)n=Mathf.Max(n,f);return n;}
        static float Candy(float x,float y)
        {
            float a=(x+y)*.707107f,b=(y-x)*.707107f;
            float center=Circle(a,b,0,0,.38f);
            float tails=Mathf.Abs(a)>.29f&&Mathf.Abs(a)<.89f?Mathf.Clamp01((.15f+.26f*((Mathf.Abs(a)-.29f)/.60f)-Mathf.Abs(b))*42f):0f;
            return Mathf.Max(center,tails);
        }
        static float Lock(float x,float y)
        {
            float shackle=Mathf.Min(Circle(x,y,0,.22f,.46f),1f-Circle(x,y,0,.22f,.26f));
            shackle*=y>-.07f?1:0;
            float body=Box(x,y,0,-.26f,.50f,.40f);
            float key=M(Circle(x,y,0,-.23f,.105f),Box(x,y,0,-.38f,.05f,.14f));
            return Mathf.Max(shackle,body*(1-key));
        }
        static float Glyph(WishKind kind,float x,float y)
        {
            switch(kind)
            {
                case WishKind.Candle:
                    return M(Box(x,y,0,-.27f,.25f,.53f),Circle(x,y,0,.49f,.22f),Segment(x,y,0,.43f,0,.83f,.09f));
                case WishKind.Strength:
                    return M(Box(x,y,0,-.14f,.55f,.40f),Circle(x,y,-.42f,.32f,.19f),
                        Circle(x,y,-.14f,.43f,.18f),Circle(x,y,.14f,.43f,.18f),Circle(x,y,.42f,.29f,.18f),
                        Segment(x,y,-.48f,-.20f,-.17f,-.05f,.19f),Box(x,y,.02f,-.63f,.39f,.19f));
                case WishKind.Reach:
                    return M(Segment(x,y,-.49f,.60f,-.49f,-.21f,.18f),Segment(x,y,.49f,.60f,.49f,-.21f,.18f),
                        Segment(x,y,-.49f,-.21f,-.27f,-.52f,.18f),Segment(x,y,.49f,-.21f,.27f,-.52f,.18f),
                        Segment(x,y,-.27f,-.52f,.27f,-.52f,.18f));
                case WishKind.Reward: return Candy(x,y);
                case WishKind.YardRight:
                    return M(Segment(x,y,-.63f,0,.63f,0,.10f),Segment(x,y,-.63f,0,-.32f,.34f,.10f),
                        Segment(x,y,-.63f,0,-.32f,-.34f,.10f),Segment(x,y,.63f,0,.32f,.34f,.10f),Segment(x,y,.63f,0,.32f,-.34f,.10f));
                case WishKind.SleepMask:
                    return M(Circle(x,y,-.32f,.04f,.40f),Circle(x,y,.32f,.04f,.40f),Box(x,y,0,.04f,.40f,.29f))*
                        (1f-M(Circle(x,y,-.30f,.04f,.15f),Circle(x,y,.30f,.04f,.15f)));
                case WishKind.Arch:
                    return M(Mathf.Min(Circle(x,y,0,.10f,.67f),1f-Circle(x,y,0,.10f,.43f))*(y>=.10f?1:0),
                        Box(x,y,-.55f,-.28f,.12f,.41f),Box(x,y,.55f,-.28f,.12f,.41f));
                default: return Candy(x,y);
            }
        }
    }
}

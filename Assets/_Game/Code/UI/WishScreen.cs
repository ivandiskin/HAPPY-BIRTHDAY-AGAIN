using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Дерево навыков на ночном небе: снизу торт-корень, от него четыре ветки звёзд.
    /// Наведение показывает навык справа, щелчок по звезде покупает уровень. Места и связи — в WishData, цены — там же.</summary>
    public partial class WishScreen : MonoBehaviour
    {
        static Color C(uint rgb) => new Color32((byte)(rgb >> 16),(byte)(rgb >> 8),(byte)rgb,255);
        static readonly Color Ink=C(0x392642), Cream=C(0xFFF5DF), Gold=C(0xFFC65D), Muted=C(0xB9B2EA), Sky=C(0x211D57);
        // Цвет ветки: руки, конфеты, время, двор.
        static readonly Color[] Accents={C(0xFF9E8A),C(0xFF9BD6),C(0xFFD479),C(0x9BE8B0)};
        const float CenterX=-235, ColumnStep=165, RootY=-415, FirstY=-205, TierStep=222, PanelX=705;

        sealed class Card
        {
            public RectTransform root, illustration;
            public Button button;
            public Image rim, paper, icon, badge, glow, burst, chip, chipIcon;
            public Text title, price;
            public Image[] pips;
            public Color accent;
            public float pulse;
            public NodeState state;
            public Link link;
            public float tilt;
        }
        /// <summary>Линия от родителя к навыку: тёмная, пока закрыто, и заливается цветом ветки, когда путь открыт.</summary>
        sealed class Link
        {
            public Image fill;
            public RectTransform root;
            public float target;
        }

        Game _g;
        Canvas _canvas;
        GameObject _root;
        Text _candy,_header,_morningText,_branch,_title,_level,_infoBody,_now,_next,_nextCaption,_hint,_buyText;
        Image _buyFace,_buyIcon,_bg,_morningFade;
        Button _buy,_morning;
        bool _morningHovered;
        readonly Dictionary<WishData,Card> _nodes=new();
        readonly Dictionary<WishKind,Sprite> _icons=new();
        readonly List<Object> _generated=new();
        WishData _hover;
        Sprite _round,_candyIcon,_inventoryCandy,_lockIcon,_checkIcon,_star,_halo,_dot,_line;
        /// <summary>Нарисованная конфета и скруглённая плашка — те же, что у счётчика в HUD.</summary>
        public Sprite CandySprite=>_candyIcon;
        public Sprite RoundPanel=>_round;
        bool _subscribed; bool _closing; WishPinataPreview _preview;
        float _hoverSoundAt;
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
            if(_subscribed)Progress.Changed-=OnProgress; if(_preview)Destroy(_preview.gameObject);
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
            _dot=MaskIcon("LevelDot",(x,y)=>Circle(x,y,0,0,.78f));
            _line=MaskIcon("BranchLine",(x,y)=>Mathf.Clamp01((1-Mathf.Abs(y))*3f),16);
            _lockIcon=MaskIcon("Lock",(x,y)=>Mathf.Max(Box(x,y,0,-.22f,.46f,.38f),Ring(x,y,0,.22f,.38f,.12f)*(y>0?1:0)));
            _checkIcon=MaskIcon("Check",(x,y)=>Mathf.Max(Seg(x,y,-.56f,-.02f,-.14f,-.40f,.13f),Seg(x,y,-.14f,-.40f,.55f,.48f,.13f)));
            _candyIcon=Sticker(WishKind.Reward);
            foreach(WishKind k in System.Enum.GetValues(typeof(WishKind))) { WishKind captured=k;_icons[k]=MaskIcon("WishGlyph_"+k,(x,y)=>WishGlyph(captured,x,y)); }

            if(BuildPinataMenu()){BuildMorningFade();return;}
            var bg=Ui.Box(_root.transform,Color.white,"BirthdayNight");
            bg.sprite=Backdrop();Ui.Stretch(bg.rectTransform,0);bg.raycastTarget=true;_bg=bg;
            var frame=Ui.Rect("DesignFrame",_root.transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            _header=Label(frame,"Загадай желание",54,TextAnchor.MiddleLeft,Cream,-890,470,900,90,true,new Vector2(0,.5f));
            BuildTree(frame);
            BuildPanel(frame);
            BuildMorningFade();
        }

        void BuildMorningFade()
        {
            // Built once; covers the diorama and interface only during the morning transition.
            _morningFade=Ui.Box(_root.transform,Color.clear,"Sleep curtain");
            Ui.Stretch(_morningFade.rectTransform,0);
            _morningFade.raycastTarget=true;
            _morningFade.gameObject.SetActive(false);
        }


        // The original star screen remains an asset-failure fallback only.
        bool BuildPinataMenu()
        {
            var host=new GameObject("Painted yard / 3D wish view",typeof(RectTransform),typeof(RawImage));
            host.transform.SetParent(_root.transform,false);
            var raw=host.GetComponent<RawImage>();Ui.Stretch(raw.rectTransform,0);raw.raycastTarget=true;
            _preview=WishPinataPreview.Create(_g,raw,SelectWish,StateOf,WishGlyph);
            if(!_preview){Destroy(host);return false;}
            BuildFestiveTree();
            var titleArea=Ui.Rect("Header",_root.transform,new Vector2(0,1),new Vector2(44,-44),new Vector2(1180,82),new Vector2(0,1));
            _header=Label(titleArea,"Загадай желание",55,TextAnchor.UpperLeft,Cream,-590,0,1120,82,true,new Vector2(0,.5f));
            Outlined(_header,3);
            // Keep the same round candy inventory motif as the first-person HUD.
            var balance=Ui.Rect("Candy balance",_root.transform,Vector2.one,new Vector2(-100,-100),new Vector2(112,112));
            var disk=MaskIcon("Wish balance disk",(x,y)=>Circle(x,y,0,0,.97f),96);
            var rim=MaskIcon("Wish balance rim",(x,y)=>Ring(x,y,0,0,.90f,.035f),96);
            Icon(balance,disk,new Color(.07f,.04f,.10f,.78f),0,0,112,112,"Disk");
            Icon(balance,rim,new Color(.8f,.72f,1f,.65f),0,0,112,112,"Rim");
            var candyTexture=MemoryArt.Icon("candy");
            var inventoryCandy=_inventoryCandy=Sprite.Create(candyTexture,new Rect(0,0,candyTexture.width,candyTexture.height),new Vector2(.5f,.5f),candyTexture.width);
            _generated.Add(inventoryCandy);
            Icon(balance,inventoryCandy,Color.white,0,18,70,70,"Candy");
            _candy=Label(balance,"",34,TextAnchor.MiddleCenter,Cream,0,-14,88,43,true);
            _candy.resizeTextMinSize=16;Ui.Shadowed(_candy,1.5f);

            // Wish text floats in the dream, without an opaque panel.
            var details=Ui.Rect("Selected wish",_root.transform,new Vector2(.5f,0),new Vector2(0,149),new Vector2(640,238));
            _title=Label(details,"Выбери желание",42,TextAnchor.MiddleCenter,Cream,0,91,720,54,true);
            _infoBody=Label(details,"",25,TextAnchor.MiddleCenter,C(0xE5DDF8),0,42,720,40);
            _next=Label(details,"",29,TextAnchor.MiddleCenter,C(0xFFD38C),0,-4,720,37,true);
            _hint=Label(details,"",19,TextAnchor.MiddleCenter,C(0xDCCFEA),0,-38,720,26);
            foreach(var t in new[]{_title,_infoBody,_next,_hint})t.rectTransform.sizeDelta=new Vector2(620,t.rectTransform.sizeDelta.y);
            _infoBody.color=_hint.color=Color.white;_next.color=C(0xFFE36B);
            Outlined(_title,3);Outlined(_infoBody,2);Outlined(_next,2.5f);Outlined(_hint,2);
            _buyFace=Rounded(details,"Buy selected wish",C(0xFFF0D0),0,-83,178,52);
            _buy=MakeButton(_buyFace);
            _buy.navigation=new Navigation{mode=Navigation.Mode.None};
            _buyIcon=Icon(_buyFace.transform,inventoryCandy,Color.white,-43,0,44,44,"Price candy");
            _buyText=Label(_buyFace.transform,"",32,TextAnchor.MiddleCenter,Ink,25,0,95,44,true);
            _buyText.resizeTextForBestFit=false;
            _buy.onClick.AddListener(()=>{if(_hover&&!_closing&&!TryBuy(_hover))DenySound();});
            _buyFace.gameObject.AddComponent<WishHover>().onPress=()=>{if(_hover&&StateOf(_hover)!=NodeState.Affordable)DenySound();};

            var nextArea=Ui.Rect("Next morning",_root.transform,new Vector2(1,0),new Vector2(-44,69),new Vector2(480,90),new Vector2(1,0));
            var nextImg=Rounded(nextArea,"Morning hit area",new Color(1f,1f,1f,.001f),0,0,480,90);
            _morning=MakeButton(nextImg);
            _morning.navigation=new Navigation{mode=Navigation.Mode.None};
            _morningText=Label(nextImg.transform,"Следующий день  →",52,TextAnchor.LowerRight,C(0xFFE0A4),0,0,480,90,true);
            Outlined(_morningText,3);
            // The text itself gets the existing button hover/press fade.
            _morning.targetGraphic=_morningText;
            _morning.onClick.AddListener(BeginMorning);
            BindMorningHover();

            var controls=Ui.Rect("Orbit help",_root.transform,new Vector2(0,0),new Vector2(44,44),new Vector2(440,107),new Vector2(0,0));
            var help=Label(controls,"ПКМ / WASD — вращать\nКолесо — масштаб\nЛКМ — выбрать / потянуть",21,TextAnchor.LowerLeft,Color.white,-220,0,440,107,false,new Vector2(0,.5f));
            Outlined(help,1.75f);
            return true;
        }

        void SelectWish(WishData wish)
        {
            if(!IsOpen||_closing||!VisibleWish(wish)||wish==_hover)return;
            _hover=wish;HoverSound();Refresh();
        }
        // Дворы открываются стенами, а не покупкой; бита появляется здесь, когда её нашли в сарае.
        bool VisibleWish(WishData wish)=>wish&&wish.kind!=WishKind.LastWish&&(!_preview||wish.kind!=WishKind.YardRight&&wish.kind!=WishKind.Arch&&(wish.kind!=WishKind.Bat||Progress.Level(WishKind.Bat)>0));
        WishData InitialWish()
        {
            if(_g.wishes==null)return null;
            foreach(var w in _g.wishes)if(VisibleWish(w)&&w.kind==WishKind.LastWish&&StateOf(w)==NodeState.Affordable)return w;
            foreach(var w in _g.wishes)if(VisibleWish(w)&&w.kind==WishKind.Candle&&StateOf(w)==NodeState.Affordable)return w;
            foreach(var w in _g.wishes)if(VisibleWish(w)&&StateOf(w)==NodeState.Affordable)return w;
            foreach(var w in _g.wishes)if(VisibleWish(w)&&StateOf(w)!=NodeState.Locked)return w;
            foreach(var w in _g.wishes)if(VisibleWish(w))return w;
            return null;
        }
        static string CompactDescription(WishData w,int stage)
        {
            if(stage>=4||w.kind==WishKind.LastWish)return Dread.WishText(w,stage);
            return w.kind switch {
                WishKind.Candle=>"Праздник длится дольше",
                WishKind.Strength=>"Удары кулаками становятся сильнее",
                WishKind.Bat=>"Бита бьёт сильнее и ломает стены потолще",
                WishKind.Reward=>"Больше конфет из каждой пиньяты",
                WishKind.Reach=>"Конфеты сами собираются с большего расстояния",
                WishKind.SleepMask=>"Надевай маску [Q] и получай больше конфет",
                WishKind.Speed=>"Быстрее бей пиньяту",
                WishKind.Heavy=>"Усиль тяжёлый удар",
                WishKind.Counter=>"Усиль встречный удар",
                WishKind.GoldWrap=>"Шанс найти золотую конфету",
                WishKind.Wax=>"Каждая свеча горит дольше",
                WishKind.ExtraTime=>"Получай время за разбитую пиньяту",
                WishKind.Respawn=>"Следующая пиньята появляется быстрее",
                WishKind.Festive=>"Шанс появления праздничной пиньяты",
                _=>w.description
            };
        }
        void RefreshPinataPanel()
        {
            _candy.text=Progress.D.candy.ToString();
            _preview.Refresh(_hover,Dread.Stage);
            RefreshFestiveTree();
            if(!_hover){_title.text="Выбери желание";_infoBody.text=_next.text=_hint.text="";_buy.interactable=false;return;}
            var w=_hover;int lvl=Progress.Level(w.kind);var state=StateOf(w);
            bool locked=state==NodeState.Locked,maxed=state==NodeState.Maxed,can=state==NodeState.Affordable&&!_closing;
            bool last=w.kind==WishKind.LastWish;
            _title.text=Dread.WishTitle(w,Dread.Stage);
            string description=CompactDescription(w,Dread.Stage);
            _infoBody.text=string.IsNullOrWhiteSpace(description)?"":"("+description+")";
            string current=WishText.Value(w.kind,lvl,_g.balance).Replace(" [E]","");
            string next=maxed?"":WishText.Value(w.kind,lvl+1,_g.balance).Replace(" [E]","");
            _next.text=maxed?current:w.kind==WishKind.Candle?(_g.balance.startCandles+lvl)+"  →  "+next:current+"  →  "+next;
            _hint.text=locked?(last?Dread.LastWishHint:w.requires&&w.requires.kind==WishKind.YardRight?"Сначала проломи стену в соседний двор":"Сначала: "+(w.requires?w.requires.title:"Предыдущее желание")):maxed?"Исполнено":state==NodeState.TooExpensive?"Не хватает конфет":"";
            _buy.interactable=can;_buyFace.color=can?C(0xFFF0D0):maxed?C(0x568568):C(0x70657F);
            _buyIcon.sprite=locked?_lockIcon:maxed?_checkIcon:_inventoryCandy;
            _buyIcon.color=locked||maxed?Cream:Color.white;
            _buyText.color=can?Ink:Cream;
            _buyText.text=maxed?"":CostOf(w).ToString();
            LayoutPrice(maxed);
        }

        // Measure the actual glyph string and centre the entire price, not a fixed-width
        // number box. Short and long values keep the same visual centre and baseline.
        void LayoutPrice(bool maxed)
        {
            const float iconSize=44, visualIconWidth=31, gap=5, maxTextWidth=105;
            if(maxed)
            {
                Place(_buyIcon.rectTransform,0,1,iconSize,iconSize);
                return;
            }
            _buyText.fontSize=32;
            float width=_buyText.preferredWidth+4;
            while(width>maxTextWidth&&_buyText.fontSize>17)
            {
                _buyText.fontSize--;
                width=_buyText.preferredWidth+4;
            }
            width=Mathf.Clamp(width,24,maxTextWidth);
            float groupWidth=visualIconWidth+gap+width;
            Place(_buyIcon.rectTransform,(visualIconWidth-groupWidth)*.5f,1,iconSize,iconSize);
            // The handwritten UI face has a slightly low optical baseline.
            Place(_buyText.rectTransform,(groupWidth-width)*.5f,10f*_buyText.fontSize/32f,width,46);
        }

        void BuildTree(RectTransform frame)
        {
            var links=Ui.Rect("Links",frame,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            var stars=Ui.Rect("Stars",frame,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            var rootPos=new Vector2(CenterX,RootY);
            Icon(stars,_halo,new Color(1f,.78f,.42f,.8f),rootPos.x,rootPos.y,300,300,"RootBloom");
            Icon(stars,_dot,C(0x18133D),rootPos.x,rootPos.y-6,152,152,"RootShadow");
            Icon(stars,_dot,Gold,rootPos.x,rootPos.y,148,148,"RootRim");
            Icon(stars,_dot,Cream,rootPos.x,rootPos.y,132,132,"RootFace");
            Icon(stars,MaskIcon("RootCake",(x,y)=>Mathf.Max(Mathf.Max(Box(x,y,0,-.46f,.66f,.22f),Box(x,y,0,-.02f,.44f,.18f)),
                Mathf.Max(Box(x,y,0,.32f,.07f,.17f),Ell(x,y,0,.66f,.11f,.17f)))),C(0x3B2869),rootPos.x,rootPos.y+3,80,80,"RootCake");
            if(_g.wishes==null)return;
            foreach(var w in _g.wishes)if(VisibleWish(w))BuildCard(stars,w);
            var tops=new Dictionary<WishBranch,(float min,float max)>();
            foreach(var kv in _nodes)
            {
                var w=kv.Key;var to=Position(w);
                kv.Value.link=BuildLink(links,w.requires?Position(w.requires):rootPos,to,kv.Value.accent);
                if(w.kind==WishKind.LastWish)continue; // растёт из корня, ветки у него нет
                tops[w.branch]=tops.TryGetValue(w.branch,out var t)?(Mathf.Min(t.min,to.x),Mathf.Max(t.max,to.x)):(to.x,to.x);
            }
            foreach(var t in tops)
                Label(frame,WishText.Branch(t.Key),30,TextAnchor.MiddleCenter,Accents[(int)t.Key],(t.Value.min+t.Value.max)*.5f,370,300,50,true);
        }

        void BuildPanel(RectTransform frame)
        {
            Icon(frame,_candyIcon,Color.white,PanelX-70,470,78,78,"Candy");
            _candy=Label(frame,"",54,TextAnchor.MiddleLeft,Cream,PanelX-18,476,240,86,true,new Vector2(0,.5f));

            var panel=Rounded(frame,"SkillPanel",new Color(.085f,.075f,.24f,.94f),PanelX,30,460,760).transform;
            _branch=Label(panel,"",26,TextAnchor.MiddleLeft,Gold,0,336,396,42,true);
            _title=Label(panel,"",42,TextAnchor.MiddleLeft,Cream,0,285,396,62,true);
            _level=Label(panel,"",24,TextAnchor.MiddleLeft,Muted,0,237,396,40);
            _infoBody=Label(panel,"",27,TextAnchor.UpperLeft,Cream,0,112,396,196);
            Label(panel,"Сейчас",22,TextAnchor.MiddleLeft,Muted,0,-18,396,34);
            _now=Label(panel,"",29,TextAnchor.MiddleLeft,Cream,0,-54,396,46,true);
            _nextCaption=Label(panel,"Станет",22,TextAnchor.MiddleLeft,Muted,0,-104,396,34);
            _next=Label(panel,"",29,TextAnchor.MiddleLeft,C(0xA8F0B9),0,-140,396,46,true);
            _hint=Label(panel,"",23,TextAnchor.MiddleCenter,Muted,0,-206,396,64);
            _buyFace=Rounded(panel,"BuyWish",Gold,0,-300,396,98);
            _buy=MakeButton(_buyFace);
            _buyIcon=Icon(_buyFace.transform,_candyIcon,Color.white,-62,0,64,64,"CandyPrice");
            _buyText=Label(_buyFace.transform,"",42,TextAnchor.MiddleLeft,Ink,-14,6,175,78,true,new Vector2(0,.5f));
            _buy.onClick.AddListener(()=>{if(_hover)TryBuy(_hover);});
            // Выключенная кнопка onClick не шлёт, поэтому отказ ловим на нажатии.
            _buyFace.gameObject.AddComponent<WishHover>().onPress=()=>{if(_hover&&StateOf(_hover)!=NodeState.Affordable)DenySound();};
            var morning=Rounded(frame,"GoodMorning",C(0x5B55A8),PanelX,-415,460,92);
            _morningText=Label(morning.transform,"Доброе утро  →",32,TextAnchor.MiddleCenter,Cream,0,0,420,78,true);
            _morning=MakeButton(morning);
            _morning.onClick.AddListener(BeginMorning);
            BindMorningHover();
        }

        // Не чаще раза в 60 мс: быстрый проезд мышью по созвездию не должен трещать.
        void HoverSound()
        {
            if(!IsOpen||!_g.sfx||Time.unscaledTime-_hoverSoundAt<.06f)return;
            _hoverSoundAt=Time.unscaledTime;Sfx.Play2D(_g.sfx.uiHover,.35f,1f,.05f);
        }
        void ClickSound(){if(_g.sfx)Sfx.Play2D(_g.sfx.uiClick,.6f);}
        void DenySound(){if(_g.sfx)Sfx.Play2D(_g.sfx.nudge,.4f,.85f);}

        static Vector2 Position(WishData w)=>new(CenterX+w.treePos.x*ColumnStep,FirstY+w.treePos.y*TierStep);

        Link BuildLink(RectTransform links,Vector2 from,Vector2 to,Color accent)
        {
            var parent=Ui.Rect("Link",links,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            Vector2 d=to-from,mid=(from+to)*.5f;
            var turn=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
            Image Bar(Color color,float width,string name)
            {
                var img=Ui.Box(parent,color,name);img.sprite=_line;
                Place(img.rectTransform,mid.x,mid.y,d.magnitude,width);img.rectTransform.localRotation=turn;return img;
            }
            Bar(C(0x4B4691),9,"Branch");
            var fill=Bar(accent,11,"BranchFill");
            fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;fill.fillAmount=0;
            return new Link{fill=fill,root=parent};
        }

        void BuildCard(RectTransform frame,WishData w)
        {
            var pos=Position(w);
            var rt=Ui.Rect("Wish_"+w.kind,frame,new Vector2(.5f,.5f),pos,new Vector2(150,150));
            var hit=rt.gameObject.AddComponent<Image>();hit.color=new Color(1,1,1,.001f);
            var button=rt.gameObject.AddComponent<Button>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;
            Color accent=Accents[(int)w.branch%Accents.Length];
            var glow=Icon(rt,_halo,Color.clear,0,2,250,250,"StarBloom");
            var burst=Icon(rt,_halo,Color.clear,0,2,250,250,"BuyBurst");
            var art=Ui.Rect("StarIllustration",rt,new Vector2(.5f,.5f),new Vector2(0,6),new Vector2(146,146));
            Icon(art,_star,C(0x18133D),0,-6,148,148,"StarShadow");
            var rim=Icon(art,_star,accent,0,0,146,146,"StarRim");
            var paper=Icon(art,_star,Cream,0,0,130,130,"StarFace");
            var icon=Icon(art,_icons[w.kind],C(0x3B2869),0,-1,50,50,"WishGlyph");
            var badge=Icon(art,_lockIcon,Cream,50,-44,30,30,"StatusBadge");

            // Табличка под звездой: название и уровни. Непрозрачная, чтобы линии ветвей проходили за ней.
            var plate=Rounded(rt,"NamePlate",Sky,0,-96,162,74);
            var title=Label(plate.transform,w.title,22,TextAnchor.MiddleCenter,Cream,0,11,156,54,true);
            title.lineSpacing=.7f;title.resizeTextMinSize=19;
            int count=Mathf.Clamp(w.maxLevel,1,8);
            var pips=new Image[count];
            for(int i=0;i<count;i++)
                pips[i]=Icon(plate.transform,_dot,C(0x5C5A99),(i-(count-1)*.5f)*16,-26,12,12,"LevelLight"+i);
            var chip=Rounded(rt,"Price",Gold,52,54,78,36);
            var chipIcon=Icon(chip.transform,_candyIcon,Color.white,-22,0,30,30,"PriceCandy");
            var price=Label(chip.transform,"",22,TextAnchor.MiddleLeft,Ink,-6,4,44,34,true,new Vector2(0,.5f));

            var hover=rt.gameObject.AddComponent<WishHover>();
            hover.onEnter=()=>{if(_hover!=w){_hover=w;HoverSound();Refresh();}};
            button.onClick.AddListener(()=>
            {
                _hover=w;
                if(TryBuy(w))return;
                Refresh();
                if(StateOf(w)==NodeState.Maxed)ClickSound();else DenySound();
            });
            _nodes[w]=new Card{root=rt,illustration=art,button=button,rim=rim,paper=paper,icon=icon,glow=glow,burst=burst,badge=badge,
                pips=pips,accent=accent,title=title,chip=chip,chipIcon=chipIcon,price=price};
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
        static bool Unlocked(WishData w)=>w.kind!=WishKind.LastWish&&(w.kind==WishKind.Bat?Progress.Level(WishKind.Bat)>0:!w.requires||Progress.Level(w.requires.kind)>=w.requiresLevel);
        public NodeState StateOf(WishData w)
        {
            int lvl=Progress.Level(w.kind);
            if(!Unlocked(w))return NodeState.Locked;
            if(lvl>=w.maxLevel)return NodeState.Maxed;
            return Progress.D.candy>=CostOf(w)?NodeState.Affordable:NodeState.TooExpensive;
        }
        public bool TryBuy(WishData w)
        {
            if(!VisibleWish(w)||_closing||StateOf(w)!=NodeState.Affordable)return false;
            if(_preview)_preview.BeginPurchase();
            if(!Progress.Spend(CostOf(w)))return false;
            Progress.LevelUp(w.kind);
            // A short, soft Magic Mallet reward from the existing licensed bank,
            // rather than the longer lyre swell. Keep all other gameplay cues unchanged.
            if(_g.sfx)Sfx.Play2D(_g.sfx.pickup is {Length:>0}?_g.sfx.pickup:_g.sfx.buy,.52f,.94f,.015f);
            if(_nodes.TryGetValue(w,out var card))card.pulse=1f; if(_preview)_preview.Purchased(w);
            _g.OnWishBought(w);Refresh();return true;
        }
        /// <summary>Последнее желание стоит ровно столько, сколько у тебя есть.</summary>
        public static int CostOf(WishData w)=>w.kind==WishKind.LastWish?Progress.D.candy:w.CostAt(Progress.Level(w.kind));

        void BindMorningHover()
        {
            // Animate only the visible label; the pointer target stays at its original size.
            var trigger=_morning.gameObject.AddComponent<EventTrigger>();
            var enter=new EventTrigger.Entry{eventID=EventTriggerType.PointerEnter};
            enter.callback.AddListener(e=>_morningHovered=true);
            var exit=new EventTrigger.Entry{eventID=EventTriggerType.PointerExit};
            exit.callback.AddListener(e=>_morningHovered=false);
            trigger.triggers.Add(enter);trigger.triggers.Add(exit);
        }

        void ResetMorningHover()
        {
            _morningHovered=false;
            if(_morningText)_morningText.rectTransform.localScale=Vector3.one;
        }

        void UpdateMorningHover()
        {
            if(!_morningText||!_morning)return;
            bool hover=_morningHovered&&!_closing&&_morning.interactable&&!DevConsole.IsOpen&&!AdminMenu.BlocksInput&&!MemoryView.IsOpen;
            float target=hover?1.06f:1f;
            float current=_morningText.rectTransform.localScale.x;
            if(current==target)return;
            float next=Mathf.Lerp(current,target,1f-Mathf.Exp(-18f*Time.unscaledDeltaTime));
            if(Mathf.Abs(next-target)<.001f)next=target;
            _morningText.rectTransform.localScale=new Vector3(next,next,1f);
        }

        void BeginMorning()
        {
            if(!IsOpen||_closing||!_g||_g.Phase!=Phase.Wishing)return;
            _closing=true;
            _buy.interactable=_morning.interactable=false;
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            ClickSound();
            StartCoroutine(FadeToMorning());
        }

        System.Collections.IEnumerator FadeToMorning()
        {
            if(!_morningFade){Close();yield break;}
            _morningFade.color=Color.clear;
            _morningFade.gameObject.SetActive(true);
            const float duration=.55f;
            for(float elapsed=0;elapsed<duration;elapsed+=Time.unscaledDeltaTime)
            {
                if(!IsOpen)yield break;
                if(!_g||_g.Phase!=Phase.Wishing){Close();yield break;}
                _morningFade.color=new Color(0,0,0,Mathf.SmoothStep(0,1,elapsed/duration));
                yield return null;
            }
            // HUD under the diorama is already black from bedtime; hold one fully dark frame.
            _morningFade.color=Color.black;
            yield return null;
            Close();
        }

        System.Collections.IEnumerator AutoClose()
        {
            _buy.interactable=_morning.interactable=false;
            yield return new WaitForSecondsRealtime(1.6f);
            _morning.interactable=true;
            Close();
        }

        /// <summary>Тот же экран, другая стадия: тон заголовка, оттенок неба, последняя звезда.</summary>
        void ApplyDread()
        {
            int stage=Dread.Stage;
            _header.text=Dread.WishHeader(stage);
            _morningText.text=_preview?"Следующий день  →":stage>=5?"Утро  →":"Доброе утро  →";
            _morning.interactable=true;
            if(_preview)return; _bg.color=Color.Lerp(Color.white,new Color(.55f,.38f,.5f),Mathf.Clamp01((stage-1)/5f));
            foreach(var kv in _nodes)
            {
                if(kv.Key.kind==WishKind.LastWish)
                {
                    bool on=Dread.LastWishVisible||Progress.Level(WishKind.LastWish)>0;
                    kv.Value.root.gameObject.SetActive(on);
                    kv.Value.link.root.gameObject.SetActive(on);
                    continue;
                }
                // Поздние стадии: звёзды чуть съезжают, как плохо приклеенные.
                kv.Value.tilt=stage>=4?((int)kv.Key.kind*37%11-5)*.8f*(stage-3):0;
            }
        }

        public void Open()
        {
            IsOpen=true;_closing=false;_hover=null; ResetMorningHover();if(_morningFade)_morningFade.gameObject.SetActive(false);
            ApplyDread();
            if(_preview)
            {
                _hover=InitialWish();_root.SetActive(true);PlayerMotor.LockCursor(false);
                _preview.Open(_hover,Dread.Stage);Refresh();
                if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
                return;
            }
            foreach(var kv in _nodes)if(kv.Key.kind==WishKind.LastWish&&StateOf(kv.Key)==NodeState.Affordable)_hover=kv.Key;
            if(!_hover)foreach(var kv in _nodes)if(StateOf(kv.Key)==NodeState.Affordable){_hover=kv.Key;break;}
            if(!_hover)foreach(var kv in _nodes)if(StateOf(kv.Key)!=NodeState.Locked){_hover=kv.Key;break;}
            if(!_hover)foreach(var kv in _nodes){_hover=kv.Key;break;}
            _root.SetActive(true);PlayerMotor.LockCursor(false);Refresh();
            foreach(var kv in _nodes){kv.Value.pulse=0;kv.Value.link.fill.fillAmount=kv.Value.link.target;}
            if(_hover&&_nodes.TryGetValue(_hover,out var n)&&EventSystem.current)EventSystem.current.SetSelectedGameObject(n.button.gameObject);
        }
        public void Close()
        {
            if(!IsOpen)return;IsOpen=false;ResetMorningHover();
            StopAllCoroutines();
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            if(_preview)_preview.Hide(); _root.SetActive(false);if(_morningFade)_morningFade.gameObject.SetActive(false);_closing=false;_g.OnWishesClosed();
        }
        void Update()
        {
            if(!IsOpen)return;
            UpdateMorningHover();
            if(_preview){_preview.Tick(!_closing&&!DevConsole.IsOpen&&!AdminMenu.BlocksInput&&!MemoryView.IsOpen);TickFestiveTree();return;}
            float dt=Time.unscaledDeltaTime,breath=.86f+.14f*Mathf.Sin(Time.unscaledTime*2.4f);
            foreach(var kv in _nodes)
            {
                var n=kv.Value;bool selected=kv.Key==_hover;
                // Ветка дорастает до открывшейся звезды, и звезда подпрыгивает.
                if(n.link.fill.fillAmount>n.link.target)n.link.fill.fillAmount=n.link.target;
                if(n.link.fill.fillAmount<n.link.target)
                {
                    n.link.fill.fillAmount=Mathf.MoveTowards(n.link.fill.fillAmount,n.link.target,dt*2.4f);
                    if(n.link.fill.fillAmount>=n.link.target)n.pulse=Mathf.Max(n.pulse,.8f);
                }
                n.pulse=Mathf.MoveTowards(n.pulse,0,dt*2.4f);
                float bounce=Mathf.Sin(n.pulse*Mathf.PI)*.22f;
                n.root.localScale=Vector3.Lerp(n.root.localScale,Vector3.one*(selected?1.09f:1f),1-Mathf.Exp(-dt*18));
                n.illustration.localScale=Vector3.one*(1+bounce);
                n.illustration.localEulerAngles=new Vector3(0,0,n.tilt+Mathf.Sin(n.pulse*Mathf.PI*2)*7);
                n.burst.rectTransform.localScale=Vector3.one*(1f+1.3f*(1-n.pulse));
                n.burst.color=new Color(1f,.9f,.6f,n.pulse*.8f);
                // Пульсирует только то, что можно купить прямо сейчас.
                var glow=selected?Color.Lerp(n.accent,Color.white,.25f):n.accent;
                glow.a=selected?.95f:n.state==NodeState.Affordable?.62f*breath:n.state==NodeState.Maxed?.42f:n.state==NodeState.TooExpensive?.18f:0f;
                n.glow.color=glow;
            }
        }
        void Refresh()
        {
            if(!_candy)return; if(_preview){RefreshPinataPanel();return;}
            _candy.text=Progress.D.candy.ToString();
            foreach(var kv in _nodes)
            {
                var w=kv.Key;var n=kv.Value;int lvl=Progress.Level(w.kind);var state=n.state=StateOf(w);
                bool locked=state==NodeState.Locked,maxed=state==NodeState.Maxed,can=state==NodeState.Affordable;
                n.link.target=locked?0f:1f;
                n.link.fill.color=lvl>0?n.accent:Color.Lerp(n.accent,C(0x4B4691),.5f);
                n.paper.color=locked?C(0x4A458E):maxed?Color.Lerp(n.accent,Gold,.35f):lvl>0||can?Cream:C(0xCFC9F6);
                n.rim.color=locked?C(0x5F5AA6):w==_hover?Color.white:n.accent;
                n.icon.color=locked?C(0x2A265F):C(0x392761);
                n.title.color=locked?C(0x9690D2):Cream;
                for(int i=0;i<n.pips.Length;i++)n.pips[i].color=i<lvl?n.accent:C(0x4B4691);
                n.badge.gameObject.SetActive(locked);
                n.chip.gameObject.SetActive(!locked);
                n.chip.color=maxed?n.accent:can?Gold:C(0x544E96);
                n.chipIcon.sprite=maxed?_checkIcon:_candyIcon;n.chipIcon.color=maxed?Ink:Color.white;
                Place(n.chipIcon.rectTransform,maxed?0:-22,0,maxed?26:30,30);
                n.price.text=maxed?"":CostOf(w).ToString();n.price.color=can?Ink:Cream;
            }
            RefreshPanel();
        }

        void RefreshPanel()
        {
            var h=_hover;
            if(!h){_title.text="Выбери желание";_buy.interactable=false;return;}
            int level=Progress.Level(h.kind);var state=StateOf(h);
            bool maxed=state==NodeState.Maxed,can=state==NodeState.Affordable,locked=state==NodeState.Locked;
            bool last=h.kind==WishKind.LastWish;int stage=Dread.Stage;
            _branch.text=last?"":WishText.Branch(h.branch);_branch.color=Accents[(int)h.branch%Accents.Length];
            _title.text=Dread.WishTitle(h,stage);
            _level.text=last?"":$"Уровень {level} из {h.maxLevel}";
            _infoBody.text=Dread.WishText(h,stage);
            _now.text=WishText.Value(h.kind,level,_g.balance);
            _nextCaption.gameObject.SetActive(!maxed);_next.gameObject.SetActive(!maxed);
            if(!maxed)_next.text=WishText.Value(h.kind,level+1,_g.balance);
            int cost=CostOf(h);
            _hint.text=last?locked?Dread.LastWishHint:maxed?"":"Цена — все конфеты, что есть":locked?$"Сначала загадай «{h.requires.title}»":maxed?"Это желание исполнено до конца":
                can?"":$"Не хватает конфет: {cost-Progress.D.candy}";
            _buy.interactable=can;
            _buyFace.color=can?Gold:C(0x4B4691);
            _buyText.color=can?Ink:Cream;
            _buyIcon.sprite=locked?_lockIcon:maxed?_checkIcon:_candyIcon;
            _buyIcon.color=locked||maxed?Cream:Color.white;
            _buyText.text=maxed?"":cost.ToString();
            Place(_buyIcon.rectTransform,maxed?0:-62,0,64,64);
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

        internal static float WishGlyph(WishKind kind,float x,float y)
        {
            float M(params float[] a){float result=0;foreach(float f in a)result=Mathf.Max(result,f);return result;}
            switch(kind)
            {
                case WishKind.Candle:
                    return M(Box(x,y,0,-.25f,.25f,.48f),Ell(x,y,0,.46f,.19f,.27f),Seg(x,y,0,.30f,0,.43f,.07f));
                case WishKind.Strength:
                    return M(Box(x,y,0,-.10f,.53f,.40f),Circle(x,y,-.39f,.30f,.18f),Circle(x,y,-.13f,.40f,.18f),
                        Circle(x,y,.13f,.40f,.18f),Circle(x,y,.40f,.28f,.18f),Box(x,y,0,-.59f,.34f,.17f));
                case WishKind.Bat:
                    // Tapered bat print with a small handle knob and end cap.
                    return M(Seg(x,y,-.53f,-.64f,-.04f,-.05f,.11f),Seg(x,y,-.04f,-.05f,.48f,.58f,.21f),
                        Circle(x,y,.48f,.58f,.21f),Circle(x,y,-.55f,-.66f,.15f));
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
                case WishKind.Speed:
                    return M(Seg(x,y,-.62f,.5f,-.12f,0,.13f),Seg(x,y,-.12f,0,-.62f,-.5f,.13f),Seg(x,y,.06f,.5f,.56f,0,.13f),Seg(x,y,.56f,0,.06f,-.5f,.13f));
                case WishKind.Heavy:
                    return M(Box(x,y,0,.34f,.56f,.28f),Box(x,y,0,-.34f,.11f,.46f));
                case WishKind.Counter:
                    return M(Seg(x,y,-.78f,0,-.22f,0,.10f),Seg(x,y,-.44f,.26f,-.18f,0,.10f),Seg(x,y,-.44f,-.26f,-.18f,0,.10f),
                        Seg(x,y,.78f,0,.22f,0,.10f),Seg(x,y,.44f,.26f,.18f,0,.10f),Seg(x,y,.44f,-.26f,.18f,0,.10f));
                case WishKind.GoldWrap:
                    return M(Seg(x,y,-.62f,-.38f,-.68f,.36f,.10f),Seg(x,y,-.68f,.36f,-.28f,0,.10f),Seg(x,y,-.28f,0,0,.52f,.10f),Seg(x,y,0,.52f,.28f,0,.10f),
                        Seg(x,y,.28f,0,.68f,.36f,.10f),Seg(x,y,.68f,.36f,.62f,-.38f,.10f),Box(x,y,0,-.32f,.62f,.24f));
                case WishKind.Wax:
                    return M(Box(x,y,0,-.32f,.46f,.44f),Ell(x,y,0,.5f,.17f,.26f),Box(x,y,0,.18f,.05f,.14f));
                case WishKind.ExtraTime:
                    return M(Ring(x,y,0,0,.62f,.10f),Seg(x,y,0,0,0,.38f,.08f),Seg(x,y,0,0,.26f,-.12f,.08f));
                case WishKind.Respawn:
                    return M(Ring(x,y,0,0,.5f,.11f)*(x>.05f&&y>0?0:1),Seg(x,y,.05f,.5f,.30f,.74f,.10f),Seg(x,y,.05f,.5f,.30f,.26f,.10f));
                case WishKind.LastWish: // задутая свеча: фитиль и дым
                    float smoke=0;
                    for(int j=0;j<10;j++){float t0=j/10f,t1=(j+1)/10f;
                        smoke=Mathf.Max(smoke,Seg(x,y,Mathf.Sin(t0*7)*.16f*t0,.28f+t0*.55f,Mathf.Sin(t1*7)*.16f*t1,.28f+t1*.55f,.05f));}
                    return M(Box(x,y,0,-.34f,.17f,.42f),Seg(x,y,0,.06f,0,.18f,.05f),smoke);
                case WishKind.Festive:
                    return M(Ell(x,y,-.05f,-.10f,.42f,.24f),Box(x,y,.30f,.24f,.11f,.38f),Ell(x,y,.42f,.56f,.24f,.13f),Seg(x,y,.24f,.62f,.22f,.80f,.06f),
                        Box(x,y,-.32f,-.48f,.08f,.26f),Box(x,y,.20f,-.48f,.08f,.26f),Seg(x,y,-.44f,.02f,-.60f,.16f,.07f));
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

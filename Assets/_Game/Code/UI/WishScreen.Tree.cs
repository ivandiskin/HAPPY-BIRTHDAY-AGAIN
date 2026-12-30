using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Праздничное дерево желаний: вокруг подвешенной ламы на лентах висят большие бумажные значки.
    /// Наведение выбирает желание, щелчок покупает уровень.</summary>
    public partial class WishScreen
    {
        // Руки, конфеты, время, двор.
        static readonly Color[] Party={C(0xFF5A4F),C(0xFF4FB2),C(0xFFB019),C(0x2FC46B)};
        // Столбец (знак — сторона от ламы, 1 — ближний) и ряд сверху вниз.
        static readonly Dictionary<WishKind,Vector2Int> Places=new()
        {
            {WishKind.Strength,new(-1,0)},{WishKind.Speed,new(-2,0)},{WishKind.Heavy,new(-3,0)},{WishKind.Counter,new(-2,1)},{WishKind.Bat,new(-1,1)},
            {WishKind.Respawn,new(-1,2)},{WishKind.Festive,new(-2,2)},
            {WishKind.Reward,new(1,0)},{WishKind.GoldWrap,new(2,0)},{WishKind.SleepMask,new(3,0)},{WishKind.Reach,new(2,1)},
            {WishKind.Candle,new(1,2)},{WishKind.Wax,new(2,2)},{WishKind.ExtraTime,new(3,2)}
        };
        static Vector2 PartyPosition(WishKind k)
        {
            var c=Places[k];int n=Mathf.Abs(c.x);
            // Ряды чуть выгнуты, как гирлянда, чтобы дерево не выглядело таблицей.
            return new Vector2(Mathf.Sign(c.x)*(243+190*n),285-236*c.y-(n==2?20:0));
        }

        static void Outlined(Graphic g,float d)
        {
            var o=g.gameObject.AddComponent<Outline>();
            o.effectColor=new Color(.20f,.08f,.27f,.95f);o.effectDistance=new Vector2(d,-d);o.useGraphicAlpha=true;
        }

        void BuildFestiveTree()
        {
            var frame=Ui.Rect("Wish tree",_root.transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            var links=Ui.Rect("Ribbons",frame,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            var tags=Ui.Rect("Tags",frame,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            var scallop=MaskIcon("PaperRosette",(x,y)=>
            {
                float r=Mathf.Sqrt(x*x+y*y),a=Mathf.Atan2(y,x);
                return Mathf.Clamp01((.90f+.055f*Mathf.Cos(a*14f)-r)*55f);
            },192);
            foreach(var w in _g.wishes)if(w&&Places.ContainsKey(w.kind))BuildTag(tags,w,scallop);
            foreach(var kv in _nodes)
            {
                var w=kv.Key;var to=PartyPosition(w.kind);
                bool fromTag=w.requires&&Places.ContainsKey(w.requires.kind)&&w.kind!=WishKind.Bat;
                Vector2 from=fromTag?PartyPosition(w.requires.kind):new Vector2(Mathf.Sign(to.x)*172,62);
                kv.Value.link=BuildRibbon(links,from,to,kv.Value.accent);
                if(!fromTag)Icon(links,_dot,Color.white,from.x,from.y,40,40,"Knot");
            }
        }

        Link BuildRibbon(RectTransform links,Vector2 from,Vector2 to,Color accent)
        {
            var parent=Ui.Rect("Ribbon",links,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            Vector2 d=to-from,mid=(from+to)*.5f;
            var turn=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
            Image Bar(Color color,float width,string name)
            {
                var img=Ui.Box(parent,color,name);img.sprite=_line;img.raycastTarget=false;
                Place(img.rectTransform,mid.x,mid.y,d.magnitude,width);img.rectTransform.localRotation=turn;return img;
            }
            Bar(new Color(1,1,1,.92f),22,"Paper edge");
            Bar(C(0xCBBFE6),13,"Path");
            var fill=Bar(accent,13,"Path open");
            fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;fill.fillAmount=0;
            return new Link{fill=fill,root=parent};
        }

        void BuildTag(RectTransform frame,WishData w,Sprite scallop)
        {
            var rt=Ui.Rect("Tag_"+w.kind,frame,new Vector2(.5f,.5f),PartyPosition(w.kind),new Vector2(172,172));
            var hit=rt.gameObject.AddComponent<Image>();hit.color=new Color(1,1,1,.001f);
            var button=rt.gameObject.AddComponent<Button>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;
            button.navigation=new Navigation{mode=Navigation.Mode.None};
            Color accent=Party[(int)w.branch%Party.Length];
            var glow=Icon(rt,_halo,Color.clear,0,4,330,330,"Glow");
            var burst=Icon(rt,_halo,Color.clear,0,4,290,290,"BuyBurst");
            var art=Ui.Rect("Rosette",rt,new Vector2(.5f,.5f),new Vector2(0,8),new Vector2(172,172));
            Icon(art,scallop,new Color(.16f,.05f,.22f,.38f),0,-8,172,172,"Shadow");
            var rim=Icon(art,scallop,Color.white,0,0,172,172,"Paper");
            var paper=Icon(art,_dot,accent,0,0,166,166,"Face");
            var icon=Icon(art,_icons[w.kind],Color.white,0,2,92,92,"Glyph");
            var badge=Icon(art,_lockIcon,C(0x4B3560),52,-46,44,44,"Lock");

            var plate=Rounded(rt,"NamePlate",Color.white,0,-96,186,64);
            var title=Label(plate.transform,w.title,24,TextAnchor.MiddleCenter,Ink,0,10,178,40,true);
            title.lineSpacing=.7f;title.resizeTextMinSize=15;
            int count=Mathf.Clamp(w.maxLevel,1,8);
            var pips=new Image[count];
            for(int i=0;i<count;i++)pips[i]=Icon(plate.transform,_dot,C(0xD6CCE6),(i-(count-1)*.5f)*17,-18,15,15,"Level"+i);

            var chip=Rounded(rt,"Price",Color.white,62,66,96,44);
            var chipIcon=Icon(chip.transform,_inventoryCandy?_inventoryCandy:_candyIcon,Color.white,-24,0,38,38,"PriceCandy");
            var price=Label(chip.transform,"",26,TextAnchor.MiddleLeft,Ink,-4,5,48,40,true,new Vector2(0,.5f));

            var hover=rt.gameObject.AddComponent<WishHover>();
            hover.onEnter=()=>{if(!_closing&&_hover!=w){_hover=w;HoverSound();Refresh();}};
            button.onClick.AddListener(()=>
            {
                if(_closing)return;
                _hover=w;
                if(TryBuy(w))return;
                Refresh();
                if(StateOf(w)==NodeState.Maxed)ClickSound();else DenySound();
            });
            _nodes[w]=new Card{root=rt,illustration=art,button=button,rim=rim,paper=paper,icon=icon,glow=glow,burst=burst,badge=badge,
                pips=pips,accent=accent,title=title,chip=chip,chipIcon=chipIcon,price=price,tilt=((int)w.kind*37%9-4)*.9f};
        }

        void RefreshFestiveTree()
        {
            foreach(var kv in _nodes)
            {
                var w=kv.Key;var n=kv.Value;bool on=VisibleWish(w);
                n.root.gameObject.SetActive(on);n.link.root.gameObject.SetActive(on);
                if(!on)continue;
                int lvl=Progress.Level(w.kind);var state=n.state=StateOf(w);
                bool locked=state==NodeState.Locked,maxed=state==NodeState.Maxed,can=state==NodeState.Affordable;
                n.link.target=locked?0f:1f;
                n.rim.color=maxed?C(0xFFE27A):Color.white;
                // Закрытое — бледная бумага, доступное горит полным цветом.
                n.paper.color=locked?Color.Lerp(n.accent,C(0xEDE4F8),.68f):can||maxed?n.accent:Color.Lerp(n.accent,Color.white,.38f);
                n.icon.color=locked?new Color(1,1,1,.92f):Color.white;
                n.title.text=w.title;n.title.color=locked?C(0x7A6A98):Ink;
                for(int i=0;i<n.pips.Length;i++)n.pips[i].color=i<lvl?n.accent:C(0xD6CCE6);
                n.badge.gameObject.SetActive(locked);
                n.chip.gameObject.SetActive(!locked);
                n.chip.color=maxed?C(0x2FC46B):can?C(0xFFE36B):C(0xE4DDF0);
                n.chipIcon.sprite=maxed?_checkIcon:_inventoryCandy;
                Place(n.chipIcon.rectTransform,maxed?0:-24,0,maxed?30:38,maxed?30:38);
                n.price.text=maxed?"":CostOf(w).ToString();n.price.color=can?Ink:C(0x84769E);
            }
        }

        void TickFestiveTree()
        {
            float dt=Time.unscaledDeltaTime,time=Time.unscaledTime;
            foreach(var kv in _nodes)
            {
                var n=kv.Value;if(!n.root.gameObject.activeSelf)continue;
                bool selected=kv.Key==_hover,can=n.state==NodeState.Affordable;
                if(n.link.fill.fillAmount!=n.link.target)
                {
                    n.link.fill.fillAmount=Mathf.MoveTowards(n.link.fill.fillAmount,n.link.target,dt*2.4f);
                    if(n.link.target>0&&n.link.fill.fillAmount>=n.link.target)n.pulse=Mathf.Max(n.pulse,.8f);
                }
                n.pulse=Mathf.MoveTowards(n.pulse,0,dt*2.2f);
                float phase=time*1.5f+n.root.anchoredPosition.x*.013f+n.root.anchoredPosition.y*.007f;
                // Доступное приподнимается само, чтобы взгляд находил, что можно купить.
                float lift=can&&!selected?.028f*Mathf.Sin(time*4f+phase):0;
                n.root.localScale=Vector3.Lerp(n.root.localScale,Vector3.one*(selected?1.13f:1f),1-Mathf.Exp(-dt*18));
                n.illustration.localScale=Vector3.one*(1+lift+Mathf.Sin(n.pulse*Mathf.PI)*.26f);
                n.illustration.localEulerAngles=new Vector3(0,0,n.tilt+Mathf.Sin(phase)*2.2f+Mathf.Sin(n.pulse*Mathf.PI*2)*10);
                n.burst.rectTransform.localScale=Vector3.one*(1f+1.5f*(1-n.pulse));
                n.burst.color=new Color(1f,.95f,.6f,n.pulse*.95f);
                n.glow.color=selected?new Color(1,1,.86f,.95f):can?new Color(1f,.93f,.45f,.50f+.22f*Mathf.Sin(time*4f+phase)):Color.clear;
            }
        }
    }
}

Shader "HBA/WishPinataPreview"
{
 Properties
 {
  [MainTexture] _BaseMap("Texture", 2D)="white"{}
  [MainColor] _BaseColor("Original paper", Color)=(1,1,1,1)
  _WishAtlas("Printed wishes",2D)="black"{}
  _Mode("0 thread, 1 paper, 2 mural", Float)=0
  _Dread("Dread",Float)=0
  _BoundsCenter("Center",Vector)=(0,0,0,0)
  _BoundsInvSize("Inverse size",Vector)=(1,1,1,0)
  _PaperScale("Physical model scale",Float)=1
  _LongX("Side axis",Float)=1
  _BlackWishOutline("Temporary outline preview",Float)=0
  _WishCue("Recommended wish index and intensity",Vector)=(-1,0,0,0)
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   Name "WishForward"
   Tags {"LightMode"="UniversalForwardOnly"}
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_WishAtlas); SAMPLER(sampler_WishAtlas);
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST,_BaseColor,_BoundsCenter,_BoundsInvSize,_WishCue;
   float _Mode,_Dread,_PaperScale,_LongX,_BlackWishOutline;
   int _ZoneCount;
   float4 _Zones[16],_Marks[16],_MarkStyle[16],_MarkInfo[16];
   CBUFFER_END
   struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
   struct Varyings {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float2 uv:TEXCOORD1;float3 local:TEXCOORD2;float3 raw:TEXCOORD3;};
   Varyings vert(Attributes i)
   {
     Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
     o.normalWS=TransformObjectToWorldNormal(i.normalOS);
     o.uv=TRANSFORM_TEX(i.uv,_BaseMap);
     o.raw=i.positionOS.xyz;
     o.local=(i.positionOS.xyz-_BoundsCenter.xyz)*_BoundsInvSize.xyz;return o;
   }
   half Glyph(float2 p,float kind)
   {
     float2 tile=float2(fmod(kind,4),floor(kind/4));
     float inside=step(max(abs(p.x),abs(p.y)),1);
     float2 uv=(tile+clamp(p*.5+.5,.0125,.9875))*.25;
     return SAMPLE_TEXTURE2D(_WishAtlas,sampler_WishAtlas,uv).r*inside;
   }
   half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC):SV_Target
   {
     half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
     if(_Mode>1.5)
     {
       // Праздничный полдень: нарисованный двор, медленные солнечные лучи из-за ламы и летящее конфетти.
       // Координаты от высоты экрана, чтобы на широких мониторах лучи не растягивались.
       float dy=1-i.uv.y;
       float dx=(i.uv.x-.5)*(_ScreenParams.x/max(1,_ScreenParams.y));
       float2 p=float2(dx,i.uv.y-.55);
       float r=length(p);
       half3 stage=lerp(dot(c,half3(.3,.59,.11)).xxx,c,1.12)*1.10;
       float rays=smoothstep(-.12,.12,sin(atan2(p.y,p.x)*11+_Time.y*.16));
       float sky=smoothstep(.24,.62,i.uv.y);
       stage=lerp(stage,half3(1,.97,.78),rays*(.10+.14*sky)*smoothstep(1.35,.12,r));
       stage=lerp(stage,half3(1,.96,.80),.38*exp(-r*r*7.5));
       [unroll] for(int layer=0;layer<2;layer++)
       {
         float2 uv=float2(dx+layer*3.7,dy)*(layer?7.5:5.0);
         float2 id0=floor(uv);
         uv.y-=_Time.y*(.34+.22*frac(sin(id0.x*91.7+layer*13.1)*4373.5));
         float2 cell=floor(uv);
         float seed=frac(sin(dot(cell,float2(127.1,311.7))+layer*5.3)*43758.5453);
         float2 q=frac(uv)-(.25+.5*frac(float2(seed*17.13,seed*53.81)));
         float a=seed*40+_Time.y*(1+seed*2);
         q=float2(q.x*cos(a)-q.y*sin(a),q.x*sin(a)+q.y*cos(a));
         q.y/=max(.25,abs(cos(_Time.y*(2+seed*3)+seed*20)));
         float bit=step(max(abs(q.x)*1.5,abs(q.y)),.062)*step(.62,seed);
         half3 tint=saturate(.62+.5*cos(6.283*(frac(seed*7.7)+float3(0,.33,.67))));
         stage=lerp(stage,tint,bit*.9);
       }
       c=stage*lerp(1,.62,_Dread);
       return half4(c,1);
     }
     half3 n=normalize(i.normalWS)*IS_FRONT_VFACE(facing,1,-1);
     // Centered key light: symmetric left/right; generous cool fill keeps the printed
     // wishes readable when the player turns or pulls the hanging model.
     half light=saturate(dot(n,normalize(half3(0,.82,-.57))));
     half key=smoothstep(.04,.92,light);
     half fill=_Mode>.5?.66+.42*key:.55+.42*key;
     half3 lampTint=lerp(half3(.88,.90,1),half3(1,.94,.84),key);
     if(_Mode>.5)
     {
       // Ещё не раскрашенная бумага: те же цвета, но выцветшие. Желания возвращают им яркость.
       half3 paper=lerp(c,half3(1,.97,.93),.20);
       float nearest=10;float amount=0;
       float markDist=10;float2 markUV=0;float4 style=0;float4 info=0;int markIndex=-1;
       [loop] for(int z=0;z<min(_ZoneCount,16);z++)
       {
         float d=distance(i.local,_Zones[z].xyz);
         if(_MarkStyle[z].w>0 && d<nearest){nearest=d;amount=_Zones[z].w;}
         if(_MarkStyle[z].w<.5)continue;
         float side=lerp(i.local.x,i.local.z,_LongX)*_MarkInfo[z].x;
         if(side<0)continue;
         float3 delta=(i.raw-_Marks[z].xyz)*_PaperScale;
         float back=abs(lerp(delta.x,delta.z,_LongX));
         if(back>.23)continue;
         float horizontal=lerp(delta.z*_MarkInfo[z].x,-delta.x*_MarkInfo[z].x,_LongX);
         float2 q=float2(horizontal,delta.y)/max(.001,_Marks[z].w);
         float md=length(q)+back*.25;
         if(md<markDist&&md<1.35){markDist=md;markUV=q;style=_MarkStyle[z];info=_MarkInfo[z];markIndex=z;}
       }
       float restore=amount>0?smoothstep(0,.85,amount)*saturate(1-nearest*.6):0;
       if(amount>.99)restore=1;
       c=lerp(paper,c,restore);
       if(style.w>.5)
       {
         // A design printed onto the existing paper strips. The imprint is clipped
         // by the actual 3D silhouette and inherits the local paper tone and lighting.
         float2 p=markUV;
         float rough=.035*sin(i.raw.x*181+i.raw.y*317)+.025*sin(i.raw.z*227-i.raw.y*98);
         float shape=max(abs(p.x)*.86+abs(p.y)*.38,abs(p.y)*.92)+rough;
         float patch=1-smoothstep(.88,.99,shape);
         float selected=info.z;
         // NodeState: 1 locked, 2 insufficient candy, 3 affordable, 4 maxed.
         // Only state 3 uses the active color and selection rainbow.
         float locked=1-step(1.5,style.w);
         float bought=step(3.5,style.w);
         float available=step(2.5,style.w)*(1-bought);
         float unavailable=1-available-bought;
         half3 pigment=lerp(half3(.32,.32,.32),style.rgb,available);
         pigment=lerp(pigment,half3(.33,.44,.36),bought);
         pigment=lerp(pigment,half3(.96,.59,.16),selected*available*.65);
         // Grey both unavailable states, even if the paper around a wish has
         // already regained color through a different purchased upgrade.
         half3 neutralPaper=dot(c,half3(.3,.59,.11)).xxx;
         half3 wash=lerp(c,pigment,.16+.23*selected+.06*available);
         wash=lerp(wash,half3(.99,.80,.38),selected*available*.45);
         wash=lerp(wash,lerp(neutralPaper,half3(.48,.48,.48),.13+.12*selected),unavailable);
         c=lerp(c,wash,patch);
         // Unavailable selections have a stationary neutral outline; rainbow
         // is reserved for a selected wish that can actually be bought.
         float hue=atan2(p.y,p.x)+_Time.y*.45;
         half3 rainbow=.52+.48*cos(hue+float3(0,2.094,4.188));
         float border=smoothstep(.71,.77,shape)*(1-smoothstep(.88,.96,shape));
         c=lerp(c,lerp(half3(.47,.47,.47),rainbow,available),border*selected*.97);
         float2 guv=p/.78;
         half g=Glyph(guv,info.y);
         half rim=max(max(Glyph(guv+float2(.082,0),info.y),Glyph(guv-float2(.082,0),info.y)),
                      max(Glyph(guv+float2(0,.082),info.y),Glyph(guv-float2(0,.082),info.y)));
         half3 ink=lerp(pigment*.42,half3(.16,.095,.13),.26+selected*.50);
         ink=lerp(ink,half3(.23,.23,.23),unavailable);
         ink=lerp(ink,half3(.10,.27,.20),bought);
         // Neutral icons remain readable, while truly locked ones are softer.
         half3 rimColor=lerp(half3(.72,.72,.72),half3(.98,.91,.76),available);
         rimColor=lerp(rimColor,rainbow,selected*available);
         c=lerp(c,rimColor,max(0,rim-g)*(1-locked*.85)*.9);
         c=lerp(c,ink,g*lerp(.45,1,1-locked));
         // An affordable (not maxed) wish catches light as a soft travelling sheen.
         float sweep=frac(_Time.y*.32+markIndex*.143)*2.8-1.4;
         float sheen=exp(-pow((p.x+p.y*.36-sweep)*5.5,2));
         float cue=step(abs(markIndex-_WishCue.x),.1)*saturate(_WishCue.y);
         float highlight=available*(1-selected)*(.22*sheen+.45*cue);
         c=lerp(c,half3(1,.93,.69),max(0,rim-g)*highlight);
         c=lerp(c,pigment*.78+half3(.22,.17,.09),patch*highlight*.34);
         c=lerp(c,half3(1,.83,.39),patch*info.w*info.w*.35*available);
       }
       return half4(c*fill*lampTint,1);
     }
     return half4(c*fill*lampTint,1);
   }
   ENDHLSL
  }
 }
}

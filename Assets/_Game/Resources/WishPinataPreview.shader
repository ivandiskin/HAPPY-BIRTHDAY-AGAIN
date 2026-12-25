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
       // Quiet painted night, illuminated by a soft symmetrical cone from the rope anchor.
       // Evaluate in height-relative coordinates so ultrawide screens do not stretch the light.
       float dy=1-i.uv.y;
       float dx=(i.uv.x-.5)*(_ScreenParams.x/max(1,_ScreenParams.y));
       float radius=.07+dy*.65;
       float radial=dx/max(.01,radius);
       float cone=exp(-radial*radial*1.85);
       float fade=lerp(1,.13,smoothstep(.10,1,dy));
       float2 haloUV=float2(dx,(i.uv.y-.65)*1.45);
       float glow=exp(-dot(haloUV,haloUV)*4.0);
       half3 stage=c*half3(.010,.015,.032)+half3(.005,.005,.014);
       stage+=half3(.026,.022,.015)*cone*fade+half3(.008,.009,.026)*glow;
       // Sparse drifting motes painted into the same mural pass. One cell lookup,
       // no particle objects, meshes, extra draws or transparent overdraw.
       float2 moteUV=float2(dx*5.0,dy*8.0)+float2(.10,-.22)*_Time.y;
       float2 cell=floor(moteUV);
       float seed=frac(sin(dot(cell,float2(127.1,311.7)))*43758.5453);
       float2 moteCenter=.20+.60*frac(float2(seed*17.13,seed*53.81));
       float dist=length(frac(moteUV)-moteCenter);
       float mote=(1-smoothstep(.014,.06,dist))*step(.64,seed);
       float flicker=.65+.35*sin(_Time.y*.7+seed*6.283);
       stage+=half3(.08,.065,.035)*mote*cone*fade*flicker;
       c=stage*lerp(1,.75,_Dread);
       return half4(c,1);
     }
     half3 n=normalize(i.normalWS)*IS_FRONT_VFACE(facing,1,-1);
     // Centered key light: symmetric left/right; generous cool fill keeps the printed
     // wishes readable when the player turns or pulls the hanging model.
     half light=saturate(dot(n,normalize(half3(0,.82,-.57))));
     half key=smoothstep(.04,.92,light);
     half fill=.34+.48*key;
     half3 lampTint=lerp(half3(.73,.80,1),half3(1,.94,.84),key);
     if(_Mode>.5)
     {
       half lum=dot(c,half3(.3,.59,.11));
       half3 paper=lerp(half3(.26,.22,.25),half3(.92,.86,.77),saturate(lum*1.45+.17));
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
         float locked=1-step(1.5,style.w);
         float affordable=step(2.5,style.w);
         float bought=step(3.5,style.w);
         half3 pigment=lerp(style.rgb,half3(.22,.18,.23),locked*.9);
         pigment=lerp(pigment,half3(.36,.32,.38),step(1.5,style.w)*(1-affordable)*.58);
         pigment=lerp(pigment,half3(.96,.59,.16),selected*(1-locked)*.65);
         // Weak wash on unselected motifs; selected area is visibly dyed, not raised above the surface.
         half3 wash=lerp(c, pigment, .16+.23*selected+.06*affordable);
         wash=lerp(wash,half3(.99,.80,.38),selected*(1-locked)*.45);
         c=lerp(c,wash,patch*(1-locked*.82));
         // Moving rainbow pigment follows the selected paper patch, rather than a floating outline.
         float hue=atan2(p.y,p.x)+_Time.y*.45;
         half3 rainbow=.52+.48*cos(hue+float3(0,2.094,4.188));
         float border=smoothstep(.71,.77,shape)*(1-smoothstep(.88,.96,shape));
         c=lerp(c,lerp(half3(.36,.36,.50),rainbow,1-locked*.65),border*selected*.97);
         float2 guv=p/.78;
         half g=Glyph(guv,info.y);
         half rim=max(max(Glyph(guv+float2(.082,0),info.y),Glyph(guv-float2(.082,0),info.y)),
                      max(Glyph(guv+float2(0,.082),info.y),Glyph(guv-float2(0,.082),info.y)));
         half3 ink=lerp(pigment*.42,half3(.16,.095,.13),.26+selected*.50);
         ink=lerp(ink,half3(.25,.23,.25),locked);
         ink=lerp(ink,half3(.10,.27,.20),bought*.65);
         // The outline is a tiny light rim of printed ink, keeping the glyph readable over restored colour.
         half3 rimColor=lerp(half3(.98,.91,.76),rainbow,selected);
         c=lerp(c,rimColor,max(0,rim-g)*(1-locked*.85)*.9);
         c=lerp(c,ink,g*lerp(.67,1,1-locked));
         // An affordable (not maxed) wish catches light as a soft travelling sheen.
         float available=affordable*(1-bought);
         float sweep=frac(_Time.y*.32+markIndex*.143)*2.8-1.4;
         float sheen=exp(-pow((p.x+p.y*.36-sweep)*5.5,2));
         float cue=step(abs(markIndex-_WishCue.x),.1)*saturate(_WishCue.y);
         float highlight=available*(1-selected)*(.22*sheen+.45*cue);
         c=lerp(c,half3(1,.93,.69),max(0,rim-g)*highlight);
         c=lerp(c,pigment*.78+half3(.22,.17,.09),patch*highlight*.34);
         c=lerp(c,half3(1,.83,.39),patch*info.w*info.w*.35);
       }
       return half4(c*fill*lampTint,1);
     }
     return half4(c*fill*lampTint,1);
   }
   ENDHLSL
  }
 }
}

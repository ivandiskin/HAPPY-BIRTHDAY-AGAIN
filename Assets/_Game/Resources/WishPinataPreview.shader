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
   float4 _BaseMap_ST,_BaseColor,_BoundsCenter,_BoundsInvSize;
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
       half l=dot(c,half3(.3,.59,.11));
       c=lerp(half3(l,l,l),c,1.13);
       // Retain the painted wall; avoid the muddy bottom veil. Cool light at the top
       // reads as a remembered birthday rather than a second nighttime scene.
       c=lerp(c,c*half3(.91,.96,1.10)+half3(.025,.018,.035),.26);
       c=lerp(c,half3(l*.65,l*.78,l*1.1),_Dread*.40);
       c*=lerp(.96,.65,_Dread);
       return half4(c,1);
     }
     half3 n=normalize(i.normalWS)*IS_FRONT_VFACE(facing,1,-1);
     half light=saturate(dot(n,normalize(half3(-.42,.8,-.65))));
     half fill=.68+.32*smoothstep(.05,.90,light);
     if(_Mode>.5)
     {
       half lum=dot(c,half3(.3,.59,.11));
       half3 paper=lerp(half3(.26,.22,.25),half3(.92,.86,.77),saturate(lum*1.45+.17));
       float nearest=10;float amount=0;
       float markDist=10;float2 markUV=0;float4 style=0;float4 info=0;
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
         if(md<markDist&&md<1.35){markDist=md;markUV=q;style=_MarkStyle[z];info=_MarkInfo[z];}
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
         float border=smoothstep(.80,.86,shape)*(1-smoothstep(.87,.96,shape));
         c=lerp(c,lerp(half3(.56,.44,.30),half3(1,.87,.38),1-locked),border*selected*.64);
         float2 guv=p/.78;
         half g=Glyph(guv,info.y);
         half rim=max(max(Glyph(guv+float2(.052,0),info.y),Glyph(guv-float2(.052,0),info.y)),
                      max(Glyph(guv+float2(0,.052),info.y),Glyph(guv-float2(0,.052),info.y)));
         half3 ink=lerp(pigment*.42,half3(.16,.095,.13),.26+selected*.50);
         ink=lerp(ink,half3(.25,.23,.25),locked);
         ink=lerp(ink,half3(.10,.27,.20),bought*.65);
         // The outline is a tiny light rim of printed ink, keeping the glyph readable over restored colour.
         half3 rimColor=lerp(half3(.98,.91,.76),half3(.025,.018,.028),_BlackWishOutline);
         c=lerp(c,rimColor,max(0,rim-g)*(1-locked*.85)*.9);
         c=lerp(c,ink,g*lerp(.67,1,1-locked));
         c=lerp(c,half3(1,.83,.39),patch*info.w*info.w*.35);
       }
       return half4(c*fill,1);
     }
     return half4(c*fill,1);
   }
   ENDHLSL
  }
 }
}

Shader "HBA/WishPinataPreview"
{
 Properties
 {
  [MainTexture] _BaseMap("Texture", 2D)="white"{}
  [MainColor] _BaseColor("Original paper", Color)=(1,1,1,1)
  _Tint("Candy tint", Color)=(1,1,1,1)
  _Mode("0 candy, 1 paper, 2 mural", Float)=0
  _Desaturate("Locked",Float)=0
  _Selected("Selected",Float)=0
  _Bought("Bought",Float)=0
  _Dread("Dread",Float)=0
  _BoundsCenter("Center",Vector)=(0,0,0,0)
  _BoundsInvSize("Inverse size",Vector)=(1,1,1,0)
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
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST,_BaseColor,_Tint,_BoundsCenter,_BoundsInvSize;
   float _Mode,_Desaturate,_Selected,_Bought,_Dread;
   int _ZoneCount;
   float4 _Zones[16];
   CBUFFER_END
   struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
   struct Varyings {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float2 uv:TEXCOORD1;float3 local:TEXCOORD2;};
   Varyings vert(Attributes i)
   {
     Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
     o.normalWS=TransformObjectToWorldNormal(i.normalOS);
     o.uv=TRANSFORM_TEX(i.uv,_BaseMap);
     o.local=(i.positionOS.xyz-_BoundsCenter.xyz)*_BoundsInvSize.xyz;return o;
   }
   half4 frag(Varyings i):SV_Target
   {
     half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
     if(_Mode>1.5)
     {
       // This is the actual in-game mural, gently graded to a birthday-evening stage.
       half l=dot(c,half3(.3,.59,.11));
       c=lerp(c,half3(l*.65,l*.78,l*1.1),.30+_Dread*.44);
       half vignette=saturate(1-.30*dot(i.uv-.5,i.uv-.5)*4);
       c*=vignette*lerp(.65,.44,_Dread);
       c=lerp(half3(.055,.046,.105),c,smoothstep(0,.35,i.uv.y));
       return half4(c,1);
     }
     half3 n=normalize(i.normalWS);
     half light=saturate(dot(n,normalize(half3(-.42,.8,-.65))));
     half fill=.68+.32*smoothstep(.05,.90,light);
     if(_Mode>.5)
     {
       half lum=dot(c,half3(.3,.59,.11));
       half3 paper=lerp(half3(.26,.22,.25),half3(.92,.86,.77),saturate(lum*1.45+.17));
       // Purchases gradually restore the original coloured paper near the chosen charm.
       float nearest=10;float amount=0;
       [loop] for(int z=0;z<min(_ZoneCount,16);z++)
       {
         float d=distance(i.local,_Zones[z].xyz);
         if(d<nearest){nearest=d;amount=_Zones[z].w;}
       }
       float restore=amount>0?smoothstep(0,.85,amount)*saturate(1-nearest*.6):0;
       if(amount>.99)restore=1;
       c=lerp(paper,c,restore);
       return half4(c*fill,1);
     }
     half lum=dot(c,half3(.3,.59,.11));
     // Foil sweets keep the source pattern and show slightly exaggerated candy facets.
     half3 tinted=lerp(c,lerp(half3(.16,.10,.20),_Tint.rgb,saturate(lum*1.65+.20)),.56);
     tinted=lerp(tinted,half3(lum*.83,lum*.77,lum*.88),_Desaturate);
     half spec=pow(saturate(dot(n,normalize(half3(-.4,.6,-1)))),10);
     half rim=pow(1-saturate(abs(n.z)),2);
     tinted=tinted*fill+spec*(.16+_Selected*.19)+rim*(_Selected*.33+_Bought*.13)*half3(1,.87,.55);
     return half4(saturate(tinted),1);
   }
   ENDHLSL
  }
 }
}

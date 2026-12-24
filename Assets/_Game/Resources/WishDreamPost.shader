Shader "HBA/WishDreamPost"
{
 Properties { [PerRendererData] _MainTex("Diorama",2D)="white"{} _Color("Tint",Color)=(1,1,1,1) }
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
  Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   float4 _MainTex_TexelSize;
   float4 _Color;
   float _HBAPsx;
   float _HBAPsxRows;
   struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
   struct v2f { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
   v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color*_Color;return o; }
   fixed4 frag(v2f i):SV_Target
   {
     float2 uv=i.uv;
     float pixel=saturate(_HBAPsx);
     float rows=clamp(_HBAPsxRows,240,720);
     float2 grid=float2(rows*_MainTex_TexelSize.z/max(1,_MainTex_TexelSize.w),rows);
     float2 cell=floor(uv*grid);
     float2 pix=(cell+.5)/grid;
     half3 src=tex2D(_MainTex,uv).rgb;
     half3 retro=tex2D(_MainTex,pix).rgb;
     // Gentle, stable ordered dither (not animated noise) and restrained colour steps.
     // Fine colour quantization, without visible checkerboard noise in the dark sky.
     retro=floor(saturate(retro)*96+.5)/96;
     half3 c=lerp(src,retro,min(.30,pixel*.72));
     // Dreamlike light diffusion: four small, bright-only samples, no extra render target/pass.
     float2 radius=abs(_MainTex_TexelSize.xy)*2.4;
     half3 halo=(tex2D(_MainTex,uv+float2(radius.x,0)).rgb+tex2D(_MainTex,uv-float2(radius.x,0)).rgb+
                tex2D(_MainTex,uv+float2(0,radius.y)).rgb+tex2D(_MainTex,uv-float2(0,radius.y)).rgb)*.25;
     c+=max(halo-.68,0)*.12;
     float lum=dot(c,float3(.299,.587,.114));
     c=lerp(lum.xxx,c,1.06);
     float vignette=smoothstep(.05,.63,dot(uv-.5,uv-.5));
     c=lerp(c,c*half3(.84,.86,.99),vignette*.32);
     return fixed4(saturate(c),1)*i.color;
   }
   ENDCG
  }
 }
}

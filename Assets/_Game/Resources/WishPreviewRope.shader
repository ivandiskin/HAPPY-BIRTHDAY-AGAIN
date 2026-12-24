Shader "HBA/WishPreviewRope"
{
    Properties
    {
        _HempLight("Golden flax", Color)=(0.89,0.73,0.51,1)
        _HempDark("Woven shadow", Color)=(0.48,0.33,0.20,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Wish rope"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _HempLight,_HempDark;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float2 uv:TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS=TransformObjectToWorldNormal(i.normalOS);
                o.uv=i.uv;return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                // Distance along cord and normalized circumference: continuous
                // three-strand helical fiber pattern, antialiased at menu scale.
                float strand=sin((i.uv.x*18.0-i.uv.y*3.0)*6.2831853);
                float aa=max(fwidth(strand),.10);
                float braid=smoothstep(-.57-aa,-.57+aa,strand);
                float thread=sin((i.uv.x*54.0-i.uv.y*9.0)*6.2831853);
                float fine=smoothstep(-1,-.25,thread);
                half3 n=normalize(i.normalWS);
                half shade=.67+.33*saturate(dot(n,normalize(half3(-.48,.66,-.70))));
                half3 c=lerp(_HempDark.rgb,_HempLight.rgb,braid)*shade*lerp(.88,1,fine);
                // No world/night global multiplier; this isolated menu has its own dream grade.
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}

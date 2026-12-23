Shader "HBA/RopeFiber"
{
    Properties { _Tint("Natural hemp", Color) = (0.72,0.55,0.35,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Rope"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
              half4 _Tint;
            CBUFFER_END
            float _HBAStyleNight;
            struct Attributes { float4 positionOS : POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv:TEXCOORD0; half fog:TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // UV.x is distance along the rope (LineRenderer Tile); UV.y is its cross-section.
                float strand = sin((i.uv.x * 22.0 + i.uv.y * 2.0) * 6.2831853);
                float aa = max(fwidth(strand), 0.08);
                float twists = smoothstep(-aa,aa,strand);
                float rounded = sqrt(saturate(1-pow(i.uv.y*2-1,2)));
                half3 hemp = _Tint.rgb * lerp(0.62,1.0,twists) * lerp(0.58,1.0,rounded);
                // Preserve a neutral earthy rope at night, not an emissive violet line.
                hemp *= lerp(half3(1,1,1),half3(0.13,0.16,0.23),saturate(_HBAStyleNight));
                return half4(MixFog(hemp,i.fog),1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

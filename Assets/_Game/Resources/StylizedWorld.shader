Shader "HBA/StylizedWorld"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _Cutoff("Cutoff", Float) = 0.5
        [HideInInspector] _AlphaClip("Alpha Clip", Float) = 0
        [HideInInspector] _Surface("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "StylizedForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull] ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            CBUFFER_START(UnityPerMaterial)
              float4 _BaseMap_ST;
              half4 _BaseColor;
              half4 _EmissionColor;
              half _Cutoff;
            CBUFFER_END
            float _HBAStyleMode, _HBAStyleNight;
            struct Attributes
            {
              float4 positionOS : POSITION;
              float3 normalOS : NORMAL;
              float2 uv : TEXCOORD0;
              UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
              float4 positionCS : SV_POSITION;
              float2 uv : TEXCOORD0;
              half3 normalWS : TEXCOORD1;
              half fog : TEXCOORD2;
              UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes v)
            {
              Varyings o;
              UNITY_SETUP_INSTANCE_ID(v);
              UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
              o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
              o.normalWS = TransformObjectToWorldNormal(v.normalOS);
              o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
              o.fog = ComputeFogFactor(o.positionCS.z);
              return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
              UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
              half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
              #if defined(_ALPHATEST_ON)
                clip(base.a - _Cutoff);
              #endif
              half3 n = normalize(i.normalWS);
              half facing = dot(n, normalize(half3(-0.45, 0.85, 0.4))) * 0.5 + 0.5;
              half3 rgb = base.rgb;
              half luminance = dot(rgb, half3(0.2126,0.7152,0.0722));
              // All three looks use material colors and a fixed artistic light, never shadow maps.
              if (_HBAStyleMode < 1.5) { /* Flat candy */ }
              else if (_HBAStyleMode < 2.5)
              {
                rgb = lerp(luminance.xxx, rgb, 0.90);
                rgb *= lerp(half3(0.66,0.72,0.87), half3(1.12,1.08,1.02), facing);
              }
              else
              {
                half band = facing > 0.68 ? 1.08 : (facing > 0.38 ? 0.86 : 0.64);
                rgb = lerp(luminance.xxx, rgb, 1.12) * band;
                rgb *= lerp(half3(0.90,0.95,1.08), half3(1.08,1.02,0.91), facing);
              }
              // Night remains a readable, cool horror palette even without physical lighting.
              rgb *= lerp(half3(1,1,1), half3(0.14,0.20,0.38), saturate(_HBAStyleNight));
              #if defined(_EMISSION)
                rgb += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
              #endif
              return half4(MixFog(max(rgb,0), i.fog), base.a);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
        UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
    }
    FallBack Off
}

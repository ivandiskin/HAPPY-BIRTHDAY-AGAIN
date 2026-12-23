Shader "HBA/GoldenCandyFoil"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted gold", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "GoldenFoil"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END
            float _HBAStyleNight;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv,_BaseMap);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 N = normalize(i.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half ndv = saturate(dot(N,V));
                half3 R = reflect(-V,N);
                half3 painted = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb * _BaseColor.rgb;

                // Artist-controlled spherical foil reflections, bright even without probes or directional light.
                // The view-centred lobe ensures a readable shine on every side as candy tumbles.
                half reflection = smoothstep(.12,.85,R.y);
                half stripe = pow(saturate(dot(R,normalize(half3(.57,.76,-.32)))),11.0);
                half facing = pow(ndv,10.0);
                half rim = pow(1.0-ndv,3.0);
                half warm = .85 + .24*reflection + .15*ndv;
                half3 gold = painted*warm + half3(.14,.085,.007);
                // A compact cream reflection reads as metallic foil instead of yellow matte plastic.
                half spec = saturate(max(facing*.82,stripe*.98) + rim*.32);
                gold = lerp(gold,half3(1.45,1.28,.83),spec);
                // Keep an amber silhouette in the horror/night scene without making it mustard.
                gold *= lerp(1.0,.84,saturate(_HBAStyleNight));
                return half4(MixFog(gold,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
        UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
    }
}

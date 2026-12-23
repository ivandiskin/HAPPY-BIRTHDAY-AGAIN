Shader "HBA/GoldenCandyHalo"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+15" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 center = TransformObjectToWorld(float3(0,0,0));
                float scale = length(TransformObjectToWorld(float3(1,0,0))-center);
                float3 vs = TransformWorldToView(center);
                // Camera-facing regardless of tumbling; sit just behind the opaque candy.
                vs.xy += v.positionOS.xy * scale;
                vs.z -= .105 * scale;
                o.positionCS = mul(UNITY_MATRIX_P,float4(vs,1));
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half r=length(i.uv*2.0-1.0);
                half edge=1.0-smoothstep(.18,1.0,r);
                half glow=edge*edge;
                // Transparent feather, golden outer colour, softer cream light towards the core.
                half3 c=lerp(half3(.64,.35,.018),half3(1.05,.76,.18),glow);
                return half4(c*glow*.72,0);
            }
            ENDHLSL
        }
    }
}

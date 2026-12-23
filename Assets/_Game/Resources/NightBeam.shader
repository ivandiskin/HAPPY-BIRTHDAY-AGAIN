Shader "HBA/NightBeam"
{
    Properties { _Tint("Dust light", Color) = (0.68,0.78,1,1) _Opacity("Dust density", Range(0,0.18)) = 0.08 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "SoftCone"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
              half4 _Tint;
              half _Opacity;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 localPos : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.localPos = v.positionOS.xyz;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = saturate(-i.localPos.y);
                float2 radial = i.localPos.xz / max(length(i.localPos.xz), 0.0001);
                float3 n = TransformObjectToWorldNormal(float3(radial.x,1,radial.y));
                float3 v = SafeNormalize(GetCameraPositionWS() - i.positionWS);
                // Approximate integrated illuminated dust; both the cone edge and floor end disperse smoothly.
                float side = smoothstep(0.015, 0.5, abs(dot(n,v)));
                float density = smoothstep(0.01,0.18,t) * pow(saturate(1-t),1.5);
                return half4(_Tint.rgb, _Opacity * density * side);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

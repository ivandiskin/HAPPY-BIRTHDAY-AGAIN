// Маска для сна: всё чёрное, кроме колец «эха» от шагов и ударов.
// Полноэкранный проход (Full Screen Pass Renderer Feature на PC_Renderer / Mobile_Renderer).
// Когда маска снята (_EchoOn = 0), картинка проходит без изменений.
Shader "HBA/EchoMask"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "EchoMask"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _HBAOutlineStrength;
            float _HBAOutlineWidth;
            float _EchoOn;

            float DepthAt(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(saturate(uv)), _ZBufferParams);
            }

            half3 DrawOutline(float2 uv, half3 rgb)
            {
                float2 stepUV = _BlitTexture_TexelSize.xy * _HBAOutlineWidth;
                float c = DepthAt(uv);
                float l = DepthAt(uv - float2(stepUV.x, 0));
                float r = DepthAt(uv + float2(stepUV.x, 0));
                float u = DepthAt(uv + float2(0, stepUV.y));
                float d = DepthAt(uv - float2(0, stepUV.y));
                // Second derivative rejects smooth planes; stronger depth breaks create clean silhouettes.
                float curvature = max(abs(l + r - 2*c), abs(u + d - 2*c));
                float threshold = max(0.015, c * 0.012);
                float edge = smoothstep(threshold, threshold * 2.7, curvature);
                float fade = 1 - smoothstep(26, 55, c);
                return lerp(rgb, min(rgb * 0.20, half3(0.045, 0.034, 0.075)), edge * fade * _HBAOutlineStrength);
            }
            float4 _EchoData[8];   // xyz — центр, w — возраст волны, с
            float4 _EchoExtra[8];  // x — сила
            float4 _EchoParams;    // x — скорость, y — жизнь, z — ширина кольца

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_HBAOutlineStrength > 0.001) col.rgb = DrawOutline(uv, col.rgb);
                if (_EchoOn < 0.5) return col;

                float raw = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float eye = LinearEyeDepth(raw, _ZBufferParams);
                float3 wp = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);

                #if UNITY_REVERSED_Z
                bool sky = raw <= 0.000001;
                #else
                bool sky = raw >= 0.999999;
                #endif

                float k = 0;
                float ringSum = 0;
                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float str = _EchoExtra[i].x;
                    float age = _EchoData[i].w;
                    float life = _EchoParams.y * (0.6 + 0.4 * str);
                    if (age < life)
                    {
                        float r = age * _EchoParams.x * (0.55 + 0.45 * str);
                        float d = distance(wp, _EchoData[i].xyz);
                        float fade = 1 - age / life;
                        float x = (d - r) / (_EchoParams.z * (0.7 + 0.3 * str));
                        float ring = exp(-x * x) * fade;
                        float inner = (d < r) ? 0.3 * fade * fade * saturate(1 - d / (r + 0.01)) : 0;
                        k = max(k, ring + inner);
                        ringSum += ring;
                    }
                }
                if (sky) { k = 0; ringSum = 0; }
                // руки и бита у самого лица видны чуть-чуть всегда
                if (eye < 0.9) k = max(k, 0.18);

                half3 tint = half3(0.55, 0.75, 1.0);
                half3 lum = dot(col.rgb, half3(0.3, 0.59, 0.11)).xxx;
                half3 shown = lerp(lum, col.rgb, 0.45) * 1.25 + tint * saturate(ringSum) * 0.55;
                return half4(lerp(col.rgb, shown, saturate(k * 0.35)), col.a); // Gentle echo highlights; never obscure the world.
            }
            ENDHLSL
        }
    }
}

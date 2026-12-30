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
        [HideInInspector] _HBABackdrop("Painted backdrop", Float) = 0
        [HideInInspector] _HBACottageGlow("Painted cottage glow", Float) = 0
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            CBUFFER_START(UnityPerMaterial)
              float4 _BaseMap_ST;
              half4 _BaseColor;
              half4 _EmissionColor;
              half _Cutoff;
              float _HBABackdrop;
              float _HBACottageGlow;
            CBUFFER_END
            float _HBAStyleMode, _HBAStyleNight, _HBABackdropSoft, _HBABackdropBlur;
            // Тёмное помещение посреди светлого дня (сарай): мировая матрица в его координаты, метры.
            float4x4 _HBADarkRoom;
            float _HBADarkRoomOn;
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
              float3 positionWS : TEXCOORD3;
              UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes v)
            {
              Varyings o;
              UNITY_SETUP_INSTANCE_ID(v);
              UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
              o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
              o.positionCS = TransformWorldToHClip(o.positionWS);
              o.normalWS = TransformObjectToWorldNormal(v.normalOS);
              o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
              o.fog = ComputeFogFactor(o.positionCS.z);
              return o;
            }
            // Use native URP light colors, direction and attenuation only. Do NOT sample shadow maps.
            // Spot and doorway light stay localized at night instead of tinting the entire yard.
            half DarkRoom(Varyings i, half3 normal)
            {
                if (_HBADarkRoomOn < 0.5) return 0;
                // Сдвиг по нормали: внутренние стены попадают в объём, наружные нет.
                float3 p = mul(_HBADarkRoom, float4(i.positionWS + normal * 0.06, 1)).xyz;
                float inside = step(abs(p.x), 0.71) * step(-0.67, p.z) * step(-0.05, p.y) * step(p.y, 2.15);
                // У порога дневной свет ещё достаёт до пола.
                return inside * smoothstep(0.74, 0.05, p.z);
            }

            half3 NightLight(Varyings i, half3 normal, half room)
            {
                half3 lightSum = half3(0.004, 0.007, 0.018);
                // A little blue fill near the camera keeps the first-person silhouette readable.
                half nearFill = 1 - smoothstep(0.6, 1.3, distance(i.positionWS, GetCameraPositionWS()));
                lightSum += nearFill * half3(0.008, 0.012, 0.024);
                Light main = GetMainLight();
                lightSum += main.color * main.distanceAttenuation * saturate(dot(normal, main.direction)) * 0.38 * (1 - room);
                lightSum += half3(0.055, 0.06, 0.085) * room;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for(uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light l = GetAdditionalLight(lightIndex, i.positionWS);
                        lightSum += l.color * l.distanceAttenuation * saturate(dot(normal,l.direction)) * 0.72;
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS);
                        // Soft diffuse illumination: no contact or projected shadows.
                        half ndl = saturate(dot(normal,l.direction));
                        lightSum += l.color * l.distanceAttenuation * ndl * 0.72;
                    LIGHT_LOOP_END
                #endif
                return max(lightSum, 0);
            }

            // Coherent, art-directed brush breakup. UV-anchored so it sticks to moving props.
            float PaintHash(float2 cell)
            {
                float3 p = frac(float3(cell.xyx) * 0.1031);
                p += dot(p,p.yzx + 33.33);
                return frac((p.x+p.y)*p.z);
            }

            float PaintNoise(float2 p)
            {
                float2 cell=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(PaintHash(cell),PaintHash(cell+float2(1,0)),f.x),
                            lerp(PaintHash(cell+float2(0,1)),PaintHash(cell+float2(1,1)),f.x),f.y);
            }

            half3 PaintedTone(Varyings i, half3 n, half3 albedo)
            {
                // Elongated marks rather than a screen overlay; silhouette bands stay clean.
                float2 mark = float2(i.uv.x + i.uv.y*.63, i.uv.y-i.uv.x*.42);
                float stroke = PaintNoise(mark * float2(18,95));
                float coarse = PaintNoise(mark * float2(7,39));
                float breakup = (stroke-.5)*.11 + (coarse-.5)*.05;
                float facing = dot(n, normalize(float3(-.38,.83,.41)))*.5+.5 + breakup;
                float aa = max(fwidth(facing)*.9,.018);
                float low = smoothstep(.31-aa,.31+aa,facing);
                float mid = smoothstep(.55-aa,.55+aa,facing);
                float high = smoothstep(.78-aa,.78+aa,facing);
                half3 tone = lerp(half3(.41,.47,.67),half3(.64,.71,.84),low);
                tone = lerp(tone,half3(.91,.91,.96),mid);
                tone = lerp(tone,half3(1.13,1.08,.97),high);
                half value = dot(albedo,half3(.2126,.7152,.0722));
                half3 vivid = lerp(value.xxx,albedo,1.08);
                // Small paper-like variations; light-colored props remain readable.
                return max(vivid,0) * tone * lerp(.95,1.045,stroke);
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
              UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
              half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
              float muralBlur = _HBABackdrop * _HBABackdropBlur;
              if (muralBlur > 0.01)
              {
                  float2 offset = float2(.0035,.0040) * muralBlur;
                  base = base * .40
                      + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv+float2(offset.x,0)) * .15
                      + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv-float2(offset.x,0)) * .15
                      + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv+float2(0,offset.y)) * .15
                      + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv-float2(0,offset.y)) * .15;
              }
              base *= _BaseColor;
              #if defined(_ALPHATEST_ON)
                clip(base.a - _Cutoff);
              #endif
              half3 n = normalize(i.normalWS);
              // Backdrop panels are thin, so shade their back with the opposite normal.
              if (_HBABackdrop > 0.5) n *= IS_FRONT_VFACE(face, 1.0, -1.0);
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
              else if (_HBAStyleMode < 3.5)
              {
                half band = facing > 0.68 ? 1.08 : (facing > 0.38 ? 0.86 : 0.64);
                rgb = lerp(luminance.xxx, rgb, 1.12) * band;
                rgb *= lerp(half3(0.90,0.95,1.08), half3(1.08,1.02,0.91), facing);
              }
              else
              {
                rgb = PaintedTone(i,n,base.rgb);
                // Mural and ceiling are an original hand-painted illustration: avoid shading that exposes wall seams.
                rgb = lerp(rgb, base.rgb, _HBABackdrop);
              }
              float soften = saturate(_HBABackdrop * _HBABackdropSoft);
              rgb = lerp(rgb, base.rgb * (_HBAStyleMode >= 3.5 ? 1.0 : .91), soften);
              // Neutralize the two differently lit blue textures where wall and ceiling meet.
              // White clouds retain their color; other objects never enter this branch.
              float topSky = smoothstep(4.05,4.95,i.positionWS.y) * smoothstep(.04,.23,base.b-base.r);
              if (_HBAStyleMode < 3.5) rgb = lerp(rgb, half3(.040,.245,.48), soften * topSky * .85);
              half night = smoothstep(0.15, 1.0, _HBAStyleNight);
              half room = DarkRoom(i, n) * (1 - night);
              half dark = max(night, room * 0.94);
              if (dark > 0.001) rgb = lerp(rgb, base.rgb * NightLight(i,n,room), dark);
              // Keep the painted windows and lantern readable after dusk, even if
              // the runtime-created material lacks an _EMISSION shader variant.
              // The atlas is black everywhere else: no dynamic light or yard wash.
              if (_HBACottageGlow > .5)
              {
                // A 4x4 painted atlas has ordinary wood directly above its
                // glowing window cell. At grazing angles its low mip can carry
                // window texels onto roof/trim. Only the real glass and lamp
                // swatch may sample emission, independently of atlas filtering.
                bool glass = all(i.uv >= float2(.5,.5)) && all(i.uv < float2(.75,.75));
                bool lantern = all(i.uv >= float2(.766,.063)) && all(i.uv < float2(.814,.125));
                if (glass || lantern)
                {
                    half3 glow = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb;
                    rgb += glow * _EmissionColor.rgb * lerp(.10, 2.2, night);
                }
              }
              #if defined(_EMISSION)
              else rgb += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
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

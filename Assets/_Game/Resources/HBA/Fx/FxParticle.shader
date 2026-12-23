// Частицы игры: текстура * цвет вершины, без света. Смешивание задаёт материал (Fx.cs).
Shader "HBA/FxParticle"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Intensity("Intensity", Float) = 1
        _Shade("Paper facet shading", Range(0,1)) = 0
        _Pull("Depth pull to camera, m", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Src", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Dst", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "FxParticle"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off Cull Off ColorMask RGB
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
              float4 _MainTex_ST;
              float _Intensity;
              float _Shade;
              float _Pull;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 toCam = GetCameraPositionWS() - ws;
                float dist = max(length(toCam), 0.0001);
                o.positionWS = ws;
                // Сдвиг вдоль луча взгляда: на экране частица на месте, но не тонет в пиньяте.
                o.positionCS = TransformWorldToHClip(ws + toCam / dist * min(_Pull, dist * 0.5));
                // Клочок у самого лица растворяется, а не закрывает экран.
                o.color = v.color;
                o.color.a *= saturate((dist - 0.2) / 0.25);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                // Плоская нормаль грани: бумага мигает светлым и тёмным, когда кувыркается.
                float3 n = cross(ddy(i.positionWS), ddx(i.positionWS));
                n /= max(length(n), 1e-9);
                float lit = abs(dot(n, float3(0.36, 0.80, -0.48)));
                c.rgb *= _Intensity * lerp(1.0, 0.62 + 0.5 * lit, _Shade);
                return c;
            }
            ENDHLSL
        }
    }
    FallBack Off
}

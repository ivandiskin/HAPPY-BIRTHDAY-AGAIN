// Приставочная картинка: низкое разрешение с точечной выборкой, 15-битный цвет с упорядоченным дизерингом,
// чуть смещённые по строкам цвета на поздних стадиях. Полноэкранный проход в конце кадра (после EchoMask).
// Глобальные параметры задаёт PsxLook: _HBAPsx (0 — выключено), _HBAPsxRows (вертикальное разрешение),
// _HBAPsxLevels (уровней на канал), _HBAPsxDread (0..1 — распад: дрожь строк, сдвиг каналов).
Shader "HBA/PsxPost"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "PsxPost"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _HBAPsx;
            float _HBAPsxRows;
            float _HBAPsxLevels;
            float _HBAPsxDread;

            static const float Bayer[16] = {
                 0,  8,  2, 10,
                12,  4, 14,  6,
                 3, 11,  1,  9,
                15,  7, 13,  5 };

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                if (_HBAPsx < 0.001) return src;

                // виртуальный экран: rows строк, ширина по пропорции
                float rows = max(90.0, _HBAPsxRows);
                float aspect = _BlitTexture_TexelSize.z / max(1.0, _BlitTexture_TexelSize.w);
                float2 grid = float2(floor(rows * aspect), rows);
                float2 cell = floor(uv * grid);

                // распад: отдельные строки иногда съезжают (плохой сигнал)
                float t = floor(_Time.y * 12.0);
                float rowNoise = Hash(cell.y * 0.37 + t);
                float shift = (rowNoise > 1.0 - 0.06 * _HBAPsxDread) ? (Hash(cell.y + t * 3.1) - 0.5) * 18.0 * _HBAPsxDread : 0.0;
                float2 puv = (cell + float2(shift, 0) + 0.5) / grid;

                half3 rgb;
                float split = _HBAPsxDread * 0.9;
                rgb.r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, puv + float2(split / grid.x, 0)).r;
                rgb.g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, puv).g;
                rgb.b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, puv - float2(split / grid.x, 0)).b;

                // упорядоченный дизеринг и квантование
                int2 p = int2(fmod(cell, 4.0));
                float threshold = (Bayer[p.y * 4 + p.x] + 0.5) / 16.0 - 0.5;
                float levels = max(2.0, _HBAPsxLevels);
                // квантуем в гамма-пространстве: тёмным тонам достаётся столько же ступеней, сколько светлым,
                // иначе ночь рассыпается на редкую сетку точек
                half3 g = sqrt(saturate(rgb));
                half3 qg = floor(g * (levels - 1.0) + threshold * 0.85 + 0.5) / (levels - 1.0);
                half3 q = qg * qg;

                return half4(lerp(src.rgb, q, _HBAPsx), src.a);
            }
            ENDHLSL
        }
    }
}

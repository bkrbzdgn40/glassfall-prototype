Shader "Glassfall/UiPrismBladeLiquid"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _RectSize ("Rect Size (px)", Vector) = (260, 40, 0, 0)
        _LiquidFill ("Hover Liquid Fill (0..1)", Range(0.0, 1.0)) = 0.0
        _Highlight01 ("Static Highlight (0..1)", Range(0.0, 1.0)) = 0.0
        _AccentColor ("Accent Color", Color) = (0.24, 0.88, 0.96, 1.0)
        _RimColor ("Rim Color", Color) = (0.86, 0.77, 0.56, 1.0)
        _UnscaledTime ("Unscaled Time", Float) = 0.0
        _Alpha ("Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _RectSize;
                float _LiquidFill;
                float _Highlight01;
                float4 _AccentColor;
                float4 _RimColor;
                float _UnscaledTime;
                float _Alpha;
            CBUFFER_END

            float SdHexBlade(float2 p, float halfW, float halfH, float tipSlope)
            {
                float ax = abs(p.x);
                float ay = abs(p.y);
                float dVert = ay - halfH;
                float dSlope = (ax + ay * tipSlope - halfW) / sqrt(1.0 + tipSlope * tipSlope);
                return max(dVert, dSlope);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.texcoord;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float w = max(8.0, _RectSize.x);
                float h = max(8.0, _RectSize.y);
                float2 p = (input.uv - 0.5) * float2(w, h);
                float v = input.uv.y; // 0 = bottom, 1 = top

                float halfW = w * 0.5 - 1.5;
                float halfH = h * 0.5 - 1.5;
                float tipSlope = 0.78;

                float sd = SdHexBlade(p, halfW, halfH, tipSlope);
                float outerMask = 1.0 - smoothstep(-0.75, 0.75, sd);
                if (outerMask <= 0.001 || _Alpha <= 0.001)
                    return half4(0, 0, 0, 0);

                // Strictly inside the outer rim so liquid fills 100% into the pointed hexagonal corners
                // without ever spilling outside the bezel!
                float innerMask = 1.0 - smoothstep(-2.1, -0.7, sd);

                // 1. Deep Art-Deco obsidian-glass base
                float3 baseCol = lerp(float3(0.032, 0.056, 0.100), float3(0.074, 0.122, 0.198), v);

                // Subtle metallic facet highlight near the pointed blade tips
                float tipStart = max(0.0, halfW - halfH * 1.15);
                float tipFactor = smoothstep(tipStart, halfW - 2.0, abs(p.x));
                baseCol += float3(0.065, 0.072, 0.085) * tipFactor * (0.45 + 0.55 * v);
                baseCol += float3(0.055, 0.065, 0.080) * smoothstep(0.76, 0.96, v);

                // Subtle static warm highlight when highlighted (e.g. "+4 PUAN" available) — NO water motion!
                if (_Highlight01 > 0.001)
                {
                    float dCenter = p.x / max(halfW * 0.85, 1.0);
                    float centerGlow = exp(-(dCenter * dCenter)) * (0.35 + 0.65 * (1.0 - v));
                    baseCol = lerp(baseCol, _AccentColor.rgb * 0.42, _Highlight01 * (0.24 + 0.22 * centerGlow));
                }

                float3 rgb = baseCol;

                // 2. Continuous, 100% seamless liquid meniscus wave — ONLY when hovered (_LiquidFill > 0)!
                if (_LiquidFill > 0.004)
                {
                    float t = _UnscaledTime;
                    float fill = saturate(_LiquidFill);

                    // Continuous multi-harmonic traveling wave across full pixel width (zero loop seam!)
                    float baseLevel = lerp(-halfH * 0.78, halfH * 0.28, fill);
                    float waveAmp = lerp(1.4, 2.8, fill);

                    float waveFront = baseLevel
                        + sin(p.x * 0.044 - t * 3.1) * waveAmp
                        + cos(p.x * 0.079 + t * 2.1) * (waveAmp * 0.48)
                        + sin(p.x * 0.021 - t * 1.4) * (waveAmp * 0.32);

                    float waveBack = baseLevel + 1.6
                        + sin(p.x * 0.052 + t * 2.3 + 1.4) * (waveAmp * 0.78)
                        + cos(p.x * 0.091 - t * 1.7) * (waveAmp * 0.34);

                    float backBody = (1.0 - smoothstep(waveBack - 1.6, waveBack + 1.4, p.y)) * innerMask;
                    float frontBody = (1.0 - smoothstep(waveFront - 1.4, waveFront + 1.2, p.y)) * innerMask;

                    // Crisp glowing liquid meniscus crest right along the curved front surface
                    float dCrest = (p.y - waveFront) * 0.72;
                    float dBackCrest = (p.y - waveBack) * 0.75;
                    float crest = exp(-(dCrest * dCrest)) * innerMask;
                    float backCrest = exp(-(dBackCrest * dBackCrest)) * innerMask * 0.42;

                    // Soft vertical depth gradient inside liquid + tiny rising specular bubbles
                    float depth01 = saturate((waveFront - p.y) / max(h * 0.75, 1.0));
                    float3 aquaCol = lerp(float3(0.18, 0.84, 0.96), _AccentColor.rgb, 0.50);
                    float3 deepLiquid = aquaCol * lerp(0.85, 0.42, depth01);

                    // Subtle drifting micro-bubbles strictly inside front liquid body
                    float bx = p.x * 0.085 - t * 0.65;
                    float by = p.y * 0.14 - t * 1.15;
                    float bCell = sin(bx * 3.7 + cos(by * 2.3)) * sin(by * 4.1 - cos(bx * 2.9));
                    float bubble = smoothstep(0.86, 0.98, bCell) * frontBody * 0.38;

                    rgb = lerp(rgb, deepLiquid * 0.72, backBody * 0.38 * fill);
                    rgb = lerp(rgb, deepLiquid, frontBody * 0.68 * fill);
                    rgb += lerp(aquaCol, float3(1.0, 1.0, 1.0), 0.62) * (crest * 0.62 + backCrest * 0.35 + bubble) * fill;
                }

                // 3. Faceted Art-Deco tip chevrons + razor-sharp outer hexagonal metallic bezel
                float outerBezel = smoothstep(-2.1, -0.75, sd) * (1.0 - smoothstep(-0.15, 0.75, sd));
                float chevronX = max(0.0, halfW - halfH * tipSlope - 5.0);
                float chevronDist = abs(abs(p.x) - (chevronX - abs(p.y) * tipSlope * 0.64));
                float chevronLine = (1.0 - smoothstep(0.45, 1.35, chevronDist)) * (1.0 - smoothstep(halfH - 4.5, halfH - 1.5, abs(p.y))) * innerMask;

                float bezelStrength = saturate(outerBezel + chevronLine * 0.48);
                float3 finalRim = lerp(_RimColor.rgb, float3(1.0, 0.98, 0.94), _LiquidFill * 0.25);
                rgb = lerp(rgb, finalRim, bezelStrength * lerp(0.76, 1.0, max(_LiquidFill, _Highlight01 * 0.65)));

                float finalAlpha = outerMask * lerp(0.94, 0.99, max(_LiquidFill, outerBezel)) * _Alpha;
                return half4(rgb, saturate(finalAlpha));
            }
            ENDHLSL
        }
    }
}

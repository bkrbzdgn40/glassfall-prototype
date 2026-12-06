Shader "Glassfall/GlassSurfaceZone"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _ZoneMode ("Mode (0=Hydrophobic Speed, 1=Warm Defroster, 2=Sticky Slow)", Float) = 0.0
        _ShapeVariant ("Shape Variant (0=Clean, 1=Curved/Streak, 2=Organic/Splatter)", Float) = 0.0
        _ShapeSeed ("Shape Seed", Float) = 0.0
        _PrimaryColor ("Primary Tint", Color) = (0.30, 0.92, 1.0, 1.0)
        _HighlightColor ("Highlight Color", Color) = (0.85, 1.0, 1.0, 1.0)
        _Opacity ("Opacity", Range(0.0, 1.0)) = 0.84
        _Aspect ("Aspect Ratio (W/H)", Float) = 2.5
        _ActiveBoost ("Player Inside (0..1)", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "CanUseSpriteAtlas" = "False"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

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
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float _ZoneMode;
                float _ShapeVariant;
                float _ShapeSeed;
                float4 _PrimaryColor;
                float4 _HighlightColor;
                float _Opacity;
                float _Aspect;
                float _ActiveBoost;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float SdRoundedBox(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            float SdSegment(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / max(dot(ba, ba), 0.0001));
                return length(pa - ba * h);
            }

            float SmoothMin(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / max(k, 0.0001));
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            float EvalChevronCell(float2 localPt, float cellCenterX, float armHeight)
            {
                float2 tip = float2(cellCenterX + 0.18, 0.0);
                float2 tail = float2(cellCenterX - 0.18, armHeight);
                float d = SdSegment(localPt, tip, tail);
                return 1.0 - smoothstep(0.032, 0.072, d);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv = input.texcoord;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float aspect = max(_Aspect, 0.5);
                float2 q = float2((input.uv.x * 2.0 - 1.0) * aspect, input.uv.y * 2.0 - 1.0);
                float boost = saturate(_ActiveBoost);
                float2 seedOff = float2(_ShapeSeed * 0.37, _ShapeSeed * 0.71);

                // =========================================================================
                // MODE 0: HYDROPHOBIC SPEED ZONE
                // Variant 0 = Clean Straight Rail | Variant 1 = Curved S-Ribbon | Variant 2 = Organic Slick Pool
                // =========================================================================
                if (_ZoneMode < 0.5)
                {
                    if (_ShapeVariant > 1.5)
                    {
                        // Variant 2: Organic Freeform Hydro-Slick Patch (outward pulsing boost ripples!)
                        float warpA = ValueNoise(input.uv * 4.2 + seedOff) - 0.5;
                        float warpB = ValueNoise(input.uv * 8.4 - seedOff * 0.6) - 0.5;
                        float2 np = float2(q.x / max(aspect * 0.86, 0.4), q.y / 0.84);
                        float r = length(np) + warpA * 0.24 + warpB * 0.09;

                        float inside = 1.0 - smoothstep(0.76, 0.94, r);
                        float outerHalo = exp(-max(r - 0.86, 0.0) * 6.5) * (0.22 + boost * 0.30);
                        if (inside <= 0.001 && outerHalo <= 0.004)
                            return half4(0.0, 0.0, 0.0, 0.0);

                        // Crisp slick specular rim
                        float rim = smoothstep(0.64, 0.78, r) * (1.0 - smoothstep(0.84, 0.95, r));

                        // OUTWARD-expanding concentric speed ripples (-t expands outward!)
                        float outwardWave = pow(0.5 + 0.5 * sin(r * 17.0 - t * (4.6 + boost * 3.4)), 5.0);
                        float boostRings = outwardWave * inside * (1.0 - smoothstep(0.68, 0.90, r));

                        // Fast radial glossy sheen + center sparkle core
                        float centerNode = (1.0 - smoothstep(0.08, 0.20, r)) * inside;
                        float glassSheen = smoothstep(0.55, 0.95, 0.5 + 0.5 * sin((q.x * 1.1 + q.y * 1.4) - t * 2.2)) * 0.16;
                        float baseFill = inside * (0.14 + glassSheen + boost * 0.12);

                        half3 finalCol = _PrimaryColor.rgb * (baseFill + outerHalo * 0.85) +
                                         _HighlightColor.rgb * (rim * (1.05 + boost * 0.45) +
                                                                boostRings * (0.95 + boost * 0.45) +
                                                                centerNode * 0.85);
                        float alpha = saturate((baseFill + outerHalo * 0.70 + rim * 0.90 +
                                                boostRings * 0.72 + centerNode * 0.70) * _Opacity) * input.color.a;
                        return half4(finalCol, alpha);
                    }

                    // Variant 0 (Straight Capsule) & Variant 1 (Curved S-Bend Ribbon)
                    float2 laneQ = q;
                    float halfH = 0.76;
                    if (_ShapeVariant > 0.5)
                    {
                        float phase = _ShapeSeed * 0.53;
                        float bend = sin(q.x * 1.05 + phase) * 0.34;
                        laneQ.y = q.y - bend;
                        halfH = 0.56;
                    }

                    float2 halfBox = float2(aspect * 0.88, halfH);
                    float cornerR = min(halfBox.x, halfBox.y) * 0.92;
                    float dBox = SdRoundedBox(laneQ, halfBox, cornerR);

                    float inside = 1.0 - smoothstep(-0.035, 0.035, dBox);
                    float outerHalo = exp(-max(dBox, 0.0) * 7.0) * (0.22 + boost * 0.32);

                    if (inside <= 0.001 && outerHalo <= 0.004)
                        return half4(0.0, 0.0, 0.0, 0.0);

                    float outerRail = (1.0 - smoothstep(0.016, 0.056, abs(dBox + 0.035))) * inside;
                    float innerRail = (1.0 - smoothstep(0.009, 0.036, abs(dBox + 0.135))) * inside * 0.52;

                    // Symmetrical outward-streaming hydro speed chevrons (<<<  ◈  >>>) following the lane curve
                    float mx = abs(laneQ.x);
                    float my = abs(laneQ.y);
                    float spacing = 0.82;
                    float flowSpeed = 2.15 + boost * 1.95;
                    float shifted = mx - t * flowSpeed;
                    float idx = floor(shifted / spacing);
                    float cellX = shifted - idx * spacing;
                    float armH = halfH * 0.54;

                    float chevA = EvalChevronCell(float2(cellX, my), spacing * 0.5, armH);
                    float chevB = EvalChevronCell(float2(cellX - spacing, my), spacing * 0.5, armH);
                    float chevC = EvalChevronCell(float2(cellX + spacing, my), spacing * 0.5, armH);
                    float chevron = max(chevA, max(chevB, chevC));

                    float centerMask = smoothstep(0.20, 0.56, mx);
                    float endMask = 1.0 - smoothstep(halfBox.x - 0.52, halfBox.x - 0.10, mx);
                    float wavePulse = 0.68 + 0.32 * sin(mx * 3.8 - t * (5.5 + boost * 4.0));
                    chevron *= inside * centerMask * endMask * wavePulse;

                    float diamondDist = abs(laneQ.x) * 0.82 + abs(laneQ.y);
                    float centerCore = (1.0 - smoothstep(0.10, 0.16, diamondDist)) * inside;
                    float centerRing = (1.0 - smoothstep(0.016, 0.046, abs(diamondDist - 0.23))) * inside * 0.72;

                    float streakNoise = ValueNoise(float2((mx - t * (5.2 + boost * 3.5)) * 1.6, laneQ.y * 12.0));
                    float fineLines = pow(0.5 + 0.5 * sin(laneQ.y * 34.0), 10.0);
                    float slipstream = fineLines * smoothstep(0.42, 0.82, streakNoise) * inside * (0.42 + boost * 0.40);

                    float glassSheen = smoothstep(0.55, 0.95, 0.5 + 0.5 * sin((laneQ.x * 0.9 + laneQ.y * 1.6) - t * 1.4)) * 0.14;
                    float baseFill = inside * (0.14 + glassSheen + boost * 0.12);

                    half3 baseCol = _PrimaryColor.rgb * (0.55 + baseFill * 0.8 + boost * 0.25);
                    half3 hiCol = _HighlightColor.rgb;
                    half3 finalCol = baseCol * (baseFill + outerHalo * 0.85) +
                                     hiCol * (outerRail * (0.95 + boost * 0.45) +
                                              innerRail * 0.65 +
                                              chevron * (1.05 + boost * 0.50) +
                                              centerCore * 0.90 +
                                              centerRing * 0.75 +
                                              slipstream * 0.85);

                    float alpha = saturate((baseFill + outerHalo * 0.75 + outerRail * 0.88 + innerRail * 0.45 +
                                            chevron * 0.92 + centerCore * 0.82 + centerRing * 0.55 + slipstream * 0.55) * _Opacity)
                                  * input.color.a;
                    return half4(finalCol, alpha);
                }
                // =========================================================================
                // MODE 1: WARM DEFROSTER PATCH (Car-window coils: Rect OR Arched Oval Vent)
                // =========================================================================
                else if (_ZoneMode < 1.5)
                {
                    bool ovalVent = _ShapeVariant > 0.5;
                    float2 halfBox = float2(aspect * 0.88, 0.80);
                    float cornerR = ovalVent ? min(halfBox.x, halfBox.y) * 0.95 : 0.30;
                    float dBox = SdRoundedBox(q, halfBox, cornerR);

                    float inside = 1.0 - smoothstep(-0.04, 0.04, dBox);
                    float outerHeat = exp(-max(dBox, 0.0) * 5.2) * (0.20 + boost * 0.28);

                    if (inside <= 0.001 && outerHeat <= 0.004)
                        return half4(0.0, 0.0, 0.0, 0.0);

                    float borderRim = (1.0 - smoothstep(0.015, 0.055, abs(dBox + 0.03))) * inside;

                    // Heating filaments (straight horizontal for Variant 0, gently arched for Variant 1)
                    float2 wireQ = q;
                    if (ovalVent)
                        wireQ.y += (q.x * q.x) * 0.09 - 0.08;

                    float rowSpacing = 0.27;
                    float nearestRow = clamp(round(wireQ.y / rowSpacing), -2.0, 2.0) * rowSpacing;
                    float rowFraction = abs(nearestRow) / max(halfBox.y, 0.1);
                    float wireHalfSpan = ovalVent
                        ? (halfBox.x - 0.18) * sqrt(saturate(1.0 - rowFraction * rowFraction * 0.55))
                        : (halfBox.x - 0.16);
                    float dWire = SdSegment(wireQ, float2(-wireHalfSpan, nearestRow), float2(wireHalfSpan, nearestRow));

                    float topRow = 2.0 * rowSpacing;
                    float busCore = 0.0;
                    if (!ovalVent)
                    {
                        float dBusL = SdSegment(q, float2(-wireHalfSpan, -topRow), float2(-wireHalfSpan, topRow));
                        float dBusR = SdSegment(q, float2(wireHalfSpan, -topRow), float2(wireHalfSpan, topRow));
                        busCore = (1.0 - smoothstep(0.022, 0.048, min(dBusL, dBusR))) * inside * 0.88;
                    }

                    float wireCore = (1.0 - smoothstep(0.016, 0.036, dWire)) * inside;
                    float wireGlow = exp(-dWire * 15.0) * inside * (0.48 + boost * 0.35);

                    float thermalWave = 0.72 + 0.28 * sin(q.x * 2.8 - t * (2.6 + boost * 2.2) + nearestRow * 5.0);

                    float steamX = q.x * 2.6 + sin(q.y * 4.5 - t * 2.8) * 0.45;
                    float steamN = ValueNoise(float2(steamX + seedOff.x, q.y * 2.4 - t * (1.35 + boost * 0.7)));
                    float steamRibbon = smoothstep(0.56, 0.88, steamN) * smoothstep(-0.75, 0.55, q.y) * inside;

                    float baseFill = inside * (0.14 + boost * 0.10);
                    half3 copper = _PrimaryColor.rgb;
                    half3 glowHot = _HighlightColor.rgb;
                    half3 steamCol = half3(1.0, 0.90, 0.76);

                    half3 finalCol = copper * (baseFill * 0.9 + outerHeat * 0.75 + borderRim * 0.65 + busCore * 0.85) +
                                     glowHot * ((wireCore * 1.15 + wireGlow * 0.75) * thermalWave + borderRim * 0.35) +
                                     steamCol * (steamRibbon * (0.38 + boost * 0.28));

                    float alpha = saturate((baseFill + outerHeat * 0.65 + borderRim * 0.58 + busCore * 0.78 +
                                            wireCore * 0.94 + wireGlow * 0.50 + steamRibbon * 0.32) * _Opacity)
                                  * input.color.a;
                    return half4(finalCol, alpha);
                }
                // =========================================================================
                // MODE 2: STICKY GRIME SLOW-DOWN ZONE
                // Variant 0 = Organic Tar Blob | Variant 1 = Curved Smear Streak | Variant 2 = Multi-Lobe Splatter
                // =========================================================================
                else
                {
                    float warpA = ValueNoise(input.uv * 4.6 + seedOff) - 0.5;
                    float warpB = ValueNoise(input.uv * 9.2 - seedOff * 0.7) - 0.5;
                    float r;

                    if (_ShapeVariant > 1.5)
                    {
                        // Variant 2: Asymmetric fused multi-lobe splatter cluster
                        float2 np = float2(q.x / max(aspect * 0.86, 0.4), q.y / 0.84);
                        float d1 = length((np - float2(-0.28, 0.12)) * float2(1.15, 1.05));
                        float d2 = length((np - float2(0.32, -0.14)) * float2(1.05, 1.25));
                        float d3 = length((np - float2(0.05, 0.28)) * float2(1.35, 1.30));
                        r = SmoothMin(SmoothMin(d1, d2, 0.28), d3, 0.24) + warpA * 0.22 + warpB * 0.08;
                    }
                    else if (_ShapeVariant > 0.5)
                    {
                        // Variant 1: Curved elongated smeared grime streak
                        float bend = sin(q.x * 1.2 + _ShapeSeed * 0.4) * 0.24;
                        float2 sq = float2(q.x / max(aspect * 0.90, 0.4), (q.y - bend) / 0.62);
                        r = length(sq) + warpA * 0.26 + warpB * 0.10;
                    }
                    else
                    {
                        // Variant 0: Irregular organic viscous tar pool
                        float2 np = float2(q.x / max(aspect * 0.88, 0.4), q.y / 0.82);
                        r = length(np) + warpA * 0.26 + warpB * 0.10;
                    }

                    float inside = 1.0 - smoothstep(0.76, 0.95, r);
                    if (inside <= 0.001)
                        return half4(0.0, 0.0, 0.0, 0.0);

                    float rim = smoothstep(0.60, 0.78, r) * (1.0 - smoothstep(0.83, 0.96, r));

                    // Slowly INWARD-pulling concentric viscous drag rings (+t pulls inward!)
                    float inwardWave = pow(0.5 + 0.5 * sin(r * 16.5 + t * (2.1 + boost * 2.2)), 4.5);
                    float dragRings = inwardWave * inside * (1.0 - smoothstep(0.70, 0.92, r));

                    // Gritty cross-hatched high-friction glass grain
                    float gritA = abs(sin((q.x + q.y) * 16.0));
                    float gritB = abs(sin((q.x - q.y) * 16.0));
                    float crossHatch = smoothstep(0.84, 0.98, max(gritA, gritB)) * inside * 0.35;

                    float tarBlob = ValueNoise(q * 3.8 + seedOff + float2(t * 0.08, -t * 0.06));
                    float coreWeight = smoothstep(0.95, 0.15, r);

                    half3 tarDark = _PrimaryColor.rgb * (0.42 + tarBlob * 0.40);
                    half3 amberEdge = _HighlightColor.rgb;

                    half3 finalCol = tarDark * (0.70 + coreWeight * 0.35) +
                                     amberEdge * (rim * (0.95 + boost * 0.40) +
                                                  dragRings * (0.58 + boost * 0.42) +
                                                  crossHatch * 0.55);

                    float alpha = saturate((inside * (0.48 + coreWeight * 0.22) +
                                            rim * 0.85 +
                                            dragRings * 0.45 +
                                            crossHatch * 0.28) * _Opacity)
                                  * input.color.a;
                    return half4(finalCol, alpha);
                }
            }
            ENDHLSL
        }
    }
}

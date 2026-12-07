Shader "Glassfall/GlassEntityCore"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _EntityMode ("Mode (0=Hunter, 1=ResonanceNode)", Float) = 0.0
        _PrimaryColor ("Primary Color", Color) = (1.35, 0.42, 0.22, 1.0)
        _SecondaryColor ("Secondary Color", Color) = (0.28, 1.35, 1.55, 1.0)
        _TelegraphColor ("Telegraph Color", Color) = (1.65, 1.25, 0.30, 1.0)
        _Health01 ("Health / Fill", Range(0.0, 1.0)) = 1.0
        _Conductivity01 ("Conductivity", Range(0.0, 1.0)) = 0.0
        _Telegraph01 ("Telegraph", Range(0.0, 1.0)) = 0.0
        _HitFlash01 ("Hit Flash", Range(0.0, 1.0)) = 0.0
        _Completed01 ("Completed", Range(0.0, 1.0)) = 0.0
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
                float _EntityMode;
                float4 _PrimaryColor;
                float4 _SecondaryColor;
                float4 _TelegraphColor;
                float _Health01;
                float _Conductivity01;
                float _Telegraph01;
                float _HitFlash01;
                float _Completed01;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv = input.texcoord;
                return output;
            }

            half4 RenderHunter(float2 p, float dist, float angle, float t)
            {
                float spinSpeed = 1.4 + _Telegraph01 * 5.0 + _Conductivity01 * 1.8;
                float a = angle + t * spinSpeed;

                // 6-blade angular prism silhouette
                float blades = abs(cos(a * 3.0));
                float outerRadius = 0.62 + blades * 0.24;
                float bodyMask = 1.0 - smoothstep(outerRadius - 0.06, outerRadius + 0.02, dist);

                // Inner glowing furnace core + concentric dark smoked-glass ring
                float coreRadius = 0.26 + _Telegraph01 * 0.08 + sin(t * 9.0) * 0.015;
                float coreGlow = 1.0 - smoothstep(coreRadius * 0.4, coreRadius * 1.35, dist);
                float dRim = (dist - outerRadius * 0.88) * 11.0;
                float dInner = (dist - 0.44) * 14.0;
                float rimBand = exp(-(dRim * dRim));
                float innerRing = exp(-(dInner * dInner));

                // Health depletion dims core & shifts shell cooler
                float hp = saturate(_Health01);
                half3 baseCol = lerp(half3(0.45, 0.52, 0.58), _PrimaryColor.rgb, 0.30 + hp * 0.70);
                baseCol = lerp(baseCol, _SecondaryColor.rgb, _Conductivity01 * 0.65);
                baseCol = lerp(baseCol, _TelegraphColor.rgb, _Telegraph01 * 0.85);

                half3 smokedGlass = half3(0.06, 0.08, 0.11);
                half3 color = smokedGlass * 0.92;
                color = lerp(color, baseCol * 0.65, innerRing * 0.75);
                color += baseCol * rimBand * (1.05 + _Telegraph01 * 0.65);
                color += lerp(baseCol, half3(1.55, 1.45, 1.25), 0.55) * coreGlow * (0.85 + hp * 0.45 + _Telegraph01 * 0.7);

                // Crackling conductive arcs when standing on wet glass
                if (_Conductivity01 > 0.02)
                {
                    float crackle = pow(0.5 + 0.5 * sin(a * 12.0 - t * 18.0), 4.0);
                    color += _SecondaryColor.rgb * crackle * rimBand * _Conductivity01 * 1.1;
                }

                if (_HitFlash01 > 0.001)
                {
                    color = lerp(color, half3(1.5, 1.75, 1.85), saturate(_HitFlash01) * 0.78);
                }

                float softHalo = exp(-dist * dist * 4.2) * (0.28 + _Telegraph01 * 0.35);
                float alpha = saturate(bodyMask * 0.94 + softHalo) * (0.55 + hp * 0.45);
                return half4(color, alpha);
            }

            half4 RenderResonanceNode(float2 p, float dist, float angle, float t)
            {
                float charge = saturate(_Health01);
                float done = saturate(_Completed01);

                // Normalized angle 0..1 starting from top (12 o'clock) clockwise
                float normAngle = frac(0.25 - angle / 6.2831853);
                float chargeArc = smoothstep(normAngle - 0.03, normAngle + 0.01, charge);

                // Concentric glass-prism anchor rings
                float dOuter = (dist - 0.82) * 16.0;
                float dCharge = (dist - 0.66) * 13.0;
                float dInnerPrism = (dist - 0.36) * 14.0;
                float outerRing = exp(-(dOuter * dOuter));
                float chargeRing = exp(-(dCharge * dCharge));
                float innerPrism = exp(-(dInnerPrism * dInnerPrism));
                float core = exp(-dist * dist * 16.0);

                // Subtle rotating glass facets
                float facet = 0.5 + 0.5 * sin(angle * 4.0 + t * (1.2 + charge * 3.5));

                half3 idleCol = _PrimaryColor.rgb;
                half3 chargeCol = _SecondaryColor.rgb;
                half3 doneCol = half3(1.15, 1.55, 1.45);

                half3 activeCol = lerp(idleCol, chargeCol, saturate(charge * 0.85 + 0.15));
                activeCol = lerp(activeCol, doneCol, done);

                half3 color = half3(0.05, 0.12, 0.18) * (1.0 - smoothstep(0.65, 0.86, dist));
                color += activeCol * outerRing * (0.55 + facet * 0.35);
                color += chargeCol * chargeRing * (0.18 + chargeArc * 1.45);
                color += activeCol * innerPrism * (0.65 + charge * 0.65);
                color += lerp(activeCol, half3(1.4, 1.6, 1.65), 0.55) * core * (0.85 + charge * 0.75);

                float bodyAlpha = 1.0 - smoothstep(0.84, 0.96, dist);
                float alpha = saturate(bodyAlpha * 0.38 + outerRing * 0.75 + chargeRing * (0.25 + chargeArc * 0.85) + innerPrism * 0.75 + core);
                alpha *= lerp(1.0, 0.45, done);
                return half4(color, alpha);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float dist = length(p);
                if (dist > 1.0)
                    return half4(0.0, 0.0, 0.0, 0.0);

                float angle = atan2(p.y, p.x);
                half4 result = _EntityMode < 0.5
                    ? RenderHunter(p, dist, angle, _Time.y)
                    : RenderResonanceNode(p, dist, angle, _Time.y);
                result.a *= input.color.a;
                return result;
            }
            ENDHLSL
        }
    }
}

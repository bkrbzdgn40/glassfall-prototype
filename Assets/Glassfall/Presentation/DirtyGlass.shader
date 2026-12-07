Shader "Glassfall/DirtyGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Dirty Texture", 2D) = "white" {}
        _DirtyTint ("Dirty Tint", Color) = (0.48, 0.39, 0.33, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.68
        _NoiseScale ("Noise Scale", Range(0.01, 20)) = 3.5
        _NoiseStrength ("Noise Strength", Range(0, 1)) = 0.12
        _EdgeSoftness ("Edge Softness", Range(0, 0.5)) = 0.04
        _ActiveBoost ("Player Inside (0..1)", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "CanUseSpriteAtlas" = "True"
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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DirtyTint;
                float _Opacity;
                float _NoiseScale;
                float _NoiseStrength;
                float _EdgeSoftness;
                float _ActiveBoost;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 local = frac(p);
                local = local * local * (3.0 - 2.0 * local);

                float lower = lerp(
                    Hash21(cell),
                    Hash21(cell + float2(1.0, 0.0)),
                    local.x);
                float upper = lerp(
                    Hash21(cell + float2(0.0, 1.0)),
                    Hash21(cell + float2(1.0, 1.0)),
                    local.x);
                return lerp(lower, upper, local.y);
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
                half4 source = SAMPLE_TEXTURE2D(
                    _MainTex,
                    sampler_MainTex,
                    input.uv);

                float t = _Time.y;
                float boost = saturate(_ActiveBoost);
                float noise = ValueNoise(input.uv * _NoiseScale);
                float variation = lerp(
                    1.0 - _NoiseStrength,
                    1.0 + _NoiseStrength,
                    noise);

                float edgeDistance = min(
                    min(input.uv.x, 1.0 - input.uv.x),
                    min(input.uv.y, 1.0 - input.uv.y));
                float edge = smoothstep(
                    0.0,
                    max(_EdgeSoftness, 0.0001),
                    edgeDistance);

                // Viscous slow-down readability layered over the authored grime mask:
                // 1) Slowly inward-pulling concentric drag rings
                // 2) Tactile gritty cross-hatch friction grain
                // 3) Crisp amber-rust meniscus contour rim
                float2 centered = input.uv * 2.0 - 1.0;
                float r = length(centered);
                float inwardRings = pow(0.5 + 0.5 * sin(r * 16.0 + t * (2.2 + boost * 2.0)), 4.5) *
                                    smoothstep(0.95, 0.15, r);
                float gritA = abs(sin((centered.x + centered.y) * 14.0));
                float gritB = abs(sin((centered.x - centered.y) * 14.0));
                float crossHatch = smoothstep(0.84, 0.98, max(gritA, gritB)) * 0.32;
                float meniscusRim = smoothstep(0.08, 0.36, source.a) * (1.0 - smoothstep(0.48, 0.86, source.a));

                half3 tarBase = saturate(source.rgb * _DirtyTint.rgb * variation * half3(0.58, 0.42, 0.30));
                half3 stickyAmber = half3(0.95, 0.58, 0.24);
                half3 color = tarBase + stickyAmber * (meniscusRim * (0.85 + boost * 0.35) +
                                                       inwardRings * (0.48 + boost * 0.38) +
                                                       crossHatch * 0.35);

                float effectiveOpacity = max(_Opacity, 0.52);
                half alpha = saturate((source.a * effectiveOpacity + meniscusRim * 0.45 + inwardRings * source.a * 0.22) * edge) * input.color.a;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}

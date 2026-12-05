Shader "Glassfall/GlassSurfaceZone"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _ZoneMode ("Mode (0=Hydrophobic, 1=Warm)", Float) = 0.0
        _PrimaryColor ("Primary Tint", Color) = (0.42, 0.92, 1.15, 1.0)
        _HighlightColor ("Highlight Color", Color) = (0.85, 1.30, 1.45, 1.0)
        _Opacity ("Opacity", Range(0.0, 1.0)) = 0.42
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
                float4 _PrimaryColor;
                float4 _HighlightColor;
                float _Opacity;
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
                float2 p = input.uv * 2.0 - 1.0;
                float t = _Time.y;

                // Organic warped ellipse/capsule mask so there are zero sharp box corners.
                float warpA = ValueNoise(input.uv * 4.5 + float2(t * 0.18, -t * 0.12)) - 0.5;
                float warpB = ValueNoise(input.uv * 8.5 - float2(t * 0.25, t * 0.20)) - 0.5;
                float warp = warpA * 0.16 + warpB * 0.07;

                if (_ZoneMode < 0.5)
                {
                    // Hydrophobic Lane: sleek horizontal wind-swept glass sheen
                    float2 q = float2(p.x * 0.92, p.y * 1.05);
                    float radial = length(q) + warp;
                    float mask = 1.0 - smoothstep(0.55, 0.96, radial);
                    if (mask <= 0.001)
                        return half4(0.0, 0.0, 0.0, 0.0);

                    // Flowing diagonal ice-sheen bands gliding along the lane
                    float streak1 = pow(0.5 + 0.5 * sin((input.uv.x * 10.0 + input.uv.y * 2.8) - t * 2.6), 5.0);
                    float streak2 = pow(0.5 + 0.5 * sin((input.uv.x * 16.0 - input.uv.y * 3.5) - t * 3.8), 7.0);
                    float sheen = streak1 * 0.65 + streak2 * 0.45;

                    // Soft glass rim glint along the feathered contour
                    float rim = smoothstep(0.45, 0.72, radial) * (1.0 - smoothstep(0.72, 0.95, radial));

                    half3 color = _PrimaryColor.rgb * (0.45 + mask * 0.35) +
                                  _HighlightColor.rgb * (sheen * 0.65 + rim * 0.55);
                    float alpha = saturate((mask * 0.42 + sheen * 0.28 + rim * 0.30) * _Opacity) * input.color.a;
                    return half4(color, alpha);
                }
                else
                {
                    // Warm Patch: soft organic heat-shimmer pool with rising convective ripples
                    float radial = length(p) + warp * 1.15;
                    float mask = 1.0 - smoothstep(0.35, 0.95, radial);
                    if (mask <= 0.001)
                        return half4(0.0, 0.0, 0.0, 0.0);

                    float riseNoise = ValueNoise(float2(input.uv.x * 6.5, input.uv.y * 6.5 - t * 0.85));
                    float ripple = smoothstep(0.35, 0.82, riseNoise);
                    float warmCore = exp(-radial * radial * 2.6);

                    half3 color = _PrimaryColor.rgb * (0.55 + ripple * 0.45) +
                                  _HighlightColor.rgb * (warmCore * 0.55 + ripple * 0.35);
                    float alpha = saturate((mask * 0.52 + warmCore * 0.30 + ripple * 0.18) * _Opacity) * input.color.a;
                    return half4(color, alpha);
                }
            }
            ENDHLSL
        }
    }
}

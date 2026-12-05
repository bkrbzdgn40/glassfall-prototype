Shader "Glassfall/BossRevealSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Reveal01 ("Vertical Reveal (0-1)", Range(0, 1)) = 1
        _Silhouette01 ("Silhouette Blend (0-1)", Range(0, 1)) = 0
        _RoarFlash01 ("Roar Flash (0-1)", Range(0, 1)) = 0
        _RevealEdgeWidth ("Reveal Edge Width", Range(0.01, 0.25)) = 0.09
        _RevealEdgeColor ("Reveal Edge Color", Color) = (0.65, 0.95, 1, 1)
        _SilhouetteColor ("Silhouette Color", Color) = (0.04, 0.06, 0.11, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color       : COLOR;
                float2 texcoord   : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color        : COLOR;
                float2 texcoord    : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _Reveal01;
                float _Silhouette01;
                float _RoarFlash01;
                float _RevealEdgeWidth;
                half4 _RevealEdgeColor;
                half4 _SilhouetteColor;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS);
                output.texcoord = TRANSFORM_TEX(input.texcoord, _MainTex);
                output.color = input.color * _Color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.texcoord);
                half4 baseCol = tex * input.color;
                if (baseCol.a <= 0.001h)
                    discard;

                // Fast path during normal combat: 100% untouched original pixel art.
                if (_Reveal01 >= 0.999 && _Silhouette01 <= 0.001 && _RoarFlash01 <= 0.001)
                    return baseCol;

                // Bottom-to-top reveal: uv.y = 0 (feet) climbs up to uv.y = 1 (face/crown).
                float v = input.texcoord.y;
                float edgeW = max(0.01, _RevealEdgeWidth);
                float revealLine = lerp(-edgeW, 1.0 + edgeW, saturate(_Reveal01));
                float belowMask = 1.0 - smoothstep(revealLine - edgeW * 0.45, revealLine + edgeW * 0.18, v);

                // Luminous horizontal ignition seam sweeping upward across the sprite.
                float edgeDist = abs(v - revealLine);
                float edgeBand = (1.0 - smoothstep(0.0, edgeW, edgeDist)) * step(0.001, _Reveal01) * step(_Reveal01, 0.998);

                // Dark ominous silhouette with subtle inner-core luminance preservation.
                float luma = dot(tex.rgb, half3(0.299h, 0.587h, 0.114h));
                float coreGlow = smoothstep(0.58, 0.95, luma);
                half3 silRgb = lerp(_SilhouetteColor.rgb, _RevealEdgeColor.rgb * 1.15h, (half)(coreGlow * 0.72));
                half3 rgb = lerp(baseCol.rgb, silRgb, (half)saturate(_Silhouette01));

                // Add scanning ignition glow band and climactic roar energy flare.
                rgb += _RevealEdgeColor.rgb * (half)(edgeBand * 1.55);
                rgb = lerp(rgb, rgb * 1.45h + _RevealEdgeColor.rgb * 0.55h, (half)saturate(_RoarFlash01));

                half finalAlpha = baseCol.a * (half)saturate(belowMask + edgeBand * 0.85);
                return half4(rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}

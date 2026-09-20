Shader "Glassfall/WetnessTrail"
{
    Properties
    {
        [PerRendererData] _MainTex ("Wetness Texture", 2D) = "white" {}
        _WetTint ("Wet Tint", Color) = (0.18, 0.50, 0.72, 1)
        _HighlightColor ("Highlight Color", Color) = (0.80, 0.96, 1, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.52
        _HighlightStrength ("Highlight Strength", Range(0, 2)) = 0.30
        _ResponseExponent ("Response Exponent", Range(0.01, 2)) = 0.75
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
            #pragma target 2.0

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
                float4 _WetTint;
                float4 _HighlightColor;
                float _Opacity;
                float _HighlightStrength;
                float _ResponseExponent;
            CBUFFER_END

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
                half sourceWetness = SAMPLE_TEXTURE2D(
                    _MainTex,
                    sampler_MainTex,
                    input.uv).a;
                half visibleWetness = pow(
                    saturate(sourceWetness),
                    max(_ResponseExponent, 0.01));
                half highlight = pow(visibleWetness, 1.5h) *
                    _HighlightStrength;
                half3 color = saturate(
                    _WetTint.rgb + _HighlightColor.rgb * highlight);
                half alpha = visibleWetness * _Opacity * input.color.a;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}

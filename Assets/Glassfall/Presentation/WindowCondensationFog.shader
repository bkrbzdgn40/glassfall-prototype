Shader "Glassfall/WindowCondensationFog"
{
    Properties
    {
        _FogMask ("Fog Mask", 2D) = "white" {}
        _FogColor ("Fog Color", Color) = (0.74, 0.86, 0.96, 0.36)
        _EdgeRimColor ("Cleared Edge Rim", Color) = (0.78, 0.96, 1.0, 0.28)
        _GrainStrength ("Frost Grain", Range(0, 0.25)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-10"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_FogMask);
            SAMPLER(sampler_FogMask);

            CBUFFER_START(UnityPerMaterial)
                float4 _FogColor;
                float4 _EdgeRimColor;
                float _GrainStrength;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;

                // Smooth 9-tap Gaussian blur so wiped condensation trails look soft and organic
                float2 t = float2(1.4 / 96.0, 1.4 / 54.0);
                float fC  = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, uv).r;
                float fL  = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, uv + float2(-t.x, 0)).r;
                float fR  = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, uv + float2( t.x, 0)).r;
                float fD  = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, uv + float2(0, -t.y)).r;
                float fU  = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, uv + float2(0,  t.y)).r;
                float fLD = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, uv + float2(-t.x, -t.y)).r;
                float fRD = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, uv + float2( t.x, -t.y)).r;
                float fLU = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, uv + float2(-t.x,  t.y)).r;
                float fRU = SAMPLE_TEXTURE2D(_FogMask, sampler_FogMask, uv + float2( t.x,  t.y)).r;

                float fog = fC * 0.24 + (fL + fR + fD + fU) * 0.12 + (fLD + fRD + fLU + fRU) * 0.07;

                // Subtle frosted condensation micro-grain + soft vertical humidity gradient
                float grain = (hash21(floor(uv * float2(320.0, 180.0))) - 0.5) * _GrainStrength;
                float edgeVignette = smoothstep(0.0, 0.18, uv.x) * smoothstep(0.0, 0.18, 1.0 - uv.x)
                                   * smoothstep(0.0, 0.18, uv.y) * smoothstep(0.0, 0.18, 1.0 - uv.y);
                float condensation = saturate(fog * (0.82 + (1.0 - edgeVignette) * 0.30) + grain * fog);

                // Very delicate moisture sheen along wiped edge (never chunky white outline)
                float grad = length(float2(fR - fL, fU - fD));
                float wipeRim = smoothstep(0.18, 0.58, grad) * smoothstep(0.05, 0.30, fog) * 0.25;

                half3 col = lerp(_FogColor.rgb, _EdgeRimColor.rgb, saturate(wipeRim));
                half alpha = saturate(condensation * _FogColor.a + wipeRim * _EdgeRimColor.a);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}

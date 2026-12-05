Shader "Glassfall/SplitLinkArc"
{
    Properties
    {
        _FlowSpeed ("Flow Speed", Float) = 9.0
        _Conductivity01 ("Conductivity", Range(0.0, 1.0)) = 0.0
        _Charge01 ("Capacitor Charge", Range(0.0, 1.0)) = 0.0
        _Tension01 ("Surface Tension Overstretch", Range(0.0, 1.0)) = 0.0
        _CoreBoost ("Core HDR Boost", Range(1.0, 3.0)) = 1.65
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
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

            CBUFFER_START(UnityPerMaterial)
                float _FlowSpeed;
                float _Conductivity01;
                float _Charge01;
                float _Tension01;
                float _CoreBoost;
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
                float u = input.uv.x;
                float v = input.uv.y;
                float crossDist = abs(v - 0.5) * 2.0;

                float t = _Time.y;
                float speed = _FlowSpeed * (1.0 + _Conductivity01 * 0.9 + _Tension01 * 0.7);

                // Dual counter-flowing energy/water waves between Primary and Mirror.
                float waveA = 0.5 + 0.5 * sin(u * 22.0 - t * speed);
                float waveB = 0.5 + 0.5 * sin(u * 34.0 + t * speed * 0.72);
                float ripple = lerp(waveA, waveA * 0.6 + waveB * 0.4, 0.5);

                // Slight transverse arc flutter that intensifies when conductive or overstretched.
                float flutterAmp = 0.05 + _Conductivity01 * 0.14 + _Tension01 * 0.16;
                float arcOffset = sin(u * 28.0 - t * (speed * 1.4)) * flutterAmp * sin(u * 3.14159265);
                float coreDist = abs((v - 0.5) * 2.0 - arcOffset);

                // Soft liquid outer sheath + luminous inner core.
                float outerSheath = smoothstep(1.0, 0.18, crossDist);
                float innerCore = exp(-pow(coreDist * (2.6 + _Tension01 * 1.1), 2.0));

                // Meniscus taper/blend near the two droplet attachments.
                float endFade = smoothstep(0.0, 0.06, u) * smoothstep(1.0, 0.94, u);
                float endMeniscus = 1.0 + (1.0 - smoothstep(0.0, 0.18, min(u, 1.0 - u))) * 0.35;

                float boost = _CoreBoost + _Conductivity01 * 0.75 + _Charge01 * 0.55;
                half3 baseRgb = input.color.rgb;
                half3 hotCore = lerp(baseRgb * boost, half3(1.35, 1.55, 1.65), 0.55 + _Conductivity01 * 0.35);

                half3 finalRgb = lerp(baseRgb * (0.75 + ripple * 0.45), hotCore, innerCore);
                float alpha = saturate((outerSheath * 0.55 + innerCore * 0.85) * endFade * endMeniscus) * input.color.a;

                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
}

Shader "Glassfall/BossArenaBarrier"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _ThemeMode ("Theme (0=FrostWall, 1=NeonPlasmaFlame, 2=Firestorm)", Float) = 0.0
        _PrimaryColor ("Primary Color", Color) = (0.45, 0.92, 1.0, 1.0)
        _AccentColor ("Accent Color", Color) = (1.0, 0.78, 0.28, 1.0)
        _SealProgress ("Seal Ignition Progress (0..1)", Range(0.0, 1.0)) = 1.0
        _SealStartAngle ("Seal Start Angle (rad)", Float) = -1.5707963
        _Enrage01 ("Boss Enrage (0..1)", Range(0.0, 1.0)) = 0.0
        _HitAngle ("Contact Hit Angle (rad)", Float) = 0.0
        _HitFlash ("Contact Hit Flash (0..1)", Range(0.0, 1.0)) = 0.0
        _PlayerAngle ("Player Angle (rad)", Float) = 0.0
        _PlayerProximity ("Player Proximity (0..1)", Range(0.0, 1.0)) = 0.0
        _Opacity ("Overall Opacity", Range(0.0, 1.0)) = 1.0
        _BoundaryRadiusUV ("Boundary Radius in Polar UV", Range(0.5, 0.9)) = 0.72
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
                float _ThemeMode;
                float4 _PrimaryColor;
                float4 _AccentColor;
                float _SealProgress;
                float _SealStartAngle;
                float _Enrage01;
                float _HitAngle;
                float _HitFlash;
                float _PlayerAngle;
                float _PlayerProximity;
                float _Opacity;
                float _BoundaryRadiusUV;
            CBUFFER_END

            static const float BARRIER_PI = 3.14159265;
            static const float BARRIER_TAU = 6.28318530;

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

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.52;
                for (int i = 0; i < 4; i++)
                {
                    v += a * ValueNoise(p);
                    p = p * 2.06 + float2(17.3, 9.2);
                    a *= 0.5;
                }
                return v;
            }

            // Periodic angle noise around circle (tileable at 2*PI!)
            float PolarFbm(float angle, float radial, float freqAngle, float radialScale, float timeSpeed)
            {
                float2 dir = float2(cos(angle), sin(angle));
                float2 p = dir * freqAngle + float2(radial * radialScale, _Time.y * timeSpeed);
                return Fbm(p);
            }

            float AngularDist(float a, float b)
            {
                float d = abs(a - b);
                d = fmod(d, BARRIER_TAU);
                return min(d, BARRIER_TAU - d);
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
                float2 centered = input.uv * 2.0 - 1.0;
                float r = length(centered);
                float angle = atan2(centered.y, centered.x);
                float t = _Time.y;

                // Soft outer fade so quad corners never show
                float quadMask = 1.0 - smoothstep(0.92, 1.0, r);
                if (quadMask <= 0.001 || _Opacity <= 0.001)
                    return half4(0, 0, 0, 0);

                // Twin-wave closing sweep during NoWayBack: races around both sides from _SealStartAngle!
                float angFromStart = AngularDist(angle, _SealStartAngle) / BARRIER_PI; // 0..1
                float sweepHead = _SealProgress * 1.08;
                float sealReveal = 1.0 - smoothstep(sweepHead - 0.08, sweepHead + 0.04, angFromStart);
                float dIgnition = (angFromStart - sweepHead) * 14.0;
                float ignitionFront = exp(-(dIgnition * dIgnition)) * step(_SealProgress, 0.995) * step(0.01, _SealProgress);

                if (sealReveal <= 0.001 && ignitionFront <= 0.001)
                    return half4(0, 0, 0, 0);

                // Local player proximity & direct bounce hit response along the perimeter
                float hitAngDist = AngularDist(angle, _HitAngle) * 3.4;
                float hitLocal = exp(-(hitAngDist * hitAngDist)) * _HitFlash;

                float playerAngDist = AngularDist(angle, _PlayerAngle) * 2.8;
                float playerLocal = exp(-(playerAngDist * playerAngDist)) * _PlayerProximity;

                float localExcite = saturate(hitLocal * 1.25 + playerLocal * 0.55 + ignitionFront * 1.15);

                // Signed radial offset from exact gameplay boundary (negative = inside arena, positive = outside)
                float boundaryR = _BoundaryRadiusUV;
                float dr = r - boundaryR;

                // Two animated turbulence layers wrapping seamlessly around the circle
                float speedBoost = lerp(1.0, 1.75, _Enrage01);
                float n1 = PolarFbm(angle + t * 0.14 * speedBoost, r * 4.5 - t * 0.9 * speedBoost, 3.6, 5.2, 1.1 * speedBoost);
                float n2 = PolarFbm(angle - t * 0.22 * speedBoost, r * 7.0 - t * 1.5 * speedBoost, 6.4, 7.5, 1.8 * speedBoost);
                float flameNoise = n1 * 0.62 + n2 * 0.38;

                float3 rgb = float3(0, 0, 0);
                float alpha = 0.0;

                // =========================================================================
                // THEME 0: WORLD 1 (FOG WARDEN) — GLACIAL ICE SPIKES + SWIRLING FROST STORM
                // =========================================================================
                if (_ThemeMode < 0.5)
                {
                    // Sharp crystalline ice fangs jutting inward and outward along the perimeter
                    float spikeWave = abs(sin(angle * 18.0 + n1 * 1.4)) * 0.55 + abs(sin(angle * 31.0 - n2 * 1.8)) * 0.45;
                    float spikeReach = (0.042 + spikeWave * 0.055 + _Enrage01 * 0.025 + localExcite * 0.045);

                    // Jagged crystal band right on the perimeter
                    float crystalCore = 1.0 - smoothstep(0.0, 0.022 + localExcite * 0.018, abs(dr - (spikeWave - 0.5) * 0.026));
                    float iceWall = smoothstep(-spikeReach * 0.55, 0.012, dr) * (1.0 - smoothstep(0.025, 0.16 + flameNoise * 0.08, dr));

                    // Swirling outer frozen blizzard veil outside the arena boundary
                    float outerBlizzard = smoothstep(-0.01, 0.10, dr) * (0.34 + 0.52 * flameNoise);

                    // Sparkling frost dust crystals around the wall
                    float sparkle = pow(saturate(ValueNoise(float2(angle * 28.0 + t * 1.2, r * 42.0 - t * 1.8))), 6.0) * iceWall;

                    float3 deepFrost = lerp(float3(0.08, 0.24, 0.42), float3(0.45, 0.12, 0.28), _Enrage01 * 0.55);
                    float3 glacialCyan = lerp(_PrimaryColor.rgb, float3(0.95, 0.35, 0.52), _Enrage01 * 0.55);
                    float3 crystalWhite = float3(0.94, 0.99, 1.0);

                    rgb = deepFrost * outerBlizzard * 0.85;
                    rgb = lerp(rgb, glacialCyan * 1.25, saturate(iceWall * (0.68 + 0.45 * spikeWave)));
                    rgb += crystalWhite * (crystalCore * 0.95 + sparkle * 1.6 + localExcite * iceWall * 0.95);
                    rgb += _AccentColor.rgb * ignitionFront * 1.35 * (1.0 - smoothstep(0.0, 0.14, abs(dr)));

                    alpha = saturate(outerBlizzard * 0.62 + iceWall * 0.86 + crystalCore * 0.92 + ignitionFront * 0.9);
                }
                // =========================================================================
                // THEME 1: WORLD 2 (NEON SOVEREIGN) — BLAZING NEON PLASMA FLAME & PRISM CAGE
                // =========================================================================
                else if (_ThemeMode < 1.5)
                {
                    // Rhythmic prism lock pylons around the circle + blazing magenta-cyan plasma tongues
                    float pylonMask = pow(saturate(cos(angle * 6.0 + t * 0.18) * 0.5 + 0.5), 10.0);
                    float plasmaTongues = flameNoise * (0.095 + _Enrage01 * 0.05 + localExcite * 0.065);

                    // Twin laser rails + licking plasma flames between them
                    float dRailInner = (dr + 0.004) / (0.012 + localExcite * 0.008);
                    float dRailOuter = (dr - 0.048) / 0.014;
                    float railInner = exp(-(dRailInner * dRailInner));
                    float railOuter = exp(-(dRailOuter * dRailOuter));
                    float flameBody = smoothstep(-0.025 - plasmaTongues * 0.38, 0.010, dr) *
                                      (1.0 - smoothstep(0.02, 0.14 + plasmaTongues, dr));

                    // Holographic scanline distortion outside the cage
                    float scan = 0.5 + 0.5 * sin(r * 130.0 - t * 8.0);
                    float outerVeil = smoothstep(0.0, 0.11, dr) * (0.28 + 0.32 * flameNoise) * (0.75 + 0.25 * scan);

                    float3 neonMagenta = lerp(_PrimaryColor.rgb, float3(1.0, 0.18, 0.32), _Enrage01 * 0.65);
                    float3 neonCyan = _AccentColor.rgb;
                    float3 hotCore = float3(1.0, 0.95, 1.0);

                    rgb = neonMagenta * outerVeil * 0.55;
                    rgb += lerp(neonMagenta, neonCyan, saturate(flameNoise * 1.25)) * flameBody * 1.28;
                    rgb += lerp(neonCyan, hotCore, 0.65) * (railInner * 1.25 + railOuter * 0.72);
                    rgb += hotCore * (pylonMask * flameBody * 0.85 + localExcite * flameBody * 1.15);
                    rgb += hotCore * ignitionFront * 1.5 * (1.0 - smoothstep(0.0, 0.14, abs(dr)));

                    alpha = saturate(outerVeil * 0.60 + flameBody * 0.84 + railInner * 0.96 + railOuter * 0.65 + ignitionFront * 0.95);
                }
                // =========================================================================
                // THEME 2: WORLD 3 (STORM APEX) — ROARING FIRESTORM & LIGHTNING RING
                // =========================================================================
                else
                {
                    // Tall flickering flame tongues roaring all around the ring!
                    float flameHeight = (0.075 + flameNoise * 0.135 + _Enrage01 * 0.055 + localExcite * 0.07);
                    float innerHeatLick = 0.028 + flameNoise * 0.042 + localExcite * 0.03;

                    // Fire band: sharp incandescent base at boundary, roaring tongues outward, glowing embers inward
                    float fireMask = smoothstep(-innerHeatLick, 0.008, dr) *
                                     (1.0 - smoothstep(0.015, flameHeight, dr));
                    float fireIntensity = saturate(fireMask * (0.65 + flameNoise * 0.95) + localExcite * 0.55 * fireMask);

                    // Crackling storm-lightning arc racing along the fire perimeter!
                    float boltOffset = (PolarFbm(angle * 2.0 + t * 1.8, t * 2.2, 4.5, 2.0, 3.2) - 0.5) * 0.055;
                    float dBolt = (dr - 0.018 - boltOffset) / 0.0085;
                    float bolt = exp(-(dBolt * dBolt)) *
                                 saturate(0.35 + 0.95 * sin(angle * 9.0 - t * 14.0));

                    // Dark smoky scorch veil outside the fire ring so the arena feels truly trapped in fire
                    float smokeVeil = smoothstep(0.02, 0.16, dr) * (0.48 + 0.36 * n1);

                    // Fire color ramp: dark scorch -> deep ember red -> blazing orange -> incandescent white-gold
                    float3 smokeCol = float3(0.10, 0.03, 0.02);
                    float3 emberRed = float3(1.15, 0.18, 0.05);
                    float3 blazeOrange = float3(1.55, 0.62, 0.10);
                    float3 whiteGold = float3(1.75, 1.48, 0.82);
                    float3 stormBolt = lerp(float3(0.55, 0.92, 1.75), float3(1.75, 0.88, 0.95), _Enrage01);

                    float3 fireCol = lerp(emberRed, blazeOrange, smoothstep(0.15, 0.58, fireIntensity));
                    fireCol = lerp(fireCol, whiteGold, smoothstep(0.62, 0.96, fireIntensity));

                    rgb = lerp(smokeCol, fireCol, saturate(fireIntensity * 1.2));
                    rgb += stormBolt * bolt * (0.95 + _Enrage01 * 0.55);
                    rgb += whiteGold * (localExcite * fireMask * 1.15 + ignitionFront * 1.65 * (1.0 - smoothstep(0.0, 0.16, abs(dr))));

                    alpha = saturate(smokeVeil * 0.68 + fireMask * (0.78 + flameNoise * 0.32) + bolt * 0.92 + ignitionFront * 0.95);
                }

                // Keep inner playable area crystal clear for combat readability!
                float innerClear = smoothstep(-0.14, -0.015, dr);
                alpha *= innerClear * sealReveal * quadMask * _Opacity * input.color.a;

                return half4(rgb * input.color.rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}

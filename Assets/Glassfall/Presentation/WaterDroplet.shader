Shader "Glassfall/WaterDroplet"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _BaseTint ("Base Water Tint", Color) = (0.76, 0.95, 1.0, 1.0)
        _PrimaryRimColor ("Primary Rim Color", Color) = (0.35, 1.35, 1.55, 1.0)
        _MirrorRimColor ("Mirror Rim Color", Color) = (0.85, 0.72, 1.55, 1.0)
        _MergedRimColor ("Merged Rim Color", Color) = (0.58, 1.25, 1.45, 1.0)
        _ContaminationColor ("Contamination Color", Color) = (0.95, 0.34, 0.12, 1.0)
        _CleanseColor ("Cleanse Color", Color) = (0.70, 1.50, 1.55, 1.0)

        _RefractionStrength ("Refraction Strength", Range(0.0, 0.08)) = 0.026
        _ChromaticSpread ("Chromatic Spread", Range(0.0, 0.015)) = 0.0035
        _BodyOpacity ("Body Tint Opacity", Range(0.0, 0.8)) = 0.20
        _FresnelPower ("Fresnel Power", Range(1.0, 6.0)) = 2.6
        _SpecularIntensity ("Specular Intensity", Range(0.0, 3.0)) = 1.45
        _CausticIntensity ("Internal Caustic", Range(0.0, 2.0)) = 0.65
        _ShadowOpacity ("Contact Shadow Opacity", Range(0.0, 0.7)) = 0.34
        _WobbleAmplitude ("Surface Wobble", Range(0.0, 0.05)) = 0.014

        // Runtime-driven state
        _FormState ("Form State (0=Merged, 1=Primary, 2=Mirror)", Float) = 0.0
        _LiquidStyle ("Liquid Form Style (0=Water, 1=Mercury, 2=Neon, 3=Cryo, 4=Plasma)", Float) = 0.0
        _Speed01 ("Normalized Speed", Range(0.0, 1.0)) = 0.0
        _Contamination01 ("Contamination", Range(0.0, 1.0)) = 0.0
        _HitFlash01 ("Hit Flash", Range(0.0, 1.0)) = 0.0
        _CleansePulse01 ("Cleanse Pulse", Range(0.0, 1.0)) = 0.0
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
                float2 worldLightDir : TEXCOORD1;
            };

            TEXTURE2D(_CameraSortingLayerTexture);
            SAMPLER(sampler_CameraSortingLayerTexture);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseTint;
                float4 _PrimaryRimColor;
                float4 _MirrorRimColor;
                float4 _MergedRimColor;
                float4 _ContaminationColor;
                float4 _CleanseColor;
                float _RefractionStrength;
                float _ChromaticSpread;
                float _BodyOpacity;
                float _FresnelPower;
                float _SpecularIntensity;
                float _CausticIntensity;
                float _ShadowOpacity;
                float _WobbleAmplitude;
                float _FormState;
                float _LiquidStyle;
                float _Speed01;
                float _Contamination01;
                float _HitFlash01;
                float _CleansePulse01;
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

                // Keep the light direction stable in world space even as the
                // droplet rotates with velocity so reflections stay anchored to
                // the window's light source.
                float2 worldRight = normalize(TransformObjectToWorldDir(float3(1.0, 0.0, 0.0)).xy);
                float2 worldUp = normalize(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0)).xy);
                float2 worldLight = normalize(float2(-0.55, 0.83));
                output.worldLightDir = normalize(float2(
                    dot(worldLight, worldRight),
                    dot(worldLight, worldUp)));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv * 2.0 - 1.0;
                float dist = length(centered);
                float angle = atan2(centered.y, centered.x);

                // Subtle organic surface tension wobble that escalates with speed,
                // low health (contamination agitation), and violent impact shockwave (_HitFlash01).
                float t = _Time.y;
                float c01Pre = saturate(_Contamination01);
                float hit01 = saturate(_HitFlash01);
                float agitation = 1.0 + smoothstep(0.35, 0.95, c01Pre) * 1.45;
                float wobble =
                    sin(angle * 3.0 + t * (3.2 * agitation)) * 0.55 +
                    cos(angle * 5.0 - t * (4.7 * agitation)) * 0.45;
                float impactShock =
                    sin(angle * 7.0 + t * 44.0) * 0.058 * hit01 +
                    cos(angle * 4.0 - t * 32.0) * 0.036 * hit01;
                float radius = 0.84 + wobble * _WobbleAmplitude * (0.65 + _Speed01 * 0.75 + c01Pre * 1.15) + impactShock;

                // Soft contact drop shadow projected opposite the world light direction.
                float2 lightDir = normalize(input.worldLightDir);
                float2 shadowCenter = centered + lightDir * 0.11;
                float shadowDist = length(shadowCenter);
                float shadowMask = (1.0 - smoothstep(radius * 0.72, radius * 1.12, shadowDist)) *
                    smoothstep(radius * 0.80, radius * 0.96, dist);

                float edgeSoftness = 0.055;
                float dropletMask = 1.0 - smoothstep(radius - edgeSoftness, radius, dist);

                if (dropletMask <= 0.001 && shadowMask <= 0.001)
                    return half4(0.0, 0.0, 0.0, 0.0);

                // Hemisphere normal for lens refraction & reflections.
                float2 normXY = centered / max(radius, 0.001);
                float r2 = saturate(dot(normXY, normXY));
                float normZ = sqrt(saturate(1.0 - r2));
                float3 normal = normalize(float3(normXY, normZ));

                // Screen-space refraction sampling the rendered glass & wetness behind the drop.
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionHCS);
                float lensProfile = pow(1.0 - normZ, 0.65) * 0.65 + 0.35;
                float2 refractOffset = -normal.xy * _RefractionStrength * lensProfile;

                float2 uvR = saturate(screenUV + refractOffset * (1.0 + _ChromaticSpread / max(_RefractionStrength, 0.001)));
                float2 uvG = saturate(screenUV + refractOffset);
                float2 uvB = saturate(screenUV + refractOffset * (1.0 - _ChromaticSpread / max(_RefractionStrength, 0.001)));

                half3 bgColor;
                bgColor.r = SAMPLE_TEXTURE2D(_CameraSortingLayerTexture, sampler_CameraSortingLayerTexture, uvR).r;
                bgColor.g = SAMPLE_TEXTURE2D(_CameraSortingLayerTexture, sampler_CameraSortingLayerTexture, uvG).g;
                bgColor.b = SAMPLE_TEXTURE2D(_CameraSortingLayerTexture, sampler_CameraSortingLayerTexture, uvB).b;

                // Slight lens brightening through the clear water center.
                half3 refracted = bgColor * (1.08 + normZ * 0.14);

                // Choose rim/identity color from form state (0=Merged, 1=Primary, 2=Mirror).
                half3 rimColor = _MergedRimColor.rgb;
                if (_FormState > 0.5 && _FormState < 1.5)
                    rimColor = _PrimaryRimColor.rgb;
                else if (_FormState >= 1.5)
                    rimColor = _MirrorRimColor.rgb;

                // Contamination progression: Clean -> Tainted (amber) -> Corrupted (murky orange) -> Critical (pulsing crimson).
                float c01 = saturate(_Contamination01);
                float taintedT = smoothstep(0.08, 0.38, c01);
                float corruptedT = smoothstep(0.36, 0.72, c01);
                float criticalT = smoothstep(0.70, 0.98, c01);

                float contamNoise = ValueNoise(centered * 4.5 + float2(t * 0.55, -t * 0.42));
                float contamDetail = ValueNoise(centered * 9.0 - float2(t * 0.85, t * 0.65));
                float veinPattern = smoothstep(0.28, 0.76, contamNoise * 0.65 + contamDetail * 0.35);

                half3 amberCol = half3(1.0, 0.68, 0.16);
                half3 orangeCol = _ContaminationColor.rgb;
                half3 criticalCol = half3(1.35, 0.18, 0.12);

                half3 contamFill = lerp(amberCol, orangeCol, corruptedT);
                contamFill = lerp(contamFill, criticalCol, criticalT);

                // As contamination rises, the droplet turns unmistakably murkier & agitated
                // so the player reads health purely from the droplet without any HUD bar.
                float murkOpacity = _BodyOpacity + taintedT * 0.34 + corruptedT * 0.30 + criticalT * 0.22;
                murkOpacity = saturate(murkOpacity);

                // Darken internal refraction sharply as purity drops; add dark pulsing veins in Corrupted/Critical.
                half3 cloudedBg = lerp(refracted, refracted * 0.32, taintedT * 0.50 + corruptedT * 0.48);
                half3 darkVeins = lerp(contamFill * 0.38, contamFill * 1.25, veinPattern);
                half3 tintedBody = lerp(
                    cloudedBg * _BaseTint.rgb + _BaseTint.rgb * 0.20,
                    darkVeins,
                    saturate(taintedT * 0.75 + corruptedT * 0.40));
                half3 bodyColor = lerp(cloudedBg, tintedBody, murkOpacity);

                // Bespoke Liquid Form visual identity (preserved cleanly under contamination feedback)
                float styleMask = 1.0 - corruptedT * 0.65;
                if (_LiquidStyle > 0.5 && _LiquidStyle < 1.5)
                {
                    // 1: MERCURY — Liquid chrome metallic mirror horizon reflection
                    float horizon = normal.y + sin(normal.x * 3.2 + t * 1.4) * 0.08;
                    half3 darkMetal = half3(0.14, 0.17, 0.24);
                    half3 midSilver = half3(0.76, 0.82, 0.90);
                    half3 brightChrome = half3(1.18, 1.24, 1.34);
                    float band = smoothstep(-0.22, 0.18, horizon);
                    float dGlint = (horizon - 0.24) * 7.5;
                    float glintBand = exp(-(dGlint * dGlint));
                    half3 chromeCol = lerp(darkMetal, midSilver, band) + brightChrome * glintBand * 0.72;
                    bodyColor = lerp(bodyColor, chromeCol, 0.74 * styleMask);
                }
                else if (_LiquidStyle >= 1.5 && _LiquidStyle < 2.5)
                {
                    // 2: NEON INK — Swirling bioluminescent cyan-magenta ink currents
                    float inkA = ValueNoise(centered * 3.8 + float2(t * 0.75, -t * 0.52));
                    float inkB = ValueNoise(centered * 7.2 - float2(t * 0.95, t * 0.68));
                    float swirl = smoothstep(0.28, 0.78, inkA * 0.65 + inkB * 0.35);
                    half3 neonCyan = half3(0.14, 1.15, 1.35);
                    half3 neonMagenta = half3(1.32, 0.22, 1.12);
                    half3 inkCol = lerp(neonCyan, neonMagenta, swirl);
                    float coreGlow = (0.35 + normZ * 0.55);
                    bodyColor = lerp(bodyColor, bodyColor * 0.55 + inkCol * coreGlow, 0.62 * styleMask);
                }
                else if (_LiquidStyle >= 2.5 && _LiquidStyle < 3.5)
                {
                    // 3: CRYO CRYSTAL — Faceted hexagonal glacial ice prism glints
                    float hexSector = abs(sin(angle * 3.0 + 0.52));
                    float facetLines = pow(1.0 - abs(sin((dist * 9.5 + hexSector * 2.1))), 10.0);
                    float crystalSpark = pow(saturate(dot(normal.xy, float2(-0.6, 0.8)) * 0.5 + 0.5) * hexSector, 3.0);
                    half3 iceBody = half3(0.68, 0.94, 1.08);
                    half3 iceDiamond = half3(1.15, 1.42, 1.60);
                    bodyColor = lerp(bodyColor, bodyColor * 0.65 + iceBody * 0.45, 0.48 * styleMask);
                    bodyColor += iceDiamond * (facetLines * 0.42 + crystalSpark * 0.36) * styleMask;
                }
                else if (_LiquidStyle >= 3.5)
                {
                    // 4: STORM PLASMA — Crackling violet-gold internal lightning filaments
                    float arcNoise = ValueNoise(centered * 5.2 + float2(t * 2.6, -t * 2.1));
                    float arcWave = abs(sin(angle * 3.0 + arcNoise * 6.2 + t * 3.5));
                    float bolt = pow(1.0 - saturate(arcWave), 9.0) * smoothstep(0.95, 0.20, dist);
                    half3 plasmaViolet = half3(0.55, 0.22, 1.18);
                    half3 plasmaGold = half3(1.55, 1.18, 0.36);
                    bodyColor = lerp(bodyColor, bodyColor * 0.58 + plasmaViolet * (0.45 + normZ * 0.35), 0.58 * styleMask);
                    bodyColor += lerp(plasmaViolet * 1.4, plasmaGold, smoothstep(0.35, 0.85, bolt)) * bolt * 1.15 * styleMask;
                }

                // Critical heartbeat pulse on the rim & outer warning ring.
                float dangerPulse = 0.5 + 0.5 * sin(t * lerp(8.5, 22.0, criticalT));
                half3 warningRim = lerp(amberCol * 1.35, criticalCol * 1.65, corruptedT * 0.55 + criticalT * 0.45);
                rimColor = lerp(rimColor, warningRim, saturate(taintedT * 0.68 + corruptedT * 0.45));

                // Fresnel rim meniscus glow (HDR > 1 triggers delicate URP Bloom).
                float fresnel = pow(saturate(1.0 - normZ), _FresnelPower);
                float rimBoost = 0.94 + taintedT * 0.42 + criticalT * (0.72 + dangerPulse * 0.75);
                bodyColor += rimColor * fresnel * rimBoost;

                // Dedicated outer diegetic warning ring when Tainted / Corrupted / Critical.
                if (c01 > 0.10)
                {
                    float normR = dist / max(radius, 0.001);
                    float dWarn = (normR - 0.85) * 12.5;
                    float warnRing = exp(-(dWarn * dWarn));
                    float warnStrength = taintedT * 0.55 + corruptedT * 0.55 + criticalT * (0.50 + dangerPulse * 0.65);
                    bodyColor += warningRim * warnRing * warnStrength;
                }

                // Subtle split-form inner core ring so Primary & Mirror read clearly at a glance.
                if (_FormState > 0.5)
                {
                    float dCoreRing = (dist / max(radius, 0.001) - 0.52) * 8.5;
                    float coreRing = exp(-(dCoreRing * dCoreRing));
                    bodyColor += rimColor * coreRing * 0.28;
                }

                // Crisp top-left primary specular highlight anchored to world light.
                float3 lightVec = normalize(float3(lightDir * 0.62, 0.78));
                float3 viewVec = float3(0.0, 0.0, 1.0);
                float3 halfVec = normalize(lightVec + viewVec);
                float specMain = pow(saturate(dot(normal, halfVec)), 36.0) * _SpecularIntensity;
                float specSecondary = pow(saturate(dot(normal, normalize(float3(lightDir * 0.82, 0.57)))), 14.0) * 0.28;

                // Bottom-right focused internal caustic glow.
                float2 causticPos = -lightDir * 0.42;
                float causticDist = length(normXY - causticPos);
                float caustic = smoothstep(0.55, 0.0, causticDist) * _CausticIntensity * (1.0 - corruptedT * 0.75);

                bodyColor += half3(1.0, 1.0, 1.0) * (specMain + specSecondary);
                bodyColor += rimColor * caustic * 0.55;

                // Unmistakable visceral damage hit flash (white-hot impact punch -> searing crimson shock rim).
                if (_HitFlash01 > 0.001)
                {
                    float h = saturate(_HitFlash01);
                    float whitePunch = smoothstep(0.58, 1.0, h);
                    float normR = dist / max(radius, 0.001);
                    float dShock = (normR - 0.80) * 9.0;
                    float shockRim = exp(-(dShock * dShock));
                    half3 crimsonFlash = half3(1.65, 0.16, 0.18);
                    half3 impactTint = lerp(crimsonFlash, half3(1.85, 1.55, 1.45), whitePunch * 0.78);
                    bodyColor = lerp(bodyColor, impactTint, h * 0.86);
                    bodyColor += half3(1.8, 0.35, 0.28) * shockRim * h * 1.15;
                }
                if (_CleansePulse01 > 0.001)
                {
                    float pulseRing = smoothstep(0.15, 0.85, fresnel + 0.35);
                    bodyColor = lerp(bodyColor, _CleanseColor.rgb, saturate(_CleansePulse01) * 0.55 * pulseRing);
                }

                // Compose contact shadow underneath the droplet silhouette.
                float finalAlpha = saturate(dropletMask + shadowMask * _ShadowOpacity);
                half3 shadowCol = half3(0.01, 0.04, 0.07);
                half3 finalColor = lerp(shadowCol, bodyColor, dropletMask / max(finalAlpha, 0.001));

                return half4(finalColor, finalAlpha * input.color.a);
            }
            ENDHLSL
        }
    }
}

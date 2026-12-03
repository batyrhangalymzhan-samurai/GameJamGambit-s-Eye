Shader "Horse/Ride Jelly"
{
    Properties
    {
        _Color ("Deep Core Color", Color) = (0.04, 0.06, 0.14, 1)
        _SSSColor ("Edge & Transmitted Color", Color) = (0.28, 0.56, 1.0, 1)
        [HDR] _RimColor ("Bright Edge Rim Color", Color) = (1.0, 0.90, 0.68, 1)
        _SpecColor ("Wet Specular Color", Color) = (1.0, 0.98, 0.92, 1)
        [HDR] _ImpactColor ("Impact Glow", Color) = (0, 0, 0, 0)
        _CenterAlpha ("Core Density (Fake Translucency)", Range(0.2, 1.0)) = 0.84
        _EdgeAlpha ("Edge Density (Fake Translucency)", Range(0.1, 1.0)) = 0.42
        _SSSStrength ("Transmission & SSS", Range(0, 3.0)) = 1.15
        _SSSWrap ("Wrap Softness", Range(0.05, 1.2)) = 0.48
        _SSSPower ("Backlight Power", Range(0.8, 8.0)) = 2.4
        _SSSDistortion ("Refraction Distortion", Range(0.0, 1.0)) = 0.52
        _Smoothness ("Wet Gloss", Range(0.1, 0.98)) = 0.92
        _SpecStrength ("Tight Wet Specular", Range(0, 2.5)) = 1.35
        _BroadSpecStrength ("Wide Liquid Specular", Range(0, 2.5)) = 0.42
        _RimPower ("Edge Rim Power", Range(0.8, 6.0)) = 2.1
        _RimStrength ("Bright Edge Rim", Range(0, 2.5)) = 0.95
        _EnvReflectStrength ("Sky Reflection", Range(0, 2.0)) = 0.85
        _Viscosity ("Viscosity (0=Jelly, 1=Honey)", Range(0, 1)) = 0.10
        _WobbleData ("Wobble (dip, squash, jx, jz)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Global Parrish environment & horizon dissolve driven by SkyBackdropView & RibbonView
            float4 _HorseHeroPos;
            float4 _HorseEnvZenith;       // rgb + w (1 = active)
            float4 _HorseEnvHorizon;
            float4 _HorseEnvNadir;
            float4 _HorseHorizonFade;     // x = colorFogStartRow, y = dissolveEndRow, z = horizonBlendRow, w = enabled
            float4 _HorseHorizonFogColor; // rgb = sunlit horizon blend color
            float4 _HorseSkyGradZenith;
            float4 _HorseSkyGradMid;
            float4 _HorseSkyGradHorizon;
            float4 _HorseSkyGradAbyss;
            float4 _HorseSkyGradSunCore;
            float4 _HorseSkyGradSunPos;   // xy = sun UV, z = radius, w = aspect
            float4 _HorseSkyGradParams;   // x = horizonHeight, y = bandWidth, z = mimicBlend, w = active

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _SSSColor;
                half4 _RimColor;
                half4 _SpecColor;
                half4 _ImpactColor;
                float4 _WobbleData; // x = vertical dip/rebound, y = squash bulge, z = jiggle X, w = jiggle Z
                half _CenterAlpha;
                half _EdgeAlpha;
                half _SSSStrength;
                half _SSSWrap;
                half _SSSPower;
                half _SSSDistortion;
                half _Smoothness;
                half _SpecStrength;
                half _BroadSpecStrength;
                half _RimPower;
                half _RimStrength;
                half _EnvReflectStrength;
                half _Viscosity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  tileMeta   : TEXCOORD2; // x = radial, y = edgeThinness, z = topHeight, w = seamCrevice
                half   fogFactor  : TEXCOORD3;
                float4 screenPos  : TEXCOORD4;
                half   ao         : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 pos = input.positionOS.xyz;
                float3 norm = normalize(input.normalOS);

                // SM_Tile_Soft.fbx (1x1x0.3m, 8x8 top grid, 10cm bevel) + baked vertex AO
                float h = saturate(pos.y / 0.30);
                float radial = saturate(length(pos.xz) / 0.56);
                float boxEdge = max(abs(pos.x), abs(pos.z)) / 0.49;
                float bevelEdge = smoothstep(0.54, 0.98, boxEdge);
                float edgeThin = saturate(bevelEdge * 0.84 + (1.0 - saturate(norm.y)) * 0.44);

                // Crisp tile-seam crevice darkening along the perimeter & lower skirt between adjacent tiles
                float perimeter = smoothstep(0.76, 1.00, boxEdge);
                float lowerSkirt = 1.0 - smoothstep(0.28, 0.90, h);
                float seamCrevice = saturate(perimeter * (0.48 + 0.52 * lowerSkirt) + lowerSkirt * 0.35);

                // Expressive gelatinous / viscous vertex wobble across the 8x8 top grid
                float dip = _WobbleData.x;
                float squash = _WobbleData.y;
                float jx = _WobbleData.z;
                float jz = _WobbleData.w;

                float centerWeight = smoothstep(0.96, 0.0, radial);
                float rippleRing = sin(radial * 7.2 - abs(squash) * 4.5) * 0.016 * abs(dip) * (1.0 - radial * 0.35);
                float verticalBend = (dip * (0.28 + 0.72 * centerWeight) + rippleRing) * (h * h);
                pos.y += verticalBend;

                // Volume-preserving lateral bulge when squashed
                float bulge = 1.0 + squash * 0.22 * sin(h * 3.14159265);
                pos.xz *= bulge;

                // Top gelatinous lateral quiver/shear
                float shearW = h * h;
                pos.x += jx * shearW;
                pos.z += jz * shearW;

                // Bend top normals along the sag/dimple gradient so wet glossy highlights visibly ripple
                if (abs(dip) > 0.0004 && h > 0.45)
                {
                    float2 gradXZ = pos.xz * (-dip * 4.6 * h * (1.0 - radial * 0.35));
                    float2 rippleGrad = pos.xz * (cos(radial * 7.2 - abs(squash) * 4.5) * abs(dip) * 0.65 * h);
                    norm = normalize(norm + float3(gradXZ.x + rippleGrad.x, 0.0, gradXZ.y + rippleGrad.y));
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(pos);
                VertexNormalInputs normInputs = GetVertexNormalInputs(norm);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = half3(normInputs.normalWS);
                output.tileMeta = half4(radial, edgeThin, h, seamCrevice);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.screenPos = ComputeScreenPos(posInputs.positionCS);
                output.ao = saturate(dot(input.color.rgb, half3(0.333h, 0.333h, 0.334h)));
                return output;
            }

            half3 SampleSkyEnv(half3 R, half smoothness)
            {
                half3 zenith  = _HorseEnvZenith.w  > 0.5 ? half3(_HorseEnvZenith.rgb)  : half3(0.08h, 0.24h, 0.58h);
                half3 horizon = _HorseEnvHorizon.w > 0.5 ? half3(_HorseEnvHorizon.rgb) : half3(0.92h, 0.72h, 0.40h);
                half3 nadir   = _HorseEnvNadir.w   > 0.5 ? half3(_HorseEnvNadir.rgb)   : half3(0.04h, 0.08h, 0.22h);

                half up = saturate(R.y * 0.5h + 0.5h);
                half horizonBand = exp(-abs(R.y - 0.08h) * (3.4h + smoothness * 3.5h));
                half3 grad = lerp(nadir, zenith, smoothstep(0.14h, 0.90h, up));
                return grad + horizon * (horizonBand * (0.48h + smoothness * 0.44h));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 N = normalize(input.normalWS);
                half3 V = normalize(half3(GetWorldSpaceViewDir(input.positionWS)));
                half ndotv = saturate(dot(N, V));
                half fresnel = pow(1.0h - ndotv, _RimPower);
                half fresnel5 = pow(1.0h - ndotv, 5.0h);

                half radial = input.tileMeta.x;
                half edgeThin = input.tileMeta.y;
                half topH = input.tileMeta.z;
                half seamCrevice = input.tileMeta.w;

                // Combine Blender's baked vertex AO + tile-to-tile seam darkening ("затемнение в стыках плиток")!
                half vertexAo = pow(saturate(input.ao), 1.25h);
                half seamOcclusion = saturate((1.0h - seamCrevice * 0.68h) * lerp(0.55h, 1.0h, vertexAo));
                half upperBevel = smoothstep(0.45h, 0.92h, topH);

                // Single warm angled directional sun (higher light-to-shadow value contrast!)
                Light mainLight = GetMainLight();
                half3 L = half3(mainLight.direction);
                half3 lightCol = half3(mainLight.color);
                half ndotlRaw = dot(N, L);
                half ndotl = saturate(ndotlRaw);

                // 1. Optical thickness & Beer-Lambert depth absorption (100% opaque, zero alpha blending)
                half bevelMask = smoothstep(0.24h, 0.96h, edgeThin);
                half thickness = saturate(1.0h - bevelMask * 0.88h);
                half depthCurve = pow(thickness, lerp(1.18h, 1.38h, _Viscosity));
                half3 volumeColor = lerp(_SSSColor.rgb, _Color.rgb, depthCurve);

                // 2. Sculpted warm key vs cool cobalt sky fill (strong lit-bevel vs shadow-bevel contrast!)
                half coreLuma = dot(_Color.rgb, half3(0.299h, 0.587h, 0.114h));
                half shadowMask = 1.0h - ndotl;
                half keyMask = smoothstep(-0.10h, 0.82h, ndotlRaw);
                half wrapNdotL;
                half3 lit;
                if (_HorseEnvZenith.w > 0.5)
                {
                    wrapNdotL = saturate((ndotlRaw + _SSSWrap * 0.34h) / (1.0h + _SSSWrap * 0.34h));
                    half3 fillDir = normalize(half3(-L.x, 0.52h, -L.z * 0.55h));
                    half fillDot = saturate(dot(N, fillDir) * 0.65h + 0.35h);
                    half3 coolFillCol = lerp(half3(0.11h, 0.21h, 0.52h), half3(0.32h, 0.50h, 0.90h), fillDot);
                    half keyWeight = lerp(lerp(0.36h, 0.96h, coreLuma), 0.80h, _Viscosity);
                    half fillWeight = lerp(lerp(0.26h, 0.32h, coreLuma), 0.24h, _Viscosity);
                    lit = volumeColor * lightCol * (ndotl * keyWeight)
                        + volumeColor * coolFillCol * ((0.34h + 0.66h * shadowMask) * fillWeight);
                }
                else
                {
                    wrapNdotL = saturate((ndotlRaw + _SSSWrap * 0.82h) / (1.0h + _SSSWrap * 0.82h));
                    half diffuseWeight = lerp(lerp(0.28h, 0.72h, coreLuma), 0.58h, _Viscosity);
                    half3 shadowTint = lerp(half3(0.46h, 0.54h, 0.72h), half3(1.0h, 0.98h, 0.94h), wrapNdotL);
                    lit = volumeColor * (lightCol * shadowTint * (0.18h + 0.84h * wrapNdotL) * diffuseWeight);
                }

                // 3. Faked translucent light transmission strictly along sunlit upper bevels (cool & deep on shadow bevel!)
                half3 refrDir = normalize(-V * 0.78h - N * _SSSDistortion);
                half3 refrSky = SampleSkyEnv(refrDir, 0.35h);
                half edgeTrans = saturate(1.0h - depthCurve * lerp(0.96h, 0.80h, _Viscosity)) * lerp(0.30h, 1.0h, upperBevel);
                half fakeSeeThrough = saturate(1.0h - lerp(_CenterAlpha, _EdgeAlpha, bevelMask)) * upperBevel;
                half3 transmittedTint = lerp(_SSSColor.rgb, volumeColor, depthCurve * 0.65h);
                half transKeyAtten = _HorseEnvZenith.w > 0.5 ? lerp(0.30h, 1.0h, keyMask) : 1.0h;
                half3 transColorBias = _HorseEnvZenith.w > 0.5
                    ? lerp(half3(0.34h, 0.52h, 0.92h), half3(1.0h, 0.96h, 0.88h), keyMask)
                    : half3(1.0h, 1.0h, 1.0h);
                lit += refrSky * transmittedTint * transColorBias * ((edgeTrans * _SSSStrength + fakeSeeThrough * 0.42h) * lerp(0.56h, 0.30h, _Viscosity) * transKeyAtten);

                // Direct forward-scattered sunlight through thin upper bevels & honey
                half3 backVec = normalize(-L + N * _SSSDistortion);
                half backScatter = pow(saturate(dot(V, backVec)), _SSSPower);
                half internalCaustic = (backScatter * edgeTrans * 0.72h + (0.14h + 0.86h * wrapNdotL) * edgeTrans * 0.70h) * _SSSStrength * lerp(0.35h, 1.0h, keyMask);
                lit += _SSSColor.rgb * lightCol * (internalCaustic * 0.54h);

                // Subtle sky translucency on sunlit upper rounded edge only (never washes out shadow bevel or seam!)
                half outerSkyBleed = smoothstep(0.62h, 0.98h, edgeThin) * fakeSeeThrough * lerp(0.28h, 0.16h, _Viscosity) * transKeyAtten;
                half3 behindSky = lerp(half3(_HorseEnvNadir.rgb), half3(_HorseEnvHorizon.rgb), saturate(0.28h + bevelMask * 0.42h));
                lit = lerp(lit, max(lit, behindSky * 0.68h + _SSSColor.rgb * 0.24h), outerSkyBleed);

                // 4. Wet liquid specular (crisp catchlight on sunlit bevels, suppressed in shadow & tile seams)
                half3 H = normalize(L + V);
                half ndoth = saturate(dot(N, H));
                half tightPower = exp2(5.4h + _Smoothness * 4.2h);
                half broadPower = lerp(26.0h, 8.2h, _Viscosity);
                half specTight = pow(ndoth, tightPower) * _SpecStrength * (0.14h + 0.86h * ndotl);
                half specBroad = pow(ndoth, broadPower) * _BroadSpecStrength * (0.16h + 0.84h * wrapNdotL) * lerp(0.70h, 0.62h, _Viscosity);

                half3 horizonL = normalize(half3(0.32h, 0.44h, 0.82h));
                half3 H2 = normalize(horizonL + V);
                half bevelSheen = pow(saturate(dot(N, H2)), lerp(30.0h, 11.0h, _Viscosity)) * bevelMask * upperBevel * lerp(0.22h, 1.0h, keyMask);
                lit += (_SpecColor.rgb * lightCol * (specTight + specBroad) + _RimColor.rgb * (bevelSheen * (_BroadSpecStrength * 0.36h + 0.20h))) * seamOcclusion;

                // 5. Glossy Fresnel sky reflection (attenuated on shadowed bevels so dark side stays sculptural)
                half3 R = reflect(-V, N);
                half envKeyAtten = _HorseEnvZenith.w > 0.5 ? lerp(0.36h, 1.0h, keyMask) : 1.0h;
                half envCoat = (0.012h + 0.988h * fresnel5 + bevelMask * 0.06h) * _EnvReflectStrength * lerp(0.72h, 0.58h, _Viscosity) * seamOcclusion * envKeyAtten;
                lit += SampleSkyEnv(R, _Smoothness) * envCoat;

                // 6. Apply tile-seam & baked vertex AO darkening cleanly across the tile volume
                lit *= lerp(0.26h, 1.0h, seamOcclusion);

                // 7. Directional sunlit bevel rim (warm gold on sun-facing lip, subtle cool cobalt rim on shadow edge)
                half bevelContour = smoothstep(0.56h, 0.94h, edgeThin) * upperBevel * (0.32h + 0.68h * (1.0h - N.y * 0.65h));
                half rimMask = (fresnel * (0.10h + 0.90h * bevelMask) + bevelContour * 0.52h) * lerp(0.35h, 1.0h, upperBevel);
                if (_HorseEnvZenith.w > 0.5)
                {
                    half warmRimWeight = lerp(0.08h, 1.15h, smoothstep(0.04h, 0.78h, ndotlRaw));
                    lit += _RimColor.rgb * (rimMask * _RimStrength * 0.82h * warmRimWeight);
                    lit += half3(0.24h, 0.44h, 0.86h) * (rimMask * (1.0h - keyMask) * 0.20h);
                }
                else
                {
                    lit += _RimColor.rgb * (rimMask * _RimStrength * 0.78h * lerp(0.45h, 1.0h, ndotl));
                }
                lit += _ImpactColor.rgb * (_ImpactColor.a * (0.35h + 0.65h * (1.0h - radial * 0.35h)));

                // 8. Light atmospheric mid-distance haze + seamless opaque horizon dissolve into Parrish sky
                if (_HorseHorizonFade.w > 0.5)
                {
                    float rowAhead = input.positionWS.z - _HorseHeroPos.z;
                    half midHaze = half(smoothstep(3.2, _HorseHorizonFade.x, rowAhead)) * 0.16h;
                    lit = lerp(lit, half3(_HorseHorizonFogColor.rgb), midHaze);

                    half colorFog = half(smoothstep(_HorseHorizonFade.x, _HorseHorizonFade.y, rowAhead));
                    half3 skyMatch = half3(_HorseHorizonFogColor.rgb);
                    if (_HorseSkyGradParams.w > 0.5 && colorFog > 0.001h)
                    {
                        float2 vpUv = input.screenPos.xy / max(0.0001, input.screenPos.w);
                        float2 sUv = (vpUv - 0.5) / 1.18 + 0.5;
                        float horizArc = (sUv.x - 0.5) * (sUv.x - 0.5) * 0.09;
                        float hLine = _HorseSkyGradParams.x - horizArc;
                        half3 midCol = half3(_HorseSkyGradMid.rgb);
                        half3 horCol = half3(_HorseSkyGradHorizon.rgb);
                        half3 zenCol = half3(_HorseSkyGradZenith.rgb);
                        half3 abyCol = half3(_HorseSkyGradAbyss.rgb);
                        half3 cerulean = lerp(midCol, half3(0.11h, 0.32h, 0.68h), 0.45h);
                        if (sUv.y >= hLine)
                        {
                            float uT = saturate((sUv.y - hLine) / max(0.08, 0.83 - hLine));
                            half3 s0 = lerp(horCol, cerulean, half(smoothstep(0.0, 0.34, uT)));
                            half3 s1 = lerp(s0, midCol, half(smoothstep(0.24, 0.62, uT)));
                            skyMatch = lerp(s1, zenCol, half(smoothstep(0.52, 0.96, uT)));
                        }
                        else
                        {
                            float lT = saturate((hLine - sUv.y) / max(0.08, hLine));
                            half3 s0 = lerp(horCol, cerulean * 0.62h, half(smoothstep(0.0, 0.28, lT)));
                            skyMatch = lerp(s0, abyCol, half(smoothstep(0.20, 0.82, lT)));
                        }
                        float bDist = abs(sUv.y - hLine) / max(0.05, _HorseSkyGradParams.y);
                        half bGlow = half(exp(-bDist * bDist * 2.5));
                        skyMatch = lerp(skyMatch, horCol, bGlow * 0.44h);

                        float2 sunDelta = sUv - _HorseSkyGradSunPos.xy;
                        sunDelta.x *= max(0.35, _HorseSkyGradSunPos.w);
                        float sunDist = length(sunDelta) / max(0.08, _HorseSkyGradSunPos.z);
                        half sunHalo = half(exp(-sunDist * sunDist * 2.9));
                        half sunCore = half(exp(-sunDist * sunDist * 14.0));
                        skyMatch += horCol * (sunHalo * 0.26h) + half3(_HorseSkyGradSunCore.rgb) * (sunCore * 0.34h);
                        half boardZone = half(smoothstep(hLine + 0.14, 0.12, sUv.y));
                        skyMatch *= lerp(1.0h, 0.78h, boardZone);
                    }
                    lit = lerp(lit, skyMatch, colorFog);
                }
                else
                {
                    lit = MixFog(lit, input.fogFactor);
                }

                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

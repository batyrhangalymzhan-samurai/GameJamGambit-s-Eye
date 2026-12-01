Shader "Horse/Ride Jelly"
{
    Properties
    {
        _Color ("Core Color", Color) = (0.94, 0.92, 0.89, 1)
        _SSSColor ("Subsurface Color", Color) = (1.0, 0.88, 0.66, 1)
        [HDR] _RimColor ("Edge Rim Color", Color) = (1.0, 0.95, 0.84, 1)
        _SpecColor ("Specular Color", Color) = (1.0, 0.98, 0.92, 1)
        [HDR] _ImpactColor ("Impact Glow", Color) = (0, 0, 0, 0)
        _CenterAlpha ("Center Opacity", Range(0.3, 1.0)) = 0.90
        _EdgeAlpha ("Edge Opacity", Range(0.2, 1.0)) = 0.62
        _SSSStrength ("SSS Strength", Range(0, 2.5)) = 0.72
        _SSSWrap ("SSS Wrap", Range(0.05, 1.2)) = 0.52
        _SSSPower ("SSS Backlight Power", Range(0.8, 8.0)) = 2.6
        _SSSDistortion ("SSS Normal Distortion", Range(0.0, 1.0)) = 0.45
        _Smoothness ("Gloss Smoothness", Range(0.1, 0.98)) = 0.86
        _SpecStrength ("Primary Specular", Range(0, 2.0)) = 0.92
        _BroadSpecStrength ("Viscous Broad Specular", Range(0, 2.0)) = 0.30
        _RimPower ("Rim Power", Range(0.8, 6.0)) = 2.6
        _RimStrength ("Rim Strength", Range(0, 2.0)) = 0.48
        _EnvReflectStrength ("Sky Reflection", Range(0, 1.5)) = 0.55
        _Viscosity ("Viscosity Factor", Range(0, 1)) = 0.15
        _WobbleData ("Wobble (dip, squash, jx, jz)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-20"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Global environment gradient driven by active BackgroundTheme (Parrish sky reflections!)
            float4 _HorseHeroPos;
            float4 _HorseEnvZenith;  // rgb + w (1 = active custom env)
            float4 _HorseEnvHorizon;
            float4 _HorseEnvNadir;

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
                float2 uv         : TEXCOORD0; // x = radial 0..1 from tile center, y = edge thinness 0..1
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half2  tileMeta   : TEXCOORD2; // x = radial, y = edgeThinness
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 pos = input.positionOS.xyz;
                float3 norm = input.normalOS;

                // Height normalized along the 0.30m thick jelly/honey cushion (0 bottom -> 1 top crown)
                float h = saturate(pos.y / 0.30);
                float radial = saturate(input.uv.x);
                float centerWeight = saturate(1.0 - radial * radial);

                // GPU gelatinous deformation on landing & neighbor ripples:
                // - Center indents softly deeper than the perimeter (pillow bend)
                // - Mid-sides bulge subtly outward when compressed (volume preservation)
                // - Top gently shears/quivers laterally (faster for jelly, heavier for honey)
                float dip = _WobbleData.x;
                float squash = _WobbleData.y;
                float jx = _WobbleData.z;
                float jz = _WobbleData.w;

                float dimple = dip * (0.42 + 0.58 * centerWeight) * h;
                pos.y += dimple;

                float bulge = 1.0 + squash * 0.14 * sin(h * 3.14159265);
                pos.xz *= bulge;

                float shearWeight = h * h;
                pos.x += jx * shearWeight;
                pos.z += jz * shearWeight;

                // Tilt top normal gently along the depression slope so glossy highlights visibly ripple!
                if (abs(dip) > 0.0005 && h > 0.55)
                {
                    float2 gradXZ = pos.xz * (-dip * 2.4 * h);
                    norm = normalize(norm + float3(gradXZ.x, 0.0, gradXZ.y));
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(pos);
                VertexNormalInputs normInputs = GetVertexNormalInputs(norm);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = half3(normInputs.normalWS);
                output.tileMeta = half2(input.uv);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half3 SampleSkyEnv(half3 R, half smoothness)
            {
                half3 zenith  = _HorseEnvZenith.w  > 0.5 ? half3(_HorseEnvZenith.rgb)  : half3(0.13h, 0.33h, 0.72h);
                half3 horizon = _HorseEnvHorizon.w > 0.5 ? half3(_HorseEnvHorizon.rgb) : half3(1.00h, 0.78h, 0.42h);
                half3 nadir   = _HorseEnvNadir.w   > 0.5 ? half3(_HorseEnvNadir.rgb)   : half3(0.07h, 0.12h, 0.29h);

                half up = saturate(R.y * 0.5h + 0.5h);
                half horizonBand = exp(-abs(R.y - 0.10h) * (3.6h + smoothness * 3.8h));
                half3 grad = lerp(nadir, zenith, smoothstep(0.15h, 0.92h, up));
                return grad + horizon * (horizonBand * (0.52h + smoothness * 0.58h));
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

                // Main directional Parrish sunlight
                Light mainLight = GetMainLight();
                half3 L = half3(mainLight.direction);
                half3 lightCol = half3(mainLight.color);
                half ndotlRaw = dot(N, L);
                half ndotl = saturate(ndotlRaw);

                // 1. Deep core vs translucent glowing edge tint (jelly stays rich & dark/crisp in core, luminous along edges)
                half edgeMask = smoothstep(0.32h, 1.0h, edgeThin);
                half depthBias = saturate((1.0h - edgeMask) * (1.0h - radial * 0.25h));
                half3 coreColor = lerp(_Color.rgb, _Color.rgb * 0.80h, depthBias * (0.28h + _Viscosity * 0.26h));
                half3 baseAlbedo = lerp(coreColor, lerp(coreColor, _SSSColor.rgb, 0.36h), edgeMask * (0.45h + _Viscosity * 0.30h));

                // 2. Soft wrapped diffuse (tighter ambient floor on dark obsidian tiles so blacks stay deep & rich!)
                half luma = dot(_Color.rgb, half3(0.299h, 0.587h, 0.114h));
                half darkKeep = lerp(0.34h, 1.0h, saturate(luma * 2.2h));
                half wrapNdotL = saturate((ndotlRaw + _SSSWrap * darkKeep) / (1.0h + _SSSWrap * darkKeep));
                half3 ambientBounce = lerp(
                    _HorseEnvNadir.w > 0.5 ? half3(_HorseEnvNadir.rgb) : half3(0.08h, 0.14h, 0.34h),
                    _HorseEnvHorizon.w > 0.5 ? half3(_HorseEnvHorizon.rgb) * 0.48h : half3(0.52h, 0.40h, 0.24h),
                    saturate(N.y * 0.5h + 0.5h));
                half3 lit = baseAlbedo * (lightCol * (0.26h + 0.74h * wrapNdotL) + ambientBounce * (0.36h * darkKeep + 0.14h));

                // 3. Fake Subsurface Scattering:
                //    - Jelly: concentrated cleanly along thin curved edges & grazing Fresnel so core stays crisp black/white!
                //    - Honey (_Viscosity high): rich molten amber internal glow radiating through the whole thick body!
                half3 backVec = normalize(-L + N * _SSSDistortion);
                half backScatter = pow(saturate(dot(V, backVec)), _SSSPower);
                half rimTransmit = pow(1.0h - ndotv, 2.0h) * (0.30h + 0.70h * edgeMask);
                half bodySss = lerp(edgeMask * 0.55h, 0.38h + 0.62h * edgeMask, _Viscosity);
                half sssAmount = (backScatter * (0.35h + 0.65h * edgeMask) * 0.58h + rimTransmit * 0.62h + wrapNdotL * bodySss * 0.45h) * _SSSStrength;
                lit += _SSSColor.rgb * lightCol * sssAmount;

                // 4. Dual-lobe specular: crisp-soft wet gelatin gleam + viscous liquid-gold sheen for honey ("тягучий блик")
                half3 H = normalize(L + V);
                half ndoth = saturate(dot(N, H));
                half tightPower = exp2(4.0h + _Smoothness * 5.2h);
                half broadPower = lerp(28.0h, 9.5h, _Viscosity);
                half specTight = pow(ndoth, tightPower) * _SpecStrength * (0.35h + 0.65h * ndotl);
                half specBroad = pow(ndoth, broadPower) * _BroadSpecStrength * (0.35h + 0.65h * wrapNdotL) * (0.35h + 0.65h * darkKeep);
                // Secondary warm horizon glint strictly along curved bevels (N.y < 0.96)
                half bevelCurve = saturate((0.99h - N.y) * 5.0h);
                half3 horizonL = normalize(half3(0.32h, 0.42h, 0.85h));
                half3 H2 = normalize(horizonL + V);
                half specSky = pow(saturate(dot(N, H2)), lerp(32.0h, 12.0h, _Viscosity)) * bevelCurve * (_BroadSpecStrength * 0.65h + 0.24h);
                lit += _SpecColor.rgb * lightCol * (specTight + specBroad) + _RimColor.rgb * specSky * 0.55h;

                // 5. Dreamy Parrish sky reflection along curved wet pillow bevels (Fresnel-driven, never washing out flat core)
                half3 R = reflect(-V, N);
                half envMask = (0.04h + 0.96h * fresnel5) * _EnvReflectStrength * (0.45h + 0.55h * _Smoothness);
                lit += SampleSkyEnv(R, _Smoothness) * envMask;

                // 6. Optional realtime point lights (disabled automatically in Fast mode)
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; li++)
                {
                    Light addLight = GetAdditionalLight(li, input.positionWS);
                    half3 addL = half3(addLight.direction);
                    half addWrap = saturate((dot(N, addL) + _SSSWrap) / (1.0h + _SSSWrap));
                    half atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                    half3 addRad = half3(addLight.color) * atten;
                    lit += (baseAlbedo + _SSSColor.rgb * (_SSSStrength * 0.25h)) * addRad * addWrap * 0.70h;
                    half3 addH = normalize(addL + V);
                    half addSpec = pow(saturate(dot(N, addH)), tightPower * 0.55h) * _SpecStrength * 0.45h;
                    lit += _SpecColor.rgb * addRad * addSpec;
                }
                #endif

                // 7. Translucent edge rim & subtle landing shimmer
                lit += _RimColor.rgb * (fresnel * _RimStrength * (0.55h + 0.45h * edgeThin));
                lit += _ImpactColor.rgb * (_ImpactColor.a * (0.45h + 0.55h * (1.0h - radial * 0.4h)));

                // 8. Soft edge translucency (rich luminous core, gentle sky translucency strictly along rounded edges!)
                half edgeMix = saturate(smoothstep(0.45h, 1.0h, edgeThin) * 0.72h + pow(1.0h - ndotv, 2.2h) * 0.42h);
                half alpha = lerp(_CenterAlpha, _EdgeAlpha, edgeMix);

                // Gentle horizon atmospheric mist blend (keep far tiles solid enough so background clouds never bleed muddily)
                lit = MixFog(lit, input.fogFactor);

                return half4(lit, saturate(alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}

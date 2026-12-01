Shader "Horse/Ride Jelly"
{
    Properties
    {
        _Color ("Deep Core Color", Color) = (0.04, 0.06, 0.14, 1)
        _SSSColor ("Edge & Transmitted Color", Color) = (0.28, 0.56, 1.0, 1)
        [HDR] _RimColor ("Bright Edge Rim Color", Color) = (1.0, 0.90, 0.68, 1)
        _SpecColor ("Wet Specular Color", Color) = (1.0, 0.98, 0.92, 1)
        [HDR] _ImpactColor ("Impact Glow", Color) = (0, 0, 0, 0)
        _CenterAlpha ("Core Opacity", Range(0.2, 1.0)) = 0.84
        _EdgeAlpha ("Edge Opacity", Range(0.1, 1.0)) = 0.42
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

            // Global Parrish environment & horizon dissolve driven by SkyBackdropView & RibbonView
            float4 _HorseHeroPos;
            float4 _HorseEnvZenith;       // rgb + w (1 = active)
            float4 _HorseEnvHorizon;
            float4 _HorseEnvNadir;
            float4 _HorseHorizonFade;     // x = colorFogStartRow, y = dissolveEndRow, z = alphaFadeStartRow, w = enabled
            float4 _HorseHorizonFogColor; // rgb = sunlit horizon blend color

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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half3  tileMeta   : TEXCOORD2; // x = radial, y = edgeThinness, z = topHeight
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 pos = input.positionOS.xyz;
                float3 norm = normalize(input.normalOS);

                // Works seamlessly on SM_Tile_Soft.fbx (1x1x0.3m, 8x8 top grid, 10cm bevel) & procedural fallback!
                float h = saturate(pos.y / 0.30);
                float radial = saturate(length(pos.xz) / 0.56);
                float boxEdge = max(abs(pos.x), abs(pos.z)) / 0.49;
                float bevelEdge = smoothstep(0.54, 0.98, boxEdge);
                float edgeThin = saturate(bevelEdge * 0.84 + (1.0 - saturate(norm.y)) * 0.44);

                // Expressive gelatinous / viscous vertex wobble across the 8x8 top grid:
                float dip = _WobbleData.x;
                float squash = _WobbleData.y;
                float jx = _WobbleData.z;
                float jz = _WobbleData.w;

                // Soft central cushion dimple + subtle elastic radial ripple ring
                float centerWeight = smoothstep(0.96, 0.0, radial);
                float rippleRing = sin(radial * 7.2 - abs(squash) * 4.5) * 0.016 * abs(dip) * (1.0 - radial * 0.35);
                float verticalBend = (dip * (0.28 + 0.72 * centerWeight) + rippleRing) * (h * h);
                pos.y += verticalBend;

                // Volume-preserving lateral bulge when squashed (stronger at mid-height like real jelly!)
                float bulge = 1.0 + squash * 0.22 * sin(h * 3.14159265);
                pos.xz *= bulge;

                // Top gelatinous lateral quiver/shear
                float shearW = h * h;
                pos.x += jx * shearW;
                pos.z += jz * shearW;

                // Bend top normals along the sag/dimple gradient so wet glossy highlights visibly ripple!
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
                output.tileMeta = half3(radial, edgeThin, h);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half3 SampleSkyEnv(half3 R, half smoothness)
            {
                half3 zenith  = _HorseEnvZenith.w  > 0.5 ? half3(_HorseEnvZenith.rgb)  : half3(0.09h, 0.30h, 0.78h);
                half3 horizon = _HorseEnvHorizon.w > 0.5 ? half3(_HorseEnvHorizon.rgb) : half3(1.00h, 0.76h, 0.38h);
                half3 nadir   = _HorseEnvNadir.w   > 0.5 ? half3(_HorseEnvNadir.rgb)   : half3(0.05h, 0.11h, 0.30h);

                half up = saturate(R.y * 0.5h + 0.5h);
                half horizonBand = exp(-abs(R.y - 0.08h) * (3.2h + smoothness * 3.5h));
                half3 grad = lerp(nadir, zenith, smoothstep(0.14h, 0.90h, up));
                return grad + horizon * (horizonBand * (0.58h + smoothness * 0.52h));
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

                // Main golden Parrish sunlight
                Light mainLight = GetMainLight();
                half3 L = half3(mainLight.direction);
                half3 lightCol = half3(mainLight.color);
                half ndotlRaw = dot(N, L);
                half ndotl = saturate(ndotlRaw);

                // 1. Optical thickness & Beer-Lambert depth absorption:
                //    - Flat center core = thick & pure (_Color: near-obsidian black / milky white / dark chestnut-amber honey)
                //    - 10 cm rounded bevels & corners = thin & translucent (_SSSColor: light passes through along edges & rim!)
                half bevelMask = smoothstep(0.24h, 0.96h, edgeThin);
                half thickness = saturate(1.0h - bevelMask * 0.90h);
                half depthCurve = pow(thickness, lerp(1.15h, 1.35h, _Viscosity));
                half3 volumeColor = lerp(_SSSColor.rgb, _Color.rgb, depthCurve);

                // 2. Core surface response (keeps obsidian truly deep dark, white jelly clean milky, honey rich dark amber!)
                half coreLuma = dot(_Color.rgb, half3(0.299h, 0.587h, 0.114h));
                half wrapNdotL = saturate((ndotlRaw + _SSSWrap) / (1.0h + _SSSWrap));
                half diffuseWeight = lerp(lerp(0.30h, 0.74h, coreLuma), 0.56h, _Viscosity);
                half3 lit = volumeColor * (lightCol * (0.28h + 0.72h * wrapNdotL) * diffuseWeight);

                // 3. Light passing through the translucent volume:
                //    - Jelly (_Viscosity ~ 0): strictly concentrated in the thin rounded edges & bevels (obsidian core stays deep!)
                //    - Honey (_Viscosity ~ 0.88): warm amber light penetrates gently into the deep golden core too
                half3 refrDir = normalize(-V * 0.78h - N * _SSSDistortion);
                half3 refrSky = SampleSkyEnv(refrDir, 0.35h);
                half edgeTrans = saturate(1.0h - depthCurve * lerp(0.97h, 0.80h, _Viscosity));
                half3 transmittedTint = lerp(_SSSColor.rgb, volumeColor, depthCurve * 0.70h);
                lit += refrSky * transmittedTint * (edgeTrans * _SSSStrength * lerp(0.64h, 0.30h, _Viscosity));

                // Direct forward-scattered sunlight passing through thin bevels & honey edges
                half3 backVec = normalize(-L + N * _SSSDistortion);
                half backScatter = pow(saturate(dot(V, backVec)), _SSSPower);
                half internalCaustic = (backScatter * edgeTrans * 0.78h + (0.24h + 0.76h * wrapNdotL) * edgeTrans * 0.72h) * _SSSStrength;
                lit += _SSSColor.rgb * lightCol * (internalCaustic * lerp(0.56h, 0.56h, _Viscosity));

                // 4. Wet liquid specular (crisp glassy wet highlight + broad syrupy sheen on honey without washing out dark core!)
                half3 H = normalize(L + V);
                half ndoth = saturate(dot(N, H));
                half tightPower = exp2(5.2h + _Smoothness * 4.4h);
                half broadPower = lerp(26.0h, 7.8h, _Viscosity);
                half specTight = pow(ndoth, tightPower) * _SpecStrength * (0.42h + 0.58h * ndotl);
                half specBroad = pow(ndoth, broadPower) * _BroadSpecStrength * (0.40h + 0.60h * wrapNdotL) * lerp(0.75h, 0.65h, _Viscosity);

                // Secondary horizon liquid sheen strictly across the curved 10cm bevel shoulder
                half3 horizonL = normalize(half3(0.28h, 0.48h, 0.82h));
                half3 H2 = normalize(horizonL + V);
                half bevelSheen = pow(saturate(dot(N, H2)), lerp(30.0h, 10.0h, _Viscosity)) * bevelMask;
                lit += _SpecColor.rgb * lightCol * (specTight + specBroad) + _RimColor.rgb * (bevelSheen * (_BroadSpecStrength * 0.42h + 0.24h));

                // 5. Crisp glossy sky reflection (strictly Fresnel-grazing & bevel-weighted so dark obsidian core stays deep!)
                half3 R = reflect(-V, N);
                half envCoat = (0.014h + 0.986h * fresnel5 + bevelMask * 0.08h) * _EnvReflectStrength * lerp(0.82h, 0.65h, _Viscosity);
                lit += SampleSkyEnv(R, _Smoothness) * envCoat;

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
                    lit += (volumeColor * 0.45h + _SSSColor.rgb * (edgeTrans * 0.55h)) * addRad * addWrap;
                    half3 addH = normalize(addL + V);
                    half addSpec = pow(saturate(dot(N, addH)), tightPower * 0.55h) * _SpecStrength * 0.45h;
                    lit += _SpecColor.rgb * addRad * addSpec;
                }
                #endif

                // 7. Bright luminous liquid edge rim ("яркая кромка") concentrated on the rounded bevel & silhouette
                half bevelContour = smoothstep(0.56h, 0.97h, edgeThin) * (0.38h + 0.62h * (1.0h - N.y * 0.65h));
                half rimMask = fresnel * (0.12h + 0.88h * bevelMask) + bevelContour * 0.62h;
                lit += _RimColor.rgb * (rimMask * _RimStrength);
                lit += _ImpactColor.rgb * (_ImpactColor.a * (0.35h + 0.65h * (1.0h - radial * 0.35h)));

                // 8. Optical alpha: solid deep core (near-obsidian / milky white / thick amber), translucent along edges!
                half edgeAlphaMix = saturate(smoothstep(0.32h, 0.98h, edgeThin) * 0.88h + pow(1.0h - ndotv, 3.0h) * 0.14h);
                half alpha = lerp(_CenterAlpha, _EdgeAlpha, edgeAlphaMix);

                // 9. Seamless horizon dissolve (Requirement 2: far rows melt smoothly into the glowing sky/clouds!)
                if (_HorseHorizonFade.w > 0.5)
                {
                    float rowAhead = input.positionWS.z - _HorseHeroPos.z;
                    half colorFog = half(smoothstep(_HorseHorizonFade.x, _HorseHorizonFade.y, rowAhead));
                    half alphaFade = 1.0h - half(smoothstep(_HorseHorizonFade.z, _HorseHorizonFade.y, rowAhead));
                    lit = lerp(lit, half3(_HorseHorizonFogColor.rgb), colorFog * 0.92h);
                    alpha *= alphaFade;
                }
                else
                {
                    lit = MixFog(lit, input.fogFactor);
                }

                return half4(lit, saturate(alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}

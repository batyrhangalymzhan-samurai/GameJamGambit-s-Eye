Shader "Horse/Ride Surface"
{
    Properties
    {
        _Color ("Base Color", Color) = (1, 1, 1, 1)
        _ShadeMin ("Ambient Floor", Range(0, 1)) = 0.34
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        [HDR] _RimColor ("Rim Color", Color) = (0, 0, 0, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.0
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.0
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
        _HeroFalloff ("Hero Light Falloff", Range(0, 1)) = 0.0
        _BevelGlint ("Warm Bevel Glint", Range(0, 1)) = 0.0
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

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Updated once per frame from RibbonView (zero material breaks, SRP Batcher intact)
            float4 _HorseHeroPos;
            float4 _HorseEnvZenith;  // rgb + w (1 = BackgroundTheme env override)
            float4 _HorseEnvHorizon;
            float4 _HorseEnvNadir;
            float4 _HorseHorizonFade;
            float4 _HorseHorizonFogColor;

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EmissionColor;
                half4 _RimColor;
                half _ShadeMin;
                half _RimPower;
                half _RimStrength;
                half _Metallic;
                half _Smoothness;
                half _HeroFalloff;
                half _BevelGlint;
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
                half   fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = half3(normInputs.normalWS);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            // Lightweight procedural studio/dungeon/sky reflection gradient so polished gold & glossy ivory gleam on mobile
            half3 SampleDungeonEnv(half3 R, half smoothness)
            {
                half up = saturate(R.y * 0.5h + 0.5h);
                half3 nadir   = _HorseEnvNadir.w   > 0.5 ? half3(_HorseEnvNadir.rgb)   : half3(0.03h, 0.08h, 0.11h);
                half3 horizon = _HorseEnvHorizon.w > 0.5 ? half3(_HorseEnvHorizon.rgb) : half3(0.76h, 0.54h, 0.28h);
                half3 zenith  = _HorseEnvZenith.w  > 0.5 ? half3(_HorseEnvZenith.rgb)  : half3(0.18h, 0.36h, 0.44h);
                half horizonBand = exp(-abs(R.y - 0.08h) * (4.5h + smoothness * 5.0h));
                half3 grad = lerp(nadir, zenith, up);
                return grad + horizon * (horizonBand * (0.45h + smoothness * 0.65h));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 N = normalize(input.normalWS);
                half3 V = normalize(half3(GetWorldSpaceViewDir(input.positionWS)));
                half ndotv = saturate(dot(N, V));

                // PBR-like diffuse/specular split from Metallic & Smoothness (Smoothness = 1 - roughness)
                half3 albedo = _Color.rgb;
                half3 diffuseColor = albedo * (1.0h - _Metallic * 0.88h);
                half3 f0 = lerp(half3(0.04h, 0.04h, 0.04h), albedo, _Metallic);
                half specPower = exp2(2.2h + _Smoothness * 6.8h);
                half specScale = (0.06h + _Smoothness * _Smoothness * 0.88h);

                // Near-knight illumination lift + gentle distant corridor darkening (concept focal depth)
                float2 heroDelta = input.positionWS.xz - _HorseHeroPos.xz;
                float heroDistSq = dot(heroDelta, heroDelta);
                float heroDist = sqrt(heroDistSq);
                half nearLift = half(exp(-heroDistSq * 0.055) * 0.28);
                half farDarken = lerp(1.0h, 0.54h, half(saturate((heroDist - 4.0) / 11.5)));
                half heroFactor = lerp(1.0h, farDarken + nearLift, _HeroFalloff);

                // Main directional light
                Light mainLight = GetMainLight();
                half3 L = half3(mainLight.direction);
                half ndotl = saturate(dot(N, L));
                half shade = _ShadeMin + (1.0h - _ShadeMin) * ndotl;
                half3 lit = diffuseColor * (shade * half3(mainLight.color));

                // Crisp metallic/glossy direct specular
                half3 H = normalize(L + V);
                half spec = pow(saturate(dot(N, H)), specPower) * specScale * (0.25h + 0.75h * ndotl);
                lit += lerp(half3(1.0h, 1.0h, 1.0h), albedo, _Metallic) * half3(mainLight.color) * spec;

                // Soft studio/dungeon specular reflection (crucial for polished gold & glossy ivory)
                half fresnel5 = pow(1.0h - ndotv, 5.0h);
                half3 F = f0 + (max(half3(_Smoothness, _Smoothness, _Smoothness), f0) - f0) * fresnel5;
                half3 R = reflect(-V, N);
                half envStrength = _Smoothness * _Smoothness * (0.32h + _Metallic * 0.78h);
                lit += SampleDungeonEnv(R, _Smoothness) * F * envStrength;

                // Crisp warm golden bevel glint strictly on 45-deg stone chamfers & tile edges (NOT flat vertical walls!)
                half bevelBand = saturate(N.y * 2.3h) * saturate((1.0h - N.y) * 2.6h) * 2.2h;
                half bevelGlint = bevelBand * pow(1.0h - ndotv * 0.55h, 1.8h) * _BevelGlint;
                lit += half3(1.0h, 0.68h, 0.28h) * (bevelGlint * (0.55h + nearLift * 1.6h));

                // Up to 4 realtime per-pixel additional point lights (disabled automatically in Fast mode!)
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; li++)
                {
                    Light addLight = GetAdditionalLight(li, input.positionWS);
                    half3 addL = half3(addLight.direction);
                    half addNdotL = saturate(dot(N, addL));
                    half atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                    half3 addRadiance = half3(addLight.color) * atten;
                    lit += diffuseColor * addRadiance * (addNdotL * 0.85h + 0.15h);
                    half3 addH = normalize(addL + V);
                    half addSpec = pow(saturate(dot(N, addH)), specPower * 0.65h) * specScale * addNdotL;
                    lit += lerp(half3(1.0h, 1.0h, 1.0h), albedo, _Metallic) * addRadiance * addSpec * 0.75h;
                }
                #endif

                // Apply focal brightness near knight & darkening in distance before rim/emission
                lit *= heroFactor;

                // Fresnel backlit rim highlight (crisp silhouette on Knight & curbs)
                half rimFresnel = pow(1.0h - ndotv, _RimPower);
                lit += _RimColor.rgb * (rimFresnel * _RimStrength);

                // True HDR emission feeds selective URP Bloom (runes, flames, eyes, mouth glow)
                lit += _EmissionColor.rgb;

                // Atmospheric distance fog (horizon glow blend in Dream, dungeon mist in Dungeon)
                if (_HorseHorizonFade.w > 0.5)
                {
                    float rowAhead = input.positionWS.z - _HorseHeroPos.z;
                    half hFog = half(smoothstep(_HorseHorizonFade.x, _HorseHorizonFade.y, rowAhead));
                    lit = lerp(lit, half3(_HorseHorizonFogColor.rgb), hFog * 0.85h);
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

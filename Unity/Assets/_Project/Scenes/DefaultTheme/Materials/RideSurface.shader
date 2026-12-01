Shader "Horse/Ride Surface"
{
    Properties
    {
        _Color ("Base Color", Color) = (1, 1, 1, 1)
        _ShadeMin ("Ambient Floor", Range(0, 1)) = 0.42
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        [HDR] _RimColor ("Rim Color", Color) = (0, 0, 0, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.0
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.0
        _SpecStrength ("Specular Strength", Range(0, 1)) = 0.18
        _Smoothness ("Smoothness", Range(1, 64)) = 18.0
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

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EmissionColor;
                half4 _RimColor;
                half _ShadeMin;
                half _RimPower;
                half _RimStrength;
                half _SpecStrength;
                half _Smoothness;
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

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 N = normalize(input.normalWS);
                half3 V = normalize(half3(GetWorldSpaceViewDir(input.positionWS)));

                // Main directional light (cool-warm dungeon key light)
                Light mainLight = GetMainLight();
                half ndotl = saturate(dot(N, half3(mainLight.direction)));
                half shade = _ShadeMin + (1.0h - _ShadeMin) * ndotl;
                half3 lit = _Color.rgb * (shade * half3(mainLight.color));

                // Crisp faceted specular glint on bevelled stone & metallic accents
                half3 H = normalize(half3(mainLight.direction) + V);
                half spec = pow(saturate(dot(N, H)), _Smoothness) * _SpecStrength * ndotl;
                lit += half3(mainLight.color) * spec;

                // Up to 4 realtime per-pixel additional point lights near knight/torches/mimic
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; li++)
                {
                    Light addLight = GetAdditionalLight(li, input.positionWS);
                    half addNdotL = saturate(dot(N, half3(addLight.direction)));
                    half atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                    half3 addRadiance = half3(addLight.color) * atten;
                    lit += _Color.rgb * addRadiance * (addNdotL * 0.85h + 0.15h);
                    half3 addH = normalize(half3(addLight.direction) + V);
                    half addSpec = pow(saturate(dot(N, addH)), _Smoothness) * _SpecStrength * addNdotL;
                    lit += addRadiance * addSpec * 0.75h;
                }
                #endif

                // Fresnel backlit rim highlight (especially crisp on SM_Knight and wall bevels)
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                lit += _RimColor.rgb * (fresnel * _RimStrength);

                // True HDR emission feeds selective URP Bloom (runes, flames, eyes, mouth glow)
                lit += _EmissionColor.rgb;

                // Atmospheric distance fog into the dungeon corridor
                lit = MixFog(lit, input.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

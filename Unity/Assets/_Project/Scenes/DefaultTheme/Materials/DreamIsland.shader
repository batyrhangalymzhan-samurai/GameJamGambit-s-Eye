Shader "Horse/Dream Island"
{
    Properties
    {
        _Color ("Base Color", Color) = (0.18, 0.25, 0.48, 1)
        _ShadowColor ("Cobalt Shadow Color", Color) = (0.06, 0.11, 0.28, 1)
        _RimColor ("Sunlit Golden Rim", Color) = (0.94, 0.78, 0.48, 1)
        _HorizonColor ("Atmospheric Horizon Mist", Color) = (0.86, 0.72, 0.56, 1)
        _RimPower ("Rim Power", Range(1.0, 6.0)) = 2.6
        _RimStrength ("Rim Strength", Range(0.0, 1.5)) = 0.50
        _HazeStrength ("Aerial Perspective", Range(0.0, 1.0)) = 0.52
        _SunDir ("Sun Direction", Vector) = (0.28, 0.52, 0.80, 0)
        _MimicBlend ("Mimic Phase Blend", Range(0, 1)) = 0.0
        _MimicTint ("Mimic Tint", Color) = (0.24, 0.10, 0.32, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+2"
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _ShadowColor;
                half4 _RimColor;
                half4 _HorizonColor;
                half4 _MimicTint;
                float4 _SunDir;
                half _RimPower;
                half _RimStrength;
                half _HazeStrength;
                half _MimicBlend;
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
                half   ao         : TEXCOORD2;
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
                output.ao = saturate(dot(input.color.rgb, half3(0.333h, 0.333h, 0.334h)));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 N = normalize(input.normalWS);
                half3 V = normalize(half3(GetWorldSpaceViewDir(input.positionWS)));
                half3 L = normalize(half3(_SunDir.xyz));

                half ao = pow(saturate(input.ao), 1.25h);
                half ndotv = saturate(dot(N, V));
                // Stronger directional light-vs-shadow value contrast sculpted by Blender baked vertex AO
                half ndotl = saturate(dot(N, L) * 0.65h + 0.35h);
                half3 lit = lerp(_ShadowColor.rgb, _Color.rgb, smoothstep(0.16h, 0.84h, ndotl));
                lit *= lerp(0.42h, 1.04h, ao);

                // Warm sunlit rim on upper contours only
                half rim = pow(1.0h - ndotv, _RimPower) * (0.30h + 0.70h * saturate(N.y * 0.5h + 0.5h)) * ao;
                lit += _RimColor.rgb * (rim * _RimStrength);

                // Aerial perspective haze pushes distant islands softly into the Parrish sky depth
                half dist = half(saturate((length(input.positionWS.xz) - 8.5) / 26.0));
                lit = lerp(lit, _HorizonColor.rgb, dist * _HazeStrength);

                // Mimic phase dusk tint
                lit = lerp(lit, lerp(lit * 0.72h, _MimicTint.rgb, 0.40h), _MimicBlend);

                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

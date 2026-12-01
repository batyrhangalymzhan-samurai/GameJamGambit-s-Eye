Shader "Horse/Ride Light Pool"
{
    Properties
    {
        [HDR] _Color ("Pool Color", Color) = (0.4, 0.9, 0.8, 1)
        _Falloff ("Radial Falloff", Range(0.5, 6.0)) = 2.8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Falloff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half   fogFactor  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float2 centered = input.uv * 2.0 - 1.0;
                half dist = length(centered);
                // Focused sconce hotspot + crisp bounded halo (avoids muddy blobs on floor tiles)
                half outer = pow(saturate(1.0h - dist), _Falloff);
                half core = pow(saturate(1.0h - dist * 1.45h), _Falloff * 1.4h) * 0.55h;
                half3 col = _Color.rgb * ((outer + core) * _Color.a);
                // Attenuate additive glow with fog so distant pools dissolve softly into mist
                col = MixFogColor(col, half3(0.0h, 0.0h, 0.0h), input.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

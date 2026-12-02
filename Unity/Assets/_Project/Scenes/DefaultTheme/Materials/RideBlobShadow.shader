Shader "Horse/Ride Blob Shadow"
{
    Properties
    {
        _Color ("Shadow Color", Color) = (0.03, 0.045, 0.12, 0.62)
        _Falloff ("Softness Falloff", Range(1.2, 6.0)) = 2.6
        _CoreBoost ("Contact Core Darkness", Range(0.0, 1.0)) = 0.45
        _Opacity ("Dynamic Opacity", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Falloff;
                half _CoreBoost;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2  uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = half2(input.uv);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 d = input.uv * 2.0h - 1.0h;
                half r2 = dot(d, d);
                // Dual-lobe shadow: crisp dark contact core right under the pedestal + soft sunlit penumbra
                half penumbra = exp(-r2 * _Falloff) * saturate(1.0h - r2);
                half core = exp(-r2 * (_Falloff * 2.8h)) * _CoreBoost;
                half mask = saturate(penumbra + core);
                return half4(_Color.rgb, mask * _Color.a * _Opacity);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

Shader "Horse/Painterly Cloud"
{
    Properties
    {
        _LitColor ("Sunlit Cloud Color", Color) = (1.0, 0.91, 0.70, 1)
        _MidColor ("Midtone Peach Color", Color) = (0.86, 0.60, 0.49, 1)
        _ShadowColor ("Cobalt Shadow Color", Color) = (0.15, 0.23, 0.50, 1)
        _RimColor ("Golden Rim Color", Color) = (1.0, 0.86, 0.54, 1)
        _Opacity ("Cloud Opacity", Range(0.1, 1.0)) = 0.92
        _Softness ("Edge Softness", Range(0.05, 0.8)) = 0.34
        _SunDir ("Painterly Sun Dir", Vector) = (0.28, 0.52, 0.80, 0)
        _MimicBlend ("Mimic Phase Blend", Range(0, 1)) = 0.0
        _MimicTint ("Mimic Cloud Tint", Color) = (0.28, 0.13, 0.34, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Background+50"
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LitColor;
                half4 _MidColor;
                half4 _ShadowColor;
                half4 _RimColor;
                half4 _MimicTint;
                float4 _SunDir;
                half _Opacity;
                half _Softness;
                half _MimicBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0; // x = height factor (0 bottom..1 top), y = puff fullness
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half2  cloudMeta  : TEXCOORD2;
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
                output.cloudMeta = half2(input.uv);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 N = normalize(input.normalWS);
                half3 V = normalize(half3(GetWorldSpaceViewDir(input.positionWS)));
                half3 L = normalize(half3(_SunDir.xyz));

                half ndotv = saturate(dot(N, V));
                half halfLambert = saturate(dot(N, L) * 0.5h + 0.5h);

                // Blend directional half-Lambert with vertical cumulus height (tops catch golden light, bellies hold Parrish cobalt)
                half heightBias = input.cloudMeta.x;
                half lightFactor = saturate(halfLambert * 0.68h + heightBias * 0.36h);

                // 3-stop painterly Maxfield Parrish cloud ramp: cobalt shadow -> warm rose-peach -> gilded cream-gold
                half3 col = lerp(_ShadowColor.rgb, _MidColor.rgb, smoothstep(0.16h, 0.58h, lightFactor));
                col = lerp(col, _LitColor.rgb, smoothstep(0.50h, 0.90h, lightFactor));

                // Warm backlit golden silver-lining along sunlit silhouettes
                half backlit = saturate(dot(-V, L) * 0.45h + 0.55h);
                half rim = pow(1.0h - ndotv, 2.2h) * (0.35h + 0.65h * lightFactor) * backlit;
                col += _RimColor.rgb * (rim * 0.62h);

                // Mimic phase dusk tint
                col = lerp(col, lerp(col * 0.72h, _MimicTint.rgb, 0.42h), _MimicBlend);

                // Soft painted silhouette edge fade (fluffy painterly edges, zero harsh polygon outlines)
                half edgeFade = smoothstep(0.06h, max(_Softness, 0.48h), ndotv);
                half alpha = _Opacity * edgeFade;

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

Shader "Horse/Painterly Cloud"
{
    Properties
    {
        _LitColor ("Sunlit Cloud Color", Color) = (1.0, 0.90, 0.68, 1)
        _MidColor ("Midtone Peach Color", Color) = (0.76, 0.56, 0.58, 1)
        _ShadowColor ("Cobalt Shadow Color", Color) = (0.11, 0.22, 0.54, 1)
        _RimColor ("Golden Rim Color", Color) = (1.0, 0.86, 0.54, 1)
        _HorizonColor ("Horizon Blend Color", Color) = (0.94, 0.75, 0.50, 1)
        _Opacity ("Cloud Opacity", Range(0.1, 1.0)) = 0.90
        _Softness ("Edge Softness", Range(0.05, 0.8)) = 0.46
        _CloudHeight ("Nominal Mesh Height", Range(1.0, 12.0)) = 5.5
        _SunDir ("Painterly Sun Dir", Vector) = (0.28, 0.52, 0.80, 0)
        _MimicBlend ("Mimic Phase Blend", Range(0, 1)) = 0.0
        _MimicTint ("Mimic Cloud Tint", Color) = (0.26, 0.12, 0.34, 1)
        _FadeAlpha ("Instance Fade", Range(0, 1)) = 1.0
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
                half4 _HorizonColor;
                half4 _MimicTint;
                float4 _SunDir;
                half _Opacity;
                half _Softness;
                half _CloudHeight;
                half _MimicBlend;
                half _FadeAlpha;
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
                half   heightNorm : TEXCOORD2;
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
                // SM_Cloud_01..04 have flat-cut bottom pivot at object-space y = 0!
                output.heightNorm = half(saturate(input.positionOS.y / max(0.5, float(_CloudHeight))));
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
                half upBias = saturate(N.y * 0.5h + 0.5h);

                // Painterly Maxfield Parrish cloud ramp: rich cobalt flat base -> warm peach midtone -> sunlit gold crown
                half lightFactor = saturate(halfLambert * 0.52h + input.heightNorm * 0.32h + upBias * 0.22h);
                half3 col = lerp(_ShadowColor.rgb, _MidColor.rgb, smoothstep(0.18h, 0.56h, lightFactor));
                col = lerp(col, _LitColor.rgb, smoothstep(0.50h, 0.88h, lightFactor));

                // Warm backlit golden silver-lining along sunlit cumulus edges
                half backlit = saturate(dot(-V, L) * 0.45h + 0.55h);
                half rim = pow(1.0h - ndotv, 2.2h) * (0.35h + 0.65h * lightFactor) * backlit;
                col += _RimColor.rgb * (rim * 0.58h);

                // Soft aerial perspective into the golden Parrish horizon for distant clouds
                half distFog = half(saturate((input.positionWS.z - 22.0) / 26.0)) * 0.38h;
                col = lerp(col, _HorizonColor.rgb, distFog);

                // Mimic phase dusk tint
                col = lerp(col, lerp(col * 0.72h, _MimicTint.rgb, 0.42h), _MimicBlend);

                // Soft painted silhouette edge
                half edgeFade = smoothstep(0.05h, max(_Softness, 0.42h), ndotv);
                half alpha = _Opacity * lerp(0.50h, 1.0h, edgeFade) * _FadeAlpha;

                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}

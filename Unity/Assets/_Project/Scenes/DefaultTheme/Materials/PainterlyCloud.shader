Shader "Horse/Painterly Cloud"
{
    Properties
    {
        _LitColor ("Sunlit Cloud Color", Color) = (0.94, 0.85, 0.66, 1)
        _MidColor ("Midtone Periwinkle Color", Color) = (0.56, 0.62, 0.78, 1)
        _ShadowColor ("Cobalt Shadow Color", Color) = (0.14, 0.22, 0.46, 1)
        _RimColor ("Golden Rim Color", Color) = (0.96, 0.86, 0.60, 1)
        _HorizonColor ("Horizon Blend Color", Color) = (0.88, 0.74, 0.54, 1)
        _Opacity ("Edge Softness Weight", Range(0.1, 1.0)) = 0.90
        _Softness ("Edge Feathering", Range(0.05, 0.8)) = 0.46
        _CloudHeight ("Nominal Mesh Height", Range(1.0, 12.0)) = 5.2
        _SunDir ("Painterly Sun Dir", Vector) = (0.28, 0.52, 0.80, 0)
        _MimicBlend ("Mimic Phase Blend", Range(0, 1)) = 0.0
        _MimicTint ("Mimic Cloud Tint", Color) = (0.26, 0.12, 0.34, 1)
        _FadeAlpha ("Horizon Mist Blend", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+5"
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
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half   heightNorm : TEXCOORD2;
                half   ao         : TEXCOORD3;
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
                output.heightNorm = half(saturate(input.positionOS.y / max(0.5, float(_CloudHeight))));
                // Blender SM_Cloud_01..04 bake soft billow-crease AO (0.45..1.0) into vertex RGB
                output.ao = saturate(dot(input.color.rgb, half3(0.333h, 0.333h, 0.334h)));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 N = normalize(input.normalWS);
                half3 V = normalize(half3(GetWorldSpaceViewDir(input.positionWS)));
                half3 L = normalize(half3(_SunDir.xyz));

                half ao = lerp(0.58h, 1.0h, saturate(input.ao));
                half ndotv = saturate(dot(N, V));
                half sunDot = saturate(dot(N, L) * 0.58h + 0.42h);

                // Painterly Parrish cloud shading sculpted by Blender's baked billow-crease AO (zero FBM, zero alpha!)
                half topFactor = saturate(input.heightNorm * 0.56h + saturate(N.y * 0.85h + 0.15h) * 0.44h);
                half lightFactor = saturate((topFactor * 0.58h + sunDot * 0.42h) * lerp(0.68h, 1.04h, ao));

                half3 col = lerp(_ShadowColor.rgb, _MidColor.rgb, smoothstep(0.18h, 0.56h, lightFactor));
                col = lerp(col, _LitColor.rgb, smoothstep(0.50h, 0.84h, lightFactor));
                col *= lerp(0.76h, 1.02h, ao);

                // Soft backlit golden crest rim on sunlit upper edge
                half upperMask = smoothstep(0.38h, 0.82h, topFactor) * smoothstep(0.42h, 0.82h, lightFactor);
                half rim = pow(1.0h - ndotv, 2.0h) * upperMask;
                col += _RimColor.rgb * (rim * 0.40h);

                // Soft atmospheric edge mist & aerial haze in the distance
                half grazingMist = pow(1.0h - ndotv, 2.4h) * (0.30h * (1.0h - upperMask * 0.45h));
                half distFog = half(saturate((input.positionWS.z - 16.0) / 24.0)) * 0.44h;
                col = lerp(col, _HorizonColor.rgb, saturate(grazingMist + distFog));

                // Mimic phase twilight shift
                col = lerp(col, lerp(col * 0.72h, _MimicTint.rgb, 0.42h), _MimicBlend);

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

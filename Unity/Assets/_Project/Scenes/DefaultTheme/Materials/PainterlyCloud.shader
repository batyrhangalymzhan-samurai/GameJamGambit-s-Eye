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
            ZWrite Off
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

            float CloudHash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float CloudNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = CloudHash(i);
                float b = CloudHash(i + float2(1.0, 0.0));
                float c = CloudHash(i + float2(0.0, 1.0));
                float d = CloudHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half CloudBrushFbm(float2 p)
            {
                float s = CloudNoise(p) * 0.62 + CloudNoise(p * 2.13 + float2(5.7, 9.2)) * 0.38;
                return half(s);
            }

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
                half sunDot = saturate(dot(N, L) * 0.5h + 0.5h);

                // Soft painterly brushstroke texture in world space (breaks up uniform CG shading & feathers silhouettes!)
                float2 brushUv = input.positionWS.xz * 0.42 + float2(input.positionWS.y * 0.55, -input.positionWS.x * 0.15);
                half brush = CloudBrushFbm(brushUv);

                // Painterly Maxfield Parrish lighting tailored to our 51-deg camera:
                //   - Sunlit upper crown (high heightNorm + upward/sun-facing normal) = warm golden light!
                //   - Lower belly & shadow flank (low heightNorm / downward or camera-near slopes) = cool bluish shadow!
                //   - Clean luminous blue-periwinkle midtone transition (NO muddy beige!)
                half topFactor = saturate(input.heightNorm * 0.58h + saturate(N.y * 0.85h + 0.15h) * 0.42h);
                half lightFactor = saturate(topFactor * 0.60h + sunDot * 0.40h + (brush - 0.5h) * 0.16h);

                half3 col = lerp(_ShadowColor.rgb, _MidColor.rgb, smoothstep(0.22h, 0.58h, lightFactor));
                col = lerp(col, _LitColor.rgb, smoothstep(0.52h, 0.82h, lightFactor));

                // Warm golden sunlit crest rim strictly on the upper sunlit crown (keeps cool bluish undersides pure!)
                half upperMask = smoothstep(0.38h, 0.82h, topFactor) * smoothstep(0.42h, 0.82h, lightFactor);
                half rim = pow(1.0h - ndotv, 1.85h) * upperMask;
                col += _RimColor.rgb * (rim * 0.52h);

                // Gentle cool-gold atmospheric perspective for far horizon clouds (kept light so zero beige wash!)
                half distFog = half(saturate((input.positionWS.z - 22.0) / 30.0)) * 0.22h;
                col = lerp(col, _HorizonColor.rgb, distFog);

                // Mimic phase dusk tint
                col = lerp(col, lerp(col * 0.72h, _MimicTint.rgb, 0.42h), _MimicBlend);

                // Soft feathered/blurred painted silhouette edge (fades smoothly to 0.0 at grazing angles + soft base mist!)
                half edgeN = ndotv + (brush - 0.5h) * 0.22h;
                half edgeSoft = smoothstep(0.10h, max(_Softness, 0.68h), edgeN);
                half baseSoft = smoothstep(0.01h, 0.18h, input.heightNorm);
                half alpha = _Opacity * pow(edgeSoft, 1.30h) * lerp(0.55h, 1.0h, baseSoft) * _FadeAlpha;

                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}

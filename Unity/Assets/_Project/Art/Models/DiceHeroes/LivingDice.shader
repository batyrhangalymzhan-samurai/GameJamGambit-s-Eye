// URP (Unity 6). Body material of the dice: slow lava or slow resin, toon light.
Shader "DiceHeroes/LivingDice"
{
    Properties
    {
        [Enum(Lava, 0, Liquid, 1, Crust, 2)] _Kind ("Kind", Float) = 0
        _C0 ("Crust dark / liquid 1", Color) = (0.373, 0.047, 0.059, 1)
        _C1 ("Crust light / liquid 2", Color) = (0.639, 0.102, 0.102, 1)
        _M0 ("Melt dull / liquid 3", Color) = (0.710, 0.078, 0.039, 1)
        _M1 ("Melt / liquid 4", Color) = (0.933, 0.267, 0.063, 1)
        _M2 ("Melt hot / stars", Color) = (1, 0.541, 0.110, 1)
        _M3 ("Melt hottest", Color) = (1, 0.788, 0.353, 1)
        _Size ("Pattern size", Float) = 0.9
        _Width ("Crack width", Range(0, 2)) = 1
        _Currents ("Bright currents (liquid)", Range(0, 1)) = 0.5
        _Stars ("Stars (liquid)", Range(0, 1)) = 0
        _Speed ("Speed, calm is 0.075", Range(0, 0.5)) = 0.075
        _Seed ("Seed", Float) = 1.5
        _Spec ("Highlight", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "LivingDice.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _C0, _C1, _M0, _M1, _M2, _M3;
            float _Kind, _Size, _Width, _Currents, _Stars, _Speed, _Seed, _Spec;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
                float fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // relief of the crust without a normal map (Mikkelsen)
            float3 Relief(float3 p, float3 n, float h)
            {
                float3 px = ddx(p), py = ddy(p);
                float3 r1 = cross(py, n), r2 = cross(n, px);
                float det = dot(px, r1);
                float3 g = (det < 0 ? -1.0 : 1.0) * (ddx(h) * r1 + ddy(h) * r2);
                return normalize(abs(det) * n - 0.09 * g + 1e-9 * n);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionOS = v.positionOS.xyz;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalOS = v.normalOS;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalOS);
                float3 eyeWS = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 p = i.positionOS + float3(3.7, 1.3, 2.1) * _Seed;
                float3 color, glow = 0;
                float melt = 0, height = 0;
                if (_Kind < 0.5)
                    LD_Lava(p, _Time.y, _Speed, _Size, _Width, _C0.rgb, _C1.rgb, _M0.rgb, _M1.rgb, _M2.rgb, _M3.rgb, color, glow, melt, height);
                else if (_Kind < 1.5)
                    LD_Liquid(p, normalize(TransformWorldToObjectDir(eyeWS)), _Time.y, _Speed, _Size, _Currents, _Stars,
                              _C0.rgb, _C1.rgb, _M0.rgb, _M1.rgb, _M2.rgb, color, glow);
                else
                    LD_Crust(p, _Size, _C0.rgb, _C1.rgb, color, height);
                n = TransformObjectToWorldNormal(Relief(i.positionOS, n, height));

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float lit = saturate(dot(n, light.direction)) * light.shadowAttenuation;
                // the same light steps as in the Blender files
                float toon = lit > 0.75 ? 1.10 : lit > 0.50 ? 0.95 : lit > 0.25 ? 0.72 : lit > 0.05 ? 0.48 : 0.34;
                float3 h = normalize(light.direction + eyeWS);
                float spec = step(0.985, dot(n, h)) * _Spec * light.shadowAttenuation;
                float3 result = color * (toon * light.color + 0.25 * max(SampleSH(n), 0.0));
                result = _Kind < 0.5 ? lerp(result, glow, melt) : result + glow;
                result += spec;
                return half4(MixFog(result, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 l = normalize(_LightPosition - p);
            #else
                float3 l = _LightDirection;
            #endif
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, n, l));
            #if UNITY_REVERSED_Z
                c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
            #else
                c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return c;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing

            float4 NormalsVert(Attributes v, out float3 normalWS : TEXCOORD0) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                normalWS = TransformObjectToWorldNormal(v.normalOS);
                return TransformObjectToHClip(v.positionOS.xyz);
            }

            half4 NormalsFrag(float4 p : SV_POSITION, float3 normalWS : TEXCOORD0) : SV_Target { return half4(normalize(normalWS), 0); }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            float4 DepthVert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.positionOS.xyz);
            }

            half4 DepthFrag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}

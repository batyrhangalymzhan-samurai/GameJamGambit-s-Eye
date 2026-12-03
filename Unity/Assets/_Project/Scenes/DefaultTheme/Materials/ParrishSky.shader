Shader "Horse/Parrish Sky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.03, 0.11, 0.42, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.09, 0.30, 0.72, 1)
        _HorizonGlowColor ("Horizon Glow Color", Color) = (1.0, 0.74, 0.32, 1)
        _SunCoreColor ("Sun Core Color", Color) = (1.0, 0.94, 0.72, 1)
        _AbyssSkyColor ("Abyss Sky Color", Color) = (0.04, 0.10, 0.30, 1)
        _MimicTintColor ("Mimic Tint Color", Color) = (0.18, 0.06, 0.24, 1)
        _CloudLitColor ("Sky Cloud Lit", Color) = (1.0, 0.89, 0.66, 1)
        _CloudShadowColor ("Sky Cloud Shadow", Color) = (0.12, 0.22, 0.54, 1)
        _HorizonHeight ("Horizon Height", Range(0.2, 0.9)) = 0.54
        _HorizonBandWidth ("Horizon Band Width", Range(0.08, 0.5)) = 0.19
        _SunPos ("Sun Screen Pos", Vector) = (0.58, 0.57, 0.34, 0.45)
        _DriftParams ("Drift & Parallax", Vector) = (0, 0, 0, 0.012)
        _MimicBlend ("Mimic Phase Blend", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+100"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonGlowColor;
                half4 _SunCoreColor;
                half4 _AbyssSkyColor;
                half4 _MimicTintColor;
                half4 _CloudLitColor;
                half4 _CloudShadowColor;
                half _HorizonHeight;
                half _HorizonBandWidth;
                float4 _SunPos;      // xy = sun UV, z = radius, w = aspect
                float4 _DriftParams; // x = cloud drift time, y = scroll parallax, z = yaw parallax, w = grain
                half _MimicBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            // Ultra-lightweight smooth painterly wave (pure trig, zero multi-octave FBM loops -> ~10x faster on mobile GPUs!)
            half SoftPainterlyWave(float2 p)
            {
                float w1 = sin(p.x * 1.9 + sin(p.y * 1.4)) * cos(p.y * 1.7 - p.x * 0.6);
                float w2 = sin(p.x * 3.7 - p.y * 2.3 + 1.4) * 0.45;
                return half(saturate((w1 + w2) * 0.36 + 0.5));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float aspect = max(0.35, _SunPos.w);
                float drift = _DriftParams.x;
                float scrollP = _DriftParams.y;
                float yawP = _DriftParams.z;

                // Gentle arched horizon below the deep Parrish cobalt upper sky
                float horizArc = (uv.x - 0.5) * (uv.x - 0.5) * 0.09;
                float hLine = _HorizonHeight - horizArc;

                // 1. Classic Maxfield Parrish vertical gradient with deeper cobalt surround so board & knight pop
                half3 ceruleanBridge = lerp(_MidSkyColor.rgb, half3(0.11h, 0.32h, 0.68h), 0.45h);
                half3 sky;
                if (uv.y >= hLine)
                {
                    float upperT = saturate((uv.y - hLine) / max(0.08, 0.83 - hLine));
                    half3 warmToCerulean = lerp(_HorizonGlowColor.rgb, ceruleanBridge, half(smoothstep(0.0, 0.34, upperT)));
                    half3 ceruleanToMid = lerp(warmToCerulean, _MidSkyColor.rgb, half(smoothstep(0.24, 0.62, upperT)));
                    sky = lerp(ceruleanToMid, _ZenithColor.rgb, half(smoothstep(0.52, 0.96, upperT)));
                }
                else
                {
                    float lowerT = saturate((hLine - uv.y) / max(0.08, hLine));
                    half3 warmToCerulean = lerp(_HorizonGlowColor.rgb, ceruleanBridge * 0.62h, half(smoothstep(0.0, 0.28, lowerT)));
                    sky = lerp(warmToCerulean, _AbyssSkyColor.rgb, half(smoothstep(0.20, 0.82, lowerT)));
                }

                // 2. Warm gilded sunset horizon glow & controlled off-center sun aureole
                float bandDist = abs(uv.y - hLine) / max(0.05, _HorizonBandWidth);
                half bandGlow = half(exp(-bandDist * bandDist * 2.5));
                sky = lerp(sky, _HorizonGlowColor.rgb, bandGlow * 0.44h);

                float2 sunDelta = uv - _SunPos.xy;
                sunDelta.x *= aspect;
                float sunDist = length(sunDelta) / max(0.08, _SunPos.z);
                half sunHalo = half(exp(-sunDist * sunDist * 2.9));
                half sunCore = half(exp(-sunDist * sunDist * 14.0));
                sky += _HorizonGlowColor.rgb * (sunHalo * 0.26h);
                sky += _SunCoreColor.rgb * (sunCore * 0.34h);

                // 3. Soft drifting high-altitude cirrus & horizon mist ridge (cheap analytical waves, zero heavy FBM!)
                float2 cirrusUv = float2((uv.x + yawP * 0.14) * 3.4 + drift * 0.16, (uv.y - hLine) * 6.2);
                half cirrus = SoftPainterlyWave(cirrusUv);
                half cirrusMask = smoothstep(0.54h, 0.84h, cirrus) *
                                  half(smoothstep(hLine + 0.03, hLine + 0.15, uv.y) * smoothstep(0.86, 0.66, uv.y));
                half3 cirrusCol = lerp(_MidSkyColor.rgb * 1.32h, _CloudLitColor.rgb, saturate(bandGlow * 0.72h + sunHalo * 0.60h));
                sky = lerp(sky, cirrusCol, cirrusMask * 0.28h);

                // Subtle scrolling twilight mist bands far below the board so downward sky subtly breathes too
                float2 lowUv = float2((uv.x + yawP * 0.20) * 2.8 - drift * 0.14, uv.y * 3.8 + scrollP * 0.18);
                half lowWave = SoftPainterlyWave(lowUv);
                half lowMask = smoothstep(0.50h, 0.82h, lowWave) * half(smoothstep(hLine - 0.08, 0.12, uv.y));
                half3 lowCloudCol = lerp(_AbyssSkyColor.rgb * 1.24h, _CloudShadowColor.rgb * 1.12h + _HorizonGlowColor.rgb * 0.08h, lowWave);
                sky = lerp(sky, lowCloudCol, lowMask * 0.24h);

                // Gentle figure-ground darkening behind & flanking the board (active in Light mode without post-processing too!)
                half boardZone = half(smoothstep(hLine + 0.14, 0.12, uv.y));
                sky *= lerp(1.0h, 0.78h, boardZone);

                // 4. Surreal twilight dusk shift during Mimic phase
                half3 mimicSky = lerp(sky * 0.74h, _MimicTintColor.rgb, 0.40h) + _HorizonGlowColor.rgb * (sunCore * 0.24h);
                sky = lerp(sky, mimicSky, _MimicBlend);

                return half4(max(half3(0.0h, 0.0h, 0.0h), sky), 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

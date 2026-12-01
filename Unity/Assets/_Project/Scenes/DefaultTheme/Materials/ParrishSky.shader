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
            "Queue" = "Background+10"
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

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float PainterlyFbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.54;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 3; i++)
                {
                    sum += ValueNoise(p) * amp;
                    p = mul(rot, p) * 2.05 + float2(11.3, 7.1);
                    amp *= 0.48;
                }
                return sum;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float aspect = max(0.35, _SunPos.w);
                float drift = _DriftParams.x;
                float scrollP = _DriftParams.y;
                float yawP = _DriftParams.z;
                half grainAmt = half(_DriftParams.w);

                // Gentle arched horizon below the deep Parrish cobalt upper sky
                float horizArc = (uv.x - 0.5) * (uv.x - 0.5) * 0.09;
                float hLine = _HorizonHeight - horizArc;

                // 1. Classic Maxfield Parrish vertical gradient with luminous cerulean bridge (avoids muddy purple!):
                //    Upper viewport (below HUD): rich luminous cobalt-ultramarine -> electric cerulean -> warm gilded horizon
                //    Lower sky beneath board: velvety deep cobalt-indigo twilight
                half3 ceruleanBridge = half3(0.16h, 0.46h, 0.84h);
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
                    half3 warmToCerulean = lerp(_HorizonGlowColor.rgb, ceruleanBridge * 0.78h, half(smoothstep(0.0, 0.30, lowerT)));
                    sky = lerp(warmToCerulean, _AbyssSkyColor.rgb, half(smoothstep(0.24, 0.86, lowerT)));
                }

                // 2. Warm gilded sunset horizon glow & soft off-center sun aureole (tight enough to preserve deep cobalt above!)
                float bandDist = abs(uv.y - hLine) / max(0.05, _HorizonBandWidth);
                half bandGlow = half(exp(-bandDist * bandDist * 2.4));
                sky = lerp(sky, _HorizonGlowColor.rgb, bandGlow * 0.58h);

                float2 sunDelta = uv - _SunPos.xy;
                sunDelta.x *= aspect;
                float sunDist = length(sunDelta) / max(0.08, _SunPos.z);
                half sunHalo = half(exp(-sunDist * sunDist * 2.8));
                half sunCore = half(exp(-sunDist * sunDist * 14.0));
                sky += _HorizonGlowColor.rgb * (sunHalo * 0.38h);
                sky += _SunCoreColor.rgb * (sunCore * 0.52h);

                // 3. Delicate sunlit high-altitude cirrus brushstrokes drifting across the deep cobalt upper sky
                float2 cirrusUv = float2((uv.x + yawP * 0.14) * 3.0 + drift * 0.032, (uv.y - hLine) * 7.0);
                float cWarp = PainterlyFbm(cirrusUv * 0.72 + float2(drift * 0.015, 0.0));
                float cirrus = PainterlyFbm(cirrusUv + float2(cWarp * 0.75, -cWarp * 0.25));
                half cirrusMask = half(smoothstep(0.56, 0.84, cirrus) *
                                       smoothstep(hLine + 0.04, hLine + 0.16, uv.y) *
                                       smoothstep(0.86, 0.68, uv.y));
                half3 cirrusCol = lerp(_MidSkyColor.rgb * 1.45h, _CloudLitColor.rgb, saturate(bandGlow * 0.75h + sunHalo * 0.65h));
                sky = lerp(sky, cirrusCol, cirrusMask * 0.42h);

                // 4. Soft distant Maxfield Parrish cumulus cloud silhouettes along the golden horizon
                float2 ridgeUv = float2((uv.x + yawP * 0.22) * 3.6 + drift * 0.042, uv.y * 4.4);
                float billow = PainterlyFbm(ridgeUv);
                float ridgeTop = hLine + 0.07 + (billow - 0.48) * 0.17;
                float ridgeBottom = hLine - 0.13 + (billow - 0.50) * 0.07;
                half inRidge = half(smoothstep(ridgeTop + 0.032, ridgeTop - 0.025, uv.y) *
                                    smoothstep(ridgeBottom - 0.05, ridgeBottom + 0.06, uv.y));
                half ridgeLit = saturate(half((uv.y - ridgeBottom) / max(0.05, ridgeTop - ridgeBottom)) * 1.12h + sunHalo * 0.42h);
                half3 ridgeCol = lerp(_CloudShadowColor.rgb, _CloudLitColor.rgb, smoothstep(0.22h, 0.86h, ridgeLit));
                half crestRim = half(exp(-pow((uv.y - ridgeTop) / 0.020, 2.0))) * inRidge;
                ridgeCol += _SunCoreColor.rgb * (crestRim * (0.34h + sunHalo * 0.35h));
                sky = lerp(sky, ridgeCol, inRidge * 0.64h);

                // 5. Subtle dreamy twilight clouds far below the horizon (keeps lower sky rich indigo-cobalt!)
                float2 lowUv = float2((uv.x + yawP * 0.25) * 2.6 - drift * 0.05, uv.y * 3.6 + scrollP * 0.045);
                float lowNoise = PainterlyFbm(lowUv);
                half lowMask = half(smoothstep(0.52, 0.84, lowNoise) * smoothstep(hLine - 0.08, 0.10, uv.y));
                half3 lowCloudCol = lerp(_AbyssSkyColor.rgb * 1.35h, _CloudShadowColor.rgb * 1.25h + _HorizonGlowColor.rgb * 0.14h, half(lowNoise));
                sky = lerp(sky, lowCloudCol, lowMask * 0.36h);

                // 6. Surreal twilight dusk shift during Mimic phase
                half3 mimicSky = lerp(sky * 0.74h, _MimicTintColor.rgb, 0.40h) + _HorizonGlowColor.rgb * (sunCore * 0.24h);
                sky = lerp(sky, mimicSky, _MimicBlend);

                // 7. Fine painterly grain / anti-banding dither
                half dither = half(Hash21(input.positionCS.xy) - 0.5) * grainAmt;
                sky = max(half3(0.0h, 0.0h, 0.0h), sky + dither);

                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

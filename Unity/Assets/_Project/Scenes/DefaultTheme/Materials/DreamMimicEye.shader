Shader "Horse/Dream Mimic Eye"
{
    Properties
    {
        _IrisOuterColor ("Iris Outer Amber", Color) = (0.72, 0.28, 0.04, 1)
        _IrisMidColor ("Iris Mid Amber", Color) = (0.95, 0.56, 0.10, 1)
        _IrisInnerColor ("Iris Inner Gold", Color) = (1.0, 0.84, 0.32, 1)
        _LimbalColor ("Limbal Ring Color", Color) = (0.14, 0.04, 0.08, 1)
        _GoldRimColor ("Socket Gold Color", Color) = (1.0, 0.74, 0.22, 1)
        _EyeParams ("Contract, GazeX, GazeZ, DrainFlash", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _HorseHeroPos;
            float4 _HorseHorizonFade;
            float4 _HorseHorizonFogColor;

            CBUFFER_START(UnityPerMaterial)
                half4 _IrisOuterColor;
                half4 _IrisMidColor;
                half4 _IrisInnerColor;
                half4 _LimbalColor;
                half4 _GoldRimColor;
                float4 _EyeParams; // x = pupilContract (0..1), y = gazeX (-1..1), z = gazeZ (-1..1), w = drainFlash (0..1)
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
                float3 positionOS : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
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
                output.positionOS = input.positionOS.xyz;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 N = normalize(input.normalWS);
                half3 V = normalize(half3(GetWorldSpaceViewDir(input.positionWS)));
                Light mainLight = GetMainLight();
                half3 L = half3(mainLight.direction);
                half3 lightCol = half3(mainLight.color);
                half ndotl = saturate(dot(N, L));
                half ndotv = saturate(dot(N, V));
                half3 H = normalize(L + V);
                half ndoth = saturate(dot(N, H));

                // SM_Tile_Mimic_Dream_Eyelid eye center in baked Unity object space: (0, y, +0.025)
                float2 p = input.positionOS.xz - float2(0.0, 0.025);
                float irisDist = length(p / float2(0.246, 0.220));

                half3 lit;
                if (irisDist > 1.04)
                {
                    // Outer golden socket rim (M_Knight_Accent outside the domed iris): warm 24k gold
                    half3 gold = _GoldRimColor.rgb;
                    half shade = 0.42h + 0.58h * ndotl;
                    half spec = pow(ndoth, 48.0h) * 0.95h * (0.35h + 0.65h * ndotl);
                    half fres = pow(1.0h - ndotv, 3.0h);
                    lit = gold * (lightCol * shade * 0.65h + half3(0.45h, 0.34h, 0.16h))
                        + gold * lightCol * spec
                        + half3(1.0h, 0.84h, 0.42h) * (fres * 0.42h);
                }
                else
                {
                    // Domed amber iris + dynamic contracting vertical cat-slit pupil locked onto the knight!
                    float contract = saturate(_EyeParams.x);
                    float2 gazeDir = float2(_EyeParams.y, _EyeParams.z);
                    float gazeLen = length(gazeDir);
                    if (gazeLen > 1.0) gazeDir /= gazeLen;
                    float flash = saturate(_EyeParams.w);

                    // Shift pupil & inner iris toward the knight's direction
                    float2 pupilOffset = gazeDir * (0.044 + 0.016 * contract);
                    float2 q = p - pupilOffset;

                    // Vertical predatory slit: wide almond at rest -> razor-narrow jet-black vertical slit on "ПРОЧИТАН!"
                    float slitW = lerp(0.058, 0.017, contract);
                    float slitH = lerp(0.132, 0.172, contract);
                    float ny = clamp(q.y / slitH, -1.0, 1.0);
                    float halfW = slitW * sqrt(max(0.0, 1.0 - ny * ny)) * (1.0 - 0.32 * ny * ny);
                    float dX = abs(q.x) - halfW;
                    float dY = (abs(q.y) - slitH) * 0.65;
                    float slitDist = max(dX, dY);
                    half inPupil = half(smoothstep(0.008, -0.003, slitDist));

                    // Radial bronze-amber iris fibres that subtly tighten as the pupil contracts
                    float radialR = saturate(length(q / float2(0.225, 0.205)));
                    float angle = atan2(q.y, q.x);
                    half fibreWave = half(0.5 + 0.5 * sin(angle * 18.0 + contract * 2.2) * 0.65
                                              + 0.35 * sin(angle * 31.0 - radialR * 7.0));
                    half fibres = pow(saturate(fibreWave), 1.8h) * smoothstep(0.15h, 0.82h, half(radialR));

                    // Luminous amber iris gradient + dark espresso limbal ring
                    half3 irisCol = lerp(_IrisInnerColor.rgb, _IrisMidColor.rgb, smoothstep(0.12h, 0.56h, half(radialR)));
                    irisCol = lerp(irisCol, _IrisOuterColor.rgb, smoothstep(0.54h, 0.90h, half(radialR)));
                    irisCol = lerp(irisCol, _IrisOuterColor.rgb * 0.52h, fibres * 0.42h);
                    half limbal = half(smoothstep(0.84, 1.01, irisDist));
                    irisCol = lerp(irisCol, _LimbalColor.rgb, limbal * 0.94h);

                    // Golden inner energy ring hugging the narrowed slit (stays saturated jewel-amber without clipping white!)
                    half slitHalo = half(exp(-max(0.0, slitDist) * lerp(20.0, 30.0, contract))) * (1.0h - inPupil);
                    half drainRing = half(exp(-pow((irisDist - (0.76 - flash * 0.40)) * 5.6, 2.0))) * half(flash);
                    half3 irisLit = irisCol * (0.56h + 0.44h * ndotl) * lightCol
                                  + irisCol * half(0.32 + 0.18 * contract + 0.30 * flash)
                                  + _IrisInnerColor.rgb * (slitHalo * half(0.30 + 0.38 * contract + 0.36 * flash))
                                  + half3(1.0h, 0.72h, 0.16h) * (drainRing * 0.52h);

                    // Jet-black obsidian velvet pupil (high contrast against glowing amber iris!)
                    half3 pupilCol = half3(0.004h, 0.003h, 0.008h);
                    lit = lerp(irisLit, pupilCol, inPupil);

                    // Wet glossy glass corneal sheen (kept crisp without fogging over the black slit!)
                    half corneaSpec = pow(ndoth, 128.0h) * 1.15h * (0.40h + 0.60h * ndotl) * (1.0h - inPupil * 0.75h);
                    half corneaFresnel = pow(1.0h - ndotv, 4.2h) * 0.30h;
                    lit += half3(1.0h, 0.96h, 0.84h) * (corneaSpec + corneaFresnel);
                }

                // Seamless Dream horizon dissolve
                if (_HorseHorizonFade.w > 0.5)
                {
                    float rowAhead = input.positionWS.z - _HorseHeroPos.z;
                    half hFog = half(smoothstep(_HorseHorizonFade.x, _HorseHorizonFade.y, rowAhead));
                    lit = lerp(lit, half3(_HorseHorizonFogColor.rgb), hFog * 0.85h);
                }
                else
                {
                    lit = MixFog(lit, input.fogFactor);
                }

                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

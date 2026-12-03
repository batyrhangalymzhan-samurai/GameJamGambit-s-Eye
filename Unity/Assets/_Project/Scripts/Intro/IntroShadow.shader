Shader "Horse/Intro/Key projection"
{
    Properties
    {
        _Mask ("Key silhouette", 2D) = "black" {}
        _Projection ("Ray slope and centre", Vector) = (0,0,0,0)
        _Extinction ("Tile fade", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Projection;
        half _Extinction;
        CBUFFER_END
        float2 Project(float3 world)
        {
            return (world.xz - world.y * _Projection.xy - _Projection.zw) * .5 + .5;
        }
        ENDHLSL
        Pass
        {
            Name "Silhouette"
            Tags { "LightMode"="IntroMask" }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex maskVert
            #pragma fragment maskFrag
            float4 maskVert(float4 pos : POSITION) : SV_POSITION
            {
                float2 clip = Project(TransformObjectToWorld(pos.xyz)) * 2 - 1;
                #if UNITY_UV_STARTS_AT_TOP
                clip.y = -clip.y;
                #endif
                return float4(clip, .5, 1);
            }
            half4 maskFrag() : SV_Target { return 1; }
            ENDHLSL
        }
        Pass
        {
            Name "Receiver"
            Tags { "LightMode"="UniversalForward" }
            Offset -1,-1
            ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex receiverVert
            #pragma fragment receiverFrag
            TEXTURE2D(_Mask);
            SAMPLER(sampler_Mask);
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V receiverVert(float4 pos : POSITION)
            {
                V o;
                float3 world = TransformObjectToWorld(pos.xyz);
                o.pos = TransformWorldToHClip(world);
                o.uv = Project(world);
                return o;
            }
            half4 receiverFrag(V i) : SV_Target
            {
                half shadow = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv).r;
                return half4(0,0,0, lerp(shadow * .54h, 1, _Extinction));
            }
            ENDHLSL
        }
    }
}

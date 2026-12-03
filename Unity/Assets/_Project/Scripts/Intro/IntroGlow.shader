Shader "Horse/Intro/Drawn light"
{
    Properties { _Ribbon ("Feather ribbon edges", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Ribbon;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; half4 color : COLOR; float edge : TEXCOORD0; };
            V vert(float4 pos : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                V o; o.pos = TransformObjectToHClip(pos.xyz); o.color = color; o.edge = uv.y; return o;
            }
            half4 frag(V i) : SV_Target
            {
                float axis = abs(2*i.edge - 1);
                half core = 1-smoothstep(.05,.32,axis);
                half glow = (1-smoothstep(.12,1,axis))*.40;
                return half4(lerp(i.color.rgb,half3(1,.94,.73),core*.6),
                    i.color.a*lerp(1,saturate(core+glow),_Ribbon));
            }
            ENDHLSL
        }
    }
}

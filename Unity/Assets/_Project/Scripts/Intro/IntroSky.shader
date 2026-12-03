Shader "Horse/Intro/Evening sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (.08,.05,.20,1)
        _Horizon ("Horizon", Color) = (.84,.48,.38,1)
        _Day ("Daylight", Range(0,1)) = 1
        _Aspect ("Frame aspect", Float) = .5625
        _Sun ("Sun in frame", Vector) = (.72,.65,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Zenith, _Horizon;
            float4 _Sun;
            float _Day, _Aspect;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float4 pos : POSITION, float2 uv : TEXCOORD0)
            {
                V o; o.pos = TransformObjectToHClip(pos.xyz); o.uv = uv; return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 uv = i.uv;
                float horizon = .535 + .016 * cos(uv.x * 2.8);
                float y = uv.y - horizon;
                half3 indigo = _Zenith.rgb;
                half3 blue = half3(.075,.10,.245);
                half3 sky = lerp(blue, indigo, smoothstep(.03,.39,abs(y)));
                sky = lerp(sky, _Horizon.rgb, exp(-abs(y)*9.5));
                float2 d = (uv - _Sun.xy) * float2(_Aspect,1);
                float radius = length(d);
                sky += _Sun.z * (half3(.45,.22,.095)*exp(-radius*10)
                    + half3(.90,.67,.40)*(1-smoothstep(.028,.030,radius)));
                // Sparse pinpricks, fixed to the distant sky as the lens pans.
                float2 skyUV = (uv + clamp(_Sun.xy,-2,2)*-.12) * float2(_Aspect,1) * 51;
                float2 cell = floor(skyUV);
                float hash = frac(sin(dot(cell,float2(12.9898,78.233)))*43758.545);
                float star = (1-smoothstep(.015,.070,length(frac(skyUV)-float2(hash,frac(hash*37.4)))))
                    * step(.91,hash) * smoothstep(.04,.29,y);
                sky += star * half3(.64,.58,.51);
                return half4(sky * _Day, 1);
            }
            ENDHLSL
        }
    }
}

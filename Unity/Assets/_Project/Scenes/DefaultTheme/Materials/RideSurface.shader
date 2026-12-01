Shader "Horse/Ride Surface"
{
    Properties
    {
        _Color ("Surface Color", Color) = (1, 1, 1, 1)
        _ShadeMin ("Ambient Floor", Range(0, 1)) = 0.62
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "Always" }
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            half _ShadeMin;

            struct MeshInput
            {
                float4 position : POSITION;
                half3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOutput
            {
                float4 position : SV_POSITION;
                half shade : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            VertexOutput Vert(MeshInput input)
            {
                VertexOutput output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.position = UnityObjectToClipPos(input.position);
                half3 normal = UnityObjectToWorldNormal(input.normal);
                half ndotl = saturate(dot(normal, normalize(half3(-0.34h, 0.86h, -0.38h))));
                output.shade = _ShadeMin + (1.0h - _ShadeMin) * ndotl;
                return output;
            }

            fixed4 Frag(VertexOutput input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return fixed4(_Color.rgb * input.shade, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}

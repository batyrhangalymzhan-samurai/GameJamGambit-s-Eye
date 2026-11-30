Shader "Horse/Ride Surface"
{
    Properties
    {
        _Color ("Surface Color", Color) = (1, 1, 1, 1)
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
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct MeshInput
            {
                float4 position : POSITION;
                half3 normal : NORMAL;
            };

            struct VertexOutput
            {
                float4 position : SV_POSITION;
                half shade : TEXCOORD0;
            };

            VertexOutput Vert(MeshInput input)
            {
                VertexOutput output;
                output.position = UnityObjectToClipPos(input.position);
                half3 normal = UnityObjectToWorldNormal(input.normal);
                output.shade = 0.78h + 0.22h * saturate(dot(normal, half3(-0.30h, 0.88h, -0.36h)));
                return output;
            }

            fixed4 Frag(VertexOutput input) : SV_Target
            {
                return fixed4(_Color.rgb * input.shade, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}

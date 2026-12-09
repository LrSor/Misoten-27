Shader "Sawada/Cordex/ScreenShareCube"
{
    Properties { _Color ("Color", Color) = (1, 0.48, 0.12, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct VERTEX_INPUT { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct VERTEX_OUTPUT { float4 vertex : SV_POSITION; float shade : TEXCOORD0; };
            fixed4 _Color;
            VERTEX_OUTPUT Vert(VERTEX_INPUT input)
            {
                VERTEX_OUTPUT output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.shade = 0.4 + 0.6 * saturate(dot(normalize(UnityObjectToWorldNormal(input.normal)), normalize(float3(-0.4, 0.8, -0.6))));
                return output;
            }
            fixed4 Frag(VERTEX_OUTPUT input) : SV_Target { return fixed4(_Color.rgb * input.shade, 1); }
            ENDCG
        }
    }
}

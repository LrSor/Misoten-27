Shader "Hidden/Sawada/UnearnedStar"
{
    Properties
    {
        _MainTex ("Star", 2D) = "white" {}
        // #737373
        _Color ("Color", Color) = (0.4509804, 0.4509804, 0.4509804, 1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half4 _Color;

            half4 frag(v2f_img input) : SV_Target
            {
                return half4(_Color.rgb, tex2D(_MainTex, input.uv).a);
            }
            ENDCG
        }
    }
}

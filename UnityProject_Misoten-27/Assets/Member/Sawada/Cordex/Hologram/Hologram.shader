Shader "Sawada/Hologram"
{
    Properties
    {
        _Tint ("Surface", Color) = (0.08,0.72,1,0.32)
        _Edge ("Edge", Color) = (0.9,1,1,0.94)
        _Width ("Edge width (pixels)", Range(0,5)) = 1.4
        _Scan ("Scan strength", Range(0,1)) = 0.22
        [Toggle] _Shard ("Triangle particle", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Edge;
                float _Width, _Scan, _Shard;
            CBUFFER_END

            struct VARYINGS
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float height : TEXCOORD1;
                half4 color : COLOR;
            };

            VARYINGS Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                VARYINGS output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = uv;
                output.height = positionOS.y;
                output.color = color;
                return output;
            }

            half4 Frag(VARYINGS input, bool frontFlag : SV_IsFrontFace) : SV_Target
            {
                float2 uv = input.uv;
                if (_Shard > 0.5)
                {
                    float d = min(uv.y - 0.1, 0.45 - uv.y * 0.5 - abs(uv.x - 0.5));
                    half4 shard = _Tint * input.color;
                    shard.a *= saturate(d / max(fwidth(d), 0.0001) + 0.5);
                    return shard;
                }

                // Each face of Unity's cube spans the full UV square.
                float2 distancePx = min(uv, 1 - uv) / max(fwidth(uv), 0.00001);
                float edge = min(distancePx.x, distancePx.y);
                float edgeMask = 1 - smoothstep(_Width - 0.5, _Width + 0.5, edge);
                float glow = exp2(-edge * 0.24);
                float y = input.height + 0.5;
                float bands = 0.5 + 0.5 * sin(y * 420 - _Time.y * 4);
                float sweep = saturate(1 - abs(frac(y * 0.62 - _Time.y * 0.23) - 0.5) * 15);
                half4 surface = _Tint;
                surface.a *= 0.62 + y * 0.55 + _Scan * (bands + sweep * 3);
                surface.rgb += _Scan * sweep * 0.45;
                half4 result = lerp(surface, _Edge, saturate(edgeMask + glow * 0.32));
                result.a *= frontFlag ? 1 : 0.24;
                return result;
            }
            ENDHLSL
        }
    }
}

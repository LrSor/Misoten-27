Shader "Sawada/ModelHologram"
{
    Properties
    {
        [MainTexture] _MainTex ("Base texture", 2D) = "white" {}
        _Tint ("Surface", Color) = (0.1,0.78,1,0.4)
        _Rim ("Rim", Color) = (0.9,1,1,1)
        _Power ("Rim power", Float) = 3
        _Detail ("Texture mix", Range(0, 2)) = 0.2
        _Scan ("Scan strength", Float) = 0.25
        [HideInInspector] _Slot ("Inventory preview", Float) = 0
        _Height ("Normalized height", Vector) = (0,1,0,0)
        [HideInInspector] _Motion ("Pivot XZ, angle, lift", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Tint, _Rim, _Height, _Motion;
                float _Power, _Detail, _Scan, _Slot;
            CBUFFER_END
            struct VARYINGS
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float height : TEXCOORD3;
            };
            VARYINGS Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                VARYINGS output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.height = dot(_Height, float4(output.positionWS, 1));
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                float sine, cosine;
                sincos(_Motion.z, sine, cosine);
                float2x2 yaw = float2x2(cosine, sine, -sine, cosine);
                output.positionWS.xz = _Motion.xy + mul(yaw, output.positionWS.xz - _Motion.xy);
                output.positionWS.y += _Motion.w;
                output.normalWS.xz = mul(yaw, output.normalWS.xz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(uv, _MainTex);
                return output;
            }
            half4 Frag(VARYINGS input) : SV_Target
            {
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 normal = normalize(input.normalWS);
                half rim = pow(1 - saturate(dot(view, normal)), _Power);
                float y = input.height;
                float phase = y * lerp(64, 17, _Slot) - _Time.y * 0.65;
                float bands = sin(phase * 6.283185) * saturate(1 - fwidth(phase));
                float sweep = saturate(1 - abs(frac(y * 0.7 - _Time.y * 0.22) - 0.5) * 16);
                half3 textureColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                half light = 0.78 + 0.22 * normal.y + _Scan * (bands + sweep);
                half3 color = lerp(_Tint.rgb, textureColor, saturate(_Detail)) * max(1.0, _Detail) * light;
                if (_Slot > 0.5)
                {
                    half3 key = normalize(half3(-0.45, 0.82, 0.35));
                    half diffuse = smoothstep(-0.55, 0.65, dot(TransformWorldToViewDir(normal), key));
                    half3 surface = lerp(_Tint.rgb, textureColor, _Detail);
                    color = surface * (lerp(0.78, 1.52, diffuse) + _Scan * (bands + sweep));
                    color += rim * half3(0.05, 0.52, 0.62);
                }
                return lerp(half4(color, _Tint.a), _Rim, rim);
            }
            ENDHLSL
        }
    }
}

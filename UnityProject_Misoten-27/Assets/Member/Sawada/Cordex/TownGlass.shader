Shader "Sawada/Town Glass"
{
    Properties
    {
        [MainTexture] _BaseMap("Glass palette", 2D) = "white" {}
        [MainColor] _BaseColor("Tint and opacity", Color) = (1,1,1,0.5)
        _Sky("Sky reflection", Color) = (0.35,0.8,0.98,1)
        _Warm("Occupied floors", Color) = (1,0.72,0.42,1)
        _Reflection("Reflection strength", Range(0,1)) = 0.65
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "TownGlass"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex ProjectGlass
            #pragma fragment PaintGlass
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _Sky;
                half4 _Warm;
                half _Reflection;
            CBUFFER_END

            struct GLASS_VERTEX
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct GLASS_VARYINGS
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            GLASS_VARYINGS ProjectGlass(GLASS_VERTEX input)
            {
                GLASS_VARYINGS output = (GLASS_VARYINGS)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 PaintGlass(GLASS_VARYINGS input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 glass = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 normal = normalize(input.normalWS);
                half3 sun = GetMainLight().color;
                half day = saturate(max(sun.r, unity_AmbientSky.b * 1.45h));
                half graze = 1.0h - saturate(dot(view, normal));
                float3 p = input.positionWS;
                // A pair of graphic reflections travels continuously around curved facades.
                float stripe = dot(p, float3(0.082, 0.067, -0.094)) + 0.085 * view.x;
                float width = clamp(fwidth(stripe), 0.002, 0.045);
                float band = frac(stripe);
                half sheen = 1.0 - smoothstep(0.068 - width, 0.068 + width, abs(band - 0.32));
                sheen += 1.0 - smoothstep(0.015 - width, 0.015 + width, abs(band - 0.44));
                half sky = saturate(0.19h + 0.51h * graze + smoothstep(8.0,36.0,p.y) * 0.30h);
                half3 blue = lerp(glass.rgb, _Sky.rgb, _Reflection * sky);
                blue += _Sky.rgb * sheen * _Reflection * 0.52h;
                // Vary warmth between groups of panes. Avoid subpixel patterns in distant views.
                float2 cell = float2((p.x + p.z * 0.72) / 1.82, (p.y - 8.0) / 4.48);
                half occupied = step(0.69, frac(dot(floor(cell), float2(0.75487,0.3691))));
                float2 edge = abs(frac(cell) - 0.5);
                float2 aa = clamp(fwidth(cell), 0.005, 0.21);
                half2 openPane = 1.0 - smoothstep(float2(0.45,0.33) - aa, float2(0.45,0.33) + aa, edge);
                half pane = openPane.x * openPane.y;
                half fade = smoothstep(11.9,12.45,p.y) * (1.0 - smoothstep(0.25,0.66,max(fwidth(cell.x), fwidth(cell.y))));
                half3 night = blue * half3(0.09h,0.15h,0.25h) + _Warm.rgb * occupied * pane * fade * 0.61h;
                half3 color = lerp(night, blue, day);
                return half4(MixFog(color, input.fog) * glass.a, glass.a);
            }
            ENDHLSL
        }
    }
}

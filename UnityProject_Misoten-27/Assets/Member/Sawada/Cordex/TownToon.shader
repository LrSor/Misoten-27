Shader "Sawada/Town Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Artwork", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _EmissionMap("Emission and window mask", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,1)
        _Middle("Midtone", Color) = (0.86,0.89,0.96,1)
        _Shade("Shadow", Color) = (0.66,0.73,0.88,1)
        _Saturation("Saturation", Range(0,1.5)) = 1.1
        [HDR] _Night("Night accent", Color) = (0,0,0,1)
        _Lift("Upper highlights", Range(0,1)) = 0
        [NoScaleOffset] _Pools("Contact and lamplight", 2D) = "black" {}
        [HideInInspector] _MapX("Local to map X", Vector) = (1,0,0,0)
        [HideInInspector] _MapZ("Local to map Z", Vector) = (0,0,1,0)
        _Detail("Ground pattern", Range(0,1)) = 0
        _Rim("Edge light", Range(0,1)) = 0.15
        _Ink("Ink", Color) = (0.105,0.15,0.23,1)
        _Stroke("Ink weight", Range(0,2)) = 0.9
        _Gloss("Painted glass", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Culling", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap);
        SAMPLER(sampler_EmissionMap);

        TEXTURE2D(_Pools);
        SAMPLER(sampler_Pools);

        CBUFFER_START(UnityPerMaterial)
            float4 _MapX;
            float4 _MapZ;
            half4 _Night;
            half _Lift;
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _Middle;
            half4 _Shade;
            half4 _Ink;
            half _Saturation;
            half _Rim;
            half _Stroke;
            half _Gloss;
            half _Detail;
        CBUFFER_END

        struct TOWN_VERTEX
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct TOWN_VARYINGS
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD3;
            #if defined(_TOWN_GROUND)
                float2 mapXZ : TEXCOORD4;
            #endif
            UNITY_VERTEX_OUTPUT_STEREO
        };

        TOWN_VARYINGS ProjectTown(TOWN_VERTEX input)
        {
            TOWN_VARYINGS output = (TOWN_VARYINGS)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_TOWN_GROUND)
                output.mapXZ = float2(dot(input.positionOS, _MapX), dot(input.positionOS, _MapZ));
            #endif
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.fog = ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "TownColor"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ProjectTown
            #pragma fragment PaintTown
            #pragma shader_feature_local _TOWN_GROUND
            #pragma shader_feature_local_fragment _TOWN_PAVING
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // Use a dark interior line only where the camera's depth prepass matches this surface.
            half EdgeMask(float4 positionCS, half3 normal, half3 view)
            {
                if (_Stroke < 0.01h || unity_OrthoParams.w > 0 || _CameraDepthTexture_TexelSize.z < 2.0) return 0;
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float2 texel = _CameraDepthTexture_TexelSize.xy;
                float eye = LinearEyeDepth(positionCS.z, _ZBufferParams);
                float center = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                if (abs(eye-center) > eye*0.001) return 0;
                float2 offset = texel * max(1.0, _Stroke * _ScaledScreenParams.y / 1080.0);
                float xp = LinearEyeDepth(SampleSceneDepth(uv + float2(offset.x,0)), _ZBufferParams);
                float xm = LinearEyeDepth(SampleSceneDepth(uv - float2(offset.x,0)), _ZBufferParams);
                float yp = LinearEyeDepth(SampleSceneDepth(uv + float2(0,offset.y)), _ZBufferParams);
                float ym = LinearEyeDepth(SampleSceneDepth(uv - float2(0,offset.y)), _ZBufferParams);
                float diff = max(xp+xm, yp+ym) - 2.0 * center;
                float threshold = max(0.018, eye * 0.002) / max(0.28, abs(dot(normal, view)));
                return smoothstep(threshold, threshold * 2.0, diff);
            }

            half4 PaintTown(TOWN_VARYINGS input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = SafeNormalize(input.normalWS) * IS_FRONT_VFACE(face, 1, -1);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                #if defined(_TOWN_GROUND) && defined(_TOWN_PAVING)
                    float2 pavingUV = (input.mapXZ + 1.0) / 12.0;
                    half grain = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, pavingUV).r;
                    half3 paint = _BaseColor.rgb * (1.0h + _Detail * (2.0h * grain - 1.0h));
                #else
                    half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                #endif
                half3 lampMask = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
                half3 lamps = lampMask * _EmissionColor.rgb;
                half luma = dot(paint, half3(0.213, 0.715, 0.072));
                paint = max(paint * 0.68h, lerp(luma.xxx, paint, _Saturation));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light sun = GetMainLight(shadowCoord, input.positionWS, half4(1,1,1,1));
                half lightLevel = saturate(max(sun.color.r, max(sun.color.g, sun.color.b)));
                half3 lightTint = lerp(half3(1,1,1), sun.color / max(lightLevel, 0.01h), 0.42h);
                half daylight = max(lightLevel, saturate(unity_AmbientSky.b * 1.45h));
                half ndl = dot(normal, sun.direction);
                half width = clamp(fwidth(ndl) * 0.6h, 0.026h, 0.09h);
                half mid = smoothstep(-0.32h - width, -0.32h + width, ndl);
                half bright = smoothstep(0.22h - width, 0.22h + width, ndl);
                half shade = smoothstep(0.26h, 0.72h, sun.shadowAttenuation);
                half3 tones = lerp(_Shade.rgb, _Middle.rgb, mid);
                tones = lerp(tones, half3(1.08h,1.04h,0.99h) * lightTint, bright);
                tones = lerp(_Shade.rgb * (0.68h + 0.22h * mid + 0.16h * bright), tones, shade);
                half3 color = paint * tones;
                half upper = smoothstep(7.0h, 23.0h, input.positionWS.y);
                color *= 1.0h + (upper - 0.3h) * _Lift;
                half edge = 1.0h - saturate(dot(view, normal));
                half rim = smoothstep(0.68h, 0.78h, edge) * saturate(ndl + 0.35h) * shade;
                color += (paint + half3(0.23h,0.22h,0.16h)) * rim * _Rim;

                // Fixed diagonal reflections stay attached to the facade as the camera moves.
                half litWindow = 1.0h;
                if (_Gloss > 0)
                {
                    float stripe = frac(dot(input.positionWS, float3(0.125,0.19,0.125)));
                    half shine = smoothstep(0.40,0.415,stripe) - smoothstep(0.51,0.525,stripe);
                    shine += smoothstep(0.55,0.565,stripe) - smoothstep(0.58,0.595,stripe);
                    color += half3(0.28h,0.62h,0.77h) * _Gloss * lampMask.r * (0.22h + 0.52h * shine + 0.26h * edge);

                    // Keep window light continuous from sill to lintel.
                    float3 p = input.positionWS;
                    float pane = (p.x + 0.82 * p.z) / 2.8;
                    float seed = frac(floor(pane) * 0.4142);
                    half mullion = smoothstep(0.0, 0.035, min(frac(pane), 1.0 - frac(pane)));
                    half warmth = 0.83h + 0.17h * sin(p.y * 1.19 + seed * 6.28);
                    litWindow = lerp(0.16h, 0.85h, smoothstep(0.12, 0.86, seed)) * warmth * (0.62h + 0.38h * mullion);
                }

                // Keep the painted light pools aligned with the static lamps on the map.
                color = lerp(paint * half3(0.048h,0.078h,0.17h), color, daylight);
                half night = 1.0h - smoothstep(0.05h, 0.93h, daylight);
                lamps += _Night.rgb * night * litWindow * lampMask.r;
                #if defined(_TOWN_GROUND)
                    half2 pools = SAMPLE_TEXTURE2D(_Pools, sampler_Pools, input.mapXZ / 128.0 + 0.5).rg;
                    half pool = pools.g * 0.58h + smoothstep(0.34h,0.42h,pools.g) * 0.25h
                              + smoothstep(0.74h,0.83h,pools.g) * 0.17h;
                    color += (paint + 0.15h) * half3(0.78h,0.45h,0.16h) * pool * night;
                    color *= 1.0h - half3(0.56h,0.48h,0.39h) * pools.r;
                #endif
                half contact = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS)).indirectAmbientOcclusion;
                color *= lerp(half3(0.33h,0.39h,0.51h), 1.0h, smoothstep(0.45h,1.0h,contact));
                half outline = EdgeMask(input.positionCS, normal, view);
                color = lerp(color + lamps, _Ink.rgb, outline * min(0.93h, _Stroke * 0.72h));
                half distanceHaze = smoothstep(36.0, 154.0, distance(input.positionWS, _WorldSpaceCameraPos)) * 0.095h;
                half3 haze = lerp(half3(0.055h,0.079h,0.162h),half3(0.53h,0.74h,0.99h),daylight);
                color = lerp(color, haze, distanceHaze);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}

// Visual study inspired by Daniel Ilett's Stylised Water (2020-04-05).
// Original implementation: procedural cellular foam and subtle world-space swells.
// Noise cutoff and depth-shaped foam also inspired by roystan.net/articles/toon-water/.
Shader "Sawada/Ocean/Wind Foam Ocean"
{
    Properties
    {
        _WaterColor ("Ocean blue", Color) = (0.02, 0.32, 0.72, 1)
        _ShallowColor ("Coastal blue", Color) = (0.03, 0.64, 0.77, 1)
        _FoamColor ("Light foam", Color) = (0.94, 0.99, 1, 1)
        _DarkFoamColor ("Dark foam", Color) = (0.015, 0.16, 0.44, 1)
        _FlowDirection ("Flow direction XZ", Vector) = (0, 1, 0, 0)
        _FlowSpeed ("Speed (m/s)", Float) = 0.6
        _WaveHeight ("Crest-to-trough height (m)", Range(0, 0.5)) = 0.2
        _Wavelength ("Swell spacing (m)", Float) = 18
        [Enum(Rings,0,Noise,1)] _FoamPattern ("Foam pattern", Float) = 1
        _NoiseCoverage ("Noise foam coverage", Range(0, 1)) = 0.45
        _NoiseDetail ("Noise foam detail", Range(0, 1)) = 0.5
        _FoamSize ("Foam size (m)", Float) = 14
        _FoamWidth ("Foam width (m)", Float) = 0.24
        _Breakup ("Foam breakup", Range(0, 0.8)) = 0.3
        _Distortion ("Curved contours (m)", Float) = 1.2
        _DarkFoamStrength ("Dark foam strength", Range(0, 1)) = 0.25
        _ShorelineWidth ("Contact foam width (m)", Float) = 0.35
        _ShallowDistance ("Coastal band (m)", Float) = 22
        _IslandBounds ("Land center XZ / half size XZ", Vector) = (0, 0, 55, 47)
        [HideInInspector] _CaptureTime ("Frozen preview time (-1 = animate)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _WaterColor, _ShallowColor, _FoamColor, _DarkFoamColor;
            float4 _FlowDirection, _IslandBounds;
            float _FlowSpeed, _FoamSize, _FoamWidth, _Breakup, _Distortion;
            float _DarkFoamStrength, _ShorelineWidth, _ShallowDistance, _CaptureTime;
            float _WaveHeight, _Wavelength;
            float _FoamPattern, _NoiseCoverage, _NoiseDetail;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 detail : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float swell : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float2 direction = _FlowDirection.xy / max(length(_FlowDirection.xy), 0.0001);
                float time = _CaptureTime >= 0 ? _CaptureTime : _Time.y;
                float phase = (dot(output.positionWS.xz, direction) - time * _FlowSpeed) * 6.2831853 / max(4, _Wavelength);
                float2 q = abs(output.positionWS.xz - _IslandBounds.xy) - _IslandBounds.zw;
                float coast = smoothstep(0, 8, length(max(q, 0)) + min(max(q.x, q.y), 0));
                float detail = 1 - smoothstep(_Wavelength / 5, _Wavelength / 2, input.detail.x);
                float amplitude = _WaveHeight * 0.5 * lerp(0.3, 1, coast) * detail;
                output.positionWS.y += amplitude * (sin(phase) * 0.8 + sin(phase * 2 + 0.6) * 0.2);
                output.swell = cos(phase) * saturate(_WaveHeight / 0.2) * detail;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float2 Hash(float2 p)
            {
                float3 v = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                v += dot(v, v.yxz + 33.33);
                return frac((v.xx + v.yz) * v.zy);
            }
            float CellEdge(float2 p)
            {
                float2 cell = floor(p), local = frac(p);
                float first = 100, second = 100;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 neighbor = float2(x, y);
                    float2 delta = neighbor + Hash(cell + neighbor) - local;
                    float d = dot(delta, delta);
                    second = min(second, max(first, d));
                    first = min(first, d);
                }
                return sqrt(second) - sqrt(first);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell).x, Hash(cell + float2(1, 0)).x, f.x),
                    lerp(Hash(cell + float2(0, 1)).x, Hash(cell + 1).x, f.x), f.y);
            }
            float NoiseMask(float value, float cutoff)
            {
                float edge = max(fwidth(value), 0.008);
                return smoothstep(cutoff - edge, cutoff + edge, value);
            }
            float Foam(float2 p, float width)
            {
                float d = CellEdge(p);
                float aa = max(fwidth(d), 0.001);
                float foamLine = 1 - smoothstep(width - aa, width + aa, d);
                // Gaps and curved edges travel with the pattern, without changing its shape.
                float gaps = sin(p.x * 2.7 + sin(p.y * 1.7)) * sin(p.y * 3.1 + 1.4) * 0.5 + 0.5;
                return foamLine * smoothstep(_Breakup - 0.08, _Breakup + 0.08, gaps);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 world = input.positionWS.xz;
                float2 q = abs(world - _IslandBounds.xy) - _IslandBounds.zw;
                float landDistance = length(max(q, 0)) + min(max(q.x, q.y), 0);
                float shallow = 1 - smoothstep(0, max(_ShallowDistance, 0.01), max(0, landDistance));
                half3 color = lerp(_WaterColor.rgb, _ShallowColor.rgb, shallow * 0.75);
                color *= 1 + input.swell * 0.045;
                float time = _CaptureTime >= 0 ? _CaptureTime : _Time.y;
                float2 direction = _FlowDirection.xy / max(length(_FlowDirection.xy), 0.0001);
                float2 moving = world - direction * time * _FlowSpeed;
                float2 warp = float2(sin(moving.y * 0.23 + sin(moving.x * 0.11)), cos(moving.x * 0.19 + sin(moving.y * 0.13)));
                float size = max(_FoamSize, 1);
                float2 p = (moving + warp * _Distortion) / size;
                float width = max(_FoamWidth / size, 0.0001);
                float noiseValue = lerp(Noise(p * 2.2), Noise(p * 4.7 + 13.8), _NoiseDetail * 0.6);
                float cutoff = lerp(0.85, 0.48, _NoiseCoverage);
                float lightFoam, darkFoam;
                if (_FoamPattern > 0.5)
                {
                    lightFoam = NoiseMask(noiseValue, cutoff);
                    darkFoam = 0;
                }
                else
                {
                    lightFoam = Foam(p, width);
                    darkFoam = Foam(p + float2(0.13, 0.11), width * 1.6);
                }
                float visibility = 1 - smoothstep(size * 12, size * 40, distance(_WorldSpaceCameraPos, input.positionWS));
                lightFoam *= visibility;
                darkFoam *= visibility;
                color = lerp(color, _DarkFoamColor.rgb, darkFoam * _DarkFoamStrength);

                float rawDepth = SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                float perspectiveDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                #if UNITY_REVERSED_Z
                    float orthoDepth = lerp(_ProjectionParams.z, _ProjectionParams.y, rawDepth);
                #else
                    float orthoDepth = lerp(_ProjectionParams.y, _ProjectionParams.z, rawDepth);
                #endif
                float sceneDepth = lerp(perspectiveDepth, orthoDepth, unity_OrthoParams.w);
                float gap = max(0, sceneDepth + TransformWorldToView(input.positionWS).z);
                float contact = _ShorelineWidth > 0 ? 1 - smoothstep(0.02, max(0.03, _ShorelineWidth), gap) : 0;
                if (_FoamPattern > 0.5 && _ShorelineWidth > 0)
                    contact = NoiseMask(noiseValue, lerp(0.2, cutoff, saturate(gap / _ShorelineWidth)))
                        * (1 - smoothstep(_ShorelineWidth * 0.8, _ShorelineWidth, gap));
                color = lerp(color, _FoamColor.rgb, max(lightFoam, contact * 0.85));
                float fog = ComputeFogFactor(TransformWorldToHClip(input.positionWS).z);
                return half4(MixFog(color, fog), 1);
            }
            ENDHLSL
        }
    }
}

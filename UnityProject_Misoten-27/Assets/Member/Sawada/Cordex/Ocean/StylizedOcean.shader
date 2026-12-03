Shader "Sawada/Ocean/Stylized Ocean"
{
    Properties
    {
        _ShallowColor ("Shallow turquoise", Color) = (0.12, 0.84, 0.76, 1)
        _DeepColor ("Deep blue", Color) = (0.025, 0.40, 0.69, 1)
        _FoamColor ("Foam", Color) = (0.87, 1, 0.97, 1)
        _WaveDirection ("Travel direction XZ", Vector) = (0, 1, 0, 0)
        _WaveSpeed ("Travel speed (m/s)", Float) = 1.2
        _BandSpacing ("Band spacing (m)", Float) = 12
        _BandWidth ("Band width (m)", Float) = 1.5
        _BandLength ("Band length period (m)", Float) = 24
        _BandGap ("Band gap ratio", Range(0, 0.8)) = 0.25
        _BandCurve ("Band curvature (m)", Float) = 0.8
        _ShallowDistance ("Shallow band (m)", Float) = 18
        _IslandBounds ("Land center XZ / half size XZ", Vector) = (0, 0, 60, 60)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Name "StylizedOcean"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor, _DeepColor, _FoamColor;
            float4 _IslandBounds, _WaveDirection;
            float _WaveSpeed, _BandSpacing, _BandWidth, _BandLength, _BandGap, _BandCurve, _ShallowDistance;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fog : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float LandDistance(float2 p)
            {
                float2 q = abs(p - _IslandBounds.xy) - _IslandBounds.zw;
                return length(max(q, 0)) + min(max(q.x, q.y), 0);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = p;
                output.positionCS = TransformWorldToHClip(p);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.positionWS.xz;
                float shallow = 1 - smoothstep(0, max(0.01, _ShallowDistance), max(0, LandDistance(p)));
                half3 color = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallow * 0.8);

                // Every part of the band pattern is evaluated in the same translating frame.
                // There is no time-dependent deformation, flicker, or vertex displacement.
                float2 direction = _WaveDirection.xy / max(length(_WaveDirection.xy), 0.0001);
                float2 sideways = float2(direction.y, -direction.x);
                float2 movingPosition = p - direction * (_Time.y * _WaveSpeed);
                float along = dot(movingPosition, direction);
                float across = dot(movingPosition, sideways);
                float curve = _BandCurve * (sin(across * 0.19) * 0.7 + sin(across * 0.43 + 1.1) * 0.3);
                float spacing = max(0.5, _BandSpacing);
                float row = floor((along + curve) / spacing + 0.5);
                float bandDistance = abs(along + curve - row * spacing);
                float seed = frac(sin(row * 127.1 + 311.7) * 43758.5453);
                float period = max(1, _BandLength);
                float sidewaysPosition = (frac(across / period + seed + 0.5) - 0.5) * period;
                float endDistance = abs(sidewaysPosition) - period * (1 - _BandGap) * 0.5;
                float halfWidth = max(0.025, _BandWidth * 0.5);
                // Capsule-shaped ends keep the wide bands soft and rounded.
                float shapeDistance = length(float2(max(endDistance + halfWidth, 0), bandDistance)) - halfWidth;
                if (_BandGap < 0.001) shapeDistance = bandDistance - halfWidth;
                float edge = max(fwidth(shapeDistance), 0.025);
                float coverage = 1 - smoothstep(-edge, edge, shapeDistance);
                // Subpixel bands fade gently rather than turning into distant moire patterns.
                coverage *= saturate(halfWidth / max(fwidth(along + curve), 0.001));
                color = lerp(color, _FoamColor.rgb, coverage);
                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}

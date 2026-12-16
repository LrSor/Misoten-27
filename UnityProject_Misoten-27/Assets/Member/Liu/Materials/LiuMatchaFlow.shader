Shader "Liu/Matcha Flow"
{
    Properties
    {
        [MainTexture] _BaseMap("Tea texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tea color", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0,1)) = 0.32
        _Metallic("Metallic", Range(0,1)) = 0
        _FoamColor("Foam color", Color) = (0.90,0.97,0.71,1)
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] [PerRendererData] _MatchaFlow("Angle, speed, foam, curl", Vector) = (0,0,0,0)
        [HideInInspector] [PerRendererData] _MatchaWhisk("Tip XZ, tea radius, speed", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Matcha"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitPassVertex
            #pragma fragment DrawTea
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            float4 _MatchaFlow;
            float4 _MatchaWhisk;
            half4 _FoamColor;

            float2 RotateTea(float2 position, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return float2(c * position.x - s * position.y, s * position.x + c * position.y);
            }

            float HashCell(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float TeaNoise(float2 position)
            {
                float2 cell = floor(position);
                float2 f = frac(position);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(HashCell(cell), HashCell(cell + float2(1, 0)), f.x);
                float b = lerp(HashCell(cell + float2(0, 1)), HashCell(cell + 1.0), f.x);
                return lerp(a, b, f.y);
            }

            // 泡の大きさと位置をばらつかせ、光の当たる側に細いハイライトを入れる。
            float BubbleLight(float2 position)
            {
                float2 cell = floor(position);
                float seed = HashCell(cell);
                float2 offset = float2(HashCell(cell + 7.1), HashCell(cell - 4.2));
                float2 delta = frac(position) - 0.3 - 0.4 * offset;
                float radius = 0.045 + 0.16 * seed * seed;
                float d = length(delta);
                float aa = max(0.015, max(length(ddx(position)), length(ddy(position))) * 0.52);
                float disk = 1.0 - smoothstep(radius - aa, radius + aa, d);
                float rim = smoothstep(0.3 * radius, radius, d);
                float shine = saturate(0.5 + (delta.y - delta.x) / radius);
                return disk * (0.26 + 0.33 * rim + 0.41 * shine) * smoothstep(0.42, 0.84, seed);
            }

            half4 DrawTea(Varyings input) : SV_Target
            {
                half4 tea;
                LitPassFragment(input, tea);
                float speed = abs(_MatchaFlow.y);
                float foam = _MatchaFlow.z;
                if (speed + foam <= 0.0) return tea;

                // 半径を1にそろえ、茶碗を拡縮しても茶面の外に描かない。
                float radius = max(_MatchaWhisk.z, 0.001);
                float2 p = TransformWorldToObject(input.positionWS).xz / radius;
                float2 tip = _MatchaWhisk.xy / radius;
                float r = length(p);
                float turn = _MatchaFlow.x;
                float curl = _MatchaFlow.w;
                float agitation = saturate(speed);
                float rush = saturate(speed - 1.0);

                // 内側ほど先に回り、外側に向かって巻き込まれる濃淡を作る。
                float2 drift = RotateTea(p, -turn);
                float bend = 0.24 * sin(8.0 * r - turn) + rush * 0.1 * sin(15.0 * r - 2.0 * turn);
                float2 spiral = RotateTea(drift, curl * (4.6 * r + bend));
                float eddy = TeaNoise(spiral * 4.2 + 1.6);
                float fine = TeaNoise(spiral * 14.0 + 5.1);
                float grain = TeaNoise(spiral * 43.0);
                float wave = spiral.y / (r + 0.12) + (eddy - 0.5) * 0.64 + (fine - 0.5) * 0.13;
                float streak = 1.0 - smoothstep(0.03, 0.46, abs(wave));
                float wisps = 1.0 - smoothstep(0.005, 0.075, abs(wave - 0.42));
                float band = smoothstep(0.1, 0.5, r) * (1.0 - smoothstep(0.81, 1.0, r));

                // 茶筅の通り道に波と細かい泡を残す。
                float2 trail = RotateTea(tip, -0.85 * curl);
                float distanceToTip = length(p - tip);
                float wake = 1.0 - smoothstep(0.06, 0.49, length(p - trail));
                float crest = 1.0 - smoothstep(0.0, 0.065, abs(distanceToTip - 0.39 + (fine - 0.5) * 0.05));
                float contact = saturate(_MatchaWhisk.w) * (0.23 * wake + 0.46 * crest * eddy);
                float froth = band * (streak * (0.4 + 0.64 * eddy) + wisps * 0.44);

                // 細かな泡は流れの筋と縁に寄せ、茶筅の周囲は少し空けておく。
                float2 flecks = RotateTea(drift, 0.17 * curl * sin(4.0 * r + turn));
                float bubbles = BubbleLight(flecks * 6.0) + 0.64 * BubbleLight(flecks * 14.0 + 1.2);
                float clusters = smoothstep(0.12, 0.85, froth + 0.4 * wake + smoothstep(0.7, 0.9, r) * eddy);

                float shade = saturate(0.25 * r + 0.28 * eddy + 0.1 * fine + 0.38 * froth);
                half3 green = lerp(half3(0.011, 0.048, 0.006), half3(0.22, 0.49, 0.055), shade);
                float light = (0.17 + 0.57 * foam) * froth + contact + 0.085 * (grain - 0.5);
                light += saturate(bubbles) * (0.12 + 1.15 * clusters) * (0.4 + foam);
                light += rush * band * (0.09 * fine + 0.45 * wisps);
                half3 surface = lerp(green, _FoamColor.rgb, saturate(light));
                surface *= 0.94 + (p.y - p.x) * 0.16;
                float blend = saturate(agitation * 0.76 + foam * 0.32) * (1.0 - smoothstep(0.73, 0.99, r));
                tea.rgb = lerp(tea.rgb, surface, blend);
                return tea;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
}

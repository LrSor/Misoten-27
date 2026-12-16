Shader "Liu/Tea House"
{
    Properties
    {
        [MainColor] _BaseColor("Pigment", Color) = (1,1,1,1)
        [HideInInspector] _BaseMap("Base", 2D) = "white" {}
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _Accent("Light", Color) = (1,1,1,1)
        [HideInInspector] _Fill("Progress", Float) = 0
        [HideInInspector] _Surface("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _Accent;
            float _Fill;
            CBUFFER_END
            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 local : TEXCOORD1;
                float3 n : TEXCOORD2;
                half4 pigment : COLOR;
                nointerpolation float kind : TEXCOORD3;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.local = v.vertex.xyz / 0.0026;
                o.n = TransformObjectToWorldNormal(v.normal);
                o.pigment = v.color;
                o.kind = v.uv.x;
                return o;
            }
            float Hash(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(0.1257,0.0983,0.1071));
                p += dot(p,p.zyx + 17.71);
                return frac((p.x + p.y) * p.z);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t = t*t*(3.0-2.0*t);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),t.x),
                            lerp(Hash(cell+float2(0,1)),Hash(cell+1.0),t.x),t.y);
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n) * (front ? 1.0 : -1.0);
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                float3 p = i.local;
                float2 st = p.xz + p.y * float2(0.13,0.32);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 l = key.direction;
                float3 c = i.pigment.rgb;
                float grain = Noise(st * 0.72);
                float gloss = 0.03;
                float shininess = 34.0;
                float ceramic = 0.0;
                int kind = (int)round(i.kind);
                if (kind == 2)
                {
                    // 板ごとにずらした柾目。節に近づくと木目が回り込む。
                    float layer = floor((p.z+101.5)/203.0);
                    float2 q = st + layer * float2(317,91);
                    q.y += 22.0*Noise(q*float2(.003,.011))+4.0*Noise(q*float2(.01,.033));
                    float stripe = Noise(q*float2(.009,.35));
                    float fiber = Noise(q*float2(.035,.96));
                    c *= 0.885+0.15*stripe+0.068*(fiber-.5)+0.083*Noise(q*.014);
                    c *= 1.0-.045*smoothstep(.57,.88,stripe);
                    gloss = .016;
                }
                else if (kind == 1)
                {
                    float freckle = Noise(st*.26 + p.y*.29);
                    c *= 1.0+.05*(Noise(st*.08)-.5)-.105*smoothstep(.837,.96,freckle);
                    gloss = .26;
                    shininess = 72;
                    ceramic = 1;
                }
                else if (kind == 3)
                {
                    c *= .90+.17*sin(n.z*7 + n.x*2);
                    gloss = .73;
                    shininess = 27;
                }
                else if (kind == 4 || kind == 12)
                {
                    c *= .94 + .12*grain;
                    if (kind==12)
                    {
                        // 刺し子の七宝つなぎ
                        float2 q = (p.xz + float2(.055,-.055)*p.zx)/71.0;
                        float2 d = abs(frac(q)-.5);
                        float ds = min(abs(length(d)-.50),abs(length(.5-d)-.50));
                        float seam = 1.0-smoothstep(.003,.027,ds);
                        c += seam*float3(.14,.105,.075);
                    }
                    gloss = .005;
                }
                else if (kind == 5)
                {
                    c *= .978 + .07*grain;
                    gloss = .078;
                    shininess = 14;
                }
                else if (kind == 6)
                {
                    c *= .96 + .065*grain;
                    gloss = .008;
                }
                else if (kind == 7)
                {
                    c *= .96+.086*Noise(st*float2(.65,.033));
                    gloss = .075;
                }
                else if (kind == 8)
                {
                    // お盆に沿って時計回りに点灯
                    float a = frac(atan2(p.x,p.z)/6.2831853+1.0);
                    float tick = smoothstep(.013,.072,abs(frac(a*60.0)-.5));
                    float lit = step(a,_Fill)*step(.0001,_Fill);
                    return half4(lerp(float3(.04,.016,.008),lerp(float3(.125,.052,.023),_Accent.rgb,lit),tick),1);
                }
                else if (kind == 9)
                {
                    c = lerp(c,LinearToSRGB(_Accent.rgb),_Fill);
                    gloss = .024;
                }
                float3 albedo = SRGBToLinear(saturate(c))*_BaseColor.rgb;
                float sun = saturate(dot(n,l));
                float shadow = key.shadowAttenuation;
                float3 light = float3(.335,.324,.344) + .13*saturate(n.y);
                light += float3(.86,.79,.68)*sun*shadow;
                light += .08*half3(1,.68,.44)*saturate(-n.z*.8);
                float3 h = normalize(l+v);
                float spec = pow(saturate(dot(n,h)),shininess)*gloss*shadow;
                float rim = pow(1.0-saturate(dot(n,v)),3);
                float3 col = albedo*light + spec*float3(1,.945,.8);
                col += (albedo*.38+.08)*gloss*rim;
                // 障子から入る柔らかい反射
                float3 ray = reflect(-v,n);
                float shoji = smoothstep(.74,.92,ray.y) * smoothstep(.18,.28,-ray.x);
                col += ceramic*(.062*shoji+.018*rim)*shadow;
                if(kind==9) col += .085*_Accent.rgb*_Fill;
                return half4(col,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

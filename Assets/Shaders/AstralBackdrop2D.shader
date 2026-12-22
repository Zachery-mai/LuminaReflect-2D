// Module 3: 光束渲染与场景美术 (翟子璇)
Shader "Lumina/AstralBackdrop2D"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused Sprite Tex", 2D) = "white" {}
        _NebulaIntensity ("Nebula Intensity", Float) = 1.0
        _AstrolabeAlpha ("Astrolabe Alpha", Float) = 0.19
        _StarDensity ("Star Intensity", Float) = 0.85
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 worldPos : TEXCOORD0;
                float4 color : COLOR;
            };

            float _NebulaIntensity;
            float _AstrolabeAlpha;
            float _StarDensity;
            float _LightCount;
            float4 _LightPos[16];    // xy = world pos, z = radius, w = intensity
            float4 _LightColor[16];  // rgb = light color

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    sum += amp * vnoise(p);
                    p = mul(rot, p) * 2.02 + float2(1.7, 9.2);
                    amp *= 0.5;
                }
                return sum;
            }

            float ringLine(float r, float targetR, float halfW)
            {
                return smoothstep(halfW, 0.0, abs(r - targetR));
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xy;
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 wp = i.worldPos;
                float r = length(wp);
                float t = _Time.y;

                // 1. 深空星穹渐变底色 + 电影感边缘暗角
                float vignette = saturate(1.0 - dot(wp * float2(0.072, 0.115), wp * float2(0.072, 0.115)));
                float3 voidOuter = float3(0.0018, 0.003, 0.011);
                float3 voidCenter = float3(0.0038, 0.010, 0.030);
                float3 col = lerp(voidOuter, voidCenter, pow(vignette, 0.75));

                // 2. 四阶 FBM 缓慢流淌星云（靛蓝 + 暮紫 + 极淡星青）
                float2 np = wp * 0.34;
                float n1 = fbm(np + float2(t * 0.012, -t * 0.008));
                float n2 = fbm(np * 1.45 - float2(t * 0.010, t * 0.014) + n1 * 1.15);
                float cloud = smoothstep(0.28, 0.85, n2);
                float3 nebBlue = float3(0.055, 0.115, 0.245);
                float3 nebViolet = float3(0.145, 0.075, 0.240);
                float3 nebTeal = float3(0.045, 0.165, 0.215);
                float3 nebula = lerp(nebBlue, nebViolet, smoothstep(0.32, 0.72, n1));
                nebula = lerp(nebula, nebTeal, smoothstep(0.55, 0.90, n2) * 0.45);
                col += nebula * cloud * (0.135 * _NebulaIntensity) * (0.45 + 0.55 * vignette);

                // 3. 多层程序化微烁星场（彻底告别小方格）
                float2 starCell = floor(wp * 3.9);
                float2 starLocal = frac(wp * 3.9) - 0.5;
                float seed = hash21(starCell);
                if (seed > 0.82)
                {
                    float2 offset = float2(hash21(starCell + 13.7), hash21(starCell + 29.3)) - 0.5;
                    float d = length(starLocal - offset * 0.68);
                    float twinkle = 0.62 + 0.38 * sin(t * (1.8 + seed * 4.5) + seed * 62.8);
                    float starSize = lerp(0.025, 0.074, saturate((seed - 0.84) / 0.16));
                    float star = exp(-d * d / (starSize * starSize * 0.35)) * twinkle;
                    float3 starTint = seed > 0.95 ? float3(1.0, 0.88, 0.66) :
                                      seed > 0.91 ? float3(0.62, 0.95, 1.0) : float3(0.86, 0.92, 1.0);
                    col += starTint * star * (0.34 * _StarDensity);
                }

                // 4. 极坐标缓慢自转香槟金天体星盘（天文台核心美学）
                float angle = atan2(wp.y, wp.x);
                float aSlow = angle + t * 0.022;
                float aRev = angle - t * 0.016;
                float ringMask = 0.0;
                ringMask += ringLine(r, 2.35, 0.014) * 0.75;
                ringMask += ringLine(r, 4.15, 0.016) * 0.90;
                ringMask += ringLine(r, 4.30, 0.009) * 0.45;
                ringMask += ringLine(r, 6.35, 0.016) * 0.80;
                ringMask += ringLine(r, 8.40, 0.014) * 0.55;

                // 旋转星盘刻度（仅在圆环窄带内）
                float ticks1 = smoothstep(0.92, 0.99, cos(aSlow * 36.0)) * ringLine(r, 4.22, 0.075);
                float ticks2 = smoothstep(0.94, 0.995, cos(aRev * 24.0)) * ringLine(r, 6.35, 0.11);
                float arcs = smoothstep(0.35, 0.42, sin(aRev * 3.0)) * ringLine(r, 2.48, 0.012) * 0.65;

                // 极淡的 12 等分方位星线（中心和边缘渐隐，不抢激光视线）
                float spokeAngle = abs(sin(aSlow * 6.0));
                float spoke = smoothstep(0.010, 0.0, spokeAngle * max(r, 0.5) * 0.16) *
                              smoothstep(1.2, 2.5, r) * (1.0 - smoothstep(6.2, 8.6, r)) * 0.32;

                float astro = saturate(ringMask + ticks1 * 0.85 + ticks2 * 0.70 + arcs + spoke);
                float3 champagneGold = float3(0.91, 0.75, 0.46);
                col += champagneGold * astro * _AstrolabeAlpha * 0.14;

                // 5. 2D 实时动态多点光源（激光发射口、反射点、靶心与过载核实时照亮背景星云与星盘）
                float3 dynLight = float3(0.0, 0.0, 0.0);
                int count = min((int)(_LightCount + 0.5), 16);
                for (int k = 0; k < 16; k++)
                {
                    if (k >= count) break;
                    float2 lp = _LightPos[k].xy;
                    float rad = max(_LightPos[k].z * 0.54, 0.25);
                    float inten = _LightPos[k].w;
                    float2 diff = wp - lp;
                    float distSq = dot(diff, diff);
                    float atten = 1.0 / (1.0 + distSq / (rad * rad));
                    float softCut = saturate(1.0 - distSq / (rad * rad * 18.0));
                    dynLight += _LightColor[k].rgb * (atten * softCut * inten);
                }
                // 动态光同时照亮星云纹理与星盘金属刻线！
                col += dynLight * (0.045 + 0.06 * cloud + 0.03 * astro);

                #ifdef UNITY_COLORSPACE_GAMMA
                    col = LinearToGammaSpace(col);
                #endif
                return half4(saturate(col) * i.color.rgb, i.color.a);
            }
            ENDCG
        }
    }
}

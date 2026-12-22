// Module 3: 光束渲染与场景美术 (翟子璇)
Shader "Lumina/LaserBeam2D"
{
    Properties
    {
        [PerRendererData] _MainTex ("Procedural footprint", 2D) = "white" {}
        _EnergyTex ("Energy along chain", 2D) = "white" {}
        _FlowSpeed ("Flow speed", Float) = 0.7
        _PulseDensity ("Pulse density", Float) = 3
        _HDRMultiplier ("HDR intensity", Float) = 1.6
        _Textured ("Sprite or particle mode", Range(0,1)) = 0
        [HideInInspector] _VisibleHalfSize ("Board half size", Vector) = (0,0,0,0)
        [HideInInspector] _RendererColor ("Sprite tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            // 无专用 LightMode：内置管线的普通 Pass，同时由 URP 2D 的 SRPDefaultUnlit 路径绘制。
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Input { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 vertex : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };
            sampler2D _MainTex, _EnergyTex;
            float4 _RendererColor;
            float4 _VisibleHalfSize;
            float _FlowSpeed, _PulseDensity, _HDRMultiplier, _Textured;

            Varyings vert(Input v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.color = v.color * _RendererColor;
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 texel = tex2D(_MainTex, i.uv);
                float edge = saturate(1.0 - abs(2.0 * i.uv.y - 1.0));
                float falloff = pow(edge, 1.55) * (edge * (3.0 - 2.0 * edge));
                float coreHot = pow(edge, 6.0);
                float phase1 = (i.uv.x - _Time.y * _FlowSpeed) * _PulseDensity;
                float phase2 = (i.uv.x - _Time.y * (_FlowSpeed * 2.15)) * (_PulseDensity * 2.3);
                float wave1 = 0.5 + 0.5 * cos(6.2831853 * phase1);
                float wave2 = 0.5 + 0.5 * cos(6.2831853 * phase2);
                float pulse = lerp(0.76, 1.18, wave1 * wave1 * 0.72 + wave2 * 0.28);
                half energy = tex2D(_EnergyTex, float2(saturate(i.uv.x), 0.5)).r;
                half alpha = lerp(saturate(falloff + coreHot * 0.35) * energy, texel.a, _Textured);
                // 仅在关卡光学台边缘淡出，防止远端光束越过面板后再次出现。追踪结果保持完整。
                if (_VisibleHalfSize.x > 0.0)
                {
                    float2 margin = _VisibleHalfSize.xy - abs(i.world);
                    alpha *= smoothstep(0.0, 0.65, min(margin.x, margin.y));
                }
                half3 coreTint = lerp(i.color.rgb, half3(1.0, 1.0, 1.0), coreHot * 0.38 * (1.0 - _Textured));
                return half4(coreTint * texel.rgb * _HDRMultiplier * lerp(pulse, 1.0, _Textured),
                             i.color.a * alpha);
            }
            ENDCG
        }
    }
}

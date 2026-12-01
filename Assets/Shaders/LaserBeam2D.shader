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
            struct Varyings { float4 vertex : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            sampler2D _MainTex, _EnergyTex;
            float4 _RendererColor;
            float _FlowSpeed, _PulseDensity, _HDRMultiplier, _Textured;

            Varyings vert(Input v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _RendererColor;
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 texel = tex2D(_MainTex, i.uv);
                float edge = saturate(1.0 - abs(2.0 * i.uv.y - 1.0));
                float falloff = edge * edge * (3.0 - 2.0 * edge);
                float phase = (i.uv.x - _Time.y * _FlowSpeed) * _PulseDensity;
                float wave = 0.5 + 0.5 * cos(6.2831853 * phase);
                float pulse = lerp(0.72, 1.0, wave * wave);
                half energy = tex2D(_EnergyTex, float2(saturate(i.uv.x), 0.5)).r;
                half alpha = lerp(falloff * energy, texel.a, _Textured);
                return half4(i.color.rgb * texel.rgb * _HDRMultiplier * lerp(pulse, 1.0, _Textured),
                             i.color.a * alpha);
            }
            ENDCG
        }
    }
}

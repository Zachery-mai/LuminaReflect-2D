// Module 3: 光束渲染与场景美术 (翟子璇)
Shader "Lumina/Sanctuary3DGeometry"
{
    Properties { _Color ("Surface tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        ZWrite On
        ZTest LEqual
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Attributes { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; };
            struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; };
            fixed4 _Color;
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = normalize(UnityObjectToWorldNormal(v.normal));
                float3 view = normalize(WorldSpaceViewDir(v.vertex));
                half light = 0.66 + 0.34 * saturate(dot(n, normalize(float3(-0.4,0.85,0.35))));
                half rim = pow(1.0 - saturate(dot(n,view)), 3.0);
                o.color = v.color * _Color;
                o.color.rgb = light * o.color.rgb + rim * (half3(0.035,0.065,0.09) + o.color.rgb * 0.12);
                return o;
            }
            fixed4 frag(Varyings i) : SV_Target { return i.color; }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}

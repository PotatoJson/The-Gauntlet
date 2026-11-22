// The box round a status icon (EnemyStatusIcons): a dark panel in a thick rim, in chunky pixels. The rim's a clock: what's left,
// in the sprite's alpha, stays lit, going out clockwise from the top. Drawn over everything in the world.
Shader "Hellbent/StatusFrame"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1) // keeps it out of the SRP batcher, which would take the sprites' own tint off their vertices
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            fixed4 _Color;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                const float N = 26;
                float2 px = min(floor(i.uv * N), N - 1);
                float2 d = min(px, N - 1 - px);
                float m = min(d.x, d.y); // from the nearest side
                float corner = d.x + d.y;
                clip(corner - 0.5); // its corners off

                if (m < 1) return fixed4(0, 0, 0, 1);
                if (m < 5)
                {
                    float2 c = (px + 0.5) / N - 0.5;
                    float around = atan2(c.x, c.y) / 6.2831853;
                    around = around < 0 ? around + 1 : around; // 0 at the top, clockwise
                    bool lit = around >= 1 - i.color.a;
                    fixed3 rim = lit ? i.color.rgb : i.color.rgb * 0.14;
                    if (lit && m < 2) rim *= 1.15;
                    if (lit && m >= 4) rim *= 0.75;
                    return fixed4(rim, 1);
                }
                if (m < 6) return fixed4(0, 0, 0, 1);
                return fixed4(0.02, 0.008, 0.014, 0.92);
            }
            ENDCG
        }
    }
}

// The Guard gauntlet's shield (GuardFx): a curved plate of gold cells in front of the arms. It spreads out from its middle with
// _Show; a blow sends a ring out through it (_Wave 0 to 1) from where it landed (_Struck, 0-1 across and up), lighting the
// cells it passes. _Low reddens it as the stamina behind it runs out.
Shader "Hellbent/HellShield"
{
    Properties
    {
        _Core ("Core", Color) = (1, 1, 0.9, 1)
        _Mid ("Body", Color) = (1, 0.78, 0.35, 1)
        _Edge ("Rim", Color) = (0.5, 0.26, 0.06, 1)
        _Size ("Size (cells)", Vector) = (7, 5, 0, 0)
        _Struck ("Struck at", Vector) = (0.5, 0.5, 0, 0)
        _Wave ("Wave", Range(0, 1)) = 1
        _Show ("Show", Range(0, 1)) = 1
        _Low ("Low", Range(0, 1)) = 0
        _Clock ("Clock", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+2" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            half4 _Core, _Mid, _Edge;
            float4 _Size, _Struck;
            float _Wave, _Show, _Low, _Clock;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            // x: how far from the edge of this cell (0 at the edge, 1 in the middle); yz: the cell's middle.
            float3 hex(float2 p)
            {
                const float2 s = float2(1, 1.7320508);
                float4 at = floor(float4(p, p - float2(0.5, 1)) / s.xyxy) + 0.5;
                float4 off = float4(p - at.xy * s, p - (at.zw + 0.5) * s);
                float2 d = dot(off.xy, off.xy) < dot(off.zw, off.zw) ? off.xy : off.zw;
                float2 q = abs(d);
                float edge = 0.5 - max(q.x, dot(q, s * 0.5));
                return float3(edge * 2, p - d);
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv * _Size.xy;
                float3 h = hex(p);
                float2 cell = h.yz / _Size.xy;

                // Round-cornered, and spreading out cell by cell.
                float2 c = cell * 2 - 1;
                float out_ = max(abs(c.x), abs(c.y) * 0.95) + 0.35 * dot(c, c) * 0.5;
                clip(_Show * 1.25 - out_);
                clip(1.12 - out_);

                half3 mid = lerp(_Mid.rgb, half3(1, 0.2, 0.08), _Low);
                float shimmer = 0.5 + 0.5 * sin(cell.x * 9 + cell.y * 6 - _Clock * 3);
                half4 col = half4(mid * (0.05 + 0.05 * shimmer), 0.06);
                if (h.x < 0.14) col = half4(mid * (0.35 + 0.25 * shimmer), 0.3);
                if (out_ > 0.92) col = half4(h.x < 0.2 ? mid : _Edge.rgb, 0.6);

                float reach = length((cell - _Struck.xy) * float2(1, _Size.y / _Size.x));
                float wave = 1 - saturate(abs(reach - _Wave * 1.1) / 0.16);
                wave *= 1 - _Wave;
                if (wave > 0.45) col = half4(_Core.rgb, 0.85);
                else if (wave > 0.12) col = half4(mid, 0.6);
                return col;
            }
            ENDCG
        }
    }
}

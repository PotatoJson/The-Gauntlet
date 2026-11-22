// The wards round Brutus's arena (WardRing): a curtain of fire between the iron posts, strung along the top with a chain of
// burning links. It grows up out of the floor with _Rise; a blow sends a ring out through it (_Flash) from where it landed
// (_CrackCentre, 0-1 across and up) and leaves it split by white-hot cracks as far out as _Crack.
Shader "Hellbent/HellWard"
{
    Properties
    {
        _Core ("Core", Color) = (1, 0.9, 0.55, 1)
        _Mid ("Body", Color) = (1, 0.42, 0.08, 1)
        _Edge ("Rim", Color) = (0.45, 0.06, 0.03, 1)
        _Size ("Size (metres)", Vector) = (6, 3.6, 0, 0)
        _CrackCentre ("Struck at (uv)", Vector) = (0.5, 0.5, 0, 0)
        _Crack ("Cracks", Range(0, 1)) = 0
        _Flash ("Flash", Range(0, 1)) = 0
        _Rise ("Rise", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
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
            float4 _Size, _CrackCentre;
            float _Crack, _Flash, _Rise;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float2 hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash2(i).x, hash2(i + float2(1, 0)).x, f.x),
                            lerp(hash2(i + float2(0, 1)).x, hash2(i + float2(1, 1)).x, f.x), f.y);
            }

            // How far from the edge between two cells of broken glass.
            float cells(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float a = 9, b = 9;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float d = length(float2(x, y) + hash2(i + float2(x, y)) - f);
                        if (d < a) { b = a; a = d; } else b = min(b, d);
                    }
                return b - a;
            }

            half4 frag(v2f i) : SV_Target
            {
                clip(_Rise - i.uv.y);
                float2 m = floor(i.uv * _Size.xy * 16) / 16; // metres, in chunky pixels
                float t = _Time.y;

                float n = noise(float2(m.x * 1.3, m.y * 1.0 - t * 1.7)) * 0.6 + noise(float2(m.x * 2.9 + t * 0.3, m.y * 2.1 - t * 3.1)) * 0.4;
                float k = n - m.y / _Size.y * 1.15 - 0.06;
                half4 c = 0;
                if (k > 0.5) c = half4(_Core.rgb * 0.62, 0.4);
                else if (k > 0.3) c = half4(_Mid.rgb * 0.42, 0.35);
                else if (k > 0.14) c = half4(_Edge.rgb * 0.5, 0.4);
                else c = half4(_Edge.rgb * 0.06, 0.12);

                // The chain: burning links along the top.
                float2 link = float2(abs(frac(m.x / 0.7) - 0.5) * 0.7, abs(m.y - _Size.y + 0.5));
                float ring = abs(link.x * 0.8 + link.y - 0.2);
                float glow = 0.5 + 0.5 * sin(m.x * 2.0 - t * 2.5);
                if (ring < 0.05) c = half4(_Mid.rgb * lerp(0.3, 0.75, glow), 0.8);
                else if (ring < 0.12 && link.y < 0.34) c = max(c, half4(_Edge.rgb * 0.5, 0.7));

                // Struck: cracks that stay, and a ring that goes.
                float2 off = (i.uv - _CrackCentre.xy) * _Size.xy;
                off = floor(off * 16) / 16;
                float reach = length(off);
                float split = cells(m * 1.5);
                if (split < 0.07 && reach < _Crack * 5.0) c = half4(_Core.rgb * 1.3, 0.9);
                else if (split < 0.16 && reach < _Crack * 5.0) c = half4(_Mid.rgb, 0.7);
                float wave = abs(reach - (1 - _Flash) * 5.0);
                if (_Flash > 0 && wave < 0.45 * _Flash + 0.1) c = half4(_Core.rgb * 1.2, 0.8);
                c.rgb += _Mid.rgb * _Flash * _Flash * 0.5;

                // Still rising: a molten lip.
                if (_Rise < 1 && i.uv.y > _Rise - 0.05) c = half4(_Core.rgb, 0.9);
                return c;
            }
            ENDCG
        }
    }
}

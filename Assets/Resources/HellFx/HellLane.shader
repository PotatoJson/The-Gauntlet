// The line Brutus's charge will run, on the floor: burning edges, and barbs marching the way he'll come, hotter the nearer he
// is to going. x across, y along, _Size in metres. _Rise lays it down from his feet.
Shader "Hellbent/HellLane"
{
    Properties
    {
        _Core ("Core", Color) = (1, 0.9, 0.55, 1)
        _Mid ("Body", Color) = (1, 0.42, 0.08, 1)
        _Edge ("Rim", Color) = (0.45, 0.06, 0.03, 1)
        _Size ("Size (metres)", Vector) = (3, 12, 0, 0)
        _Rise ("Rise", Range(0, 1)) = 0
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
            float4 _Size;
            float _Rise;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(v2f i) : SV_Target
            {
                clip(_Rise * 1.15 - i.uv.y);
                float2 m = floor(i.uv * _Size.xy * 14) / 14;
                float t = _Time.y, across = abs(m.x - _Size.x * 0.5);
                float in_ = _Size.x * 0.5 - across; // from the nearer edge

                // Burning edges, eaten in by noise.
                float burn = noise(float2(m.x * 3 + 7, m.y * 2.2 - t * 2.0)) * 0.34 + 0.1;
                half4 c = 0;
                if (in_ < burn * 0.45) c = half4(_Core.rgb, 0.8);
                else if (in_ < burn * 0.8) c = half4(_Mid.rgb, 0.75);
                else if (in_ < burn * 1.2) c = half4(_Edge.rgb, 0.7);

                // Barbs, marching.
                float march = frac((m.y - across * 0.9 - t * (3 + 5 * _Rise)) / 2.2);
                float barb = in_ > burn * 1.3 ? march : 1;
                if (barb < 0.1) c = half4(lerp(_Mid.rgb, _Core.rgb, _Rise), 0.8);
                else if (barb < 0.22) c = half4(_Edge.rgb * 1.2, 0.6);
                else if (c.a == 0) c = half4(_Edge.rgb * 0.25 * _Rise, 0.35 * _Rise);

                // Its leading end.
                if (_Rise < 0.87 && i.uv.y > _Rise * 1.15 - 0.03) c = half4(_Core.rgb, 0.9);
                clip(c.a - 0.01);
                return c;
            }
            ENDCG
        }
    }
}

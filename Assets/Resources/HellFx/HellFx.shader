// Hellfire drawn on a mesh (HellFx): three flat bands of colour, a hot core, a body and a dark rim, cut out of drifting noise
// in chunky pixels. The mesh's v runs from where it burns out of to where it licks away; u runs along it. As _Age goes from
// 0 to 1 the noise eats it away, so it burns out rather than fades. The vertex colour's alpha thins it.
Shader "Hellbent/HellFx"
{
    Properties
    {
        _Core ("Core", Color) = (1, 0.95, 0.7, 1)
        _Mid ("Body", Color) = (1, 0.5, 0.1, 1)
        _Edge ("Rim", Color) = (0.4, 0.06, 0.03, 1)
        _Age ("Age", Range(0, 1)) = 0
        _Cells ("Noise (along, across)", Vector) = (24, 3, 0, 0)
        _Flow ("Noise drift", Vector) = (0, -2, 0, 0)
        _Fade ("Thinning (v start, v end, u ends)", Vector) = (0.1, 0.8, 0, 0)
        _Clock ("Clock", Float) = 0
        _UseTime ("Run on game time", Float) = 0
        _Seed ("Seed", Float) = 0
        _Cover ("How solid", Range(0, 1)) = 0.8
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

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            half4 _Core, _Mid, _Edge;
            float _Age, _Clock, _UseTime, _Seed, _Cover;
            float4 _Cells, _Flow, _Fade;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Repeats every 'per' along x, so it joins up round a ring.
            float noise(float2 p, float per)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float x0 = i.x - per * floor(i.x / per), x1 = (i.x + 1) - per * floor((i.x + 1) / per);
                return lerp(lerp(hash(float2(x0, i.y)), hash(float2(x1, i.y)), f.x),
                            lerp(hash(float2(x0, i.y + 1)), hash(float2(x1, i.y + 1)), f.x), f.y);
            }

            half4 frag(v2f i) : SV_Target
            {
                float clock = _Clock + _Time.y * _UseTime;
                float2 p = i.uv * _Cells.xy + _Flow.xy * clock + float2(0, _Seed);
                p = floor(p * 4) / 4;
                float n = noise(p, _Cells.x) * 0.65 + noise(p * 2, _Cells.x * 2) * 0.35;

                float shape = saturate(i.uv.y / max(0.001, _Fade.x)) * saturate((1 - i.uv.y) / max(0.001, _Fade.y)) * i.color.a;
                if (_Fade.z > 0) shape *= saturate(i.uv.x / _Fade.z) * saturate((1 - i.uv.x) / _Fade.z);

                float k = shape * 0.8 + (n - 0.5) * 1.1 * saturate(shape * 2.5) - lerp(0.1, 1.2, _Age);
                clip(k);
                half3 rgb = k < 0.14 ? _Edge.rgb : k < 0.5 ? _Mid.rgb * (0.75 + k * 0.6) : _Core.rgb;
                half a = k < 0.14 ? _Cover : k < 0.5 ? _Cover * 0.6 : _Cover * 0.35;
                return half4(rgb * i.color.rgb, a);
            }
            ENDCG
        }
    }
}

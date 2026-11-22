// Broken rock and shards (HellFx): flat-shaded facets that glow while they're hot and cool to stone. _Heat for a mesh, the
// particle's alpha for debris.
Shader "Hellbent/HellRock"
{
    Properties
    {
        _Stone ("Stone", Color) = (0.16, 0.11, 0.12, 1)
        _Core ("Hot", Color) = (1, 0.9, 0.5, 1)
        _Mid ("Cooling", Color) = (1, 0.4, 0.08, 1)
        _Heat ("Heat", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float up : TEXCOORD1; fixed4 color : COLOR; };

            half4 _Stone, _Core, _Mid;
            half _Heat;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.up = v.uv.y;
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half lit = dot(normalize(i.normal), normalize(float3(0.4, 0.9, -0.3))) * 0.5 + 0.5;
                lit = floor(lit * 3 + 0.5) / 3;
                half heat = saturate(_Heat * i.color.a * i.color.a * 1.5 - i.up * 0.75);
                half3 rgb = _Stone.rgb * (0.45 + lit * 1.1);
                rgb = heat > 0.66 ? _Core.rgb : heat > 0.3 ? _Mid.rgb * (0.7 + lit * 0.4) : lerp(rgb, _Mid.rgb * 0.4, step(0.12, heat) * 0.6);
                return half4(rgb, 1);
            }
            ENDCG
        }
    }
}

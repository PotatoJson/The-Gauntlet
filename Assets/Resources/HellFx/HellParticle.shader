// Particles of the same fire (HellFx): the texture's red is heat, banded into the three colours; the particle's alpha burns it
// away from the coolest part in, rather than fading it.
Shader "Hellbent/HellParticle"
{
    Properties
    {
        _MainTex ("Heat (R), shape (A)", 2D) = "white" {}
        _Core ("Core", Color) = (1, 0.95, 0.7, 1)
        _Mid ("Body", Color) = (1, 0.5, 0.1, 1)
        _Edge ("Rim", Color) = (0.4, 0.06, 0.03, 1)
        _Cover ("How solid", Range(0, 1)) = 0.7
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1" "IgnoreProjector"="True" }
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

            sampler2D _MainTex;
            half4 _Core, _Mid, _Edge;
            half _Cover;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.uv);
                clip(tex.a - 0.5);
                half k = tex.r - (1 - i.color.a);
                clip(k - 0.02);
                half3 rgb = k < 0.3 ? _Edge.rgb : k < 0.62 ? _Mid.rgb : _Core.rgb;
                return half4(rgb * i.color.rgb, k < 0.3 ? _Cover : _Cover * 0.6);
            }
            ENDCG
        }
    }
}

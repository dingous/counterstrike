Shader "FirstShoot/CombatSparks"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct InputVertex { float4 vertex : POSITION; half4 color : COLOR; half2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; half4 color : COLOR; half2 uv : TEXCOORD0; };
            Varyings vert(InputVertex v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Narrow tail, incandescent leading edge, softly tinted halo.
                half2 p = i.uv;
                p.x *= 1.25h - .45h * p.y;
                half halo = saturate(1.0h - dot(p,p));
                half core = saturate(halo * 3.8h - 2.9h) * saturate(.72h + p.y);
                half alpha = halo * i.color.a;
                return half4((i.color.rgb + core * .72h) * alpha, alpha * .88h);
            }
            ENDCG
        }
    }
}

Shader "FirstShoot/DepthLaser"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(Vertex v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                half edge = abs(2 * i.uv.y - 1);
                half core = saturate(1 - 5 * edge);
                half glow = (1-edge)*(1-edge);
                half strength = (.25h * glow + .66h * core) * (1 - .28h * i.uv.x);
                return half4(1, .03h + core*.22h, .07h + core*.12h, .85h) * strength;
            }
            ENDCG
        }
    }
}

Shader "FirstShoot/Grip"
{
    Properties { _MainTex ("Fabric", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Varying { float4 position: SV_POSITION; float2 uv: TEXCOORD0; half3 light: TEXCOORD1; };
            Varying vert(appdata_base v)
            {
                Varying o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                half3 n = normalize(mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal)));
                half diffuse = saturate(dot(n,half3(-0.42,0.74,0.52)));
                half rim = 1-saturate(n.z);
                o.light = half3(0.48h + 1.6h*diffuse, rim*rim*rim, saturate(n.y));
                return o;
            }
            half4 frag(Varying i): SV_Target
            {
                half3 color = tex2D(_MainTex,i.uv).rgb * i.light.x;
                color += half3(0.015h,0.024h,0.033h) * (i.light.y + 0.42h*i.light.z);
                return half4(color,1);
            }
            ENDCG
        }
    }
}

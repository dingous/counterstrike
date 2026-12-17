Shader "FirstShoot/Uniform"
{
    Properties { _Tint ("Uniform", Color) = (1,1,1,1) }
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
            half4 _Tint;
            struct Input { float4 vertex: POSITION; float3 normal: NORMAL; half4 color: COLOR; };
            struct Output { float4 pos: SV_POSITION; half3 tint: COLOR; };
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = UnityObjectToWorldNormal(v.normal);
                float3 view = normalize(WorldSpaceViewDir(v.vertex));
                half key = saturate(dot(n,normalize(float3(-0.4,0.85,0.35)+view*0.7)));
                half edge = pow(1-saturate(dot(n,view)),3);
                half3 albedo = v.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                albedo = GammaToLinearSpace(albedo);
                #endif
                o.tint = albedo * _Tint.rgb * (0.67h + key * 1.1h) + half3(0.11h,0.135h,0.16h)*edge;
                return o;
            }
            half4 frag(Output i): SV_Target { return half4(i.tint,1); }
            ENDCG
        }
    }
}

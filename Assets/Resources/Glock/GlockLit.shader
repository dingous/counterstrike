Shader "Arena/Glock"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _MetallicMap ("Metallic", 2D) = "black" {}
        _RoughnessMap ("Roughness", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard noforwardadd nolightmap exclude_path:deferred
        #pragma target 3.0
        sampler2D _MainTex, _BumpMap, _MetallicMap, _RoughnessMap;
        struct Input { float2 uv_MainTex; };
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 uv = i.uv_MainTex;
            o.Albedo = tex2D(_MainTex, uv).rgb;
            o.Normal = UnpackNormal(tex2D(_BumpMap, uv));
            o.Metallic = tex2D(_MetallicMap, uv).r;
            o.Smoothness = 1.0h - tex2D(_RoughnessMap, uv).r;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}

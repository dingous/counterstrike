Shader "FirstShoot/Impact"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Pulse ("Death, damage, shot, aspect", Vector) = (0,0,0,1)
        _Flash ("Muzzle position", Vector) = (0.566,0.62,0,0)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Pulse;
            float4 _Flash;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = float2(v.texcoord.x, 1.0 - v.texcoord.y);
                return o;
            }

            // Each lane has a different viscosity, neck width and release time.
            // Coordinates are measured in screen heights so drops stay round.
            half4 curtain(float2 uv, float time, float aspect, half edge)
            {
                float x = uv.x * aspect;
                float lane = x * 13.0 + 0.27;
                float seed = frac((floor(lane) + 1.0) * 0.618034);
                float speed = frac(seed * (seed + 8.37));
                float drift = 0.085 * sin(uv.y * 16.0 + seed * 23.0);
                float dx = (frac(lane) - 0.5 + drift + 0.2 * (seed - 0.5)) / 13.0;
                float progress = saturate(time * 1.36 - 0.07);
                float wave = 0.032 * sin(x * 21.0 + time * 4.0) + 0.015 * sin(x * 49.0);
                float front = progress * (0.67 + 0.55 * progress) + wave - 0.055;
                float run = saturate((time - seed * 0.16) * 3.7);
                float tip = front + run * (0.035 + 0.36 * speed);
                float radius = 0.006 + 0.014 * seed;
                float dy = uv.y - tip;
                float neck = radius * (0.42 + 0.58 * smoothstep(-0.04, 0.0, dy));
                float stem = length(float2(dx, max(dy, 0.0))) - neck;
                float pool = uv.y - front;
                // A soft union blends each run into the leading edge.
                float seam = saturate(1.0 - abs(pool - stem) * 24.0);
                float dist = min(pool, stem) - 0.0104 * seam * seam;

                float fall = saturate((time - 0.19 - 0.30 * seed) * 2.8);
                float bead = length(float2(dx, dy - fall * fall * 0.75)) - radius * 0.52;
                dist = min(dist, bead);
                half coverage = 1.0h - smoothstep(-0.002, 0.002, dist);
                half gloss = saturate(1.0 - abs(dist + 0.005) * 260.0);
                half rim = saturate(1.0 + dist * 16.0);
                half3 red = lerp(half3(0.085, 0.001, 0.009), half3(0.49, 0.008, 0.022), rim);
                red += gloss * half3(0.23, 0.043, 0.033);
                red *= 1.0h - 0.55h * edge;
                half opacity = saturate(0.16h + edge * 0.31h + coverage * 0.70h);
                return half4(red * opacity, opacity);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half2 p = abs(i.uv * 2.0 - 1.0);
                half edge = saturate(dot(p * p, p * p));
                UNITY_BRANCH
                if (_Pulse.x > 0.0)
                    return curtain(i.uv, _Pulse.x, _Pulse.w, edge);

                half wound = _Pulse.y * edge * 0.82h;
                half2 d = (i.uv - _Flash.xy) * float2(_Pulse.w, 1.0);
                half glow = saturate(1.0h - dot(d, d) * 16.0h);
                half flash = glow * glow * _Pulse.z * _Pulse.z * 0.29h;
                half3 tint = wound * half3(0.72, 0.006, 0.012) + flash * half3(1.0, 0.57, 0.19);
                return half4(tint, wound + flash);
            }
            ENDCG
        }
    }
}

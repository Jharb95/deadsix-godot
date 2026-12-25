// Body cam footage: a cheap wide lens. The picture bulges, the corners go dark, and there's noise in it.
Shader "DeadSix/BodyCam"
{
    Properties
    {
        [PerRendererData] _MainTex("What the camera sees", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct Corner
            {
                float4 at : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Seen
            {
                float4 at : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Seen Vert(Corner v)
            {
                Seen o;
                o.at = UnityObjectToClipPos(v.at);
                o.uv = v.uv;
                return o;
            }

            float Any(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            half4 Frag(Seen i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float far = dot(p, p);
                float2 uv = 0.5 + p * (0.80 + 0.42 * far);
                float3 c;
                c.r = tex2D(_MainTex, uv + p * 0.004).r;
                c.g = tex2D(_MainTex, uv).g;
                c.b = tex2D(_MainTex, uv - p * 0.004).b;
                c = LinearToGammaSpace(c);
                float grey = dot(c, float3(0.3, 0.59, 0.11));
                c = lerp(grey.xxx, c, 0.72) * float3(0.94, 1.03, 1.0);
                c = c * 1.25 + 0.015;
                c += (Any(floor(i.uv * float2(512, 288)) + frac(_Time.y) * 91.0) - 0.5) * 0.07;
                c *= 0.96 + 0.04 * sin(i.uv.y * 900.0);
                c *= 1.0 - smoothstep(0.18, 0.52, far);
                return half4(GammaToLinearSpace(max(c, 0)), 1);
            }
            ENDHLSL
        }
    }
}

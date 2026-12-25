// The round map in the corner: a picture of the city from above, turned so that forward is up. The picture is made darker and
// greyer so the marks on it stand out.
Shader "DeadSix/Minimap"
{
    Properties
    {
        [PerRendererData] _MainTex("Picture from above", 2D) = "black" {}
        _Middle("You, on the picture", Vector) = (0.5, 0.5, 0, 0)
        _Turn("Where you look, in radians", Float) = 0
        _Zoom("How much of the picture fits across", Float) = 0.5
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Middle;
            float _Turn, _Zoom;

            struct Corner
            {
                float4 at : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Point
            {
                float4 at : SV_POSITION;
                float2 uv : TEXCOORD0;
                float alpha : TEXCOORD1;
                nointerpolation float light : TEXCOORD2;
            };

            Point Vert(Corner v)
            {
                Point o;
                o.at = UnityObjectToClipPos(v.at);
                o.uv = v.uv;
                o.alpha = v.color.a;
                // the smallest copy of the picture is one dot with its average color: a city at night would be too dark to read
                float3 average = LinearToGammaSpace(tex2Dlod(_MainTex, float4(0.5, 0.5, 0, 12)).rgb);
                o.light = 0.85 * clamp(0.3 / max(dot(average, float3(0.3, 0.59, 0.11)), 0.01), 1, 3);
                return o;
            }

            half4 Frag(Point i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float far = length(p);
                float s = sin(_Turn), c = cos(_Turn);
                float2 uv = _Middle.xy + float2(p.x * c + p.y * s, p.y * c - p.x * s) * _Zoom;
                float3 color = LinearToGammaSpace(tex2Dgrad(_MainTex, uv, ddx(uv), ddy(uv)).rgb) * i.light;
                color = (color - 0.5) * 1.15 + 0.5;
                color = max(lerp(dot(color, float3(0.333, 0.333, 0.333)).xxx, color, 0.6), 0);
                if (any(uv < 0) || any(uv > 1))
                    color = float3(0.06, 0.06, 0.07);
                float inside = 1 - smoothstep(0.47, 0.475, far);
                float ring = smoothstep(0.455, 0.465, far) * (1 - smoothstep(0.49, 0.5, far));
                color = lerp(color, float3(0.75, 0.2, 0.15), ring);
                return half4(GammaToLinearSpace(color), max(inside * 0.92, ring) * (1 - smoothstep(0.495, 0.5, far)) * i.alpha);
            }
            ENDHLSL
        }
    }
}

// The silver on a lottery ticket. _Worn says where it has been rubbed off: 0 not at all, 1 down to the paper. The edge crumbles
// instead of being smooth, throws a small shadow on the paper, and the whole layer shines where the coin is.
Shader "DeadSix/Silver"
{
    Properties
    {
        [PerRendererData] _MainTex("The silver", 2D) = "gray" {}
        _Worn("Rubbed off", 2D) = "black" {}
        _Coin("Where the coin is", Vector) = (0.5, 0.5, 0, 0)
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
            sampler2D _Worn;
            float4 _Coin;

            struct Corner
            {
                float4 at : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Seen
            {
                float4 at : SV_POSITION;
                float2 uv : TEXCOORD0;
                float alpha : TEXCOORD1;
            };

            Seen Vert(Corner v)
            {
                Seen o;
                o.at = UnityObjectToClipPos(v.at);
                o.uv = v.uv;
                o.alpha = v.color.a;
                return o;
            }

            float Grain(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float4 h = frac(sin(float4(dot(c, float2(12.99, 78.23)), dot(c + float2(1, 0), float2(12.99, 78.23)), dot(c + float2(0, 1), float2(12.99, 78.23)),
                    dot(c + float2(1, 1), float2(12.99, 78.23)))) * 43758.55);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }

            // how much silver is left here
            float Left(float2 uv, float grain)
            {
                return 1 - smoothstep(0.42, 0.52, tex2Dlod(_Worn, float4(uv, 0, 0)).r + (grain - 0.5) * 0.42);
            }

            half4 Frag(Seen i) : SV_Target
            {
                float2 fine = i.uv * float2(4, 3);
                float grain = Grain(fine * 34) * 0.6 + Grain(fine * 78) * 0.4;
                float left = Left(i.uv, grain);
                float above = Left(i.uv + float2(-0.0035, 0.0047), grain);             // the light comes from the top left
                float3 color = tex2D(_MainTex, i.uv).rgb;
                float2 to = (i.uv - _Coin.xy) * float2(4, 3) / 3;
                color *= 0.92 + 0.42 * exp(-dot(to, to) * 9);
                color *= 1 + 0.55 * (left - above);                                   // a bright rim on one side of a scratch
                float shadow = above * (1 - left) * 0.34;
                float alpha = left + shadow;
                return half4(alpha > 0.001 ? color * left / alpha : color, alpha * i.alpha);
            }
            ENDHLSL
        }
    }
}

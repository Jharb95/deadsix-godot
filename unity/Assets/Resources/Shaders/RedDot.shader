// The glass of a red dot sight. A real red dot is focused far away: it stays on the target even if your eye
// moves, and slides out of the glass when you look from the side. So the dot is drawn by direction (where you
// look compared to where the gun points), not at a spot on the glass.
Shader "DeadSix/RedDot"
{
    Properties
    {
        _Ring("Ring instead of a dot", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Ring;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 look : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(at);
                o.look = at - GetCameraPositionWS();
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 look = normalize(i.look);
                float3 axis = TransformObjectToWorldDir(float3(0, 0, -1));     // guns point along their own -z
                float f = max(dot(look, axis), 0.001);
                float d = length(look / f - axis);
                float px = max(fwidth(d), 0.00001);
                float core = _Ring > 0.5 ? 0.0034 : 0.0050;
                float spot = 1.0 - smoothstep(core - px, core + px, d);
                float glow = exp(-d * d / (core * core * 5.0)) * 0.55;
                if (_Ring > 0.5)
                {
                    float w = 0.0019;
                    float r = abs(d - 0.030);
                    spot = max(spot, 1.0 - smoothstep(w - px, w + px, r));
                    glow = max(glow, exp(-r * r / 0.00002) * 0.25);
                }
                float a = saturate(spot + glow);
                // faint coated-glass tint, stronger when seen from the side
                float side = pow(1.0 - abs(dot(look, normalize(i.normalWS))), 3.0);
                float glass = 0.05 + 0.4 * side;
                float3 color = lerp(float3(0.030, 0.055, 0.070), float3(1.0, 0.0, 0.0) * 1.3, smoothstep(0.0, 0.25, a));
                return half4(color, max(a, glass));
            }
            ENDHLSL
        }
    }
}

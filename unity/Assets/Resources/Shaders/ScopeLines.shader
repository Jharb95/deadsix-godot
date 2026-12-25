// Looking through a sniper scope, part 2. Drawn after the gun: the lines you aim with, and the soft black edge.
Shader "DeadSix/ScopeLines"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+100" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Scope.hlsl"

            float Line(float2 p, float2 a, float2 b, float w, float px)
            {
                float2 ab = b - a;
                float t = saturate(dot(p - a, ab) / dot(ab, ab));
                return 1.0 - smoothstep(w - px, w + px, length(p - a - ab * t));
            }

            float Chevron(float2 p, float2 at, float s, float w, float px)
            {
                return max(Line(p, at, at + float2(-s, s * 1.25), w, px), Line(p, at, at + float2(s, s * 1.25), w, px));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 at = i.at;
                float r = length(at - _Center.xy) / _Radius;
                float2 q = float2(at.x, -at.y) / _Radius;       // y down. The aim point is always the middle of the screen
                float px = fwidth(q.y);
                float ink = 0.0;
                float lit = 0.0;
                if (_Pso > 0.5)
                {
                    // SVD: chevrons with a side scale and a range finder
                    ink = Chevron(q, float2(0, 0), 0.030, 0.0022, px);
                    lit = ink;
                    float2 m = float2(abs(q.x), q.y);
                    for (int c = 1; c < 4; c++)
                        ink = max(ink, Chevron(q, float2(0.0, 0.10 * c + 0.02 * c * c), 0.022, 0.0020, px));
                    for (int k = 1; k <= 10; k++)
                    {
                        float x = 0.05 + 0.028 * k;
                        float h = (k == 5 || k == 10) ? 0.030 : 0.016;
                        ink = max(ink, Line(m, float2(x, 0.018), float2(x, 0.018 + h), 0.0016, px));
                    }
                    ink = max(ink, Line(m, float2(0.078, 0.018), float2(0.33, 0.018), 0.0016, px));
                    ink = max(ink, Line(q, float2(-0.46, 0.44), float2(-0.14, 0.44), 0.0018, px));
                    float t = saturate((q.x + 0.46) / 0.32);
                    float curve = 0.44 - 0.030 - 0.12 * t * t;
                    float inside = step(-0.46, q.x) * step(q.x, -0.14);
                    float along = 1.0 - smoothstep(0.0022 - px, 0.0022 + px, abs(q.y - curve));
                    float dash = step(abs(frac(t * 5.0) - 0.5), 0.05) * step(curve - 0.03, q.y) * step(q.y, curve);
                    ink = max(ink, inside * max(along, dash));
                }
                else
                {
                    // Barrett: mil-dot cross with heavy outer posts
                    float2 a = abs(q);
                    float thin = 0.0014;
                    ink = max(1.0 - smoothstep(thin - px, thin + px, a.x), 1.0 - smoothstep(thin - px, thin + px, a.y));
                    ink *= smoothstep(0.012, 0.016, length(q));
                    float post = 0.0075;
                    ink = max(ink, step(0.52, a.y) * (1.0 - smoothstep(post - px, post + px, a.x)));
                    ink = max(ink, step(0.52, a.x) * (1.0 - smoothstep(post - px, post + px, a.y)));
                    for (int k = 1; k < 5; k++)
                    {
                        float mil = 0.1 * k;
                        float d = min(length(float2(a.x - mil, a.y)), length(float2(a.x, a.y - mil)));
                        ink = max(ink, 1.0 - smoothstep(0.0062 - px, 0.0062 + px, d));
                    }
                    lit = 1.0 - smoothstep(0.0032 - px, 0.0032 + px, length(q));
                    ink = max(ink, lit);
                }
                // soft black ring; it slides a little when the gun kicks, like a real scope
                float edge = max(smoothstep(0.86, 0.99, r), smoothstep(0.90, 1.08, length(q)));
                float3 color = float3(0.85, 0.06, 0.03) * lit * (1.0 - edge);
                float hole = 1.0 - smoothstep(1.0 - px * 1.5, 1.0 + px * 1.5, r);
                return half4(color, max(max(ink, edge), 0.03) * hole * _Amount);
            }
            ENDHLSL
        }
    }
}

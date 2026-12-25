// Looking through a sniper scope, part 1. Drawn before the gun, over the whole screen: where the scope's glass is, it
// stops the gun from being drawn, so you see the zoomed world there. Everywhere else it darkens the world.
Shader "DeadSix/ScopeHole"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-100" "RenderType" = "Opaque" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Scope.hlsl"

            half4 Frag(Varyings i, out float depth : SV_Depth) : SV_Target
            {
                float r = length(i.at - _Center.xy) / _Radius;
                bool hole = r < 1.0 && _Amount > 0.5;
                depth = hole ? 1.0 - UNITY_RAW_FAR_CLIP_VALUE : UNITY_RAW_FAR_CLIP_VALUE;
                return half4(0, 0, 0, r < 1.0 ? 0 : 0.9 * _Amount);
            }
            ENDHLSL
        }
    }
}

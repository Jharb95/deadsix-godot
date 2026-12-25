// Light that adds to what's behind it: muzzle flashes, tracers and sparks.
Shader "DeadSix/Glow"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
        [HDR][MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Flat.hlsl"
            half4 Frag(Varyings i) : SV_Target
            {
                return Picture(i);
            }
            ENDHLSL
        }
    }
}

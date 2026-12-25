// Flat see-through things: bullet holes, blood on the ground, dust and drops of blood in the air.
// _Lit: how much the sun and sky light it (0 = always the same brightness).
Shader "DeadSix/Stain"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Lit("How much light matters", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Flat.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = Picture(i);
                half3 light = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * saturate(_MainLightPosition.y);
                c.rgb *= lerp(half3(1, 1, 1), light, _Lit);
                return c;
            }
            ENDHLSL
        }
    }
}

Shader "DeadSix/Roam/DaySky"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Pass
        {
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Resources/City/CityLook.hlsl"
            float4 _DSRoamSky;
            float3 _Sunward;
            struct Varyings { float4 pos:SV_POSITION; float3 way:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p);
                o.way = p;
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                float3 v = normalize(i.way);
                float y = saturate(v.y);
                float3 t = SkyPicture(Flip(v), 0);
                float3 low = SkyPicture(Flip(v), 6);
                float3 weights = float3(.25,.61,.14);
                float shape = clamp(dot(t,weights) / max(.05,dot(low,weights)), .45, 1.6);
                float cloud = saturate((t.r - t.b * .61) * 2.7);
                float3 daylight = lerp(float3(.83,.91,1), float3(.12,.37,.78), pow(y,.48));
                daylight = lerp(daylight, float3(.99,1,1.06),cloud*.92);
                daylight *= shape;
                float sun = saturate(dot(v,_Sunward));
                daylight += float3(1,.87,.66) * (.46 * pow(sun,16) + 1.87 * pow(sun,380) + 7 * smoothstep(.9998,.99998,sun));
                float3 grey = lerp(float3(.69,.76,.83),float3(.30,.38,.51),y) * shape;
                float3 overcast = lerp(grey * float3(.09,.13,.23), grey, _DSRoamSky.x);
                float3 sky = lerp(daylight,overcast,_DSRoamSky.z);
                float3 horizon = lerp(float3(.07,.10,.17),float3(.48,.61,.74), _DSRoamSky.x);
                return half4(lerp(horizon,sky,smoothstep(-.07,.02,v.y)),1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

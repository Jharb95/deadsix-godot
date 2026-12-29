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
            float4 _Season;         // the color of the season's sky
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
                daylight *= shape * _Season.rgb;
                float sun = saturate(dot(v,_Sunward));
                daylight += float3(1,.87,.66) * (.46 * pow(sun,16) + 1.87 * pow(sun,380) + 7 * smoothstep(.9998,.99998,sun));
                // x: how much day it is, z: a storm, w: the red of sunrise and sunset. A clear night is the city's own sky.
                float3 night = Heaven(Flip(v), normalize(float3(0.45078957, 0.62108785, 0.64112294)));
                float toSun = saturate(dot(normalize(float3(v.x,0,v.z) + 1e-5), normalize(float3(_Sunward.x,0,_Sunward.z) + 1e-5)));
                float3 red = float3(1,.46,.18) * (_DSRoamSky.w * exp(-y * 5.0) * (.22 + .78 * toSun * toSun));
                float3 clear = lerp(night, daylight, _DSRoamSky.x) + red;
                float3 grey = lerp(float3(.69,.76,.83),float3(.30,.38,.51),y) * shape;
                float3 overcast = lerp(grey * float3(.09,.13,.23), grey, _DSRoamSky.x);
                float3 sky = lerp(clear,overcast,_DSRoamSky.z);
                float3 horizon = lerp(float3(.07,.10,.17),float3(.48,.61,.74), _DSRoamSky.x) + red * .6;
                float3 all = lerp(horizon,sky,smoothstep(-.07,.02,v.y));
                return half4(lerp(all, night + red, (1 - _DSRoamSky.x) * (1 - _DSRoamSky.z)),1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

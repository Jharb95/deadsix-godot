Shader "DeadSixGraphics/Asphalt"
{
    Properties
    {
        [MainTexture] _BaseMap("Existing road albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Road tint",Color) = (.36,.36,.36,1)
        [NoScaleOffset] _DSGDetail("Slopes, aggregate and hollows",2D) = "gray" {}
        _Smoothness("Water coverage",Range(0,1)) = .55
        [HideInInspector] _Cull("Cull",Float) = 2
        [HideInInspector] _ZWrite("Depth",Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "UniversalMaterialType"="ComplexLit" }
        Pass
        {
            Name "Road"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment RoadFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            // URP 17.7 supplies the regular Lit vertex path, shadow coordinates,
            // probe or baked GI and the PBR light loop for forward-only objects.
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            TEXTURE2D(_DSGDetail);
            SAMPLER(sampler_DSGDetail);
            TEXTURE2D(_DSGReflection);
            SAMPLER(sampler_DSGReflection);
            float4x4 _DSGReflectionVP;
            float _DSGReflectionStrength;

            half4 RoadFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                InputData d;
                InitializeInputData(input, half3(0,0,1), d);
                float2 p = d.positionWS.xz;
                float2 rotated = float2(.8*p.x-.6*p.y,.6*p.x+.8*p.y);
                half4 grit = SAMPLE_TEXTURE2D(_DSGDetail,sampler_DSGDetail,p/1.58);
                half4 stone = SAMPLE_TEXTURE2D(_DSGDetail,sampler_DSGDetail,rotated/4.27+.38);
                half basin = SAMPLE_TEXTURE2D(_DSGDetail,sampler_DSGDetail,p/16.0+stone.a*.028).a;
                half stain = SAMPLE_TEXTURE2D(_DSGDetail,sampler_DSGDetail,rotated/43.6).a;
                half low = .57*basin+.29*stain+.14*stone.a;
                half water = smoothstep(.19,.79,_Smoothness+1.25*(low-.5)+.08*(stone.b-.5))*saturate(_Smoothness*5);
                half pool = water*smoothstep(.53,.74,low+.30*(_Smoothness-.53)+.12*(stone.a-.5));
                half grain = grit.b-.5+.39*(stone.b-.5);
                half roughness = lerp(.85+.10*grain,.25+.08*grain,water);
                roughness = lerp(roughness,.045,pool);

                // World projection works on road meshes without usable tangents.
                // Normals flatten where water rises above the aggregate.
                half2 slope = (.16*(grit.rg-.5)+.068*(stone.rg-.5))*(1-.95*pool);
                d.normalWS = normalize(d.normalWS+half3(slope.x,0,slope.y));
                InitializeBakedGIData(input,d);
                SurfaceData road = (SurfaceData)0;
                road.albedo = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb*_BaseColor.rgb;
                road.albedo *= (1.16+.56*grain+.36*(stone.a-.5)+.31*(stain-.5))*(1-.30*water);
                road.smoothness = saturate(1-roughness);
                road.occlusion = saturate(1+.21*grain);
                road.normalTS = half3(0,0,1);
                road.alpha = 1;
                // Planar reflections supply the specular sky. Avoid adding a second sky from the probe.
                float3 color = UniversalFragmentPBR(d,road,false,true,false,false,true,false,false).rgb;
                // Diffuse sky fill keeps the grit visible under the warehouse shadow.
                color += road.albedo * float3(.075,.10,.145) * road.occlusion;
                UNITY_BRANCH if (_DSGReflectionStrength>0 && water>.01)
                {
                    float4 q = mul(_DSGReflectionVP,float4(d.positionWS,1));
                    float2 uv = .5+.5*q.xy/max(q.w,.0001);
                    uv += mul((float3x3)UNITY_MATRIX_V,float3(slope.x,0,slope.y)).xy*.082;
                    float2 edge = min(uv,1-uv);
                    float valid = smoothstep(0,.055,min(edge.x,edge.y))*step(.0001,q.w);
                    float grazing = 1-saturate(dot(d.normalWS,d.viewDirectionWS));
                    float fresnel = .084+.916*grazing*grazing*grazing*grazing*grazing;
                    float coverage = water*(.32+.68*pool);
                    float3 mirror = SAMPLE_TEXTURE2D_LOD(_DSGReflection,sampler_DSGReflection,
                                                        saturate(uv),saturate(roughness-.045)*12).rgb;
                    color = lerp(color,mirror,saturate(valid*coverage*fresnel*_DSGReflectionStrength));
                }
                return half4(ClampExposed(d.preExposureMultiplier*BlendDistanceFog(color,input.positionCS)),1);
            }
            ENDHLSL
        }
        // Use the geometric road normal for the AO prepass. Tiny aggregate
        // belongs in lighting, not in the large-scale occlusion estimate.
        UsePass "Universal Render Pipeline/Complex Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Complex Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Complex Lit/DepthNormalsOnly"
        UsePass "Universal Render Pipeline/Complex Lit/MotionVectors"
    }
    Fallback Off
}

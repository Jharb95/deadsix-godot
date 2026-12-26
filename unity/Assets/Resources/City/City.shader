// Everything in the loot city. How it looks is in CityLook.hlsl; this lets Unity's lights and shadows fall on it.
// _Kind: 0 solid, 1 windows, 2 things with holes, 3 glass, 4 water. CityMap.cs makes the five materials.
Shader "DeadSix/City"
{
    Properties
    {
        _Kind("What it is", Float) = 0
        [HideInInspector] _From("Blend from", Float) = 1
        [HideInInspector] _To("Blend to", Float) = 0
        [HideInInspector] _Depth("Writes depth", Float) = 1
        [HideInInspector] _Sides("Which sides are drawn", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Kind;
            float _From;
            float _To;
            float _Depth;
            float _Sides;
        CBUFFER_END

        #include "CityLook.hlsl"

        struct Attributes
        {
            float3 at : POSITION;
            float3 normal : NORMAL;
            float4 color : COLOR;
            float2 uv : TEXCOORD0;
            float4 more : TEXCOORD1;            // which look, which room, how big the window is
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 at : TEXCOORD0;              // these two the Godot way round
            float3 normal : TEXCOORD1;
            float4 color : TEXCOORD2;
            float2 uv : TEXCOORD3;
            nointerpolation float4 more : TEXCOORD4;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        // In the game the city is made of big blocks that stand at 0, 0, 0. In the editor furniture is on its own and can be anywhere.
        Varyings Vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 at = TransformObjectToWorld(v.at);
            o.positionCS = TransformWorldToHClip(at);
            o.at = Flip(at);
            o.normal = Flip(TransformObjectToWorldNormal(v.normal));
            o.color = v.color;
            o.uv = v.uv;
            o.more = v.more;
            return o;
        }

        int LookOf(Varyings i) { return (int)(i.more.x * 255.0 + 0.5); }
        int RoomOf(Varyings i) { return (int)(i.more.y * 255.0 + 0.5); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_From] [_To]
            ZWrite [_Depth]
            Cull [_Sides]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _EXPOSURE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normal), eye = Flip(GetCameraPositionWS()), mirror = 0;
                int kind = (int)(_Kind + 0.5);
                if (kind >= 2 && !front)
                    n = -n;
                Surf s = (Surf)0;
                if (kind == 0)
                    s = Look(i.at, n, i.color, i.uv, LookOf(i), RoomOf(i), eye);
                else if (kind == 1)
                    s = Window(i.at, n, i.color, i.uv, i.more.zw * 12.75, RoomOf(i), eye, mirror);
                else if (kind == 2)
                {
                    s = Holed(i.at, n, i.color, i.uv, LookOf(i), RoomOf(i), eye);
                    clip(s.alpha - 0.4);
                    s.alpha = 1.0;
                }
                else if (kind == 3)
                    s = Glass(i.at, n, i.color, i.uv, LookOf(i), RoomOf(i), eye);
                else
                    s = Water(i.at, RoomOf(i), eye, _Time.y, mirror);
                bool own = kind == 1 || kind == 4;                      // windows and water work out what they reflect themselves

                // Reflections of the sky only where you can see it. Unity lets one number, 'occlusion', dim both those and the
                // baked light, so the light is made stronger by as much.
                half open = lerp(0.12, 1.0, s.sky);
                SurfaceData d = (SurfaceData)0;
                d.albedo = s.color;
                d.metallic = s.metal;
                d.smoothness = 1.0 - s.rough;
                d.normalTS = half3(0, 0, 1);
                d.emission = s.glow + mirror;
                d.occlusion = open;
                d.alpha = s.alpha;
                InputData p = (InputData)0;
                p.positionWS = Flip(i.at);
                p.positionCS = i.positionCS;
                p.normalWS = Flip(s.normal);
                p.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p.positionWS);
                p.shadowCoord = TransformWorldToShadowCoord(p.positionWS);
                p.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                p.bakedGI = s.light / open;
                p.shadowMask = half4(1, 1, 1, 1);
                p.preExposureMultiplier = GetPreExposureMultiplier();
                half4 c = UniversalFragmentPBR(p, d, false, true, false, false, true, kind >= 3, !own);
                c.rgb = ClampExposed(p.preExposureMultiplier * BlendDistanceFog(c.rgb, i.positionCS));
                return half4(clamp(c.rgb, 0.0, 60.0), s.alpha);        // one pixel that's far too bright becomes a flash with bloom
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVert(Attributes v) : SV_POSITION
            {
                float3 at = TransformObjectToWorld(v.at), normal = TransformObjectToWorldNormal(v.normal);
                UNITY_SETUP_INSTANCE_ID(v);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 light = normalize(_LightPosition - at);
                #else
                    float3 light = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(at, normal, light)));
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Sides]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag

            half DepthFrag(Varyings i) : SV_Target
            {
                if (_Kind > 1.5)
                    clip(Holed(i.at, normalize(i.normal), i.color, i.uv, LookOf(i), RoomOf(i), Flip(GetCameraPositionWS())).alpha - 0.4);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Sides]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            half4 NormalFrag(Varyings i) : SV_Target
            {
                if (_Kind > 1.5)
                    clip(Holed(i.at, normalize(i.normal), i.color, i.uv, LookOf(i), RoomOf(i), Flip(GetCameraPositionWS())).alpha - 0.4);
                return half4(PackNormalWSToTexture(normalize(Flip(i.normal))), 0);
            }
            ENDHLSL
        }
    }
}

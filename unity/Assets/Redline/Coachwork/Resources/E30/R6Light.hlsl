// R6 chassis-space rain, clear coat and glass for the Dead Six URP camera.
#ifndef REDLINE_CAR_LIGHT
#define REDLINE_CAR_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct R6Vertex
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float2 texcoord : TEXCOORD0;
};

float3 R6Probe(float3 direction, float lod)
{
    half4 rgbm = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, direction, lod);
    return max(0,DecodeHDREnvironment(rgbm, unity_SpecCube0_HDR));
}

float3 R6LightDirection()
{
    return dot(_MainLightPosition.xyz, _MainLightPosition.xyz) > .1
        ? _MainLightPosition.xyz : normalize(float3(.36,.75,.33));
}

float4 _DSRoamSky;
#define _R6Night (.72*(1.0-_DSRoamSky.x))
float _R6Weather, _R6Club, _R6Headlights, _R6StopLamps, _R6ReverseLamps, _R6WashPhase;
static const float _Studio=0;

float3 CircuitIrradiance(float3 world)
{
    // Use local probes in the city and garages instead of alpine light maps.
    return _R6Night * min(.45, SampleSH(half3(0,1,0)));
}

// A single cell contains one irregular drop with an individual lifetime and
// settling speed. Stay clear of cell edges and fade when the film is subpixel.
float4 WaterBeads(float2 panel,float frequency,float drain,float age)
{
    float2 uv=panel*frequency;
    float texel=max(fwidth(uv.x),fwidth(uv.y));
    float visible=1-smoothstep(.13,.58,texel);
    float3 seed=frac(float3(floor(uv).xy,floor(uv.x))*float3(.1031,.1030,.0973));
    seed+=dot(seed,seed.yzx+33.33);
    seed=frac((seed.xxy+seed.yzz)*seed.zyx);
    float t=frac(seed.z+_Time.y*(.29+.38*seed.x));
    float alive=smoothstep(.005,.16,t)*(1-smoothstep(.76,.99,t));
    float onset=smoothstep(.02,.125,age-.44*seed.y);
    float2 c=frac(uv)-.5;
    c.x-=(seed.x-.5)*.56;
    c.y-=(seed.y-.5)*(.52-.26*drain)+(.12-.26*t*t)*drain;
    float radius=.042+.147*seed.z*seed.z;
    float2 u=c/radius;
    u.y*=1-.26*drain;
    float aa=max(.045,texel*.54/radius);
    float r=length(u);
    float wet=visible*alive*onset;
    float cover=(1-smoothstep(1-aa,1+aa,r))*wet;
    float catchLight=exp2(-dot(u-float2(-.24,.38),u-float2(-.24,.38))*17);
    float rim=exp2(-pow(abs(r-.70)*5,2))*saturate(-u.y);
    return float4(u*cover,cover,(catchLight+rim*.40)*cover);
}
#endif



// Shared by the two scope shaders. Both are on a square right in front of the gun camera that covers the whole screen.
#ifndef DEADSIX_SCOPE_INCLUDED
#define DEADSIX_SCOPE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Set by ScopeView. Positions are measured from the middle of the screen, in screen heights, y up.
float4 _Center;
float _Radius;
float _Amount;
float _Pso;
float _Cover;       // the square is this many screen heights wide

struct Attributes
{
    float4 positionOS : POSITION;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 at : TEXCOORD0;
};

Varyings Vert(Attributes v)
{
    Varyings o;
    o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
    o.at = v.positionOS.xy * _Cover;
    return o;
}
#endif

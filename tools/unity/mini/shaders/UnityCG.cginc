// The few things our screen shaders use from Unity's own file of this name, for check_shaders.py.
cbuffer UnityCGStandIn
{
    float4x4 unity_MatrixVP, unity_ObjectToWorld;
    float4 _Time, _ScreenParams;
};
float4 UnityObjectToClipPos(float4 at) { return mul(unity_MatrixVP, mul(unity_ObjectToWorld, float4(at.xyz, 1.0))); }
float3 LinearToGammaSpace(float3 c) { return max(1.055 * pow(max(c, 0.0), 0.416666667) - 0.055, 0.0); }
float3 GammaToLinearSpace(float3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
#ifndef MICROSOFT
#define tex2Dlod(picture, at) tex2D(picture, (at).xy)      // this compiler does not know it
#endif

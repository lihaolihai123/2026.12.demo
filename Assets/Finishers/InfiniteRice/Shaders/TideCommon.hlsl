#ifndef IR_COMMON
#define IR_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float4 _RiceClock; // frame, stage, pressure, light impulse
float4 _IRBowl;  // local world center, scale
float4 _IRRoot;
float4 _IRFluke;
float4 _IRTouch;
TEXTURE2D(_GrainNoise);SAMPLER(sampler_GrainNoise);
#define F (_RiceClock.x)
#define SETNUM (_RiceClock.y)
#define impact (_RiceClock.w)
#define PI2 6.283185307
float2 spun(float2 p,float r){float s,c;sincos(r,s,c);return mul(float2x2(c,-s,s,c),p);}
float pulse(float t,float r){return exp2(-t*t/(r*r));}
float n2(float2 p){return SAMPLE_TEXTURE2D_LOD(_GrainNoise,sampler_GrainNoise,(p+.5)/256.,0).x;}
float n3(float3 p){
    float3 u=floor(p);float3 f=frac(p);f=f*f*(3.-2.*f);
    float2 nu=u.xy+float2(37,17)*u.z+f.xy;
    float2 a=SAMPLE_TEXTURE2D_LOD(_GrainNoise,sampler_GrainNoise,(nu+.5)/256.,0).rg;
    return lerp(a.x,a.y,f.z);
}
float fbm2(float2 p){
    return .54*n2(p)+.264*n2(p*2.21)+.129*n2(p*4.63)+.067*n2(p*9.17);
}
float hash12(float2 p){
    float3 q=frac(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);
}
float3 softClip(float3 rgb){
    float3 high=max(rgb-.68,0);
    return min(rgb,.68)+.41*high/(.41+high)+.105*high;
}
float3 sunDir(){return normalize(float3(.35,.55,.72));}
float3 foamWhite(){return float3(.98,1.1,1.24);}
#endif

#ifndef ARMONIA_PROJECTION_INCLUDED
#define ARMONIA_PROJECTION_INCLUDED
// Unit disc in the optical plane. The mask blocks flux before the core focuses it.
float ArmoniaGoboMask(float2 uv,float4 gobo)
{
    if (gobo.x < .5 || gobo.y <= .001) return 1;
    float r=length(uv), aa=clamp(fwidth(r)*.9,.008,.042);
    float shape;
    if (gobo.x < 1.5) {
        shape=1-smoothstep(.125-aa,.125+aa,abs(r-.60));
    } else if (gobo.x < 2.5) {
        float ruled=abs(frac(dot(uv,float2(1.35,.71))+.5)-.5);
        shape=1-smoothstep(.16-aa,.16+aa,ruled);
    } else if (gobo.x < 3.5) {
        float field=sin(uv.x*6.1+sin(uv.y*3.4)*1.3)+cos(uv.y*6.7-uv.x*2.7)+.43*sin(dot(uv,float2(7.1,5.4)));
        shape=smoothstep(-.15-3*aa,-.15+3*aa,field);
    } else {
        float a=atan2(uv.y,uv.x+.00001);
        float boundary=.51+.21*cos(a*5);
        float petalBand=1-smoothstep(.105-aa,.105+aa,abs(r-boundary));
        shape=max(petalBand,1-smoothstep(.085,.14,r));
    }
    return lerp(1,shape,1-pow(1-saturate(gobo.y),2.3));
}
float ArmoniaCore(float2 uv,float4 gobo)
{
    float radius=lerp(.066,.77,saturate(gobo.z));
    return exp2(-1.6*dot(uv,uv)/(radius*radius))*saturate(gobo.w);
}
float ArmoniaProjectionGain(float2 uv,float4 gobo)
{
    float referenceCore=ArmoniaCore(uv,float4(0,0,.35,.55));
    return (gobo.x>.5 ? lerp(1,1.45,saturate(gobo.y)) : 1)*max(.08,1+1.45*(ArmoniaCore(uv,gobo)-referenceCore))*ArmoniaGoboMask(uv,gobo);
}
// Broad, feathered profile field. Keep the optical angle and wash response;
// lower the shoulder slightly more than the centre where colours overlap.
float ArmoniaProfileAir(float radiusSquared, float wash)
{
    float trim = lerp(.83, .71, smoothstep(.10, .82, radiusSquared));
    return lerp(trim, 1, wash);
}

float ArmoniaProfilePool(float wash)
{
    return lerp(.76, 1, wash);
}
#endif

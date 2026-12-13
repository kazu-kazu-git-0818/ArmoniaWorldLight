#ifndef PRISM_RIBBON_COLOR_INCLUDED
#define PRISM_RIBBON_COLOR_INCLUDED
float4 _Emission,_CenterGel,_TintB,_DeskRainbow;
float _Scheme,_RootHue,_ColorMix,_Spectrum,_Ribs;

#include "Assets/Preview/Resources/RearTruss/EnsembleOptics.cginc"
float4 _EmitterRGB,_EmitterTrim;
half3 NativeRibbonGel(float u, float ray)
{
    u=saturate(u);
    if(_DeskRainbow.x>.5)
    {
        float3 wheel=saturate(abs(frac(_DeskRainbow.y+u+float3(0,2.0/3,1.0/3))*6-3)-1);
        float3 rgb=_DeskRainbow.w*lerp(1,wheel,_DeskRainbow.z);
        #ifndef UNITY_COLORSPACE_GAMMA
        rgb=GammaToLinearSpace(rgb);
        #endif
        return rgb;
    }
    if(_Scheme>1.5 && _Scheme<2.5)
    {
        // Exact three gels on optical cores; blend between them only in air.
        float zone=2*u;
        if(ray>.5) zone=round(zone);
        return lerp(lerp(_Emission.rgb,_CenterGel.rgb,saturate(zone)),
                    _TintB.rgb,saturate(zone-1));
    }
    if(_Spectrum>.5)
    {
        float h=_RootHue+u*(_Ribs-1)/max(_Ribs,2);
        float3 rgb=saturate(abs(frac(h+float3(0,.6666667,.3333333))*6-3)-1);
        return .12+.88*rgb;
    }
    return lerp(_Emission.rgb,_TintB.rgb,smoothstep(0,1,u)*_ColorMix);
}
half3 RibbonGel(float u,float ray){return enTintValue(NativeRibbonGel(u,ray),_EmitterRGB,_EmitterTrim.x);}
#endif

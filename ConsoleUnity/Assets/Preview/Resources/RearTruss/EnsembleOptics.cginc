#ifndef AWL_ENSEMBLE_OPTICS
#define AWL_ENSEMBLE_OPTICS
float4 _EnsembleTint[116], _EnsembleAttr[116], _EnsembleTrim[116];
// Tint samples are premultiplied in linear light; hue knobs operate in display space.
float3 enTintValue(float3 source,float4 tint,float turn)
{

    if(tint.w<=0 && abs(turn)<.00001)return source;
    #ifdef UNITY_COLORSPACE_GAMMA
    float3 c=LinearToGammaSpace(GammaToLinearSpace(source)*(1-tint.w)+tint.rgb);
    #else
    float3 rgbLinear=source*(1-tint.w)+tint.rgb;
    if(abs(turn)<.00001)return rgbLinear;
    float3 c=LinearToGammaSpace(rgbLinear);
    #endif
    float hi=max(c.r,max(c.g,c.b)), lo=min(c.r,min(c.g,c.b)), d=hi-lo;
    if(d>.00001 && abs(turn)>.00001){
        float h=c.r>=hi?(c.g-c.b)/d:c.g>=hi?(2+(c.b-c.r)/d):(4+(c.r-c.g)/d);
        float3 wheel=saturate(abs(frac(h/6+turn+float3(0,2./3.,1./3.))*6-3)-1);
        c=lo+d*wheel;
    }
    #ifndef UNITY_COLORSPACE_GAMMA
    return GammaToLinearSpace(c);
    #else
    return c;
    #endif
}
float3 enGel(float3 source,int id){return enTintValue(source,_EnsembleTint[id],_EnsembleTrim[id].x);}
float enLevel(float cue,float full,int id)
{
    float4 attr=_EnsembleAttr[id];
    return (cue*(1-attr.y)+full*attr.x)*(1+_EnsembleTrim[id].y);
}
#endif

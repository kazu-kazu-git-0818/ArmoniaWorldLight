#ifndef ARMONIA_CONDUCTOR_LIGHT
#define ARMONIA_CONDUCTOR_LIGHT
float4 _ConductorSurface, _ConductorColor, _ConductorA, _ConductorB, _ConductorC;
float conChase(float lane)
{
    if(abs(_ConductorColor.w-3)>.5)return 1;
    float offset=.375*(clamp(lane,-1,1)+1);
    float d=abs(frac(_ConductorColor.z/8-offset+.5)-.5);
    return 1-smoothstep(.045,.20,d);
}
float conWidth(float w) { return w>0 ? w:1; }
float conGrain(float2 p,float beat,float strength)
{
    float2 q=p*float2(13,21)+float2(sin(beat*.09817),cos(beat*.09817))*1.7;
    float grain=.50+.25*sin(q.x+1.6*sin(q.y*1.3))+.25*cos(q.y+.72*q.x);
    return lerp(1,.32+1.17*grain,strength);
}
float3 conSwatch(float i) {return i<.5?_ConductorA.rgb:i<1.5?_ConductorB.rgb:_ConductorC.rgb;}
float3 conColor(float3 cue,float idx,float count)
{
    float n=_ConductorColor.x,mode=_ConductorColor.y,beat=_ConductorColor.z;
    float3 result=cue;
    if(n>=.5)
    {
        if(mode>2.5)
        {
            float3 rgb=_ConductorA.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
            // Unity linearises SetColor. Rotate the operator's sRGB hue exactly
            // as CPU fixtures do, then return energy in the render colour space.
            rgb=LinearToGammaSpace(rgb);
            #endif
            float hi=max(max(rgb.r,rgb.g),rgb.b),lo=min(min(rgb.r,rgb.g),rgb.b),d=max(.0001,hi-lo);
            float hue=hi==rgb.r?(rgb.g-rgb.b)/d:hi==rgb.g?2+(rgb.b-rgb.r)/d:4+(rgb.r-rgb.g)/d;
            float h=frac(hue/6+idx/max(count,1)+beat/16);
            result=hi*lerp(1,saturate(abs(frac(h+float3(0,2.0/3,1.0/3))*6-3)-1),max(.66,(hi-lo)/max(.0001,hi)));
            #ifndef UNITY_COLORSPACE_GAMMA
            result=GammaToLinearSpace(result);
            #endif
        }
        else if(mode<.5 || n<1.5)result=conSwatch(fmod(idx,max(1,n)));
        else
        {
            float phase=frac(beat/(mode>1.5?16:8)+(mode<1.5?idx/max(count,1):0))*n;
            result=lerp(conSwatch(floor(phase)),conSwatch(fmod(floor(phase)+1,max(1,n))),smoothstep(0,1,frac(phase)));
        }
    }
    return result;
}
float conGroup(float mode,float beat,float lane,float i)
{
    if(mode < .5) return 1;
    if(mode < 2.5) {
        float group = mode < 1.5 ? fmod(i,2) : step(0,lane);
        float fade = smoothstep(-.5,.5,sin(beat*.78539816));
        return lerp(.12,1,lerp(1-fade,fade,group));
    }
    if(mode > 4.5) {
        float phase = frac(beat);
        float tail = 1-smoothstep(.07,.38,phase);
        float attack = smoothstep(.93,1,phase);
        return lerp(.08,1,max(tail,attack));
    }
    float horizontal = clamp(lane,-1,1);
    float distance = mode < 3.5 ? .5+.5*horizontal : abs(horizontal);
    float localPhase = abs(frac(beat*.25-.75*distance+.5)-.5);
    return lerp(.16,1,1-smoothstep(.035,.235,localPhase));
}
#endif

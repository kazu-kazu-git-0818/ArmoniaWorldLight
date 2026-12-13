#ifndef PRISM_REAR_TRUSS
#define PRISM_REAR_TRUSS
#include "UnityCG.cginc"
#include "EnsembleOptics.cginc"
float _WashFamilyMaster;
float4 _EnsembleProgramCentre; // calibrated pan, tilt, animated axes
#include "Assets/Preview/Resources/ConductorLight.cginc"
float4 _ConductorPose,_ConductorBlend,_ConductorGate,_ConductorNoise;
float4 _Plot, _GelA, _GelB, _GelC, _Section;
float _SectionThrow, _Mood;
float4 _Family;
float4 _OldSection,_OldNative,_OldPose,_OldBlend;
float _PoseHold,_PoseBeat;
float4 _ProgramFixture[32];
float4 _FixtureAxes[32], _FixtureRGB[32], _FixtureDim[32];
float _Phase, _Motion, _Energy, _Width, _Count, _Level, _Bloom, _Focus, _Scheme, _Fog;
struct fixtureInput {
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float2 uv : TEXCOORD0;
    float4 fixture : TEXCOORD1; // horizontal lane, truss row, patch order, optic type
    float3 part : TEXCOORD2;
    float3 lensSpace : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
float washHead(float4 d) {
    float pair = floor(abs(fmod(d.z,16)-7.5));
    return 1-step(2.0,fmod(pair + 1 + 2*d.y,4.0));
}
int enTrussId(float4 d){
    return (washHead(d)>.5?70:18)+(int)floor(d.z*.5);
}
float3 liveMark(float mode,float3 cue,float3 origin,float4 d,float4 controls,float poseBeat)
{
    float3 pos=cue;
    if(mode>.5)
    {
        float lane=d.x,row=d.y,angle=poseBeat*.39269908;
        if(mode>2.5 && mode<5.5)angle-=lane*2.35+row*.31;
        float x=.57*lane,depth=.44+.055*row,lift=0;
        if(mode<1.5)x+=.43*sin(angle);
        else if(abs(mode-4)<.5)lift=(.5+.5*sin(angle))*max(2.6,_Plot.y*.58);
        else if(abs(mode-5)<.5)depth=.50+.407*sin(angle);
        else if(abs(mode-6)<.5){float phase=angle*2-abs(lane)*.65-row*.22;x=sign(lane)*(.28-.63*cos(phase));depth=.5+.38*sin(phase);}
        else if(mode>6.5){x=lane*.12;depth=.42;}
        pos=float3(x*_Plot.x*.92,.028+lift,depth*_Plot.y);
        if(abs(mode-2)<.5)
        {
            float tilt=radians(50-50*cos(angle));
            pos=origin+max(3,_Plot.y*1.45)*float3(0,sin(tilt),-cos(tilt));
        }
    }
    float3 ray=pos-origin;
    float pan=controls.y*.01745329,tilt=controls.z*.01745329;
    float distance=max(.01,length(ray)),bearing=atan2(ray.x,ray.z)+pan;
    float elevation=asin(clamp(ray.y/distance,-1,1))+tilt;
    return origin+distance*float3(sin(bearing)*cos(elevation),sin(elevation),cos(bearing)*cos(elevation));
}
float3 scoreTarget(float4 d,float3 origin,float4 section,float4 native,float4 controls,float4 blend) {
    float lane = d.x, row = d.y, hand = sign(lane);
    float a = native.x * 25.1327412;
    float slow = sin(a - abs(lane)*.9 + row*1.2);
    float wave = sin(a*2.0 - lane*2.35 - row*.85);
    float opening = .15 + .85*(.5+.5*cos(a*2-abs(lane)*1.35));
    // The front bar paints the deck. The rear bar throws past its lip onto the house floor.
    float frontX = lane*.68 + native.y*(.22*slow + .30*native.z*wave);
    float backX = lane*(.40+.40*native.z) - hand*native.y*(.26+.42*native.z)*opening;
    float wash=washHead(d);
    // Broad fields frame the singer marks. Profile spots travel through the space between them.
    float wing=hand*(.20+.54*abs(lane)) + native.y*(.12*slow+.13*native.z*wave);
    float x = clamp(lerp(lerp(frontX,backX,row),wing,wash*.66) + native.w, -.91, .91);
    float zFront = (.47 + .19*native.y*cos(a - lane*1.45))*_Plot.y;
    float zBack = -lerp(.44,1.12,.5+.5*cos(a - lane*1.20)*native.y)*_Plot.y;
    // These paired scores use the same normalised stage coordinates as PrismShowMotion.SectionFloor.
    float radial = abs(lane);
    float av = native.x * 6.2831853 * section.z - .48 * lane - .72 * row;
    float ac = native.x * 6.2831853 * section.w - .34 * radial - .45 * row;
    float2 verse = float2(.43*lane + (.17+.035*row)*blend.w*sin(av),
                          .27+.34*row + (.13+.035*radial)*blend.w*cos(av));
    float2 chorus = float2(hand*(.25+.12*radial - (.50+.105*radial)*blend.w*cos(ac)),
                           .44+.10*row + (.27+.05*radial)*blend.w*sin(ac));
    // House-side throws land on the apron; deck-side throws trace the performance floor.
    verse.y  = lerp(verse.y,  -(.12+.77*verse.y),  row);
    chorus.y = lerp(chorus.y, -(.12+.77*chorus.y), row);
    verse.x = clamp(verse.x+native.w,-.98,.98);
    chorus.x = clamp(chorus.x+native.w,-.98,.98);
    float2 legacy = float2(x,lerp(zFront,zBack,row)/_Plot.y);
    float2 mark = legacy * (1-section.x-section.y) + verse*section.x + chorus*section.y;
    float3 fallback=float3(mark.x*_Plot.x,lerp(.028,-_Plot.z+.032,row),mark.y*_Plot.y);
    if(controls.w<.5)return fallback;
    return lerp(liveMark(blend.x,fallback,origin,d,controls,blend.z),liveMark(controls.x,fallback,origin,d,controls,blend.z),blend.y);
}
float3 scoreFloorTarget(float4 d,float3 origin)
{
    float3 current=scoreTarget(d,origin,_Section,float4(_Phase,_Motion,_Energy,_Focus),
        _ConductorPose,float4(_ConductorBlend.xy,_PoseBeat,_SectionThrow));
    if (_PoseHold>0) current=lerp(current,scoreTarget(d,origin,_OldSection,_OldNative,_OldPose,_OldBlend),_PoseHold);
    float3 pose=_ProgramFixture[(int)d.z].xyz;
    if (pose.z<=0) return current;
    float3 home=float3(d.x*.36*_Plot.x,.018,.44*_Plot.y)-origin;
    float reach=max(.25,length(home));
    float pan=atan2(home.x,home.z)+radians(pose.x);
    float tilt=asin(clamp(home.y/reach,-1,1))+radians(pose.y);
    float3 dest=float3(sin(pan)*cos(tilt),sin(tilt),cos(pan)*cos(tilt));
    float3 native=current-origin;
    float3 src=normalize(native);
    float angle=acos(clamp(dot(src,dest),-1,1));
    float3 tangent=dest-src*dot(dest,src);
    float tangency=length(tangent);
    // Stable great-circle path for partial influence, including opposite directions.
    if (tangency<.0001) tangent=normalize(cross(src,abs(src.y)>.98?float3(0,0,1):float3(0,1,0)));
    else tangent/=tangency;
    float3 dir=pose.z>=.99999?dest:src*cos(angle*pose.z)+tangent*sin(angle*pose.z);
    return origin+lerp(length(native),reach,pose.z)*dir;
}
float3 floorTarget(float4 d,float3 origin)
{
    float3 base=scoreFloorTarget(d,origin);
    int id=enTrussId(d);
    float swing=_EnsembleTrim[id].z;
    bool programmed=_ProgramFixture[(int)d.z].z>0;
    bool moving=programmed ? _EnsembleProgramCentre.z>.5 : (_Motion>.0001 || _ConductorPose.x>.5);
    if(id<34 && moving && abs(swing)>.0001 && _ConductorPose.x<6.5){
        float3 centre=float3(d.x*.36*_Plot.x,.018,.44*_Plot.y);
        if(programmed){
            float3 ray=centre-origin;
            float distance=max(.25,length(ray));
            float pan=atan2(ray.x,ray.z)+radians(_EnsembleProgramCentre.x);
            float tilt=asin(clamp(ray.y/distance,-1,1))+radians(_EnsembleProgramCentre.y);
            centre=origin+distance*float3(sin(pan)*cos(tilt),sin(tilt),cos(pan)*cos(tilt));
        }
        base=lerp(centre,base,1+swing);
    }
    float4 axes=_FixtureAxes[(int)d.z];
    if(axes.z<=0 && axes.w<=0) return base;
    float3 home=float3(d.x*.36*_Plot.x,.018,.44*_Plot.y)-origin;
    float3 ray=base-origin;
    float reach=max(.25,length(ray));
    float pan=atan2(ray.x,ray.z),tilt=asin(clamp(ray.y/reach,-1,1));
    if(axes.z>0) {
        float delta=atan2(home.x,home.z)+radians(axes.x/axes.z)-pan;
        pan+=atan2(sin(delta),cos(delta))*axes.z;
    }
    if(axes.w>0) tilt=lerp(tilt,asin(clamp(normalize(home).y,-1,1))+radians(axes.y/axes.w),axes.w);
    return origin+float3(sin(pan)*cos(tilt),sin(tilt),cos(pan)*cos(tilt))*reach;
}
float opticSlope(float wash,float3 aim,float programWeight) {
    // Tangents of the half angles: approx. 10–24 deg profile, 24–48 deg wash.
    float slope=lerp(lerp(.1584,.3057,_Width),lerp(.2867,.4877,_Width),wash);
    // Reserve clearance for the upper rim on shallow throws into the house.
    slope*=conWidth(lerp(_ConductorGate.z,_ConductorGate.w,wash));
    return programWeight>0 || _ConductorPose.x>.5 ? slope : min(slope,.59*abs(aim.y)/max(.001,length(aim.xz)));
}
float programmedPan(float3 origin,float4 d) {
    return atan2(d.x*.36*_Plot.x-origin.x,.44*_Plot.y-origin.z)+radians(_ProgramFixture[(int)d.z].x);
}
void basis(float3 origin, float3 aim, float4 d, out float3 side, out float3 up) {
    side=normalize(cross(aim, abs(aim.y)>.985 ? float3(0,0,1) : float3(0,1,0)));
    float4 activePose=_PoseHold>.5 ? _OldPose : _ConductorPose;
    if(_ProgramFixture[(int)d.z].z<=0 && abs(activePose.x-2)<.5 && (_PoseHold>.5 ? _OldBlend.y : _ConductorBlend.y)>.999)
    {
        float pan=radians(activePose.y);
        side=float3(cos(pan),0,-sin(pan));
    }
    float weight=_ProgramFixture[(int)d.z].z;
    if(weight>0) {
        float yaw=programmedPan(origin,d);
        float3 axle=float3(-cos(yaw),0,sin(yaw));
        float3 wanted=axle-aim*dot(axle,aim);
        if(length(wanted)>.001) {
            wanted=normalize(wanted);
            float t=atan2(dot(cross(side,wanted),aim),dot(side,wanted))*weight;
            side=weight>=.99999?wanted:side*cos(t)+cross(aim,side)*sin(t);
        }
    }
    up=normalize(cross(side,aim));
}
float familyGain(float4 d, float isWash) {
    float output=_Family.w < .5 ? 1 : lerp(_Family.x, lerp(_Family.y,_Family.z,step(0,d.x)), isWash);
    if(_ConductorPose.w>.5)output*=lerp(_ConductorGate.x,_ConductorGate.y*conGroup(_ConductorBlend.z,_ConductorColor.z,d.x,d.z),isWash);
    return output * ((isWash > .5 && _ConductorBlend.z > 2.5) ? 1 : conChase(d.x));
}
float rankGain(float4 d) {
    float column=fmod(d.z,16.0);
    float pairIndex=floor(abs(column-7.5));
    float order=fmod(pairIndex*5+1,8.0)*4 + d.y*2 + step(8.0,column);
    float base=saturate(_Count-order)*familyGain(d,washHead(d));
    float4 individual=_FixtureDim[(int)d.z];

    float full=(_Family.w<.5?1:_Family.x)*(_ConductorPose.w>.5?_ConductorGate.x:1);
    return enLevel(base*(1-individual.w)+full*individual.x,washHead(d)>.5?_WashFamilyMaster:full,enTrussId(d));
}
float3 scoreGel(float4 d) {
    float n=floor(d.z+.01);
    float3 result=_GelA.rgb;
    if (_Mood>.5) result=washHead(d)>.5 ? _GelB.rgb : d.y<.5 ? _GelA.rgb : _GelC.rgb;
    else if (_Scheme>2.5) {
        float h=frac(.58 + n/32.0);
        result=lerp(1,saturate(abs(frac(h+float3(0,2.0/3,1.0/3))*6-3)-1),.89);
    }
    else if (_Scheme>1.5) result=fmod(n,3)<1 ? _GelB.rgb : fmod(n,3)<2 ? _GelA.rgb : _GelC.rgb;
    else if(_Scheme<.5) result=lerp(_GelA.rgb,_GelB.rgb,d.y);
    return conColor(result,n,32);
}
float3 gel(float4 d) {
    float3 result=scoreGel(d);
    float4 channel=_FixtureRGB[(int)d.z];
    if(channel.w>0) {
        #ifdef UNITY_COLORSPACE_GAMMA
            result=LinearToGammaSpace(GammaToLinearSpace(result)*(1-channel.w)+channel.rgb);
        #else
            result=result*(1-channel.w)+channel.rgb;
        #endif
    }
    return enGel(result,enTrussId(d));
}
#endif

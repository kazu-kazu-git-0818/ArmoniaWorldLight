#ifndef PRISM_FIXTURE_FINISH
#define PRISM_FIXTURE_FINISH

float FixtureGaussian(float2 delta, float2 radii)
{
    delta/=radii;
    return exp(-dot(delta,delta));
}
float3 FixtureFinish(float2 surface,float3 optic,float3 normal,float3 world,float3 gel)
{
    float f=surface.y;
    float3 n=normalize(normal),view=normalize(_WorldSpaceCameraPos-world);
    n=faceforward(n,-view,n);
    float3 key=normalize(float3(-.36,.79,.50)), kick=normalize(float3(.68,.23,-.69));
    float fres=1-saturate(dot(n,view));
    float nl=saturate(dot(n,key)),nr=saturate(dot(n,kick));
    float3 reflected=reflect(-view,n);
    float gray=saturate((f-.07)/.64);
    float3 paint=lerp(float3(.008,.010,.014),float3(.135,.159,.177),gray*gray);
    if(f>.76 && f<.9) paint=float3(.41,.218,.073);
    float3 metal=paint*(.32+.67*nl+.27*nr);
    float stripe=FixtureGaussian(reflected.xy-float2(-.38,.63),float2(.19,.47))
               + .50*FixtureGaussian(reflected.xy-float2(.71,.24),float2(.12,.36));
    metal+=float3(.087,.108,.130)*stripe*(.13+gray)+float3(.046,.069,.088)*pow(fres,3);
    if(f<.9)return metal+gel*surface.x*1.35;
    if(optic.z<.5)return float3(.009,.027,.039)+gel*surface.x*.6;

    // Recover the front element's tangent directions once per fragment. This keeps softbox reflections
    // continuous at mesh rings and allows the image of the iris to move behind the front element.
    float3 dx=ddx(world),dy=ddy(world);
    float2 du=ddx(optic.xy),dv=ddy(optic.xy);
    float det=du.x*dv.y-du.y*dv.x;
    float s=det<0?-1:1;
    float3 t=(dx*dv.y-dy*du.y)*s;
    float3 b=(dy*du.x-dx*dv.x)*s;
    t*=rsqrt(max(dot(t,t),1e-14)); b*=rsqrt(max(dot(b,b),1e-14));
    float2 look=float2(dot(view,t),dot(view,b));
    float2 q=optic.xy; float radius=saturate(length(q));
    float profile=1-step(1.5,optic.z);
    float2 iris=q+look*.28;
    float radial=saturate(length(iris));float pupil=smoothstep(.07,.72,radial);
    float edge=smoothstep(.68,.98,radius);
    float3 deep=lerp(float3(.005,.009,.019),float3(.021,.075,.095),pupil);
    float oil=.5+.5*sin(4.1*q.x-3.6*q.y+1.8*look.x);
    float3 coat=lerp(float3(.019,.105,.124),float3(.108,.040,.112),oil);
    float3 base=deep+coat*(.12+.75*edge)+float3(.037,.067,.085)*smoothstep(.95,1,radius);
    float2 gl=q+look*.33-float2(-.33,.38);
    float2 skew=float2(.83*gl.x+.56*gl.y,-.56*gl.x+.83*gl.y);
    float catchlight=FixtureGaussian(skew,float2(.46,.092))*.60+FixtureGaussian(skew,float2(.34,.029))*.27;
    float ghost=FixtureGaussian(q+look*.22-float2(.32,-.32),float2(.11,.22))*.095;
    base+=catchlight*float3(.76,.91,1)+ghost*float3(.58,.31,.76);
    float emissionGain=lerp(.37+.35*(1-radius*radius),.055+.47*pupil+.14*edge,profile);
    return base+gel*emissionGain*1.32;
}
#endif
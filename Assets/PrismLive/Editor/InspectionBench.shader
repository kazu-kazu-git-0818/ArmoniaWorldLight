Shader "PrismLive/Inspection bench" {
 Properties { _Single("One fixture",Float)=0 }
 SubShader { Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float _Single;
 struct outp {float4 pos:SV_POSITION;float3 world:TEXCOORD0;};
 outp vert(float4 v:POSITION){outp o;o.world=mul(unity_ObjectToWorld,v).xyz;o.pos=UnityObjectToClipPos(v);return o;}
 float4 frag(outp i):SV_Target {
    float2 p=i.world.xz;
    float l=exp(-dot(p-float2(-.45,.5),p-float2(-.45,.5))*.75);
    float3 ink=lerp(float3(.018,.023,.033),float3(.104,.122,.145),l);
    float2 pa=(p-float2(-.343,.01))/float2(.35,.19), pb=(p-float2(.343,.01))/float2(.35,.19);
    if(_Single>.5)pa=pb=p/float2(.35,.19);
    float soft=max(exp(-dot(pa-float2(.21,-.3),pa-float2(.21,-.3))*.78),exp(-dot(pb-float2(.21,-.3),pb-float2(.21,-.3))*.78));
    float foot=max(exp(-dot(pa*pa,pa*pa)*2.1),exp(-dot(pb*pb,pb*pb)*2.1));
    ink*=1-.47*foot-.31*soft;
    return float4(ink,1);
 }
 ENDCG
 } }
}
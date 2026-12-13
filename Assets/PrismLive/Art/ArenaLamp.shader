Shader "PrismLive/Arena lamp" {
Properties {
    _Ink("Gel", Color)=(.18,.6,1,1)
    _Level("Dimmer", Float)=0
    _Native("VRSL fixture",Float)=0
    _Emission("VRSL gel", Color)=(.2,.6,1,1)
    _GlobalIntensity("VRSL intensity",Float)=0
    _FinalIntensity("VRSL trim",Float)=1
}
SubShader {
 Tags {"RenderType"="Opaque" "DisableBatching"="True"}
 Pass {
    Cull Off ZWrite On
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma target 3.0
    #pragma multi_compile_instancing
    #include "UnityCG.cginc"
    #include "PrismFixtureFinish.cginc"
    struct input {float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float2 joint:TEXCOORD1;float3 optics:TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct vary {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 n:TEXCOORD1;float3 world:TEXCOORD2;float3 optics:TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO};
    UNITY_INSTANCING_BUFFER_START(Lights)
    UNITY_DEFINE_INSTANCED_PROP(float4,_Ink)
    UNITY_DEFINE_INSTANCED_PROP(float,_Level)
    UNITY_DEFINE_INSTANCED_PROP(float4,_Emission)
    UNITY_DEFINE_INSTANCED_PROP(float,_GlobalIntensity)
    UNITY_DEFINE_INSTANCED_PROP(float,_FinalIntensity)
    UNITY_INSTANCING_BUFFER_END(Lights)
    float _Native;
    vary vert(input v) {
        vary o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(vary,o);UNITY_TRANSFER_INSTANCE_ID(v,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.n=UnityObjectToWorldNormal(v.normal);o.uv=v.uv;o.optics=v.optics;
        if(v.joint.x>.5 && _Native<.5) {
            float3 origin=mul(unity_ObjectToWorld,float4(0,0,0,1)).xyz;
            float3 aim=mul((float3x3)unity_ObjectToWorld,float3(0,0,1)); 
            float scale=length(aim); float2 heading=aim.xz+float2(0,1e-6);
            float3 forward=v.joint.x<1.5?float3(normalize(heading).x,0,normalize(heading).y):float3(0,0,1);
            float3 side=float3(forward.z,0,-forward.x); float signY=v.joint.y;
            o.world=origin+scale*(side*v.vertex.x+float3(0,signY*v.vertex.y,0)+forward*v.vertex.z);
            o.n=side*v.normal.x+float3(0,signY*v.normal.y,0)+forward*v.normal.z;
        }
        o.pos=UnityWorldToClipPos(o.world); return o;
    }
    float4 frag(vary i):SV_Target {
        UNITY_SETUP_INSTANCE_ID(i);
        float3 light=_Native>.5?UNITY_ACCESS_INSTANCED_PROP(Lights,_Emission).rgb*UNITY_ACCESS_INSTANCED_PROP(Lights,_GlobalIntensity)*UNITY_ACCESS_INSTANCED_PROP(Lights,_FinalIntensity)
            :UNITY_ACCESS_INSTANCED_PROP(Lights,_Ink).rgb*UNITY_ACCESS_INSTANCED_PROP(Lights,_Level);
        return float4(FixtureFinish(i.uv,i.optics,i.n,i.world,light),1);
    }
    ENDCG
 }
}
}
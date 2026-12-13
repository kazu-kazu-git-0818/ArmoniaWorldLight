Shader "Hidden/PrismLive/Original barrel inspection" {
Properties {_Ink("Gel",Color)=(.18,.6,1,1) _Level("Dimmer",Float)=0}
SubShader { Tags {"RenderType"="Opaque" "DisableBatching"="True"} Pass {
Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#pragma multi_compile_instancing
#include "UnityCG.cginc"
struct input {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
struct vary {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 n:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO};
UNITY_INSTANCING_BUFFER_START(Lights)
UNITY_DEFINE_INSTANCED_PROP(float4,_Ink)
UNITY_DEFINE_INSTANCED_PROP(float,_Level)
UNITY_INSTANCING_BUFFER_END(Lights)
vary vert(input v){ vary o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(vary,o);UNITY_TRANSFER_INSTANCE_ID(v,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.n=UnityObjectToWorldNormal(v.normal);return o;}
float4 frag(vary i):SV_Target {UNITY_SETUP_INSTANCE_ID(i);float light=saturate(dot(normalize(i.n),normalize(float3(-.45,.81,-.56))));
float3 casing=float3(.042,.054,.073)*(.4+light+.7*i.uv.y);
return float4(casing+UNITY_ACCESS_INSTANCED_PROP(Lights,_Ink).rgb*UNITY_ACCESS_INSTANCED_PROP(Lights,_Level)*i.uv.x*1.48,1);}
ENDCG
}}}

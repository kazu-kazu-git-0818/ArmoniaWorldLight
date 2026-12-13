Shader "ArmoniaWorldLight/Audience blinders"
{
    Properties
    {
        _Output ("Left and right intensity",Vector)=(.1,.1,0,0)
        _Gel ("Audience gel",Color)=(1,.68,.36,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-8" "RenderType"="Transparent" "DisableBatching"="True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Assets/PrismLive/Shaders/ConductorLight.cginc"
        float4 _Output, _Gel;
        struct app {float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float2 pod:TEXCOORD1; float2 lensOffset:TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct data {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 pod:TEXCOORD1; float3 normal:TEXCOORD2; float3 gel:TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO};
        data vert(app v) {
            data o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(data,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float sy=length(mul((float3x3)unity_ObjectToWorld,float3(0,1,0)));
            float sx=length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
            v.vertex.x += v.lensOffset.x*(sy/max(sx,.0001)-1.0);
            o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.pod=float2(lerp(_Output.x,_Output.y,v.pod.x)*conChase(clamp(v.vertex.x/6.88,-1,1)),v.pod.y);
            o.gel=conColor(_Gel.rgb,round(saturate((v.vertex.x+6.88)/13.76)*15),16);
            o.normal=UnityObjectToWorldNormal(v.normal); return o;
        }
        ENDCG
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(data i):SV_Target {
                clip(1.5-i.pod.y);
                if(i.pod.y<.5) {
                    float finish=.016+.036*saturate(dot(normalize(i.normal),normalize(float3(.45,.8,-.35))));
                    return half4(finish*.82,finish*.91,finish,1);
                }
                float2 cell=i.uv-.5;
                float r=length(cell); clip(.49-r);
                float aa=max(.008,fwidth(r)); float reflector=1-smoothstep(.378-aa,.378+aa,r);
                float rim=1-smoothstep(.41-aa,.41+aa,r);
                float facets=.88+.12*cos(r*48)*saturate(1-fwidth(r)*50);
                float core=exp(-14*r*r);
                float3 filament=lerp(i.gel,float3(1,.93,.74),.15+.60*core);
                return half4(.010+rim*.04+reflector*(.038+filament*i.pod.x*(.70+3.10*core)*facets),1);
            }
            ENDCG
        }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(data i):SV_Target {
                clip(i.pod.y-1.5);
                float2 p=abs(i.uv-.5)*2;
                float glow=exp2(-4.0*dot(p,p)/conWidth(_ConductorSurface.x))*(1-smoothstep(.75,1,max(p.x,p.y)));
                return half4(i.gel*conGrain(i.uv,_ConductorSurface.z,_ConductorSurface.y)*(.34*i.pod.x*i.pod.x*glow),0);
            }
            ENDCG
        }
    }
}

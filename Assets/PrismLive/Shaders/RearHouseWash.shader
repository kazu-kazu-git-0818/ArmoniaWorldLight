Shader "PrismLive/House side wash"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "RearTruss.cginc"
            struct result { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; float kind:TEXCOORD1; float3 color:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            result vert(fixtureInput v) {
                result o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(result,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 base=v.vertex.xyz, hit=v.part;
                // A broad architectural wall wash frames the room at a lower trim.
                float w=min(_Plot.w*lerp(1.6,4.6,_Width),.08+length(hit-base)*lerp(.16,.34,_Width));
                int id=86+(int)v.fixture.z;w*=conWidth(_ConductorGate.w)*max(.065,1+_EnsembleTrim[id].z);
                float3 p;
                if(v.fixture.w<.5){
                    p=lerp(base,hit,v.uv.y);
                    float3 eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz;
                    float3 across=cross(normalize(hit-base),eye-p);
                    across*=rsqrt(max(dot(across,across),.00001));
                    p+=across*v.uv.x*lerp(.075*_Plot.w,w,v.uv.y);
                } else if(v.fixture.w<1.5) {
                    p=hit+float3(0,v.uv.y*w*1.10,v.uv.x*w*1.45);
                } else {
                    p=base+float3(v.uv.y*.095,.012,v.uv.x*.42)*_Plot.w;
                }
                o.clip=UnityObjectToClipPos(float4(p,1));
                o.uv=v.uv; o.kind=v.fixture.w;
                float fade=lerp(.25,.98,saturate(_Count/32.0));
                o.color=enGel(_Mood>.5 && _ConductorColor.x<.5?_GelB.rgb:scoreGel(v.fixture),id)*_Level*enLevel(fade*familyGain(v.fixture,1),_WashFamilyMaster,id);
                return o;
            }
            half4 frag(result i):SV_Target {
                float r=dot(i.uv,i.uv);
                float x=abs(i.uv.x);
                float veil=.32*exp2(-2.8*x*x)*(1-smoothstep(.55,1,x))*lerp(.88,.54,i.uv.y)*lerp(.64,1,_Fog);
                float pool=.53*exp2(-2.35*r)*(1-smoothstep(.48,1,r));
                float strip=.74*(1-.55*abs(i.uv.y))*(.81+.19*cos(i.uv.x*28));
                return half4(i.color*conGrain(i.uv,_ConductorColor.z,_ConductorNoise.y)*(i.kind<.5?veil:i.kind<1.5?pool:strip),0);
            }
            ENDCG
        }
    }
}

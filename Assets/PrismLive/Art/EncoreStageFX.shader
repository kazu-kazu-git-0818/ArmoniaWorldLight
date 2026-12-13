Shader "PrismLive/Stage effects"
{
    Properties { _Beat("Show beat",Float)=0 _Level("Master",Float)=1 }
    SubShader {
        Tags {"Queue"="Transparent+24" "RenderType"="Transparent" "DisableBatching"="True" "IgnoreProjector"="True"}
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float _Beat, _Level;
            struct Input {float4 vertex:POSITION;float2 uv:TEXCOORD0;float2 data:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct ToFrag {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 tint:COLOR;float2 data:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO};
            float hash(float v) {return frac(sin(v*12.9898+7.92)*4371.23);}
            ToFrag vert(Input v) {
                UNITY_SETUP_INSTANCE_ID(v);
                ToFrag o; UNITY_INITIALIZE_OUTPUT(ToFrag,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float id=v.data.x, family=v.data.y;
                float4 r=float4(hash(id+.25),hash(id+46.15),hash(id+74),hash(id+119));
                float2 quad=v.uv*2-1;
                float3 p=0;float2 extent=0;float angle=0;
                float alpha=1;float3 color=float3(1,1,1);
                if (family<.5) {
                    float t=frac(_Beat/12+r.x*.36+r.w*.22);
                    float side=fmod(id,2)*2-1;
                    p=float3(side*(5.85-t*(4+r.z*6))+sin(t*11+r.y*6)*.48,
                        .98+18*t*(1-t)+sin(t*9+r.y*6)*.32,
                        2.0+r.z*2.4+t*(2*r.w-1)*3.0);
                    extent=float2(.039+.027*r.y,.015+.011*r.z);
                    extent.x*=.23+.77*abs(cos(t*16+r.x*6));angle=t*7+r.z*6;
                    color=lerp(float3(1,.59,.12),float3(1,.18,.44),step(.37,r.y));
                    color=lerp(color,float3(.42,.87,1),step(.68,r.y))*(1+.5*r.z);
                    alpha=smoothstep(.005,.06,t)*(1-smoothstep(.80,.97,t));
                } else if (family<1.5) {
                    float t=frac(_Beat*.65+r.x);
                    float column=fmod(id,4);
                    float x=(column-1.5)*3.83;
                    float drift=(r.y-.5)*t*(.42+1.10*t);
                    p=float3(x+drift,.85+t*4.35,2.25+.28*fmod(column,2)+(r.z-.5)*t);
                    extent=(.065+t*(.30+.28*r.y))*float2(1,1.42);
                    angle=r.w*6+sin(_Beat*.18+r.x)*.65;
                    color=lerp(float3(.51,.73,.92),float3(1,.95,.89),1-t);
                    float gate=frac((_Beat-1.48*t)/4.0);
                    alpha=(.11+.16*r.z)*(1-smoothstep(.58,1,t))*(1-smoothstep(.28,.57,gate));
                } else if (family<2.5) {
                    p=float3((r.x-.5)*13,1.45+r.y*4.4,5.5+r.z*1.7);
                    float glow=pow(max(0,cos((_Beat/8+r.w)*6.283)),5);
                    extent=(.019+glow*.062)*float2(1,1.35);
                    color=lerp(float3(.73,.85,1),float3(1,.75,.33),r.y)*(1+glow);
                    alpha=.18+.82*glow;
                } else {
                    float bank=floor(id/16);float slot=fmod(id,16);
                    p=float3((slot-7.5)*.90,bank<.5?.92:1.05,bank<.5?.64:6.87);
                    float wave=.5+.5*cos((slot/16-_Beat/4+bank*.5)*6.283);
                    extent=float2(.265,.048+.039*wave);
                    color=lerp(float3(.05,.57,1),float3(1,.24,.44),bank)*(1+1.1*wave);
                    alpha=.08+.90*pow(wave,3);
                }
                if (family>2.5) {
                    p+=float3(quad.x*extent.x,quad.y*extent.y,0);
                    o.pos=UnityObjectToClipPos(float4(p,1));
                } else {
                    float2 q=quad*extent;
                    float2 rotated=float2(cos(angle)*q.x-sin(angle)*q.y,sin(angle)*q.x+cos(angle)*q.y);
                    float4 view=mul(UNITY_MATRIX_MV,float4(p,1));
                    view.xy+=rotated;
                    o.pos=mul(UNITY_MATRIX_P,view);
                }
                o.uv=quad;o.data=float2(family,r.w);o.tint=float4(color,alpha*_Level);return o;
            }
            half4 frag(ToFrag i):SV_Target {
                float2 q=abs(i.uv);float alpha=i.tint.a;
                if (i.data.x>.5 && i.data.x<1.5) {
                    float d=length(q)+.089*sin(i.uv.y*7+i.data.y*13)*cos(i.uv.x*8);
                    alpha*=1-smoothstep(.12,1,d);
                } else if (i.data.x>1.5 && i.data.x<2.5) {
                    alpha*=saturate(1-4.4*sqrt(q.x*q.y)-.4*length(q));
                } else alpha*=1-smoothstep(.71,1,max(q.x,q.y));
                return half4(i.tint.rgb,alpha);
            }
            ENDCG
        }
    }
}

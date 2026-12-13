Shader "PrismLive/Arena shafts"
{
    Properties {
        _Gobo("Gobo / density / core width / core level",Vector)=(0,.70,.35,.55)
        _Ink("Gel",Color)=(.18,.6,1,1)
        _Level("Dimmer",Float)=0
        _Mode("Landing pool",Float)=0
        _Bloom("Lens halo",Range(0,1))=.45
        _SoftEdge("Wash optics",Range(0,1))=0
        _FocusOrigin("Explicit optical origin / iris",Vector)=(0,0,0,0)
        _FocusEnd("Beam endpoint / radius",Vector)=(0,0,0,0)
    }
    SubShader {
        Tags {"Queue"="Transparent+12" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True"}
        Pass {
            Cull Off ZWrite Off ZTest Always Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Assets/PrismLive/Shaders/ArmoniaGobo.cginc"
            struct input { float4 vertex:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct vary { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 beam:TEXCOORD1; float3 eye:TEXCOORD2;
                float3 optics:TEXCOORD3; float4 screen:TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            UNITY_INSTANCING_BUFFER_START(Lights)
            UNITY_DEFINE_INSTANCED_PROP(float4,_ConductorSurface)
            UNITY_DEFINE_INSTANCED_PROP(float4,_Ink)
            UNITY_DEFINE_INSTANCED_PROP(float4,_Gobo)
            UNITY_DEFINE_INSTANCED_PROP(float4,_FocusOrigin)
            UNITY_DEFINE_INSTANCED_PROP(float4,_FocusEnd)
            UNITY_DEFINE_INSTANCED_PROP(float,_Level)
            UNITY_DEFINE_INSTANCED_PROP(float,_Bloom)
            UNITY_DEFINE_INSTANCED_PROP(float,_SoftEdge)
            UNITY_INSTANCING_BUFFER_END(Lights)
            #define GET(n) UNITY_ACCESS_INSTANCED_PROP(Lights,n)
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_CameraDepthTexture);
            float _Mode;
            vary vert(input v) {
                vary o;
                UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(vary,o);UNITY_TRANSFER_INSTANCE_ID(v,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 origin=GET(_FocusOrigin),end=GET(_FocusEnd);
                bool explicitAxis=origin.w>.0001;
                float3 source=explicitAxis?origin.xyz:mul(unity_ObjectToWorld,float4(0,0,0,1)).xyz;
                o.uv=v.uv;
                if(v.uv.x>1.5) {
                    float3 lens=mul(UNITY_MATRIX_V,float4(source,1)).xyz;
                    lens.xy+=(v.uv-float2(2.5,.5))*lerp(.48,.85,GET(_Bloom));
                    o.pos=mul(UNITY_MATRIX_P,float4(lens,1));
                } else if (_Mode>.5) {
                    o.pos=UnityObjectToClipPos(v.vertex);
                } else {
                    float3 throwVector=explicitAxis ? end.xyz-source : mul((float3x3)unity_ObjectToWorld,float3(0,0,1));
                    float extent=max(.001,length(throwVector)),iris=explicitAxis?origin.w:.105;
                    float endRadius=explicitAxis?end.w:length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
                    float slope=max(.0001,(endRadius-iris)/extent);
                    float3 axis=throwVector/extent;
                    float3 right=normalize(cross(abs(axis.y)>.98?float3(0,0,1):float3(0,1,0),axis));
                    float3 up=cross(axis,right);
                    float3 toEye=_WorldSpaceCameraPos-source;
                    if(unity_OrthoParams.w>.5){
                        float3 opticPoint=source+v.vertex.z*throwVector+(v.vertex.x*right+v.vertex.y*up)*lerp(iris,endRadius,v.vertex.z);
                        toEye=opticPoint+UNITY_MATRIX_V[2].xyz*200-source;
                    }
                    o.eye=float3(dot(toEye,right),dot(toEye,up),dot(toEye,axis));
                    o.beam=float3(v.vertex.xy*lerp(iris,endRadius,v.vertex.z),v.vertex.z*extent);
                    o.optics=float3(iris,slope,extent);
                    o.pos=UnityWorldToClipPos(source+right*o.beam.x+up*o.beam.y+axis*o.beam.z);
                }
                o.screen=ComputeScreenPos(o.pos);
                o.screen.z=o.pos.w;
                return o;
            }
            half4 frag(vary i):SV_Target {
                UNITY_SETUP_INSTANCE_ID(i);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 gel=GET(_Ink).rgb;
                float level=GET(_Level),wash=GET(_SoftEdge);
                float depth=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_CameraDepthTexture,i.screen.xy/i.screen.w).r;
                float scene=LinearEyeDepth(depth);
                if(unity_OrthoParams.w>.5) scene=1e6;
                if(i.uv.x>1.5) {
                    clip(scene+.012-i.screen.z);
                    float2 q=(i.uv-float2(2.5,.5))*2;float r2=dot(q,q);
                    return half4(gel*level*lerp(.85,1,wash)*GET(_Bloom)*(.36*exp2(-6*r2)+.62*exp2(-28*r2))*(1-smoothstep(.5,1,r2)),0);
                }
                if (_Mode>.5) {
                    clip(scene+.012-i.screen.z);
                    float2 q=i.uv*2-1;float r2=dot(q,q);
                    float profile=(.69+.31*exp2(-2.5*r2))*(1-smoothstep(.48,.97,r2))*ArmoniaProjectionGain(q,GET(_Gobo));
                    return half4(gel*level*ArmoniaProfilePool(wash)*lerp(profile,exp2(-3*r2)*(1-smoothstep(.52,1,r2)),wash)*.65,0);
                }
                // Integrate once at the far surface, including a spectator within the cone.
                float extent=i.optics.z,iris=i.optics.x,slope=i.optics.y;
                float3 path=i.beam-i.eye;
                float distanceToEye=max(.001,length(path));float3 direction=path/distanceToEye;
                float radius=iris+slope*i.beam.z;
                float A=dot(direction.xy,direction.xy)-slope*slope*direction.z*direction.z;
                float B=dot(i.beam.xy,direction.xy)-radius*slope*direction.z;
                float C=min(0,dot(i.beam.xy,i.beam.xy)-radius*radius);
                // Identify the exit by the outward normal in optical space. This is
                // independent of render-texture Y inversion, stereo and mirrored parents.
                bool exitBoundary=i.beam.z<.0001 ? direction.z<0 : i.beam.z>extent-.0001 ? direction.z>0 : B>0;
                if(!exitBoundary)discard;
                float discriminant=B*B-A*C;
                float chord=distanceToEye;
                if(direction.z>.0001)chord=min(chord,max(0,i.beam.z/direction.z));
                if(direction.z<-.0001)chord=min(chord,max(0,(extent-i.beam.z)/-direction.z));
                if(A>.00001 || (B<-.00001 && discriminant>=0)){
                    float root=sqrt(max(0,discriminant));
                    float side=B<0 ? C/min(B-root,-.000001) : (B+root)/max(A,.000001);
                    chord=min(chord,max(0,side));
                }
                float entryDistance=max(0,distanceToEye-chord);
                float behind=clamp(distanceToEye*(1-scene/max(.001,i.screen.z)),0,chord);
                float3 scatterPoint=i.beam-direction*((chord+behind)*.5);
                chord-=behind;
                float localRadius=max(.025,iris+slope*scatterPoint.z);
                float r2=saturate(dot(scatterPoint.xy,scatterPoint.xy)/(localRadius*localRadius));
                float edge=(1-smoothstep(.24,1,r2))*lerp(1,exp2(-2*r2),wash);
                float air=(1-exp2(-.62*min(chord/localRadius,4.0)))*edge;
                float axial=saturate(scatterPoint.z/extent);
                float4 control=GET(_ConductorSurface);
                float grain=1+control.y*.15*sin(axial*18+scatterPoint.x/localRadius*4+sin(control.z*.09817));
                // At the operator's eye a field is clear air; preserve the remote cone and
                // lens while attenuating scatter when many beams cross the same head position.
                float eyeTrim=lerp(.18,1,smoothstep(.25,2.6,entryDistance));
                float4 gobo=GET(_Gobo);
                float transmitted=lerp(1,.54,step(.5,gobo.x)*gobo.y*(1-wash));
                return half4(gel*level*air*lerp(.36,.215,wash)*lerp(1,.63,axial)*grain*eyeTrim*transmitted*ArmoniaProfileAir(r2,wash),0);
            }
            ENDCG
        }
    }
}

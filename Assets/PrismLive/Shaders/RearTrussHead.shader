Shader "PrismLive/Rear truss heads" {
    SubShader {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        Pass {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "RearTruss.cginc"
            #include "Assets/PrismLive/Art/PrismFixtureFinish.cginc"
            struct output { float4 pos:SV_POSITION; half2 finish:TEXCOORD0; float3 normal:TEXCOORD1; float3 world:TEXCOORD2; half3 light:TEXCOORD3;half3 optics:TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            output vert(fixtureInput v) {
                output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 aim=normalize(floorTarget(v.fixture,v.vertex.xyz)-v.vertex.xyz),side,up; basis(v.vertex.xyz,aim,v.fixture,side,up);
                float2 heading=normalize(aim.xz+float2(0,1e-6));
                float4 activePose=_PoseHold>.5 ? _OldPose : _ConductorPose;
                if(_ProgramFixture[(int)v.fixture.z].z<=0 && abs(activePose.x-2)<.5){
                    float pan=radians(activePose.y);
                    heading=-float2(sin(pan),cos(pan));
                }
                float weight=_ProgramFixture[(int)v.fixture.z].z;
                if(weight>0){
                    float yaw=programmedPan(v.vertex.xyz,v.fixture),baseYaw=atan2(heading.x,heading.y);
                    float diff=yaw-baseYaw;
                    float azimuth=baseYaw+weight*atan2(sin(diff),cos(diff));
                    heading=float2(sin(azimuth),cos(azimuth));
                }
                side=float3(heading.y,0,-heading.x);
                up=normalize(cross(aim,side));
                if(v.fixture.w>.5) {
                    aim=v.fixture.w>1.5?float3(0,0,1):float3(heading.x,0,heading.y);
                    side=float3(aim.z,0,-aim.x); up=float3(0,1,0);
                }
                float3 position=v.vertex.xyz + side*v.part.x + up*v.part.y + aim*v.part.z;
                o.world=mul(unity_ObjectToWorld,float4(position,1)).xyz;
                o.normal=UnityObjectToWorldNormal(side*v.normal.x+up*v.normal.y+aim*v.normal.z);
                o.pos=UnityWorldToClipPos(o.world);
                o.finish=v.uv; o.optics=v.lensSpace; o.light=gel(v.fixture)*rankGain(v.fixture)*_Level;
                return o;
            }
            half4 frag(output i):SV_Target { return half4(FixtureFinish(i.finish,i.optics,i.normal,i.world,i.light),1); }
            ENDCG
        }
    }
}

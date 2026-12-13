Shader "PrismLive/Rear truss optics"
{
    Properties { _GelA("Gel",Color)=(.15,.44,1,1) }
    SubShader {
        Tags { "Queue"="Transparent+13" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "RearTruss.cginc"
            #include "Assets/Preview/Resources/ArmoniaGobo.cginc"
            float4 _Gobo;
            struct output {
                float4 pos:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 eye:TEXCOORD1;
                float4 optic:TEXCOORD2; // slope, iris radius, throw, soft wash
                float3 outward:TEXCOORD3;
                float4 card:TEXCOORD4; // uv or floor x/z, optic type, truss row
                float3 tint:TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            output vert(fixtureInput v) {
                output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(output,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float level=rankGain(v.fixture)*_Level;
                if (level<=.0001) {
                    o.pos=float4(0,0,0,1);
                    return o;
                }
                float3 origin=v.vertex.xyz, end=floorTarget(v.fixture,origin);
                float3 aim=normalize(end-origin),side,up;
                basis(origin,aim,v.fixture,side,up);
                float3 eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz-origin;
                float wash=washHead(v.fixture);
                float4 axes=_FixtureAxes[(int)v.fixture.z];
                float manual=max(axes.z,axes.w);
                float slope=opticSlope(wash,aim,max(manual,_ProgramFixture[(int)v.fixture.z].z));
                if(wash>.5)slope*=max(.065,1+_EnsembleTrim[enTrussId(v.fixture)].z);
                float iris=lerp(.090,.123,wash)*_Plot.w;
                o.eye=float3(dot(eye,side),dot(eye,up),dot(eye,aim));
                o.optic=float4(slope,iris,length(end-origin),wash);
                o.card=float4(v.uv,v.fixture.w,v.fixture.y);
                o.tint=gel(v.fixture)*level;
                if (v.fixture.w>.5 && v.fixture.w<1.5) {
                    float3 view=UnityObjectToViewPos(origin);
                    view.xy+=v.uv*(_Plot.w*lerp(.17,.47,_Bloom)+min(.085,abs(view.z)*.00075));
                    o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                    return o;
                }
                // Once the whole plot is up, four symmetrical pairs lead the
                // picture. The supporting heads remain readable at their lenses.
                float pair=floor(abs(fmod(v.fixture.z,16)-7.5));
                float circuit=fmod(pair+2*v.fixture.y,4);
                float trim=circuit<1 ? .93 : circuit<2 ? .44 : circuit<3 ? .28 : .74;
                o.tint*=lerp(.89,trim,smoothstep(6,27,_Count));
                bool pool=v.fixture.w>1.5;
                float2 rim=pool?v.uv:v.part.xy;
                float3 radial=side*rim.x+up*rim.y;
                float3 start=origin+iris*radial, ray=aim+slope*radial;
                float floorY=lerp(.028,-_Plot.z+.032,v.fixture.y);
                bool custom=_ConductorPose.w>.5 && (_ConductorPose.x>.5 || abs(_ConductorPose.y)+abs(_ConductorPose.z)>.01);
                bool programmed=manual>0 || _ProgramFixture[(int)v.fixture.z].z>0;
                if(!programmed && custom && pool && abs(end.y-floorY)>.09 && abs(end.y-.028)>.09){o.pos=float4(0,0,0,1);return o;}
                float distanceToFloor=custom ? length(end-origin) : (end.y-start.y)/min(ray.y,-.0001);
                if(custom && abs(end.y-.028)<.09 && aim.y<-.08)distanceToFloor=clamp((end.y-start.y)/min(ray.y,-.001),0,2*length(end-origin));
                if (programmed) {
                    // Project onto the actual deck/apron under this ray. Preserve the aerial
                    // beam when it misses both, and suppress a floating projection card.
                    float hit=aim.y<-.008 ? (.028-origin.y)/aim.y : -1;
                    float3 center=origin+aim*hit;
                    float receiving=.028;
                    bool landed=hit>.20 && abs(center.x)<=_Plot.x && center.z>=0 && center.z<=_Plot.y;
                    if (!landed && aim.y<-.008) {
                        receiving=-_Plot.z+.032;
                        hit=(receiving-origin.y)/aim.y;
                        center=origin+aim*hit;
                        landed=hit>.20 && center.z<0 && center.z>-3*_Plot.y && abs(center.x)<1.5*_Plot.x;
                    }
                    if (pool && !landed) {o.pos=float4(0,0,0,1);return o;}
                    distanceToFloor=landed ? clamp((receiving-start.y)/min(ray.y,-.001),0,2*hit) : length(end-origin);
                    o.optic.z=landed?hit:length(end-origin);
                    if (pool) o.card.w=receiving<0?1:0;
                }
                float along=(pool?1:v.part.z)*distanceToFloor;
                float3 position=start+along*ray;
                o.local=float3(rim*(iris+slope*along),along);
                o.pos=UnityObjectToClipPos(float4(position,1));
                if (pool) {
                    o.card.xy=position.xz/float2(_Plot.x,_Plot.y);
                    // Spread flux over the illuminated area. The rear row's
                    // oblique incidence makes a longer, dimmer landing field.
                    float rimRadius=iris+slope*o.optic.z;
                    float normalRadius=rimRadius/max(.001,_Plot.w);
                    o.tint*=abs(aim.y)*min(1,3.0/(.75+normalRadius*normalRadius));
                }
                if (v.normal.z>.5) o.outward=-float3(side.y,up.y,aim.y);
                else if (v.normal.z<-.5) o.outward=float3(0,0,-1);
                else o.outward=float3(v.normal.xy,-slope);
                return o;
            }

            half4 frag(output i):SV_Target {
                float wash=i.optic.w;
                if (i.card.z>.5 && i.card.z<1.5) {
                    float r2=dot(i.card.xy,i.card.xy);
                    float flare=(.39*exp2(-7*r2)+1.45*exp2(-64*r2))*saturate((1-r2)*4);
                    float hot=.21*max(max(i.tint.r,i.tint.g),i.tint.b)*exp2(-92*r2);
                    return half4((i.tint*flare+hot)*lerp(.85,1,wash),0);
                }
                float radius=i.optic.y+i.optic.x*i.local.z;
                if (i.card.z>1.5) {
                    float2 deck=i.card.xy;
                    if(i.card.w<.5) clip(min(1-abs(deck.x),min(deck.y,1-deck.y)));
                    else clip(-deck.y);
                    float r2=dot(i.local.xy,i.local.xy)/max(.0001,radius*radius);
                    float washPool=exp2(-3.4*r2)*(1-smoothstep(.46,1,r2));
                    float spotPool=(.46+.54*exp2(-2*r2))*(1-smoothstep(.48,.93,r2));
                    float2 opticUV=i.local.xy/max(.0001,radius);
                    spotPool*=ArmoniaProjectionGain(opticUV,_Gobo);
                    return half4(i.tint*ArmoniaProfilePool(wash)*lerp(spotPool*.39,washPool*.17,wash),0);
                }
                // One analytic chord per pixel and per eye. Draw only the far
                // boundary of the truncated cone, including when the eye is inside it.
                float3 path=i.local-i.eye;
                float eyeDistance=max(length(path),.00001);
                float3 dir=path/eyeDistance;
                clip(dot(dir,i.outward)-.000001);
                float slope=i.optic.x;
                float A=dot(dir.xy,dir.xy)-slope*slope*dir.z*dir.z;
                float B=dot(i.local.xy,dir.xy)-radius*slope*dir.z;
                float C=min(0,dot(i.local.xy,i.local.xy)-radius*radius);
                float discriminant=B*B-A*C;
                float root=sqrt(max(0,discriminant));
                float chord=eyeDistance;
                if (dir.z>.00001) chord=min(chord,max(0,i.local.z/dir.z));
                if (A>.00001 || (B<-.00001 && discriminant>=0)) {
                    float sideHit=B<0 ? C/min(B-root,-.000001) : (B+root)/max(A,.000001);
                    chord=min(chord,max(0,sideHit));
                }
                float3 samplePoint=i.local-dir*chord*.5;
                float sampleRadius=max(.02,i.optic.y+slope*samplePoint.z);
                float r2=dot(samplePoint.xy,samplePoint.xy)/(sampleRadius*sampleRadius);
                float axial=saturate(samplePoint.z/i.optic.z);
                float material=lerp((1-smoothstep(.30,1,r2))*(.63+.37*exp2(-2.5*r2)),exp2(-2.6*r2),wash);
                float opacity=1-exp2(-min(chord/sampleRadius,6.0)*lerp(.62,.53,wash));
                // Slightly denser mist below the middle truss; no beat dimming.
                float mist=.96+.04*sin(7*axial+1.35*samplePoint.x/sampleRadius+25.1327412*_Phase);
                float falloff=.23+.77*exp2(-2.3*axial);
                float scatter=material*opacity*lerp(.32,.24,wash)*falloff*lerp(.69,1,_Fog)*mist;
                return half4(i.tint*scatter*ArmoniaProfileAir(r2,wash)*conGrain(float2(samplePoint.x/sampleRadius,axial),_ConductorColor.z,lerp(_ConductorNoise.x,_ConductorNoise.y,wash)),0);
            }
            ENDCG
        }
    }
}


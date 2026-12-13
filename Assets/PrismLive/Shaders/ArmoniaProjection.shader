Shader "PrismLive/Armonia Projection"
{
    Properties {
        _Ink("Gel",Color)=(1,.74,.38,1)
        _Level("Dimmer",Float)=1
        _SoftEdge("Wash",Float)=0
        _Zone("Projection trim",Float)=1
        _Gobo("Gobo / density / core width / core level",Vector)=(0,.70,.35,.55)
    }
    SubShader {
        Tags {"Queue"="Transparent+13" "RenderType"="Transparent" "IgnoreProjector"="True"}
        Pass {
            Cull Off ZWrite Off Blend One One
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "ArmoniaGobo.cginc"
            struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct output {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
            float4 _Ink,_Gobo,_FloorLimits,_FloorAim,_Footprint,_HouseSource; float _Level,_Zone,_SoftEdge;
            output vert(app v) {
                output o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(output,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv*2-1;return o;
            }
            half4 frag(output i):SV_Target {
                float receiverGain=1;
                if(_Footprint.z>.5){
                    float2 aim=_FloorAim.zw;
                    aim=dot(aim,aim)>.0001 ? normalize(aim) : float2(0,1);
                    float2 world=_FloorAim.xy+float2(aim.y,-aim.x)*(i.uv.x*_Footprint.x)+aim*(i.uv.y*_Footprint.y*_Footprint.w);
                    clip(min(min(world.x-_FloorLimits.x,world.y-_FloorLimits.y),min(_FloorLimits.z-world.x,_FloorLimits.w-world.y)));
                    if(_HouseSource.w>.5){
                        // For a horizontal floor, relative inverse square attenuation is
                        // cos²(incidence). Lambert's law adds one more cosine. Stage and
                        // ceiling receivers keep their locally calibrated projection trim.
                        float2 delta=world-_HouseSource.xz;
                        float height=max(.05,_HouseSource.y);
                        float incidence=height*rsqrt(dot(delta,delta)+height*height);
                        float ratio=saturate(incidence/.78);
                        receiverGain=ratio*ratio*ratio*smoothstep(.12,.42,incidence);
                    }
                }
                float r2=dot(i.uv,i.uv);
                float aperture=(.59+.41*exp2(-2.5*r2))*(1-smoothstep(.48,.97,r2));
                float spot=aperture*ArmoniaProjectionGain(i.uv,_Gobo);
                float wash=exp2(-3.6*r2)*(1-smoothstep(.43,1,r2));
                return half4(_Ink.rgb*_Level*_Zone*receiverGain*ArmoniaProfilePool(_SoftEdge)*lerp(spot,wash,_SoftEdge),0);
            }
            ENDCG
        }
    }
}

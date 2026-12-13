Shader "PrismLive/Armonia Mirror Floor" {
    Properties { _Emission("Gel",Color)=(1,1,1,1) _GlobalIntensity("Dimmer",Float)=0 _MirrorPhase("Turn",Float)=0 }
    SubShader {
        Tags {"Queue"="Transparent+13" "RenderType"="Transparent"}
        Pass {
            ZWrite Off Cull Off Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct app {float4 vertex:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct output {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
            float4 _Emission;float _GlobalIntensity,_MirrorPhase;
            output vert(app v) {output o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(output,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
            float flecks(float2 p) {
                float2 grid=floor(p);
                float2 j=frac(sin(float2(dot(grid,float2(23.73,13.41)),dot(grid,float2(19.61,27.31))))*4375.13);
                float2 delta=frac(p)-(.25+.50*j);
                return exp2(-95*dot(delta,delta))*(.3+.7*j.x);
            }
            half4 frag(output i):SV_Target {
                float2 p=(i.uv-.5)*float2(18,10);
                float angle=6.283185*_MirrorPhase;
                float2 r=float2(cos(angle)*p.x-sin(angle)*p.y,sin(angle)*p.x+cos(angle)*p.y);
                float light=flecks(r)+.47*flecks(r*1.38+2.13);
                return half4(_Emission.rgb*_GlobalIntensity*light*.72,0);
            }
            ENDCG
        }
    }
}

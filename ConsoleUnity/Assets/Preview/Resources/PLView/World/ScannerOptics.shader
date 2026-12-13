Shader "PrismLive/Scanner optical contact"
{
    Properties
    {
        [HDR] _Emission ("Scanner gel",Color) = (.2,.75,1,1)
        [HDR] _TintB ("Companion gel",Color) = (.2,.75,1,1)
        _Level ("Output",Float) = 1
        _Impact ("Receiver plate",Float) = 0
        _Scheme ("Palette scheme",Float) = 0
        _RootHue ("Starting hue",Float) = 0
        [HDR] _CenterGel ("Middle gel",Color) = (1,1,1,1)
        _Ribs ("Number of rays",Float) = 2
        _Span ("Occupied strip",Float) = .9
        _PatchWidth ("Width of contact (m)",Float) = 2
        _Fill ("Haze between rays",Float) = .5
        _ColorMix ("Mix across fan",Range(0,1)) = 0
        _Spectrum ("Spectral fan",Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Blend One One
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "PrismRibbonColor.cginc"
            float _Level,_Impact,_Span,_PatchWidth,_Fill;
            struct app { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct interp { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 n:TEXCOORD1; float3 world:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            interp vert(app v)
            {
                interp o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv;
                o.n=UnityObjectToWorldNormal(v.normal);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                return o;
            }
            half4 frag(interp i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if(_Impact<.5)
                {
                    float face=abs(dot(normalize(i.n),normalize(UnityWorldSpaceViewDir(i.world))));
                    half3 source=_DeskRainbow.x>.5?RibbonGel(.5,0):enTintValue(_Emission.rgb,_EmitterRGB,_EmitterTrim.x);
                    return half4(source*(.54+.48*face)*_Level,0);
                }
                float u=(i.uv.x-.5)/max(.01,_Span)+.5;
                float last=max(1,_Ribs-1);
                float nearest=_Ribs<1.5?.5:clamp(round(u*last),0,last)/last;
                float dx=(u-nearest)*_PatchWidth*_Span;
                float dy=(i.uv.y-.5)*.13;
                float d2=dx*dx+dy*dy;
                float core=exp2(-3200*d2);
                float glow=exp2(-950*d2)*.35;
                float veil=.16*_Fill*exp2(-2200*dy*dy)*saturate(20*min(u,1-u));
                half3 dotGel=RibbonGel(nearest,1);
                half3 filmGel=RibbonGel(u,0);
                return half4((dotGel*(core+glow)+filmGel*veil)*_Level,0);
            }
            ENDCG
        }
    }
}

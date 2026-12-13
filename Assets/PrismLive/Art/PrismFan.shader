Shader "PrismLive/Laser fan membrane"
{
    Properties
    {
        [HDR] _Emission ("Laser", Color) = (.2,1,.8,1)
        [HDR] _TintB ("Companion gel", Color) = (.7,.9,1,1)
        _Reach ("Throw (m)", Float) = 8
        _HalfSpan ("Half span at receiver (fixture space)", Vector) = (2,0,0,0)
        _Scheme ("Palette scheme",Float) = 0
        _RootHue ("Starting hue",Float) = 0
        [HDR] _CenterGel ("Middle gel",Color) = (1,1,1,1)
        _Ribs ("Number of rays", Float) = 2
        _Fill ("Haze between rays", Range(0,1)) = .55
        _Level ("Output", Range(0,1)) = 1
        _ColorMix ("Mix across fan", Range(0,1)) = 0
        _Spectrum ("Spectral fan", Range(0,1)) = 0
        _GrainKind ("Membrane texture", Float)=0
        _GrainDepth ("Texture depth", Range(0,1))=0
        _GrainBeat ("Texture beat", Float)=0
        _Soft ("Diffusion", Range(0,1)) = .5
    }
    SubShader
    {
        Tags { "Queue"="Transparent-4" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend One One
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "PrismRibbonColor.cginc"
            float4 _HalfSpan;
            float _Reach, _Fill, _Level, _Soft;
            float _GrainKind, _GrainDepth, _GrainBeat;
            float grainHash(float2 p)
            {
                float3 h=frac(p.xyx*float3(.1031,.1030,.0973));
                h+=dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }
            float fieldNoise(float2 p)
            {
                float2 tile=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(grainHash(tile),grainHash(tile+float2(1,0)),f.x),
                            lerp(grainHash(tile+float2(0,1)),grainHash(tile+1),f.x),f.y);
            }
            float membraneTexture(float u,float t)
            {
                if (_GrainKind<.5 || _GrainDepth<=0) return 1;
                // A periodic field wrapped around the transport beat. Lobes never displace a ray.
                float theta=_GrainBeat*.09817477;
                float2 drift=float2(sin(theta),cos(theta));
                float cloud=fieldNoise(float2(u*7,t*5)+drift*2);
                float grain=cloud;
                if (_GrainKind>1.5 && _GrainKind<2.5)
                    grain=.5+.5*sin(82*u+1.4*cloud+3*drift.x);
                else if (_GrainKind>2.5 && _GrainKind<3.5)
                    grain=.5+.5*cos(48*length(float2((u-.5)*1.7,t-.8)) + 2.2*cloud - 4*drift.y);
                else if (_GrainKind>3.5)
                    grain=.55*fieldNoise(float2(u*12+cloud*3,t*9)+3*drift)+.45*fieldNoise(float2(31*u,25*t)+2*drift.yx);
                return lerp(1,lerp(.12,1.9,smoothstep(.15,.85,grain)),_GrainDepth);
            }

            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; float2 layer:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varying {
                float4 pos:SV_POSITION; float4 optics:TEXCOORD0; float2 section:TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varying vert(Input v)
            {
                Varying o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // The persisted mesh has 36 transverse intervals and three coincident UV layers.
                // The middle layer is one flat haze sheet. Pairs of columns in the front layer
                // are individual camera-facing strips. Connecting columns are masked below.
                float column=round(v.uv.x*36.0);
                column+=v.layer.x<-.5?36:0;
                float index=min(floor(column*.5),_Ribs-1);
                float side=fmod(column,2.0)*2-1;
                bool ray=abs(v.layer.x)>.5;
                float u=ray ? (_Ribs<1.5?.5:index/max(1,_Ribs-1)) : v.uv.x;
                float t=lerp(.002,1,v.uv.y);
                float3 direction=float3(0,0,_Reach)+(2*u-1)*_HalfSpan.xyz;
                float3 world=mul(unity_ObjectToWorld,float4(direction*t,1)).xyz;
                if(ray)
                {
                    float3 axial=UnityObjectToWorldDir(direction);
                    float3 edge=cross(axial, UnityWorldSpaceViewDir(world));
                    edge *= rsqrt(max(dot(edge,edge),.00001));
                    world += edge*side*lerp(.016,.074,t);
                }
                
                o.pos=UnityWorldToClipPos(world);
                o.optics=float4(u,v.uv.y,column,side);
                o.section=float2(abs(v.layer.x),t);
                return o;
            }
            half4 frag(Varying i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float u=i.optics.x, t=i.optics.y;
                float intensity;
                if(i.section.x>.5)
                {
                    clip(2*_Ribs-1.0-i.optics.z);
                    clip(.5002-frac(i.optics.z*.5));
                    float d=abs(i.optics.w);
                    float opticalCore=exp2(-26*d*d);
                    float halo=exp2(-5.5*d*d)*lerp(.18,.31,_Soft);
                    intensity=(opticalCore+halo)*(1-smoothstep(.92,1,d))*lerp(.92,.68,t);
                    intensity*=membraneTexture(u+.05*d,t);
                }
                else
                {
                    float edge=saturate(4*u*(1-u));
                    float mist=lerp(.58,1,sqrt(edge));
                    // A soft optical veil with no temporal brightness modulation.
                    intensity=membraneTexture(u,t)*_Fill*lerp(.14,.25,_Soft)*mist*lerp(.48,1,smoothstep(.03,.58,t));
                }
                half3 gel=RibbonGel(u, i.section.x);
                return half4(gel*intensity*_Level,0);
            }
            ENDCG
        }
    }
}

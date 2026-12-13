Shader "PrismLive/Ribbon pixel bar"
{
    Properties
    {
        _Gel ("Gel hue, saturation, value", Vector) = (.08,.86,1,0)
        _Scheme ("Color distribution", Float) = 0
        _Mode ("Dimmer movement", Float) = 0
        _Level ("Grand master", Float) = .6
        _Beat ("Show beat", Float) = 0
        _Mood ("Song palette",Float)=0
        _MoodA ("Main gel",Color)=(1,1,1,1)
        _MoodB ("Second gel",Color)=(1,1,1,1)
        _MoodC ("Accent gel",Color)=(1,1,1,1)
        _Flash ("Flash", Float) = 0
        _Bloom ("Optical diffusion", Range(0,1)) = .5
    }
    SubShader
    {
        Tags { "Queue"="Transparent+35" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Assets/Preview/Resources/ConductorLight.cginc"
        #include "Assets/Preview/Resources/RearTruss/EnsembleOptics.cginc"

            float4 _Gel, _MoodA, _MoodB, _MoodC;
            float _Mood;
            float _Scheme, _Mode, _Level, _Beat, _Flash, _Bloom;
            struct Input
            {
                float4 vertex : POSITION;
                float2 metres : TEXCOORD0;
                float2 position : TEXCOORD1;
                float2 cell : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 vertex : SV_POSITION;
                float2 metres : TEXCOORD0;
                float4 light : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Hsv(float hue, float saturation)
            {
                return lerp(1, saturate(abs(frac(hue + float3(0, 2.0/3, 1.0/3)) * 6 - 3) - 1), saturation);
            }

            float3 Gel(float index, float tower)
            {
                float h=_Gel.x,s=_Gel.y;
                float3 result=Hsv(h,s);
                if (_Mood>.5) {
                    float zone=fmod(floor(index/4),3);
                    result=zone<1 ? _MoodA.rgb : zone<2 ? _MoodB.rgb : _MoodC.rgb;
                }
                else if(_Scheme<.5)result=Hsv(h,s*lerp(.94,.60,tower));
                else if(_Scheme>=1.5)
                {
                    if(s<.08){h=210.0/360;s=.34;}
                    result=_Scheme<2.5?Hsv(h+(fmod(index,3)-1)/12,s):Hsv(h+index/112,.88);
                }
                return conColor(result,index,112);
            }

            float Dimmer(float2 position)
            {
                if (_Mode < .5) return 1;
                if (_Mode < 1.5) return frac(_Beat * 2) < .24 ? 1 : .035;
                float travel = _Mode < 2.5 ? position.x : position.y;
                float bandCenter = lerp(-.29, 1.29, frac(_Beat / 4));
                return lerp(.10, 1, 1 - smoothstep(.065, .28, abs(travel - bandCenter)));
            }

            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                int routed=(int)round(v.cell.x);
                int module=routed<24?8+((23-routed)>>3):routed<88?((routed-24)>>3):11+((routed-88)>>3);
                int id=100+module;
                o.metres = v.metres;
                o.metres.y/=max(.065,1+_EnsembleTrim[id].z);
                o.light.rgb = lerp(Gel(v.cell.x, v.cell.y), 1, _Flash);
                o.light.a = lerp(_Level * Dimmer(v.position) * conChase(v.position.x*2-1), 1, _Flash);
                o.light.rgb=enGel(o.light.rgb,id);
                o.light.a=enLevel(o.light.a,_Level,id);
                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                // Rounded strip diffuser with a reflected rim and a soft optical skirt.
                float2 p = abs(i.metres);
                p.y/=conWidth(_ConductorSurface.x);
                float2 q = p - float2(.049, .022);
                float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - .009;
                float px = max(.0006, fwidth(d) * .65);
                float core = 1 - smoothstep(-px, px, d);
                float rim = exp2(-100 * abs(d + .004));
                float outside = max(d, 0);
                float skirt = exp2(-outside * lerp(38, 20, _Bloom*2 - _Bloom*_Bloom)) *
                    (1 - smoothstep(.175, .22, length(float2(max(0,p.x-.042),p.y))));
                float density = i.light.a*conGrain(i.metres*6,_Beat,_ConductorSurface.y);
                float3 color = i.light.rgb;
                float3 diffuser = lerp(color, 1, .21) * core * 1.23 + color * (.16 * rim * core);
                float3 bloom = color * skirt * _Bloom * (.58 + .62 * _Bloom);
                return half4((diffuser + bloom) * density, 0);
            }
            ENDCG
        }
    }
}

Shader "ArmoniaWorldLight/Stage washes"
{
    Properties
    {
        _DeckGel ("Deck gel", Color) = (.72,.81,1,1)
        _CrossGel ("Side gel", Color) = (.38,.62,1,1)
        _CycGel ("Wing gel", Color) = (.83,.52,.84,1)
        _BankGain ("Deck / side / wing / master",Vector) = (.56,.32,.54,.8)
        _Phrase ("Beat / motion / left / right",Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-7" "RenderType"="Transparent" "DisableBatching"="True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Assets/Preview/Resources/ConductorLight.cginc"
        #include "Assets/Preview/Resources/RearTruss/EnsembleOptics.cginc"
        float4 _DeckGel,_CrossGel,_CycGel,_BankGain,_Phrase;
        struct app
        {
            float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;
            float4 optic:TEXCOORD1;float4 ray:TEXCOORD2;UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct data
        {
            float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 optic:TEXCOORD1;
            float3 gel:TEXCOORD2;float energy:TEXCOORD3;float finish:TEXCOORD4;UNITY_VERTEX_OUTPUT_STEREO
        };
        data vert(app v)
        {
            data o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(data,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float bank=v.optic.x,part=v.optic.z;
            int id=34+(bank<.5?0:bank<1.5?10:16)+(int)round(v.optic.w*(bank<.5?9:bank<1.5?5:7));
            float width=conWidth(_ConductorSurface.x)*max(.065,1+_EnsembleTrim[id].z);
            float3 positionOS=v.vertex.xyz;
            if(part<.5)
            {
                float3 axis=v.ray.xyz;
                float3 toEye=ObjSpaceViewDir(float4(positionOS,1));
                float3 side=cross(axis,toEye);
                if(dot(side,side)<.000001) side=cross(axis,float3(0,0,1));
                positionOS+=normalize(side)*(v.uv.x*2-1)*lerp(.095,v.ray.w*width,v.uv.y);
            }
            else if(part<1.5){ positionOS.xz+=(v.uv*2-1)*v.ray.w*(width-1); }
            o.pos=UnityObjectToClipPos(float4(positionOS,1));o.uv=v.uv;o.optic=v.optic;
            o.gel=bank<.5?_DeckGel.rgb:bank<1.5?_CrossGel.rgb:_CycGel.rgb;
            float count=bank<.5?10:bank<1.5?6:8;
            float index=round(v.optic.w*(count-1));
            o.gel=enGel(conColor(o.gel,index,count),id);
            float gain=bank<.5?_BankGain.x:bank<1.5?_BankGain.y:_BankGain.z;
            // Stage-left to stage-right coordinate of the source, independent of its aim.
            float lane = bank < .5 ? v.optic.w * 2 - 1 : v.optic.y;
            if(bank > 1.5) lane *= (4.64 + .62 * fmod(index, 4)) / 7.06;
            float mode = _ConductorSurface.w;
            float chase = mode < 2.5 ? conChase(bank < .5 ? v.optic.w * 2 - 1 : v.optic.y) : 1;
            float wash = conGroup(mode, _Phrase.x, mode < 2.5 ? v.optic.w-.5 : lane, index);
            o.energy = chase * wash * gain * _BankGain.w * (v.optic.y < 0 ? _Phrase.z : _Phrase.w);
            o.energy=enLevel(o.energy,_BankGain.w,id);
            o.finish=.018+.05*saturate(dot(UnityObjectToWorldNormal(v.normal),float3(.35,.82,-.44)));
            return o;
        }
        ENDCG
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(data i):SV_Target
            {
                clip(i.optic.z-1.5);
                if(i.optic.z<2.5) return half4(i.finish*.80,i.finish*.90,i.finish,1);
                float r=length(i.uv*2-1); clip(.99-r);
                float core=1-smoothstep(.25,.91,r);
                return half4(.027+.028*core+i.gel*i.energy*(.38+1.95*core),1);
            }
            ENDCG
        }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(data i):SV_Target
            {
                clip(1.5-i.optic.z);
                clip(i.energy-.0001);
                if(i.optic.z<.5)
                {
                    float along=i.uv.y,across=abs(i.uv.x*2-1);
                    float feather=pow(saturate(1-across*across),2.8);
                    float air=lerp(.20,.065,along)*smoothstep(0,.035,along)*(1-smoothstep(.73,1,along));
                    return half4(i.gel*i.energy*air*feather*conGrain(i.uv,_Phrase.x,_ConductorSurface.y),0);
                }
                float2 p=i.uv*2-1;
                float field=saturate(1-dot(p,p));
                return half4(i.gel*(i.energy*.15*field*field),0);
            }
            ENDCG
        }
    }
}

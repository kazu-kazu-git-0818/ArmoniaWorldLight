Shader "PrismLive/Monitor spotlight"
{
    Properties
    {
        _Emission("Gel",Color)=(1,.2,.05,1)
        _Level("Output",Float)=1
        _Reach("Throw",Float)=6
        _Radius("End radius",Float)=.6
        _Ground("Pool",Float)=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent+10" "RenderType"="Transparent" "DisableBatching"="True"}
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Emission;
            float _Level,_Reach,_Radius,_Ground;
            struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
            V vert(appdata_base v)
            {
                V o;
                o.uv=v.texcoord.xy;
                if (_Ground>.5)
                    o.pos=UnityObjectToClipPos(v.vertex);
                else
                {
                    float3 source=mul(unity_ObjectToWorld,float4(0,0,0,1)).xyz;
                    float3 axis=normalize(mul((float3x3)unity_ObjectToWorld,float3(0,0,1)));
                    float3 toEye=normalize(_WorldSpaceCameraPos-source);
                    if (unity_OrthoParams.w>.5) toEye=UNITY_MATRIX_V[2].xyz;
                    float3 across=cross(axis,toEye);
                    if(dot(across,across)<.00001) across=UNITY_MATRIX_V[0].xyz;
                    float u=o.uv.x*2-1, t=o.uv.y;
                    float3 world=source+axis*(_Reach*t)+normalize(across)*u*lerp(.038,_Radius,t);
                    o.pos=mul(UNITY_MATRIX_VP,float4(world,1));
                }
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 uv=i.uv;
                float weight;
                if (_Ground>.5)
                {
                    float r=length(2*uv-1);
                    weight=(1-smoothstep(.16,1,r))*(.42+.42*exp(-5*r*r));
                }
                else
                {
                    float x=abs(uv.x*2-1), t=uv.y;
                    float centre=exp(-2.1*x*x)*(1-smoothstep(.43,1,x));
                    float extinction=exp(-1.7*t)*(1-smoothstep(.70,1,t));
                    float hot=exp(-t*30)*exp(-3*x*x);
                    weight=centre*extinction*(.64+.36*exp(-3*t));
                    half3 gel=lerp(_Emission.rgb,half3(1,.85,.65),hot*.45);
                    return half4(gel,saturate(_Level*weight));
                }
                return half4(_Emission.rgb,saturate(weight*_Level));
            }
            ENDCG
        }
    }
}

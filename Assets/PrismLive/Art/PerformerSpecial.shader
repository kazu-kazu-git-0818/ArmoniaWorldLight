Shader "PrismLive/Performer special"
{
    Properties
    {
        [HDR] _Emission ("Lamp gel", Color) = (1,.84,.68,1)
        _Level ("Output", Range(0,1)) = 0
        _Pool ("Floor projection", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-2" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Assets/PrismLive/Shaders/ConductorLight.cginc"
            half4 _Emission;
            float _Level,_Pool;
            struct Input {float4 vertex:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Varying {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
            Varying vert(Input i)
            {
                Varying o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.uv=i.uv;
                if(_Pool>.5) o.pos=UnityObjectToClipPos(i.vertex);
                else
                {
                    float3 source=mul(unity_ObjectToWorld,float4(0,0,0,1)).xyz;
                    float3 axis=mul((float3x3)unity_ObjectToWorld,float3(0,0,1));
                    float radius=length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
                    float3 toEye=normalize(_WorldSpaceCameraPos-source);
                    if(unity_OrthoParams.w>.5)toEye=UNITY_MATRIX_V[2].xyz;
                    float3 across=cross(normalize(axis),toEye);
                    if(dot(across,across)<.0001)across=UNITY_MATRIX_V[0].xyz;
                    float t=i.uv.y;
                    float3 world=source+axis*t+normalize(across)*(2*i.uv.x-1)*lerp(.031,radius,t);
                    o.pos=mul(UNITY_MATRIX_VP,float4(world,1));
                }
                return o;
            }
            half4 frag(Varying i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float level;
                if(_Pool>.5)
                {
                    float r=length(2*i.uv-1);
                    level=(1-smoothstep(.32,1,r))*(.09+.105*exp(-3*r*r));
                }
                else
                {
                    float t=i.uv.y, x=abs(2*i.uv.x-1);
                    float penumbra=(.72+.28*exp(-2.0*x*x))*(1-smoothstep(.50,1,x));
                    level=penumbra*lerp(.23,.09,t)*(1-smoothstep(.96,1,t));
                }
                return half4(_Emission.rgb,saturate(level*_Level*conGrain(i.uv,_ConductorSurface.z,_ConductorSurface.y)));
            }
            ENDCG
        }
    }
}

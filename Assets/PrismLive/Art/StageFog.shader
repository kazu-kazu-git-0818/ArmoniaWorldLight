Shader "PrismLive/Stage fog"
{
    Properties
    {
        _Flow("Fog noise",2D)="gray" {}
        _Tint("Cue colour",Color)=(1,.53,.22,1)
        _Density("Fog density",Range(0,1))=.25
    }
    SubShader
    {
        Tags {"Queue"="Transparent-40" "RenderType"="Transparent" "DisableBatching"="True"}
        Pass
        {
            Cull Front ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata {float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct v2f
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float4 screen:TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _Flow;
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_CameraDepthTexture);
            float4 _Tint;
            float _Density;
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.screen=ComputeScreenPos(o.pos);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                return o;
            }
            half4 frag(v2f i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 ray=normalize(i.world-_WorldSpaceCameraPos);
                float3 origin=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz;
                float3 dir=mul((float3x3)unity_WorldToObject,ray);
                float3 invDir=1.0/(lerp(-1.,1.,step(0.,dir))*max(abs(dir),.00001));
                float3 a=(-.5-origin)*invDir, b=(.5-origin)*invDir;
                float3 nearSide=min(a,b), farSide=max(a,b);
                float start=max(0,max(nearSide.x,max(nearSide.y,nearSide.z)));
                float end=min(farSide.x,min(farSide.y,farSide.z));
                float depth=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_CameraDepthTexture,i.screen.xy/i.screen.w).r;
                float sceneDistance=LinearEyeDepth(depth)/max(.01,-mul((float3x3)UNITY_MATRIX_V,ray).z);
                end=min(end,sceneDistance);
                clip(end-start-.008);
                float stride=(end-start)*.125;
                float3 p=origin+dir*(start+stride*.5);
                float drift=fmod(_Time.y,4096.)*.007;
                float sum=0;
                [unroll] for(int n=0;n<8;n++)
                {
                    float3 uv=p+.5;
                    float2 st=uv.xz*float2(1.38,.84)+float2(uv.y*.24,-uv.y*.3);
                    float coarse=tex2Dlod(_Flow,float4(st+float2(drift,.32*drift),0,1)).r;
                    float fine=tex2Dlod(_Flow,float4(st*2.6+float2(-drift*.81,drift*.55)+coarse*.32,0,1)).g;
                    float cloud=smoothstep(.18,.81,.69*coarse+.31*fine);
                    float edge=saturate((.5-abs(p.x))*12)*saturate((.5-abs(p.z))*10);
                    // A low dense bank under a thin layer of stage haze. Keep head height readable.
                    float height=exp2(-uv.y*(6.1-1.6*cloud))*saturate((1-uv.y)*6);
                    // Keep a low wing haze; leave faces and the central sight line clear.
                    float wing=lerp(.22,1.,smoothstep(.08,.42,abs(p.x)));
                    sum+=edge*wing*height*(.10+.70*cloud)*stride;
                    p+=dir*stride;
                }
                float extinction=_Density*lerp(.49,1,smoothstep(.19,.87,_Density));
                float alpha=1-exp(-sum*extinction*.48);
                float3 tint=_Tint.rgb/max(.6,max(_Tint.r,max(_Tint.g,_Tint.b)));
                return half4(lerp(float3(.12,.15,.21),tint*.47,.45),saturate(alpha)*.23);
            }
            ENDCG
        }
    }
}

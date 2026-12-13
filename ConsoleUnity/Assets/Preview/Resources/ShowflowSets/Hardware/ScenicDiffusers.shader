Shader "Prism Live/Scenic diffusers"
{
    Properties
    {
        _Gel ("Light",Color) = (.31,.59,1,1)
        _Accent ("Second light",Color) = (1,.65,.28,1)
        _Level ("Master",Range(0,1)) = .48
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct meshInput
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct surface
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                half3 code : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            half4 _Gel, _Accent;
            half _Level;
            surface vert(meshInput v)
            {
                surface o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.code=v.color.rgb;
                return o;
            }
            half4 frag(surface i) : SV_Target
            {
                half key=.32h+.68h*saturate(dot(normalize(i.normal),normalize(float3(-.3,.7,-.6))));
                half3 body=lerp(half3(.034,.044,.058),half3(.21,.185,.14),i.code.b)*key;
                half3 lamp=lerp(_Gel.rgb,_Accent.rgb,i.code.g);
                return half4(body+lamp*i.code.r*_Level*2.25h,1);
            }
            ENDCG
        }
    }
}

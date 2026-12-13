Shader "PrismLive/Scenic lamp bank"
{
    Properties
    {
        _Tint("Gel", Color) = (1,.65,.33,1)
        _Drive("Dimmer", Range(0,1)) = .5
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            fixed4 _Tint; float _Drive;
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                float2 cell=frac(i.uv*float2(2,3))-.5;
                float radius=length(cell);
                float feather=max(.009,fwidth(radius)*.9);
                float lens=1-smoothstep(.315-feather,.315+feather,radius);
                float rim=1-smoothstep(.355-feather,.355+feather,radius);
                float filament=exp(-17*radius*radius);
                float ripples=.87+.13*cos(radius*66);
                float3 reflector=lerp(_Tint.rgb,float3(1,.95,.85),filament*.45)*_Drive;
                return half4(.006+rim*.033+lens*(.018+reflector*(.16+.84*filament)*ripples),1);
            }
            ENDCG
        }
    }
}

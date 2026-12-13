Shader "PrismLive/PL1 Program Picture"
{
    Properties
    {
        _MainTex ("Program feed", 2D) = "black" {}
        _Flip ("Invert video texture", Float) = 0
        _HasPatch ("Remove valid lighting rows", Float) = 0
        _FixtureBand ("Remove individual-fixture footer", Float) = 0
        _IwaStream ("AVPro gamma video", Float) = 0
        _ScreenAspect ("Screen width / height", Float) = 1.77778
    }
    SubShader
    {
        Tags { "Queue"="Geometry+2" "RenderType"="Opaque" }
        Pass
        {
            Cull Back ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Flip, _ScreenAspect, _HasPatch, _IwaStream, _FixtureBand;
            struct input { float4 vertex:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            output vert(input i)
            {
                output o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(i.vertex);
                o.uv = i.uv;
                return o;
            }
            fixed4 frag(output i):SV_Target
            {
                float ratio = _ScreenAspect / max(0.01, _MainTex_TexelSize.z / _MainTex_TexelSize.w);
                float2 uv = (i.uv - 0.5) * float2(max(1, ratio), max(1, 1 / ratio)) + 0.5;
                if (any(uv < 0) || any(uv > 1)) return fixed4(0.006,0.008,0.01,1);
                uv.y = uv.y * (1.0-(_HasPatch+_FixtureBand)/9.0) + _FixtureBand/9.0;
                if (_Flip > 0.5) uv.y = 1.0 - uv.y;
                fixed3 rgb=tex2D(_MainTex,uv).rgb;
#ifndef UNITY_COLORSPACE_GAMMA
                if(_IwaStream>.5)rgb=GammaToLinearSpace(rgb);
#endif
                return fixed4(rgb,1);
            }
            ENDCG
        }
    }
}

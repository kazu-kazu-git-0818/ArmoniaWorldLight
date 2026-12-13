Shader "PrismLive/Monitor video wall"
{
    Properties { _MainTex("Clean program",2D)="white"{} _Color("Brightness",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Color;
            half4 frag(v2f_img i):SV_Target { return half4(tex2D(_MainTex,i.uv).rgb*_Color.rgb,1); }
            ENDCG
        }
    }
}

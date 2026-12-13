Shader "Hidden/Armonia/ConductorBloom"
{
    Properties { _MainTex ("Source",2D)="black"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex,_Glow;
        float2 _Axis;
        float _Amount;
        half4 threshold(v2f_img i):SV_Target {
            half3 c=tex2D(_MainTex,i.uv).rgb;
            half peak=max(c.r,max(c.g,c.b));
            return half4(c*smoothstep(.86,1.28,peak),1);
        }
        half4 blur(v2f_img i):SV_Target {
            half3 c=tex2D(_MainTex,i.uv).rgb*.227027;
            c+=(tex2D(_MainTex,i.uv+_Axis*1.3846).rgb+tex2D(_MainTex,i.uv-_Axis*1.3846).rgb)*.316216;
            c+=(tex2D(_MainTex,i.uv+_Axis*3.2308).rgb+tex2D(_MainTex,i.uv-_Axis*3.2308).rgb)*.070270;
            return half4(c,1);
        }
        half4 composite(v2f_img i):SV_Target {
            half4 base=tex2D(_MainTex,i.uv);
            half3 light=base.rgb+tex2D(_Glow,i.uv).rgb*_Amount*.54;
            // Give coincident floor projections a photographic highlight shoulder.
            // Scale the entire RGB triplet together so saturated gels retain their hue.
            half peak=max(light.r,max(light.g,light.b));
            if(peak>.62h)light*= (.62h+.31h*(1-exp(-((peak-.62h)/.31h))))/peak;
            return half4(light,base.a);
        }
        ENDCG
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment threshold
            ENDCG
        }
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment blur
            ENDCG
        }
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment composite
            ENDCG
        }
    }
}
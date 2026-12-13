Shader "PrismLive/Venue Screen Average"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
        _VideoGamma ("Gamma encoded stream", Float) = 0
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _VideoGamma;

            // Both player orientations leave the middle 72 percent free of PL control rows.
            float4 frag(v2f_img input) : SV_Target
            {
                float halfStart = input.uv.x < 0.5 ? 0 : 0.5;
                float3 sum = 0;
                [unroll] for (int x = 0; x < 6; x++)
                [unroll] for (int y = 0; y < 5; y++)
                {
                    float2 uv = float2(halfStart + (x + 0.5) / 12, 0.14 + (y + 0.5) * 0.72 / 5);
                    float3 color = tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb;
                    #if defined(UNITY_COLORSPACE_GAMMA)
                        color = GammaToLinearSpace(color);
                    #else
                        if (_VideoGamma > 0.5) color = GammaToLinearSpace(color);
                    #endif
                    sum += color;
                }
                return float4(LinearToGammaSpace(saturate(sum / 30.0)), 1);
            }
            ENDCG
        }
    }
}

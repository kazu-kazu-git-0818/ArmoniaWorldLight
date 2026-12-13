Shader "Hidden/Armonia/Rear aim measurement"
{
    SubShader
    {
        Pass
        {
            ZWrite Off Cull Off ZTest Always
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment measure
            #include "../Shaders/RearTruss.cginc"
            float4 measure(v2f_img v) : SV_Target
            {
                float3 origin=float3(-6,6.2,2.2);
                float4 slot=float4(-.86667,0,1,0);
                return float4(normalize(floorTarget(slot,origin)-origin),1);
            }
            ENDCG
        }
    }
}
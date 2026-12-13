Shader "PrismLive/PL1 Sample"
{
    Properties { _MainTex ("Encoded video", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex;

            float2 DecodeColumn(int col, bool flip,int baseRow)
            {
                int value = 0;
                float valid = 1.0;
                [unroll] for (int row = 0; row < 8; row++)
                {
                    float v = (baseRow + row + 0.5) / 72.0;
                    if (!flip) v = 1.0 - v;
                    float dark = tex2Dlod(_MainTex, float4(0.5 / 128.0, v, 0, 0)).g;
                    float light = tex2Dlod(_MainTex, float4(1.5 / 128.0, v, 0, 0)).g;
                    float signal = tex2Dlod(_MainTex, float4((col + 0.5) / 128.0, v, 0, 0)).g;
                    valid *= step(0.12, light - dark);
                    int bit = signal > (light + dark) * 0.5 ? 1 : 0;
                    if (col >= 2) bit ^= (col * 17 + row * 11 + (col >> 1) + (row >> 1)) & 1;
                    value = (value << 1) | bit;
                }
                return float2(value / 255.0, valid);
            }
            float DecodePatch(int col,bool flip,int baseRow)
            {
                int value=0;
                [unroll] for(int row=0;row<8;row++)
                {
                    float v=(baseRow+row+.5)/72.0;
                    if(!flip)v=1.0-v;
                    float3 s=tex2Dlod(_MainTex,float4((col+.5)/128.0,v,0,0)).rgb;
                    value=(value<<1)|(s.r>s.b?1:0);
                }
                return value/255.0;
            }
            float4 frag(v2f_img i) : SV_Target
            {
                // Each output texel represents one column. A 104-wide compatibility
                // read and a 128-wide programmer read sample the same pixel centres.
                int col=(int)i.pos.x;
                if(col>=402)
                {
                    if(col>=914)return float4(DecodePatch(col-914+98,false,0),DecodePatch(col-914+98,true,0),1,1);
                    int data=col-402;
                    int baseRow=48+(data/256)*8, physical=data%128;
                    if((data%256)>=128)return float4(DecodePatch(physical,false,baseRow),DecodePatch(physical,true,baseRow),1,1);
                    float2 up=DecodeColumn(physical,false,baseRow), down=DecodeColumn(physical,true,baseRow);
                    return float4(up.x,down.x,up.y,down.y);
                }
                if((col>=128 && col<144) || col>=272)
                {
                    int physical=col<144?80+col-128:col>=400?96+col-400:col-272;
                    int offset=col>=272 && col<400?64:0;
                    return float4(DecodePatch(physical,false,offset),DecodePatch(physical,true,offset),1,1);
                }
                int baseRow=col>=144?64:0;
                int source=col>=144?col-144:col;
                float2 top = DecodeColumn(source, false,baseRow);
                float2 bottom = DecodeColumn(source, true,baseRow);
                return float4(top.x, bottom.x, top.y, bottom.y);
            }
            ENDCG
        }
    }
}

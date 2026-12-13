// The venue and Windows player share these physical limits. Byte values are
// integers so a remote frame and a saved motion cue replay identically.
public static class ProgrammerChannels
{
    public const int Count = 16;
    public const int PatchCount = 7;
    public static int[] PatchDefaults()
    {
        return new int[] {255,255,255,255,3,0,3};
    }
    public static int PatchDefault(int channel)
    {
        return channel<4?255:channel==5?0:3;
    }
    public static bool ValidPatch(int[] p)
    {
        if(p==null || p.Length!=PatchCount)return false;
        for(int i=0;i<PatchCount;i++)
        {
            int limit=i<4?255:i==4?3:i==5?1:100;
            if(p[i]<0 || p[i]>limit)return false;
        }
        return true;
    }
    public static int[] Defaults()
    {
        return new int[] {0,0,0,1,1,1,1,90,90,35,16,4,4,0,64,128};
    }

    public static int Default(int channel)
    {
        switch(channel)
        {
            case 3: case 4: case 5: case 6: return 1;
            case 7: case 8: return 90;
            case 9: return 35;
            case 10: return 16;
            case 11: case 12: return 4;
            case 14: return 64;
            case 15: return 128;
            default: return 0;
        }
    }
    public static int Minimum(int channel) { return channel==3 || channel==4 ? 1 : 0; }
    public static int Maximum(int channel)
    {
        switch(channel)
        {
            case 0: return 100;
            case 1: return 6;
            case 2: return 3;
            case 3: return 8;
            case 4: return 4;
            case 5: case 6: return 5;
            case 7: case 8: return 180;
            case 9: case 10: return 90;
            case 11: case 12: return 7;
            case 13: case 14: case 15: return 255;
            default: return 0;
        }
    }
    public static int Clamp(int channel,int value)
    {
        int min=Minimum(channel), max=Maximum(channel);
        return value<min?min:value>max?max:value;
    }
}

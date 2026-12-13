public static class EnsembleChannels
{
    public const int Length=443, Membership=428;
    public static int Count(int family){return family==0?34:family==1?66:family==2?14:family==3?2:0;}
    public static int Offset(int family,int id){return family==1?id*5:family==2?330+id*5:family==3?400+id*6:-1;}
    public static int Group(int family){return 412+family*4;}
    public static int Ordinal(int family,int id){return (family==0?0:family==1?34:family==2?100:114)+id;}
    public static bool Included(byte[] values,int family,int id)
    {
        int n=Ordinal(family,id);return (values[Membership+n/8]&(1<<(n%8)))==0;
    }
    public static bool Valid(byte[] values){return ValidAt(values,0) && values.Length==Length;}
    public static bool ValidAt(byte[] values,int offset)
    {
        if(values==null || offset<0 || values.Length-offset<Length)return false;
        for(int i=0;i<400;i+=5)if(values[offset+i]>3 || values[offset+i+4]>100)return false;
        for(int i=400;i<412;i+=6)
            if(values[offset+i]>7 || values[offset+i+4]>100 || values[offset+i+5]>100)return false;
        for(int i=412;i<428;i+=4)
            if(values[offset+i]>7 || values[offset+i+1]>240 || values[offset+i+2]>200 || values[offset+i+3]>200)return false;
        return (values[offset+442]&240)==0;
    }
}

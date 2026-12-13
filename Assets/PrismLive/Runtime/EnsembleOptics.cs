using UnityEngine;

// Render ordinals follow patch order: 34 profiles, 66 washes, 14 LED bars, two scanners.
public static class EnsembleOptics
{
    public const int Fixtures=116;
    public static int Ordinal(int rig,int index)
    {
        int mover=MotionProgram.FixtureNumber(rig,index);
        if(mover>0)return mover-1;
        if(rig==0)return index==4?98:99;
        if(rig==1)return index<12?58+index-6:64+index-18;
        int soft=0;
        for(int k=0;k<index;k++)if(MotionProgram.FixtureNumber(2,k)==0)soft++;
        return 70+soft;
    }

    public static int Prepare(byte[] sheet,float duration,float now,bool initialized,Vector4[] tint,Vector4[] attr,Vector4[] trim,
        Vector4[] from,Vector4[] to,float[] began,float[] seconds,int[] active)
    {
        int count=0;
        for(int id=0;id<Fixtures;id++)
        {
            int f=id<34?0:id<100?1:id<114?2:3;
            int slot=id-(f==0?0:f==1?34:f==2?100:114);
            Vector4 colour=Vector4.zero,level=Vector4.zero,group=Vector4.zero;
            if(sheet!=null && sheet.Length==443)
            {
                if(f>0)
                {
                    int at=EnsembleChannels.Offset(f,slot),mask=sheet[at];
                    if((mask&1)!=0)colour=new Vector4(Mathf.GammaToLinearSpace(sheet[at+1]/255f),Mathf.GammaToLinearSpace(sheet[at+2]/255f),Mathf.GammaToLinearSpace(sheet[at+3]/255f),1);
                    if((mask&2)!=0){level.x=sheet[at+4]*.01f;level.y=1;}
                    if(f==3 && (mask&4)!=0){level.z=sheet[at+5]*.01f;level.w=1;}
                }
                if(EnsembleChannels.Included(sheet,f,slot))
                {
                    int at=412+4*f,mask=sheet[at];
                    if((mask&1)!=0)group.x=(sheet[at+1]-120)/240f;
                    if((mask&2)!=0)group.y=sheet[at+2]*.01f-1f;
                    if((mask&4)!=0)group.z=sheet[at+3]*.01f-1f;
                }
            }
            for(int c=0;c<3;c++)
            {
                int j=id*3+c;
                Vector4 next=c==0?colour:c==1?level:group;
                if(to[j]!=next){
                    from[j]=c==0?tint[id]:c==1?attr[id]:trim[id];
                    to[j]=next;began[j]=now;seconds[j]=initialized?duration:0;
                }
                else if(seconds[j]<=0)continue;
                if(seconds[j]<=0){if(c==0)tint[id]=next;else if(c==1)attr[id]=next;else trim[id]=next;}
                else active[count++]=j;
            }
        }
        return count;
    }
    public static int Advance(float now,Vector4[] tint,Vector4[] attr,Vector4[] trim,Vector4[] from,Vector4[] to,
        float[] began,float[] seconds,int[] active,int count)
    {
        int left=0;
        for(int k=0;k<count;k++){
            int j=active[k],id=j/3,c=j%3;
            float t=Mathf.Clamp01((now-began[j])/seconds[j]);
            Vector4 current=Vector4.Lerp(from[j],to[j],Mathf.SmoothStep(0,1,t));
            if(c==0)tint[id]=current;else if(c==1)attr[id]=current;else trim[id]=current;
            if(t<1)active[left++]=j;else seconds[j]=0;
        }
        return left;
    }
    public static Color Gel(Color source,Vector4 rgb,Vector4 trim)
    {
        Color gel=FixtureChannelOutput.Tint(source,rgb);
        if(Mathf.Abs(trim.x)<.00001f)return gel;
        float h,s,v;Color.RGBToHSV(gel,out h,out s,out v);
        return Color.HSVToRGB(Mathf.Repeat(h+trim.x,1f),s,v,true);
    }
    public static float Gain(float source,float master,Vector4 attr,Vector4 trim)
    {
        return (source*(1f-attr.y)+master*attr.x)*(1f+trim.y);
    }
    public static Vector3 Swing(Vector3 target,Vector3 home,float width,bool animated)
    {
        return !animated || Mathf.Abs(width)<.0001f?target:Vector3.LerpUnclamped(home,target,1f+width);
    }
    public static void Upload(MaterialPropertyBlock ink,Vector4[] tint,Vector4[] attr,Vector4[] trim)
    {
        ink.SetVectorArray("_EnsembleTint",tint);ink.SetVectorArray("_EnsembleAttr",attr);ink.SetVectorArray("_EnsembleTrim",trim);
    }
}

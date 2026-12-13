using UnityEngine;

// Interpolate a control's premultiplied value and weight together. Releasing a
// single attribute therefore fades back into the running cue without freezing it.
public static class FixtureChannelOutput
{
    public static bool Tick(byte[] rows,int[] patch,int rig,float now,int[] keys,float[] starts,
        Vector4[] source,Vector4[] shown,ref bool initialized)
    {
        bool valid=rows!=null && rows.Length==238, changed=false;
        float duration=patch!=null && patch.Length==7?Mathf.Clamp(patch[6],0,100)*.1f:.3f;
        for(int i=0;i<keys.Length/4;i++)
        {
            int id=MotionProgram.FixtureNumber(rig,i);
            if(id==0)continue;
            int row=(id-1)*7,mask=valid?rows[row]&15:0;
            for(int a=0;a<4;a++)
            {
                int j=4*i+a;
                int key=0;
                if((mask&(1<<a))!=0)
                {
                    if(a==2)key=1+((rows[row+3]<<16)|(rows[row+4]<<8)|rows[row+5]);
                    else key=1+(int)rows[row+(a==3?6:a+1)];
                }
                if(key!=keys[j])
                {
                    source[j]=shown[j];keys[j]=key;starts[keys.Length+j]=duration;starts[j]=initialized && duration>0f?Mathf.Max(.00001f,now):-1f;
                }
                else if(starts[j]<=0f)continue;
                float t=starts[j]<0f?1f:Mathf.SmoothStep(0,1,Mathf.Clamp01((now-starts[j])/starts[keys.Length+j]));
                int v=key-1;Vector4 dest=Vector4.zero;
                if(key>0)
                {
                    if(a==2)dest=new Vector4(Mathf.GammaToLinearSpace(((v>>16)&255)/255f),
                        Mathf.GammaToLinearSpace(((v>>8)&255)/255f),Mathf.GammaToLinearSpace((v&255)/255f),1);
                    else dest=new Vector4(a==3?Mathf.Clamp(v,0,100)*.01f:Mathf.Clamp(v,0,180)-90f,0,0,1);
                }
                shown[j]=Vector4.Lerp(source[j],dest,t);
                if(t>=1f)starts[j]=-1f;
                changed=true;
            }
        }
        initialized=true;return changed;
    }
    public static Vector4 Axes(Vector4[] shown,int i)
    {
        Vector4 p=shown[i*4],t=shown[i*4+1];
        return new Vector4(p.x,t.x,p.w,t.w);
    }
    public static Vector3 Aim(Vector4 axes,Vector3 origin,Vector3 cue,Vector3 low,Vector3 high,float lane)
    {
        if(axes.z<=0 && axes.w<=0)return cue;
        Vector3 home=new Vector3(Mathf.Lerp(low.x,high.x,.5f+.18f*lane),high.y+.018f,Mathf.Lerp(low.z,high.z,.44f))-origin;
        Vector3 current=cue-origin;float length=Mathf.Max(.25f,current.magnitude);
        float pan=Mathf.Atan2(current.x,current.z)*Mathf.Rad2Deg;
        float tilt=Mathf.Asin(Mathf.Clamp(current.y/length,-1f,1f))*Mathf.Rad2Deg;
        if(axes.z>0)pan+=Mathf.DeltaAngle(pan,Mathf.Atan2(home.x,home.z)*Mathf.Rad2Deg+axes.x/axes.z)*axes.z;
        if(axes.w>0)tilt=Mathf.Lerp(tilt,Mathf.Asin(Mathf.Clamp(home.normalized.y,-1f,1f))*Mathf.Rad2Deg+axes.y/axes.w,axes.w);
        pan*=Mathf.Deg2Rad;tilt*=Mathf.Deg2Rad;
        return origin+new Vector3(Mathf.Sin(pan)*Mathf.Cos(tilt),Mathf.Sin(tilt),Mathf.Cos(pan)*Mathf.Cos(tilt))*length;
    }
    public static Color Tint(Color original,Vector4 channel)
    {
        if(channel.w<=0)return original;
        float dry=1f-channel.w;
        return new Color(Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(original.r)*dry+channel.x),
            Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(original.g)*dry+channel.y),
            Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(original.b)*dry+channel.z),original.a);
    }
    public static float Level(float original,float full,Vector4 dimmer)
    {return dimmer.w<=0f?original:original*(1f-dimmer.w)+full*dimmer.x;}
    public static void Upload(MaterialPropertyBlock props,Vector4[] shown,Vector4[] axes,Vector4[] tints,Vector4[] levels)
    {
        for(int i=0;i<axes.Length;i++){axes[i]=Axes(shown,i);tints[i]=shown[i*4+2];levels[i]=shown[i*4+3];}
        props.SetVectorArray("_FixtureAxes",axes);props.SetVectorArray("_FixtureRGB",tints);props.SetVectorArray("_FixtureDim",levels);
    }
}

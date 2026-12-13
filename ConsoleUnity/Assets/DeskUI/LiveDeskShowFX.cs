using UnityEngine;

public sealed partial class LiveDeskUI
{
    bool showDeskTab=true, modulationTab;
    int[] noiseDraft;
    readonly int[] activeNoise=new int[32];
    readonly int[] lastNoise=new int[7];

    int ReadBaseNoise(int i)
    {
        if(i<7)return activeNoise[11+i*3]==0?show.GetConductor(2+i):activeNoise[i];
        if(i==7)return show.GetSpectrum(14);
        if(i==8)return show.Get(26);
        if(i==9)return show.GetSpectrum(13);
        if(i==10)return show.Get(19);
        return activeNoise[i];
    }

    int ReadNoise(int i){return noiseDraft==null?ReadBaseNoise(i):noiseDraft[i];}
    int ReadMod(int family,int axis){return ReadNoise(11+3*family+axis);}
    void WriteMod(int family,int axis,int value){WriteNoise(11+3*family+axis,value);}

    int[] NoiseSnapshot()
    {
        if(noiseDraft!=null)return (int[])noiseDraft.Clone();
        var values=new int[32];
        lock(show.Gate)for(int i=0;i<values.Length;i++)values[i]=ReadBaseNoise(i);
        return values;
    }

    void WriteNoise(int i,int value)
    {
        if(link.MonitorOnly)return;
        if(noiseDraft==null)noiseDraft=NoiseSnapshot();
        noiseDraft[i]=value;
        selectOverwrite=false;
        if(liveWrite)liveWriteQueued=true;
        nextPoll=0;
    }

    void CommitNoiseDraft()
    {
        if(noiseDraft==null)return;
        noiseDraft.CopyTo(activeNoise,0);
        noiseDraft=null;
        for(int f=0;f<7;f++){
            lastNoise[f]=activeNoise[f];
            show.SetConductor(2+f,lastNoise[f]);
        }
        show.SetSpectrum(14,activeNoise[7]);
        show.Put(26,activeNoise[8]);
        show.SetSpectrum(13,activeNoise[9]);
        show.Put(19,activeNoise[10]);
        TickNoiseModulation();
    }

    void TickNoiseModulation()
    {
        if(link.MonitorOnly)return;
        lock(show.Gate){
            double beat=show.Beat;
            for(int f=0;f<7;f++){
                int at=11+f*3,mode=activeNoise[at];
                if(mode==0)continue;
                int actual=show.GetConductor(2+f);
                // A fresh mixer or preset write takes back the channel.
                if(actual!=lastNoise[f]){activeNoise[at]=0;continue;}
                double cycles=beat/(.5*(1<<activeNoise[at+2]));
                float phase=(float)(cycles-System.Math.Floor(cycles));
                float wave;
                if(mode==1)wave=Mathf.Sin(phase*2*Mathf.PI);
                else if(mode==2)wave=1-4*Mathf.Abs(phase-.5f);
                else if(mode==3)wave=Mathf.PerlinNoise((float)(cycles%4096),f+0.38f)*2-1;
                else wave=Mathf.Pow(Mathf.Max(0,Mathf.Cos((phase-f/7f)*2*Mathf.PI)),4);
                int amount=Mathf.Clamp(Mathf.RoundToInt(activeNoise[f]+wave*activeNoise[at+1]),0,100);
                if(amount!=actual)show.SetConductor(2+f,amount);
                lastNoise[f]=amount;
            }
        }
    }
}

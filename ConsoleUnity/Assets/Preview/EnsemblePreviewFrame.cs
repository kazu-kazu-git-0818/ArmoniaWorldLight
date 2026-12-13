using UnityEngine;

internal sealed class EnsemblePreviewFrame
{
    internal readonly Vector4[] tint=new Vector4[116],attr=new Vector4[116],trim=new Vector4[116];
    readonly Vector4[] source=new Vector4[348],target=new Vector4[348];
    readonly float[] began=new float[348],seconds=new float[348];
    readonly int[] active=new int[348];
    byte[] sample=new byte[443],previous=new byte[443];
    int running,lastFrame=-1;
    bool ready;
    internal int revision;
    internal void Read(byte[] packet,int fade)
    {
        ArmoniaPreviewPatch.ReadEnsembleRows(packet,sample);
        bool change=!ready;
        if(!change)for(int i=0;i<sample.Length;i++)if(sample[i]!=previous[i]){change=true;break;}
        Tick();
        if(!change)return;
        running=EnsembleOptics.Prepare(sample,fade*.1f,Time.unscaledTime,ready,tint,attr,trim,source,target,began,seconds,active);
        var swap=previous;previous=sample;sample=swap;ready=true;revision++;
    }
    internal void Tick()
    {
        if(running==0 || lastFrame==Time.frameCount)return;
        running=EnsembleOptics.Advance(Time.unscaledTime,tint,attr,trim,source,target,began,seconds,active,running);
        lastFrame=Time.frameCount;revision++;
    }
}

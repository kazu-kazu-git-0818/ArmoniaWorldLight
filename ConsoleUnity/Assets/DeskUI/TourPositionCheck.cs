using System;
using UnityEngine;

public partial class LiveStagePreview
{
    // Opt-in acceptance runner samples the transforms that drive the visible stage.
    internal void ReadTourAimPoints(Vector3[] output)
    {
        for(int i=0;i<8;i++)output[i]=stage.InverseTransformPoint(moverTargets[i].position);
        for(int i=0;i<24;i++)output[8+i]=arenaBanks.targets[i];
        for(int i=0;i<2;i++)output[32+i]=stage.InverseTransformPoint(laserContact[i].transform.position);
    }
}

public sealed partial class EncoreDeskCheck
{
    static readonly int[] aimBeats={4,12,20,30,44,54};
    readonly Vector3[,,] aimSamples=new Vector3[2,6,34];
    readonly Vector3[] previousAims=new Vector3[34],currentAims=new Vector3[34];
    double previousAimBeat;
    int aimMarker;
    void BeginAimCapture(){previousAimBeat=-1;aimMarker=0;}
    void RecordAim(int take)
    {
        if(aimMarker>=aimBeats.Length)return;
        var preview=desk.GetComponent<LiveStagePreview>();
        double beat=desk.show.Beat;
        preview.ReadTourAimPoints(currentAims);
        if(previousAimBeat>=0 && beat>=aimBeats[aimMarker] && beat>previousAimBeat)
        {
            float t=(float)((aimBeats[aimMarker]-previousAimBeat)/(beat-previousAimBeat));
            for(int i=0;i<34;i++)aimSamples[take,aimMarker,i]=Vector3.Lerp(previousAims[i],currentAims[i],t);
            aimMarker++;
        }
        previousAimBeat=beat;
        Array.Copy(currentAims,previousAims,currentAims.Length);
    }
    void VerifyAimReplay()
    {
        Require(aimMarker==6,"Missing measured stage samples.");
        float[] largest=new float[3];double[] sum=new double[3];int[] samples=new int[3];
        for(int j=0;j<6;j++)for(int i=0;i<34;i++)
        {
            int group=i<8?0:i<32?1:2;
            float distance=Vector3.Distance(aimSamples[0,j,i],aimSamples[1,j,i]);
            largest[group]=Mathf.Max(largest[group],distance);sum[group]+=distance*distance;samples[group]++;
        }
        Pass(string.Format("Six equal musical beats in two real performances: mover endpoints RMS {0:F3} m / max {1:F3} m, bank RMS {2:F3} / max {3:F3} m, laser contacts RMS {4:F3} / max {5:F3} m. 34 actual stage transforms sampled between rendered frames.",
            Math.Sqrt(sum[0]/samples[0]),largest[0],Math.Sqrt(sum[1]/samples[1]),largest[1],Math.Sqrt(sum[2]/samples[2]),largest[2]));
        Require(largest[0]<.6f && largest[1]<.6f && largest[2]<.22f,"Optical positions diverged between restarts.");
    }
}

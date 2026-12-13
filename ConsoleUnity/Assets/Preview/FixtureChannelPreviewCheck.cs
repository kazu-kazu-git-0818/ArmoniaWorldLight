using System;
using System.IO;
using PrismLive.Control;
using UnityEngine;

public partial class LiveStagePreview
{
    internal void VerifyFixtureChannels(string directory)
    {
        Directory.CreateDirectory(directory);
        var original=poseFrame==null?null:(byte[])poseFrame.Clone();var control=new Show();
        control.Put(13,80);
        var row=new byte[238];int seq=120;
        void Bind(int id,int pan,int tilt,byte r,byte g,byte b,byte level)
        {
            int p=(id-1)*7;row[p]=15;row[p+1]=(byte)(pan+90);row[p+2]=(byte)(tilt+90);
            row[p+3]=r;row[p+4]=g;row[p+5]=b;row[p+6]=level;
        }
        void Frame(){control.ApplyFixtureRows(row,0);ShowFrame(control.Packet(seq++,4));DrawRearTruss();}
        void Need(bool ok,string condition){if(!ok)throw new InvalidDataException("Studio fixture renderer: "+condition);}
        var mpb=new MaterialPropertyBlock();
        Color Colour(Renderer r,string name){r.GetPropertyBlock(mpb);return mpb.GetColor(name);}
        float Level(Renderer r){r.GetPropertyBlock(mpb);return mpb.GetFloat("_Level");}
        try
        {
            Frame();Vector3 nativeBase=moverTargets[0].position, auxBase=arenaBanks.targets[0];
            Bind(1,27,4,255,0,0,100);Bind(7,-18,0,0,255,0,75);Bind(34,3,1,0,0,255,100);Frame();
            Need((moverTargets[0].position-nativeBase).magnitude>.1f && (arenaBanks.targets[0]-auxBase).magnitude>.1f,"native / auxiliary aim");
            Need(shafts[0].enabled && arenaBanks.beams[0].enabled && Colour(shafts[0],"_Ink").r>.95f &&
                Colour(pools[0],"_Ink").b<.001f && Colour(arenaBanks.hardware[0],"_Ink").g>.95f && Colour(arenaBanks.footprints[0],"_Ink").g>.95f,"beam / lens / projection gel");
            float full=Level(shafts[0]);row[6]=50;Frame();float half=Level(shafts[0]);
            Need(full>.001f && Mathf.Abs(half/full-.5f)<.025f,"dimmer is not linear at 50%");
            var blue=FixtureChannelGpuProbe.Measure(extraOptics[venue],31,Path.Combine(directory,"Rear034-Blue.png"));
            Need(blue.b>.001f && blue.b>4*(blue.r+.00001f),"GPU blue "+blue.ToString("F4"));
            Bind(34,3,1,255,0,0,100);Frame();
            var red=FixtureChannelGpuProbe.Measure(extraOptics[venue],31,Path.Combine(directory,"Rear034-Red.png"));
            Need(red.r>.001f && red.r>4*(red.b+.00001f),"GPU red "+red.ToString("F4"));
            row[6]=0;Frame();Need(!shafts[0].enabled && arenaBanks.beams[0].enabled,"individual blackout affected neighbour");
            File.WriteAllText(Path.Combine(directory,"Individual-render.txt"),FormattableString.Invariant($"PASS Preview fixture 01, 07 and 34 through normal FR1 frames. Native/aux physical targets changed. Beam/hardware/spot = red/green. Dimmer 100% / 50% {full:F4} / {half:F4}. Rear 034 isolated live lens, blue {blue.ToString("F4")}, red {red.ToString("F4")}."));
        }
        finally{if(original!=null){ShowFrame(original);DrawRearTruss();}}
    }
}

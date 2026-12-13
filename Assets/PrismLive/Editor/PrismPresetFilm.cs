using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Video;
using VRC.SDKBase;
using VRC.Udon;
using static PrismArenaCheck;

internal static class PrismPresetFilm
{
    static readonly Vector3 Seat = new Vector3(4.4f,2.45f,-6.25f);
    static readonly Vector3 Aim = new Vector3(0,2.50f,3.75f);

    internal static IEnumerator Record(Camera camera,string qa,UdonBehaviour desk,UdonBehaviour rig)
    {
        var op=new Op(desk,camera);
        op.Click("_InputLocal");
        op.Click("_RibbonTab");
        yield return null; yield return null;
        new Op(desk,camera).Click("_EaseHold");
        var settle=Wait(.55f);while(settle.MoveNext())yield return null;
        Require(Val<int>(desk,"outShape")==12 && Val<int>(desk,"outDivision")==2,"factory preset selected for recording");
        int bpm=Val<int>(desk,"outBpm");
        double period=8*60.0/bpm;
        // Start just as the next opening begins. All four comparisons share one camera.
        int lap=(int)Math.Floor(Beat(desk)/8d);
        double deadline=Time.realtimeSinceStartupAsDouble+period+1;
        while((int)Math.Floor(Beat(desk)/8d)==lap && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        var origin=Beat(desk);
        var sheet=Val<MeshRenderer[]>(rig,"fanSheets")[0];
        var props=new MaterialPropertyBlock();
        var samples=new List<string>();
        string sceneFrames=Path.Combine(qa,"preset-frames");
        var film=PrismClip.Record(camera,qa,Seat,Aim,55,"preset-frames",period*2,()=>{
            sheet.GetPropertyBlock(props);
            double beat=Beat(desk);
            float halfWidth=((Vector3)props.GetVector("_HalfSpan")).magnitude;
            samples.Add(string.Format(CultureInfo.InvariantCulture,"{0:F5},{1:F5}",beat,halfWidth));
        });
        while(film.MoveNext())yield return null;
        File.WriteAllLines(Path.Combine(sceneFrames,"samples.csv"),samples);
        File.WriteAllText(Path.Combine(qa,"preset-film.txt"),string.Format(CultureInfo.InvariantCulture,
            "Unity ClientSim audience camera locked in place. Two complete eight-beat cycles at {0} BPM; {1} readback frames. Starting beat {2:F4}. Width in the caption is read from the emitted laser sheet.\n",bpm,samples.Count,origin));
        var wire=Playback(qa,camera,desk);
        while(wire.MoveNext())yield return null;
    }

    static double Beat(UdonBehaviour desk)
    {
        return Val<double>(desk,"beatBase") + (Networking.GetServerTimeInSeconds()-Val<double>(desk,"beatStamp"))*Val<int>(desk,"outBpm")/60d;
    }

    static IEnumerator Playback(string qa,Camera camera,UdonBehaviour desk)
    {
        string path=Path.Combine(qa,"preset-signal.mp4");
        Require(File.Exists(path),"actual Studio preset recording is required");
        var receiver=Find("PrismVideoInput");
        new Op(desk,camera).Click("_InputVideo");
        var host=new GameObject("QA playback of recorded Studio preset");
        var player=host.AddComponent<VideoPlayer>();
        var rt=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        try
        {
            player.playOnAwake=false;player.source=VideoSource.Url;player.url=path;
            player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=rt;
            player.audioOutputMode=VideoAudioOutputMode.None;
            player.Prepare();
            double end=Time.realtimeSinceStartupAsDouble+15;
            while(!player.isPrepared && Time.realtimeSinceStartupAsDouble<end)yield return null;
            Require(player.isPrepared,"Studio recording prepared");
            receiver.SetProgramVariable("testSource",rt);
            player.Play();
            var uniquePackets=new HashSet<int>();
            end=Time.realtimeSinceStartupAsDouble+Math.Min(60,player.length+3);
            while(Time.realtimeSinceStartupAsDouble<end){
                if(Val<bool>(desk,"videoLive") && Val<int>(desk,"outShape")==12){
                    var packet=Val<int[]>(desk,"videoPacket");
                    if(packet!=null && packet[4]==5 && (packet[24]&15)==12)
                        uniquePackets.Add((packet[7]<<16) | (packet[8]<<8) | packet[9]);
                }
                if(!player.isPlaying && uniquePackets.Count>0 && player.time>0)break;
                yield return null;
            }
            Require(uniquePackets.Count>10,"distinct video beat positions decoded as eased preset");
            File.AppendAllText(Path.Combine(qa,"preset-film.txt"),"Actual recorded H.264 output played through world video sampler and receiver. Decoded eased shape on "+uniquePackets.Count+" distinct musical timestamps.\n");
        }
        finally {receiver.SetProgramVariable("testSource",null);player.Stop();player.targetTexture=null;UnityEngine.Object.DestroyImmediate(host);rt.Release();UnityEngine.Object.DestroyImmediate(rt);}
    }
}

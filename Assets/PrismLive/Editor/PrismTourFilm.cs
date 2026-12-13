using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;
using VRC.Udon;
using static PrismArenaCheck;

internal static class PrismTourFilm
{
    internal static IEnumerator Record(Camera cam,string qa,UdonBehaviour desk,UdonBehaviour receiver,UdonBehaviour arena,List<string> report)
    {
        string path=Path.Combine(qa,"tour-signal.mp4");
        Require(File.Exists(path),"real Windows Tour recording is missing");
        var host=new GameObject("QA Windows Tour H264");
        var player=host.AddComponent<VideoPlayer>();
        var texture=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        texture.Create();
        string error=null;player.errorReceived+=(vp,msg)=>error=msg;
        try
        {
            player.playOnAwake=false;player.source=VideoSource.Url;player.url=path;
            player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=texture;
            player.aspectRatio=VideoAspectRatio.Stretch;player.audioOutputMode=VideoAudioOutputMode.None;
            player.waitForFirstFrame=true;player.isLooping=false;player.Prepare();
            double deadline=Time.realtimeSinceStartupAsDouble+12;
            while(!player.isPrepared && error==null && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Require(player.isPrepared && error==null && player.length>=29.7f,"cannot open real 16-bar Studio recording "+error);
            receiver.SetProgramVariable("testSource",texture);player.Play();
            deadline=Time.realtimeSinceStartupAsDouble+3;
            while(!Val<bool>(desk,"videoLive")&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Require(Val<bool>(desk,"videoLive"),"production video decoder did not lock to Tour");
            var cues=new List<int>();var counts=new HashSet<int>();
            var cuts=new List<string>();
            bool previousSide=false;double firstBeat=-1d,firstSource=-1d;
            int visible=0,frames=0,changes=0,last=-1;
            double duration=Math.Min(30.15,Math.Max(29,player.length-player.time-.09));
            double filmEpoch=Time.realtimeSinceStartupAsDouble;
            var clip=PrismClip.Record(cam,qa,PrismTourCheck.Front,PrismTourCheck.FrontAim,58,"tour-world-frames",duration,()=>{
                double t=player.time;bool side=(t>=4.0 && t<10.85)||(t>=18.8 && t<26);
                if(previousSide!=side)cuts.Add(PrismTourCheck.F("film {0:F3} s / player {1:F3} s / {2}",Time.realtimeSinceStartupAsDouble-filmEpoch,t,side?"side":"front"));
                previousSide=side;
                Vector3 eye=side?PrismTourCheck.Side:PrismTourCheck.Front, target=side?PrismTourCheck.SideAim:PrismTourCheck.FrontAim;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                cam.fieldOfView=side?63:58;frames++;
                if(!Val<bool>(desk,"videoLive"))return;
                visible++;
                int[] packet=Val<int[]>(desk,"videoPacket");
                if(firstBeat<0) {firstBeat=packet[7]*256+packet[8]+packet[9]/256d;firstSource=t;}
                Require(packet[4]==4 && Val<int>(desk,"outBpm")==128,"wire format or tempo changed");
                if(packet[5]!=last)changes++;
                last=packet[5];int cue=Val<int>(desk,"outCue");counts.Add(Val<int>(arena,"activeCount"));
                if(cues.Count==0 || cues[cues.Count-1]!=cue)cues.Add(cue);
            });
            while(clip.MoveNext())yield return null;
            report.Add(PrismTourCheck.F("Actual 1280x720 Studio H.264 through production GPU decoder, {0:F2} s, {1}/{2} acquired evidentiary frames, {3} fresh carrier frames observed. Cues {4}; additional active count range {5}…{6}. Real deck/side cameras at 1.65/1.68 m.",duration,visible,frames,changes,string.Join("/",cues),counts.Min(),counts.Max()));
            report.Add(PrismTourCheck.F("Recording alignment: first decoded beat {0:F4}, first player time {1:F3} s; camera cuts {2}.",firstBeat,firstSource,string.Join(" | ",cuts)));
            Require(visible>frames*.96f && changes>150 && cues.SequenceEqual(PrismTourCheck.Cues) && counts.Contains(24),
                "two-camera Studio production did not traverse all chapters while locked");
        }
        finally
        {
            receiver.SetProgramVariable("testSource",null);player.Stop();player.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(host);texture.Release();UnityEngine.Object.DestroyImmediate(texture);
        }
        var stale=Wait(1.6f);while(stale.MoveNext())yield return null;
        Require(!Val<bool>(desk,"videoLive"),"stopping video failed to release external control");
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using static PrismArenaCheck;

public static class PrismTourCheck
{
    internal static readonly int[] Cues={0,1,3,4,2,5};
    internal static readonly int[] Starts={0,8,16,24,40,48};
    internal static readonly Vector3 Front=new Vector3(0,1.65f,-6.72f), FrontAim=new Vector3(0,3.13f,4.10f);
    internal static readonly Vector3 Side=new Vector3(7.2f,1.68f,-3.15f), SideAim=new Vector3(-.50f,3.11f,4.0f);
    internal static string F(string format, params object[] args) {return string.Format(CultureInfo.InvariantCulture,format,args);}
    public static void Run(){PrismPlayCheck.Run();}

    internal static IEnumerator Exercise(Camera camera,string qa,UdonBehaviour desk,UdonBehaviour baseRig)
    {
        var arena=Find("PrismArenaRig");var input=Find("PrismVideoInput");
        Require(arena && input && arena.HasDoneStart && input.HasDoneStart,"Tour rig and iwaSync3 are live");
        var op=new Op(desk,camera);
        var report=new List<string>{"PRISM TOUR / Windows desktop ClientSim, real EventSystem controls and Udon outputs"};
        try
        {
            var geometry=new PrismTourGeometry(arena,baseRig,report);
            var state=Val<Text>(desk,"tourStatus");
            Require(state && state.isActiveAndEnabled,"visible playback state");
            op.Click("_InputLocal");op.Click("_Cue2");
            Require(!Val<bool>(desk,"tourRunning") && Val<int>(desk,"outCue")==2,"manual control is initially available");
            op.Click("_TourStart");
            var delay=Wait(3.91f);while(delay.MoveNext())yield return null;
            Require(Val<int>(desk,"outCue")==1 && Val<bool>(desk,"tourRunning"),"automatic beat-8 A verse");
            var board=(RectTransform)op.Button("_TourStart").GetComponentInParent<Canvas>().transform;
            var corners=new Vector3[4];board.GetWorldCorners(corners);
            Vector3 centre=board.TransformPoint(board.rect.center);
            float distance=Vector3.Distance(corners[0],corners[1])*.59f/Mathf.Tan(18f*Mathf.Deg2Rad);
            PrismPlayCheck.Capture("tour-world-console",centre-board.forward*distance,centre,36,board.up,width:1440);
            int heldLevel=Val<int>(desk,"outLevel"),heldWidth=Val<int>(desk,"outWidth");
            double heldBase=Val<double>(desk,"beatBase"),heldStamp=Val<double>(desk,"beatStamp");
            op.Click("_TourTakeover");
            Require(!Val<bool>(desk,"tourRunning") && Val<int>(desk,"outCue")==1,"takeover preserves onstage verse");
            Require(Math.Abs(Val<int>(desk,"outLevel")-heldLevel)<=5 && Math.Abs(Val<int>(desk,"outWidth")-heldWidth)<=5 &&
                Math.Abs(Val<double>(desk,"beatBase")-heldBase)<.005 && Math.Abs(Val<double>(desk,"beatStamp")-heldStamp)<.015,"takeover during crossfade preserved dimmer, beam width and exact score clock");
            op.Click("_Cue2");op.Click("_Target2");
            Require(Val<int>(desk,"outCue")==2 && Val<int>(desk,"outTarget")==2,"manual controls after release");
            report.Add("Physical tour start, hold at verse, manual ballad and right-side focus all applied. HUD: "+state.text);
            op.Click("_TourStart");
            delay=Wait(5.76f);while(delay.MoveNext())yield return null;
            double beforeTap=BeatNow(desk);
            op.Click("_Tap");
            double afterTap=BeatNow(desk);
            Require(Val<bool>(desk,"tourRunning") && Val<int>(desk,"outCue")==1 && beforeTap>11 && afterTap>11 && Math.Abs(afterTap-beforeTap)<=1.05,"manual TAP during a live score reset the song position");
            report.Add(F("Physical TAP during automatic verse: beat {0:F3} before, {1:F3} after; original chapter retained.",beforeTap,afterTap));
            op.Click("_TourTakeover");
            var a=new RunTrace();var b=new RunTrace();
            var first=Manual(op,desk,geometry,a,report,qa,true);while(first.MoveNext())yield return null;
            var repeat=Manual(op,desk,geometry,b,report,qa,false);while(repeat.MoveNext())yield return null;
            Compare(a,b,report);
            geometry.Summarize(report);
            op.Click("_Blackout");delay=Wait(.40f);while(delay.MoveNext())yield return null;
            Require(Val<bool>(desk,"outBlackout") && Val<float[]>(arena,"gains").All(n=>n<.002f),"all additional heads dark");
            op.Click("_Restore");op.Click("_InputVideo");
            var film=PrismTourFilm.Record(camera,qa,desk,input,arena,report);while(film.MoveNext())yield return null;
            var inherited=StartFromFreshVideo(op,desk,input,report);while(inherited.MoveNext())yield return null;
            report.Add("VERDICT PASS");
        }
        finally {File.WriteAllLines(Path.Combine(qa,"tour-world-check.txt"),report);}
    }

    static double BeatNow(UdonBehaviour desk)
    {
        return Val<double>(desk,"beatBase")+(Networking.GetServerTimeInSeconds()-Val<double>(desk,"beatStamp"))*Val<int>(desk,"outBpm")/60d;
    }

    static IEnumerator StartFromFreshVideo(Op op,UdonBehaviour desk,UdonBehaviour input,List<string> report)
    {
        var texture=new Texture2D(256,144,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        int[] packet=new int[32];packet[1]=255;packet[2]=80;packet[3]=76;packet[4]=4;packet[5]=(Val<int>(input,"lastSequence")+1)&255;
        packet[6]=143;packet[10]=3;packet[13]=83;packet[14]=32;packet[15]=56;packet[17]=2;
        packet[21]=16;packet[22]=78;packet[23]=63;packet[24]=3;packet[25]=1;packet[27]=222;
        packet[28]=2;packet[29]=1;packet[30]=90;
        try
        {
            PrismPlayCheck.DrawPacket(texture,packet,false,false);input.SetProgramVariable("testSource",texture);
            double end=Time.realtimeSinceStartupAsDouble+2;
            while((!Val<bool>(desk,"videoLive") || Val<int>(desk,"outBpm")!=143) && Time.realtimeSinceStartupAsDouble<end)yield return null;
            Require(Val<bool>(desk,"videoLive") && Val<int>(desk,"outSpotFlags")==222,"fresh 143 BPM/five performers solo3 follow test picture");
            op.Click("_TourStart");
            Require(!Val<bool>(desk,"externalMode") && Val<bool>(desk,"tourRunning") &&
                Val<int>(desk,"outBpm")==143 && Val<int>(desk,"outSpotFlags")==222 && BeatNow(desk)<1,"physical local GO did not inherit live tempo and performers");
            op.Click("_TourTakeover");
            report.Add("Fresh PL4 video at 143 BPM, 5 performers, solo 3, follow -> local physical tour GO kept displayed tempo and cast and started from beat 0. Manual takeover remained available.");
        }
        finally {input.SetProgramVariable("testSource",null);UnityEngine.Object.DestroyImmediate(texture);}
    }

    sealed class RunTrace
    {
        internal readonly Vector3[,] optics=new Vector3[16,32];
        internal readonly float[] offset=new float[16];
        internal readonly List<int> cues=new List<int>();
        internal int samples;
    }

    static IEnumerator Manual(Op op,UdonBehaviour desk,PrismTourGeometry geometry,RunTrace trace,List<string> report,string qa,bool capture)
    {
        op.Click("_TourStart");
        Require(Val<bool>(desk,"tourRunning") && Val<int>(desk,"outCue")==0,"running opener");
        geometry.BeginRun();
        double epoch=Val<double>(desk,"beatStamp")-Val<double>(desk,"beatBase")*60d/Val<int>(desk,"outBpm");
        var previous=new Vector3[32];var current=new Vector3[32];geometry.Positions(previous);
        double priorBeat=0;
        int section=0, sample=0;
        double deadline=Time.realtimeSinceStartupAsDouble+35;
        while(Time.realtimeSinceStartupAsDouble<deadline)
        {
            double beat=(Networking.GetServerTimeInSeconds()-epoch)*Val<int>(desk,"outBpm")/60d;
            int cue=Val<int>(desk,"outCue");
            if(trace.cues.Count==0 || trace.cues[trace.cues.Count-1]!=cue)
            {
                Require(section<Cues.Length && cue==Cues[section] && Math.Abs(beat-Starts[section])<.7,
                    F("running order, chapter {0}, cue {1}, observed beat {2:F3}",section,cue,beat));
                trace.cues.Add(cue);section++;
            }
            geometry.Positions(current);geometry.Probe();
            if(sample<16 && beat>=2+4*sample)
            {
                double wanted=2+sample*4;
                float fraction=beat>priorBeat?Mathf.Clamp01((float)((wanted-priorBeat)/(beat-priorBeat))):1f;
                for(int i=0;i<32;i++)trace.optics[sample,i]=Vector3.Lerp(previous[i],current[i],fraction);
                trace.offset[sample]=(float)(beat-wanted);
                if(capture && (sample==0 || sample==5 || sample==7 || sample==10 || sample==13))
                {
                    bool side=sample==5 || sample==13;
                    PrismPlayCheck.Capture("tour-world-"+cue+(side?"-side":"-front"),side?Side:Front,side?SideAim:FrontAim,side?63:58,width:1440);
                }
                sample++;
            }
            Array.Copy(current,previous,current.Length);priorBeat=beat;trace.samples++;
            if(beat>64.4)break;
            yield return null;
        }
        Require(sample==16 && trace.cues.SequenceEqual(Cues) && !Val<bool>(desk,"tourRunning") && Val<int>(desk,"outCue")==5,"ended in held finale");
        report.Add(F("Physical {0}: 16 bars at {1} BPM, observed cues {2}. All 16 beat-2 checkpoints; max sample lateness {3:F3} beat. Finale held after beat 64.",capture?"run 1":"run 2",Val<int>(desk,"outBpm"),string.Join("/",trace.cues),trace.offset.Max()));
    }

    static void Compare(RunTrace a,RunTrace b,List<string> report)
    {
        var augmented=new List<float>();var vrsl=new List<float>();
        for(int sample=0;sample<16;sample++)for(int i=0;i<32;i++)
        {
            float delta=Vector3.Distance(a.optics[sample,i],b.optics[sample,i]);
            if(i<24)augmented.Add(delta);else vrsl.Add(delta);
        }
        augmented.Sort();vrsl.Sort();
        float qA=augmented[(int)(augmented.Count*.95f)],qV=vrsl[(int)(vrsl.Count*.95f)];
        report.Add(F("Repeated independently started tours, matched monotonic beats 2, 6, …, 62 with linear interpolation between actual frames. Additional 24: 95th {0:F3} m, peak {1:F3} m. Native 8 VRSL target transforms: 95th {2:F3} m, peak {3:F3} m.",qA,augmented.Last(),qV,vrsl.Last()));
        Require(qA<.6f && qV<.95f,"repeated beat-relative physical positions diverged beyond normal presentation sampling");
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;
using VRC.Udon;
using static PrismArenaCheck;

internal sealed class PrismArenaRendering
{
    static readonly Vector3 Front=new Vector3(0,1.66f,-6.45f);
    static readonly Vector3 FrontAim=new Vector3(0,3.0f,3.6f);
    static readonly Vector3 Side=new Vector3(7.3f,1.69f,-2.6f);
    static readonly Vector3 SideAim=new Vector3(-.2f,3.05f,4f);
    const float FrontFov=56f,SideFov=63f;
    readonly Camera camera;
    readonly string qa;
    readonly UdonBehaviour desk,arena;

    internal PrismArenaRendering(Camera camera,string qa,UdonBehaviour desk,UdonBehaviour arena)
    {
        this.camera=camera;this.qa=qa;this.desk=desk;this.arena=arena;
    }

    static string Format(string template,params object[] values) {return string.Format(CultureInfo.InvariantCulture,template,values);}
    static bool Finite(float v){return !float.IsNaN(v) && !float.IsInfinity(v);}
    internal void CheckFixtures(UdonBehaviour rig,List<string> report)
    {
        var origins=Val<Vector3[]>(arena,"origins");
        var beams=Val<MeshRenderer[]>(arena,"beams");
        var fixtures=Val<MeshRenderer[]>(arena,"hardware");
        var feet=Val<MeshRenderer[]>(arena,"footprints");
        Require(Val<Transform[]>(rig,"moverTargets").Length==8 && origins.Length==24,"8 VRSL movers + 24 Arena heads");
        Require(origins.Distinct().Count()==24 && Val<Transform[]>(arena,"pivots").Distinct().Count()==24,"24 unique launch positions and pivots");
        foreach(var group in new[]{beams,fixtures,feet})
            Require(group.Length==24 && group.Distinct().Count()==24 &&
                group.All(r=>r && r.sharedMaterial && r.sharedMaterial.shader.isSupported && r.GetComponent<MeshFilter>().sharedMesh),
                "24 unique renderers with supported shaders in each bank");
        var bounds=new Bounds(origins[0],Vector3.zero);
        foreach(var origin in origins)bounds.Encapsulate(origin);
        Require(bounds.size.x>8f && (bounds.size.y>1.2f || bounds.size.z>2f),"Arena fixtures spread over multiple levels or depths");
        Require(!arena.GetComponentsInChildren<Light>(true).Any(l=>l.enabled && l.lightmapBakeType!=LightmapBakeType.Baked),"additional real-time light per fixture");
        report.Add(Format("Installed: 8 VRSL movers + 24 individually aimed Arena heads, 24 launch shells, 24 beam meshes, 24 receiving marks. Arena origin bounds {0} to {1} m; no additional real-time Light components.",bounds.min.ToString("F2"),bounds.max.ToString("F2")));
    }

    internal IEnumerator MeasureMovement(List<string> report)
    {
        Vector3[] baseline=(Vector3[])Val<Vector3[]>(arena,"targets").Clone();
        float[] motion=new float[24];
        var origins=Val<Vector3[]>(arena,"origins");
        float far=0,near=float.MaxValue,low=float.MaxValue,high=0,maxContrast=0;
        int samples=0, updates=0, boundaries=0;
        var last=(Vector3[])baseline.Clone();
        double previousPhase=Val<double>(arena,"phase");
        int previousBeat=(int)Math.Floor(Val<double>(arena,"syncBeat"));
        float maxStep=0f, maxBoundaryStep=0f;
        double end=Time.realtimeSinceStartupAsDouble+2.15;
        while(Time.realtimeSinceStartupAsDouble<end)
        {
            var goals=Val<Vector3[]>(arena,"targets");
            var gains=Val<float[]>(arena,"gains");
            Require(goals.Length==24 && gains.Length==24,"24 aims and dimmers");
            float min=gains.Min(),max=gains.Max();
            maxContrast=Mathf.Max(maxContrast,max-min);
            double phase=Val<double>(arena,"phase");
            int beat=(int)Math.Floor(Val<double>(arena,"syncBeat"));
            float step=0;
            for(int i=0;i<24;i++)
            {
                float distance=Vector3.Distance(origins[i],goals[i]);
                Require(Finite(distance) && distance>.4f && distance<55 && Finite(gains[i]) && gains[i]>=-.005f && gains[i]<2.05f,"bounded travel and gain "+i);
                near=Mathf.Min(near,distance);far=Mathf.Max(far,distance);
                low=Mathf.Min(low,gains[i]);high=Mathf.Max(high,gains[i]);
                motion[i]=Mathf.Max(motion[i],Vector3.Distance(goals[i],baseline[i]));
                step=Mathf.Max(step,Vector3.Distance(goals[i],last[i]));
                last[i]=goals[i];
            }
            if(phase!=previousPhase) {updates++;maxStep=Mathf.Max(maxStep,step);}
            if(beat!=previousBeat) {boundaries++;maxBoundaryStep=Mathf.Max(maxBoundaryStep,step);}
            previousBeat=beat;previousPhase=phase;
            samples++; yield return null;
        }
        Require(samples>4 && motion.Count(x=>x>.025f)>=12,"phase animation reaches both sides and moves selected optics");
        Require(high>.12f && maxContrast>.065f,"foreground and supporting fixtures have distinguishable intensity");
        report.Add(Format("Full-density crown over 2.15 s, {0} samples. {1}/24 endpoints moved >2.5 cm, max {2:F2} m. Throw range {3:F2}–{4:F2} m. Actual gain {5:F3}–{6:F3}; largest simultaneous difference {7:F3}.",samples,motion.Count(x=>x>.025f),motion.Max(),near,far,low,high,maxContrast));
        Require(boundaries>0 && updates>5,"consecutive target samples across beat boundaries");
        report.Add(Format("{0} distinct optics updates straddled {1} whole-beat boundaries. Maximum endpoint step {2:F3} m across any adjacent update, {3:F3} m across a beat.",updates,boundaries,maxStep,maxBoundaryStep));
    }

    internal void MeasureViews(List<string> report)
    {
        Compare("arena-front",Front,FrontAim,FrontFov,report);
        Compare("arena-side",Side,SideAim,SideFov,report);
    }

    void Compare(string file,Vector3 eye,Vector3 aim,float fov,List<string> report)
    {
        const int width=1600; int height=width*9/16;
        var optics=Val<MeshRenderer[]>(arena,"beams").Concat(Val<MeshRenderer[]>(arena,"footprints")).ToArray();
        var enabled=optics.Select(r=>r.enabled).ToArray();
        var full=PrismPlayCheck.Capture(file,eye,aim,fov);
        Color32[] reference;
        try
        {
            foreach(var r in optics)r.enabled=false;
            reference=PrismPlayCheck.Capture(null,eye,aim,fov);
        }
        finally{for(int i=0;i<optics.Length;i++)optics[i].enabled=enabled[i];}
        int changed=0,clipped=0; int[] quadrants=new int[4];
        for(int i=0;i<full.Length;i++)
        {
            Color32 a=full[i],b=reference[i];
            if(a.r>245 && a.g>245 && a.b>245)clipped++;
            if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)<12)continue;
            changed++;
            int x=i%width,y=i/width;
            quadrants[(x>=width/2?1:0)+(y>=height/2?2:0)]++;
        }
        Require(changed>full.Length*.003 && quadrants.Count(n=>n>100)>=3,"Arena optics contribute to multiple audience regions: "+file);
        Require(clipped<full.Length*.35,"full-density whiteout: "+file);
        report.Add(Format("{0} eye {1}, target {2}, vertical FOV {3}. Matched full-vs-optics-disabled render changed {4:P2} of pixels; four quadrant counts {5}; near-white {6:P2}.",file,eye,aim,fov,(double)changed/full.Length,string.Join("/",quadrants),(double)clipped/full.Length));
    }

    internal void BlackoutPhoto(){PrismPlayCheck.Capture("arena-blackout",Front,FrontAim,FrontFov);}

    internal IEnumerator Film(UdonBehaviour receiver,List<string> report)
    {
        string path=Path.Combine(qa,"arena-signal.mp4");
        Require(File.Exists(path),"Studio recording required at "+path);
        var go=new GameObject("QA real Studio H.264 playback");
        var player=go.AddComponent<VideoPlayer>();
        var target=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        target.Create();
        try
        {
            player.playOnAwake=false;player.source=VideoSource.Url;player.url=path;
            player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=target;
            player.aspectRatio=VideoAspectRatio.Stretch;player.audioOutputMode=VideoAudioOutputMode.None;
            player.isLooping=false;player.waitForFirstFrame=true;
            string error=null;player.errorReceived+=(sender,msg)=>error=msg;
            player.Prepare();
            double deadline=Time.realtimeSinceStartupAsDouble+12;
            while(!player.isPrepared && error==null && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Require(player.isPrepared && error==null && player.length>16,"Studio theatre recording could not be prepared: "+error);
            receiver.SetProgramVariable("testSource",target);player.Play();
            deadline=Time.realtimeSinceStartupAsDouble+3;
            while(!Val<bool>(desk,"videoLive") && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Require(Val<bool>(desk,"videoLive"),"actual Studio file failed to lock");
            var looks=new HashSet<string>();var modes=new HashSet<int>();var levels=new HashSet<int>();
            int frames=0,prev=-1,changes=0,liveFrames=0;
            double duration=Math.Min(18.5,Math.Max(16.0,player.length-player.time-.12));
            var clip=PrismClip.Record(camera,qa,Front,FrontAim,FrontFov,"arena-frames",duration,()=>{
                double t=player.time;bool side=t>=4 && t<8 || t>=13 && t<16.3;
                var eye=side?Side:Front; var aim=side?SideAim:FrontAim;
                camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                camera.fieldOfView=side?SideFov:FrontFov;
                frames++;
                if(!Val<bool>(desk,"videoLive"))return;
                liveFrames++;
                int sequence=Val<int>(receiver,"lastSequence");
                if(sequence!=prev)changes++;prev=sequence;
                int cue=Val<int>(desk,"outCue"),pat=Val<int>(arena,"resolvedPattern"),count=Val<int>(arena,"activeCount");
                modes.Add(pat);levels.Add(count);
                looks.Add(Format("cue {0}, pattern {1}, requested density {2}, active {3}",cue,pat,Val<int>(desk,"outArenaDensity"),count));
            });
            while(clip.MoveNext())yield return null;
            report.Add(Format("Actual Studio H.264 -> Unity VideoPlayer -> production GPU sampler -> Udon -> live front/side cameras, {0:F2}s; {1}/{2} renders locked, {3} distinct 8-bit sequence changes. Recorded looks: {4}.",duration,liveFrames,frames,changes,string.Join(" | ",looks.OrderBy(s=>s))));
            Require(changes>=24 && liveFrames>=frames*.85 && levels.Contains(12) && levels.Contains(24) && modes.Contains(2) && modes.Contains(3) && modes.Contains(5),
                "actual Studio recording omitted expected build, X gate or finale");
        }
        finally
        {
            receiver.SetProgramVariable("testSource",null);player.Stop();player.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(go);target.Release();UnityEngine.Object.DestroyImmediate(target);
        }
    }
}

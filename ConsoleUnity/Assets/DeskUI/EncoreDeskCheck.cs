using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Opt-in acceptance check on an idle player. The scene, buttons and HLS encoder are the product instances.
public sealed partial class EncoreDeskCheck : MonoBehaviour
{
    StudioLink desk;
    LiveDeskUI ui;
    bool feedOnly, arena, arenaViews,tour,tourViews,ribbon;
    string folder, report;
    readonly List<RaycastResult> hits=new List<RaycastResult>();
    static float Now {get {return Time.realtimeSinceStartup;}}

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        var args=Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,"-prism-encore-check");
        bool feed=Array.IndexOf(args,"-prism-encore-feed")>=0;
        if(index<0 && feed)index=Array.IndexOf(args,"-prism-encore-feed");
        bool arenaCheck=Array.IndexOf(args,"-prism-arena-check")>=0;
        bool arenaFeed=Array.IndexOf(args,"-prism-arena-feed")>=0;
        bool views=Array.IndexOf(args,"-prism-arena-views")>=0;
        if(arenaCheck||arenaFeed||views) {feed=arenaFeed;index=Array.IndexOf(args,views?"-prism-arena-views":arenaFeed?"-prism-arena-feed":"-prism-arena-check");}
        int tourIndex=Array.FindIndex(args,a=>a=="-prism-tour-check"||a=="-prism-tour-feed"||a=="-prism-tour-views");
        if(tourIndex>=0){index=tourIndex;feed=args[index]=="-prism-tour-feed";}
        int ribbonIndex=Array.IndexOf(args,"-prism-ribbon-check");
        if(ribbonIndex>=0)index=ribbonIndex;
        int presetIndex=Array.IndexOf(args,"-prism-preset-check");
        if(presetIndex>=0)index=presetIndex;
        if(index<0) return;
        if(index+1>=args.Length || !Path.IsPathRooted(args[index+1]) ||
           Array.IndexOf(args,"-prism-check")>=0 || Array.IndexOf(args,"-prism-rehearsal")>=0 ||
           Array.IndexOf(args,"-prism-view-check")>=0)
        {
            Debug.LogError("Pass one player acceptance mode and an absolute QA directory.");
            Application.Quit(2); return;
        }
        var runner=new GameObject("Encore desk acceptance").AddComponent<EncoreDeskCheck>();
        runner.presetCheck=presetIndex>=0;runner.folder=args[index+1];runner.feedOnly=feed;runner.arena=arenaCheck||arenaFeed||views;runner.arenaViews=views;
        runner.tour=tourIndex>=0;runner.tourViews=args[index]=="-prism-tour-views";runner.ribbon=ribbonIndex>=0;
    }

    IEnumerator Start()
    {
        var steps=new Stack<IEnumerator>();
        steps.Push(presetCheck?CheckPreset():ribbon?CheckRibbon():tour?CheckTour():arena?CheckArena():feedOnly?NativeFeed():Run());
        float deadline=Now+(feedOnly?3600:160);
        while(steps.Count>0)
        {
            object wait;
            try
            {
                Require(Now<deadline,"Player check watchdog expired.");
                var task=steps.Peek();
                if(!task.MoveNext()) {steps.Pop();continue;}
                wait=task.Current;
                var sub=wait as IEnumerator;
                if(sub!=null) {steps.Push(sub);continue;}
            }
            catch(Exception error)
            {
                if(ui!=null) ui.enabled=true;
                if(desk!=null) desk.enabled=true;
                string failure="FAIL "+error.Message;
                Debug.LogError(failure);
                if(report!=null) File.AppendAllText(report,failure+Environment.NewLine);
                Application.Quit(2);
                yield break;
            }
            yield return wait;
        }
        Application.Quit(0);
    }
    IEnumerator NativeFeed()
    {
        Directory.CreateDirectory(folder);
        report=Path.Combine(folder,"encore-feed.txt");
        File.WriteAllText(report,"Native client HLS handoff / "+DateTime.UtcNow.ToString("u")+Environment.NewLine);
        string control=Path.Combine(folder,"encore-feed-control.txt");
        File.WriteAllText(control,"five");
        while((desk=FindObjectOfType<StudioLink>())==null || GameObject.Find("Prism Live control surface")==null)yield return null;
        ui=FindObjectOfType<LiveDeskUI>();
        yield return null;yield return new WaitForEndOfFrame();
        Pad(4);Press(1250,103);yield return null;yield return new WaitForEndOfFrame();
        Press(1350,271);Press(1150,530);Press(1285,392);
        Press(294,33);yield return null;yield return new WaitForEndOfFrame();
        Press(1216,614);Press(1318,33);
        Require(desk.Active,"Could not start native feed: "+desk.Status);
        yield return Received(()=>desk.ReceivedVersion==4 && desk.ReceivedPerformers==5 && desk.ReceivedSolo==3 &&
            desk.ReceivedTracking && desk.ReceivedFx==4,"native feed ready: five, solo 3, tracking, star twinkle");
        bool three=false;
        while(true)
        {
            string action=File.ReadAllText(control).Trim();
            if(action=="stop")break;
            if(action=="three" && !three)
            {
                Press(1216,614);Press(1250,103);yield return null;yield return new WaitForEndOfFrame();
                Press(1216,271);Press(1310,462);Press(1015,393);
                yield return Received(()=>desk.ReceivedVersion==4 && desk.ReceivedPerformers==3 &&
                    desk.ReceivedSolo==0 && !desk.ReceivedTracking && desk.ReceivedFx==0,"native feed changed: three, all, fixed, FX off");
                three=true;
            }
            yield return new WaitForSecondsRealtime(.3f);
        }
        Press(1318,33);Pass("Native feed closed.");
    }

    IEnumerator Run()
    {
        Directory.CreateDirectory(folder);
        report=Path.Combine(folder,"encore-desk.txt");
        File.WriteAllText(report,"Prism Live Encore / Windows player / "+DateTime.UtcNow.ToString("u")+Environment.NewLine);
        float until=Now+12;
        while((desk==null || ui==null || GameObject.Find("Prism Live control surface")==null) && Now<until)
        {
            desk=FindObjectOfType<StudioLink>(); ui=FindObjectOfType<LiveDeskUI>();yield return null;
        }
        Require(desk!=null && ui!=null && desk.Program!=null && !desk.Active,"Idle console and real program camera required.");
        yield return new WaitForSecondsRealtime(2.0f);
        yield return new WaitForEndOfFrame();
        Show show=desk.show;
        Press(971,103);
        yield return null;
        yield return new WaitForEndOfFrame();
        for(int i=0;i<Show.Pads.Length;i++)
        {
            Pad(i);
            Require(show.ReadCueStatus().Current==i && show.ReadCueStatus().Pending<0,"Immediate pad F"+(i+1)+" failed.");
        }
        Pass("All twelve real cue pads launch immediately on a fresh desk.");
        Pad(4);
        Tempo(96);
        Press(377,788); Press(805,733); Pad(10);
        var queued=show.ReadCueStatus();
        Require(queued.Current==4 && queued.Pending==10 && queued.RemainingBeats>2,"Chorus / F11 standby mismatch.");
        Require(show.Packet(1,null)[24]==8,"Packet changed before the chosen bar.");
        yield return new WaitForEndOfFrame();
        Texture2D shot=CaptureDisplay();
        Require(shot!=null,"Screenshot unavailable.");
        try {File.WriteAllBytes(Path.Combine(folder,"encore-desk.png"),shot.EncodeToPNG());}
        finally {Destroy(shot);}
        Press(1105,391);
        Require(show.Get(16)==2 && show.ReadCueStatus().Pending==10,"Manual gel edit disturbed the queued pad.");
        Press(1310,788);
        Require(show.ReadCueStatus().Pending<0 && show.ReadCueStatus().Current==4,"Cancel changed the live cue.");
        Pass("Standby and live labels are separate; manual colour stays usable; cancel preserves live.");
        Press(805,733);Pad(11);Pad(2);
        Require(show.ReadCueStatus().Pending==2,"Replacing standby did not select the latest pad.");
        Press(1083,788);
        Require(show.ReadCueStatus().Current==2 && show.ReadCueStatus().Pending<0,"GO did not launch the staged ballad immediately.");
        Pass("Last selection replaces standby. GO applies it before the next bar.");
        Pad(10);Press(1140,33);
        byte[] dark=show.Packet(2,show.Beat+8);
        Require(show.ReadCueStatus().Pending<0 && show.ReadCueStatus().Current==2 && (dark[27]&1)==1,
            "Master blackout did not cancel and hold through later boundaries.");
        Press(1140,33);
        Require((show.Packet(3,null)[27]&1)==0 && show.ReadCueStatus().Current==2,"Restore changed the retained cue.");
        Pass("Master blackout cancels standby immediately and holds. Restore retains ballad.");
        Tempo(120);Press(275,788);Press(805,733);Pad(6);
        double first=-1;
        until=Now+2;
        while(Now<until)
        {
            byte[] packet=show.Packet(4,null);
            double beat=packet[7]*256+packet[8]+packet[9]/256.0;
            if((packet[24]&15)==1 && (packet[28]&7)==1) {first=beat;break;}
            Require(beat<1,"Old look survived the next beat in the packet.");
            yield return null;
        }
        Require(first>=1 && first<1.5 && show.ReadCueStatus().Current==6,"Next-beat cue missed the first observed beat.");
        Pass(string.Format("Next-beat SOLO first observed at beat {0:F3}, target 1.000.",first));
        Press(377,788);Press(805,733);Pad(10);
        yield return new WaitForSecondsRealtime(.12f);
        double before=show.Beat;
        Tempo(150);
        double after=show.Beat;
        Require(after>=before && after-before<.35 && show.ReadCueStatus().Pending==10,"BPM change jumped the timeline or discarded standby.");
        Press(805,733);
        queued=show.ReadCueStatus();
        Require(queued.Pending==10 && queued.RemainingBeats>3.8 && queued.RemainingBeats<=4,"Downbeat failed to realign the pending bar.");
        Press(173,788);
        Require(show.ReadCueStatus().Pending<0 && show.ReadCueStatus().Current==6,"Switching to immediate mode fired an old reservation.");
        Pass("BPM edit retains phase; downbeat reset schedules the next full bar; immediate mode clears standby.");

        Pad(2);Tempo(128);Press(1318,33);
        Require(desk.Active,"Could not start the actual HLS output: "+desk.Status);
        until=Now+16;
        while(!(desk.Signal && desk.ReceivedCue==2) && Now<until) yield return null;
        Require(desk.Signal && desk.ReceivedCue==2,"Encoded ballad did not return through HLS.");
        Press(377,788);Press(805,733);Pad(10);
        Require(show.ReadCueStatus().Current==2 && show.ReadCueStatus().Pending==10,"Bar queue did not arm.");
        // No StudioLink.Update preview packets, UI polling, or test Packet calls during this interval.
        ui.enabled=false;desk.enabled=false;
        until=Now+4;
        while(show.Get(24)!=7 && Now<until) yield return null;
        double commit=show.Beat;
        bool writerApplied=show.Get(24)==7 && show.ReadCueStatus().Current==10 && show.ReadCueStatus().Pending<0;
        desk.enabled=true;ui.enabled=true;
        Require(writerApplied && commit>=4 && commit<4.65,"Encoder alone did not commit F11 on the next bar; beat "+commit);
        Pass(string.Format("With both UI and preview Updates disabled, the H.264 writer committed F11; observed at beat {0:F3}, target 4.000.",commit));
        until=Now+14;
        while(!(desk.Signal && desk.ReceivedShape==7 && desk.ReceivedDance==2 &&
                desk.ReceivedTurn==0 && desk.ReceivedDepth==98) && Now<until) yield return null;
        Require(desk.Signal && desk.ReceivedCue==4 && desk.ReceivedShape==7 && desk.ReceivedDance==2 &&
            desk.ReceivedTurn==0 && desk.ReceivedDepth==98,"HLS decoded state did not settle to F11.");
        Pass("Global raycast -> queued F11 -> H.264 -> loopback decoder: cue 4, shape 7, orbit 2, 2 beats/turn, depth 98%.");
        yield return PerformerAndMidiCheck();
        Press(1318,33);
        Require(!desk.Active,"HLS remained active after Stop.");
        File.AppendAllText(report,"VERDICT PASS"+Environment.NewLine);
    }

    IEnumerator PerformerAndMidiCheck()
    {
        Show show=desk.show;
        Press(173,788); Pad(2); Press(215,633); Press(1250,103);
        yield return null;yield return new WaitForEndOfFrame();
        Press(1216,271);
        yield return Received(()=>desk.ReceivedVersion==4 && desk.ReceivedPerformers==3 && desk.ReceivedSolo==0 && !desk.ReceivedTracking,"PL4, three performers, fixed positions");
        yield return ScreenShot("encore-three");
        Press(1350,271);
        yield return Received(()=>desk.ReceivedVersion==4 && desk.ReceivedPerformers==5 && desk.ReceivedSolo==0,"PL4, five performers simultaneously");
        yield return ScreenShot("encore-five");
        Press(1366,530);Press(1285,392);
        yield return Received(()=>desk.ReceivedPerformers==5 && desk.ReceivedSolo==5 && desk.ReceivedTracking,"PL4, individual 5, follow");
        yield return ScreenShot("encore-solo");
        Press(1216,271);
        Require(show.performers.Solo==0,"Invalid solo persisted when formation shrank.");
        Press(1250,155);
        yield return Received(()=>desk.ReceivedVersion==4 && desk.ReceivedPerformers==0,"PL4 with specials off");
        Press(1350,271);Press(1015,393);
        Press(294,33);yield return null;yield return new WaitForEndOfFrame();
        for(int i=0;i<4;i++) Press(948+i*134,614);
        yield return Received(()=>desk.ReceivedVersion==4 && desk.ReceivedFx==15 && desk.ReceivedShape==0 && desk.ReceivedPerformers==5,
            "PL4 full FX mask, retained sheet and five performer flags");
        yield return ScreenShot("encore-fx");
        for(int i=0;i<4;i++) Press(948+i*134,614);
        yield return Received(()=>desk.ReceivedVersion==4 && desk.ReceivedFx==0 && desk.ReceivedPerformers==5,"PL4 with FX off");
        Press(420,33);yield return null;yield return new WaitForEndOfFrame();
        Pass("WinMM enumerated "+ui.midi.Names.Count+" MIDI inputs: "+string.Join(", ",ui.midi.Names.ToArray())+".");
        Press(1216,347);yield return null;yield return new WaitForEndOfFrame();
        Press(948,412);
        int level=show.Get(13);
        ui.midi.Rehearse(0xB2|(74<<8)|(96<<16));yield return null;yield return null;
        int learned=(11<<12)|(3<<7)|74;
        Require(ui.MidiKey(15)==learned && show.Get(13)==level,"Learning triggered live output or assigned the wrong control.");
        ui.LoadMidi();Require(ui.MidiKey(15)==learned,"MIDI binding failed to reload from the QA preference slot.");
        ui.midi.Rehearse(0xB1|(74<<8)|(95<<16));yield return null;yield return null;
        Require(show.Get(13)==level,"Learned control fired on a different MIDI channel.");
        ui.midi.Rehearse(0xB2|(74<<8)|(95<<16));yield return null;yield return null;
        Require(show.Get(13)==75,"MIDI CC did not move the master to 75%.");
        ui.midi.Rehearse(0x90|(46<<8)|(100<<16));yield return null;yield return null;
        Require(show.ReadCueStatus().Current==10,"Default note 46 did not recall F11.");
        ui.midi.Rehearse(0x90|(50<<8)|(100<<16));yield return null;yield return null;
        ui.midi.Rehearse(0x80|(50<<8));ui.midi.Rehearse(0x90|(50<<8));yield return null;yield return null;
        Require(show.Get(27)==1,"Note-off or velocity zero toggled blackout.");
        ui.midi.Rehearse(0x90|(50<<8)|(100<<16));yield return null;yield return null;
        ui.midi.Rehearse(0x90|(60<<8)|(110<<16));yield return null;yield return null;
        Require(show.Get(27)==0 && show.FxMask==1,"MIDI FX or blackout restore failed.");
        yield return Received(()=>desk.ReceivedFx==1 && desk.ReceivedShape==7,"MIDI note -> real HLS PL4 confetti with F11 sheet");
        yield return ScreenShot("encore-midi");
        Pass("Injected MIDI short messages traversed the native callback queue and normal desk actions: channel-specific learn, persistent reload, CC, F11, blackout, note-off filtering and confetti. No physical key was pressed.");
        var fade=new Show();fade.Recall(2);fade.Packet(1,fade.Beat+2);
        fade.Recall(4);double origin=fade.Beat;
        int begin=fade.Packet(2,origin)[13],mid=fade.Packet(3,origin+.5)[13],end=fade.Packet(4,origin+1.01)[13];
        Require(begin==42 && mid>begin && mid<end && end==86,"Dimmer did not ease for one beat.");
        fade.Recall(2);fade.Put(13,31);Require(fade.Packet(5,fade.Beat+.18)[13]==31,"Manual dimmer was not released from cue fade.");
        Pass("One-beat dimmer fade sampled "+begin+" -> "+mid+" -> "+end+"; manual level takes immediate control.");
    }
    IEnumerator Received(Func<bool> values,string label)
    {
        float until=Now+14;
        while(Now<until && !(desk.Signal && values()))yield return null;
        Require(desk.Signal && values(),"HLS timeout for "+label+". Last format "+desk.ReceivedVersion+", performers "+
            desk.ReceivedPerformers+", solo "+desk.ReceivedSolo+", FX "+desk.ReceivedFx+", shape "+desk.ReceivedShape);
        Pass("H.264 return verified: "+label+".");
    }
    IEnumerator ScreenShot(string name)
    {
        yield return new WaitForSecondsRealtime(.18f);
        yield return new WaitForEndOfFrame();
        Texture2D shot=CaptureDisplay();
        Require(shot!=null,"Missing "+name+" screenshot.");
        try {File.WriteAllBytes(Path.Combine(folder,name+".png"),shot.EncodeToPNG());}
        finally {Destroy(shot);}
    }
    Texture2D CaptureDisplay()
    {
        var previous=RenderTexture.active;
        RenderTexture.active=null;
        Texture2D native=null;
        try {native=ScreenCapture.CaptureScreenshotAsTexture();}
        finally {RenderTexture.active=previous;}
        if(native!=null)
        {
            for(int y=1;y<14;y++)
                for(int x=1;x<24;x++)
                    if(native.GetPixel(native.width*x/24,native.height*y/14).maxColorComponent>.19f) return native;
            Destroy(native);
        }
        // A minimized/occluded Windows player can lack a back buffer. Render its actual live
        // Canvas and its current program RenderTexture at exactly the same pixel size.
        var canvas=ui.GetComponentInChildren<Canvas>();
        var savedMode=canvas.renderMode;
        var savedCamera=canvas.worldCamera;
        var camera=new GameObject("Encore control surface capture").AddComponent<Camera>();
        camera.enabled=false;
        var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
        try
        {
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            camera.targetTexture=target;camera.transform.position=new Vector3(0,0,-500);
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;
            Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
            var result=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            result.ReadPixels(new Rect(0,0,target.width,target.height),0,0);result.Apply();
            File.AppendAllText(report,"INFO Captured the actual player Canvas through a camera render surface."+Environment.NewLine);
            return result;
        }
        finally
        {
            canvas.worldCamera=savedCamera;canvas.renderMode=savedMode;
            camera.targetTexture=null;RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(target);Destroy(camera.gameObject);Canvas.ForceUpdateCanvases();
        }
    }

    void Pad(int i)
    {
        Press(354,33);
        Press(948+134*(i%4),197+53*(i/4));
    }
    void Tempo(int bpm)
    {
        var input=Click(112,733).GetComponent<InputField>();
        Require(input!=null && input.name=="BPM","Tempo control missed.");
        input.text=bpm.ToString();
        input.onEndEdit.Invoke(input.text);
        input.DeactivateInputField();
        Require(desk.show.Get(6)==bpm,"Tempo field did not write BPM.");
    }
    void Press(int x,int y)
    {
        var target=Click(x,y);
        Require(target.GetComponent<Button>()!=null,"Expected button at "+x+","+y+"; hit "+target.name);
    }
    GameObject Click(int x,int y)
    {
        Canvas.ForceUpdateCanvases();
        float scale=Mathf.Min(Screen.width/1440f,Screen.height/810f);
        var point=new Vector2(Screen.width*.5f+(x-720)*scale,Screen.height*.5f+(405-y)*scale);
        var evt=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};
        hits.Clear(); EventSystem.current.RaycastAll(evt,hits);
        Require(hits.Count>0,"No hit at "+x+","+y);
        var target=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        Require(target!=null,"No click handler at "+x+","+y);
        ExecuteEvents.Execute(target,evt,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(target,evt,ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(target,evt,ExecuteEvents.pointerClickHandler);
        return target;
    }
    void Pass(string message) {File.AppendAllText(report,"PASS "+message+Environment.NewLine);}
    static void Require(bool ok,string message) {if(!ok) throw new InvalidOperationException(message);}
}

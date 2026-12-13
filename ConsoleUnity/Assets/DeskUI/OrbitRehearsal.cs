using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Opt in on a separate Windows player with -prism-rehearsal "absolute QA directory".
public sealed class OrbitRehearsal : MonoBehaviour
{
    sealed class Cue
    {
        public readonly string name;
        public readonly int pad, wireCue, mode, period, depth, shape;
        public float issued;
        public bool seenLive;
        public Cue(string name,int pad,int wireCue,int mode,int period,int depth,int shape)
        {
            this.name=name; this.pad=pad; this.wireCue=wireCue; this.mode=mode;
            this.period=period; this.depth=depth; this.shape=shape;
        }
        public string Values()
        {
            return string.Format("cue {0}, orbit {1}, {2} beats/turn, depth {3}%, sheet {4}",
                wireCue,mode,2<<period,depth,shape);
        }
    }

    readonly Cue[] cues={
        new Cue("ビルド",3,3,1,2,75,0),
        new Cue("サビ",4,4,2,1,90,8),
        new Cue("Aメロ",1,1,3,2,58,3),
        new Cue("アンコール",11,5,4,1,100,11)
    };
    readonly Cue fast=new Cue("ダンスブレイク",10,4,2,0,98,7);
    readonly float[] starts={0f,4f,9f,13f};
    readonly List<RaycastResult> hits=new List<RaycastResult>();
    StudioLink desk;
    string folder, report, movie, screenshot;
    float recordingStart;
    static float Now { get {return Time.realtimeSinceStartup;} }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        string[] args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-prism-rehearsal");
        if(i<0) return;
        if(i+1>=args.Length || !Path.IsPathRooted(args[i+1]) ||
           Array.IndexOf(args,"-prism-check")>=0 || Array.IndexOf(args,"-prism-view-check")>=0)
        {
            Debug.LogError("Supply one player QA mode and an absolute rehearsal directory.");
            Application.Quit(2);
            return;
        }
        var driver=new GameObject("Orbit rehearsal").AddComponent<OrbitRehearsal>();
        driver.folder=Path.GetFullPath(args[i+1]);
    }

    IEnumerator Start()
    {
        bool success=false;
        float deadline=Now+100f;
        var steps=new Stack<IEnumerator>();
        steps.Push(Run());
        while(steps.Count>0)
        {
            object wait=null;
            try
            {
                Require(Now<deadline,"100 s rehearsal watchdog expired.");
                var current=steps.Peek();
                if(!current.MoveNext()) {steps.Pop();continue;}
                wait=current.Current;
                var nested=wait as IEnumerator;
                if(nested!=null) {steps.Push(nested);continue;}
            }
            catch(Exception error)
            {
                string message="FAIL "+error.Message;
                Debug.LogError(message);
                if(report!=null) File.AppendAllText(report,message+Environment.NewLine);
                if(desk!=null && desk.Active)
                {
                    try {Press(1318,33);} catch(Exception stopError) {Debug.LogError(stopError.Message);}
                }
                Application.Quit(2);
                yield break;
            }
            yield return wait;
        }
        success=File.Exists(Path.Combine(folder,"orbit-signal.mp4"));
        Application.Quit(success?0:2);
    }

    IEnumerator Run()
    {
        Directory.CreateDirectory(folder);
        report=Path.Combine(folder,"studio-orbit.txt");
        string id=Guid.NewGuid().ToString("N");
        movie=Path.Combine(folder,"OrbitRehearsal-"+id+".mp4");
        screenshot=Path.Combine(folder,"OrbitRehearsal-"+id+".png");
        File.WriteAllText(report,"Prism Live Studio / Windows player / UI to H.264 PL1 / "+
            DateTime.UtcNow.ToString("u")+Environment.NewLine);
        float until=Now+12;
        while((desk==null || GameObject.Find("Prism Live control surface")==null) && Now<until)
        {
            desk=FindObjectOfType<StudioLink>();yield return null;
        }
        Require(desk!=null && desk.Program!=null && EventSystem.current!=null,"Desk or rendered program unavailable.");
        Require(!desk.Active && !desk.MonitorOnly,"Rehearsal requires an idle desktop player.");
        yield return ChangePage(1329);
        yield return TypeField(1110,485,"録画先",movie);
        Require(desk.recording==movie,"Recording field did not accept the temporary file path.");
        yield return FireCue(cues[0]);
        Press(805,733);  // Downbeat.
        Press(1318,33);
        recordingStart=Now;
        cues[0].issued=recordingStart;
        Require(desk.Active,"Output did not start: "+desk.Status);
        Log("START recording and HLS. Built-in VJ, 128 BPM. Timings below are wall-clock seconds.");

        int active=0;
        bool shot=false;
        while(Now-recordingStart<18f)
        {
            float elapsed=Now-recordingStart;
            if(active+1<cues.Length && elapsed>=starts[active+1]) yield return FireCue(cues[++active]);
            for(int i=0;i<=active;i++) Observe(cues[i]);
            if(!shot && active==1 && elapsed>=5.3f)
            {
                yield return new WaitForEndOfFrame();
                Texture2D image=ScreenCapture.CaptureScreenshotAsTexture();
                Require(image!=null,"Could not capture the choreography screen.");
                try {File.WriteAllBytes(screenshot,image.EncodeToPNG());}
                finally {Destroy(image);}
                shot=true;
            }
            yield return null;
        }
        Require(active==3 && shot,"All timed looks and the real player screenshot are required.");
        int liveCount=0;
        foreach(var cue in cues)
        {
            Observe(cue);
            if(cue.seenLive) liveCount++;
            else Log("INFO HLS did not present "+cue.name+" before the 18 s recording stopped. Checking the recorded pixels below.");
        }
        Log(string.Format("STOP after {0:F2} s. HLS observed {1}/4 looks, {2} valid packets.",Now-recordingStart,liveCount,desk.ReceivedPackets));
        Press(1318,33);
        Require(!desk.Active && File.Exists(movie) && new FileInfo(movie).Length>65536,
            "Encoder did not finalize the new MP4: "+desk.Status);

        // Read the recorded movie through the same real monitor and per-frame CRC decoder in timeline order.
        yield return ChangePage(1329);
        yield return TypeField(1110,595,"受信URL",movie);
        Press(962,641);
        Require(desk.MonitorOnly,"File monitoring did not start.");
        int found=0;
        float playback=Now;
        while(found<cues.Length && Now-playback<31)
        {
            if(Matches(cues[found]))
            {
                Log(string.Format("PASS MP4 playback +{0:F2} s   {1}   {2}",Now-playback,cues[found].name,Received()));
                found++;
            }
            yield return null;
        }
        Require(found==cues.Length,"Recorded-file playback decoded "+found+"/4 looks in order. Last "+Received());
        Require(liveCount>0,"HLS loopback decoded none of the four recorded looks.");
        Press(1140,641);

        // Run the fast F11 choreography independently so it never enters the four-look recording.
        yield return TypeField(1110,485,"録画先","");
        Require(desk.recording=="","Recording path was not cleared.");
        yield return FireCue(fast);
        Press(1318,33);
        Require(desk.Active,"Second output did not start.");
        until=Now+17f;
        while(!Matches(fast) && Now<until) yield return null;
        Require(Matches(fast),"HLS did not decode the fast double helix. Last "+Received());
        Observe(fast);
        Press(1318,33);
        Press(1150,390);
        Press(1350,519);
        Require(desk.show.Get(28)==0 && desk.show.Get(29)==3,"Fixed / 16-beat controls failed.");
        Log("PASS fixed and 16-beat controls. F11 was tested in a separate live stream.");
        Press(1285,314);
        yield return ChangePage(1150);
        Press(1044,738);
        Require(desk.show.Get(12)==1 && desk.show.Get(28)==0,"Manual spotlight sweep did not release orbit control.");
        Log("PASS manual spotlight sweep takes over from the vortex.");
        Publish(screenshot,Path.Combine(folder,"studio-orbit.png"));
        Publish(movie,Path.Combine(folder,"orbit-signal.mp4"));
        Log("PASS orbit-signal.mp4 finalized and independently decoded; studio-orbit.png captured in the first chorus.");
    }

    IEnumerator ChangePage(int x)
    {
        Press(x,103);
        // Unity updates Graphic.raycastDepth for children of the newly activated canvas at render time.
        yield return null;
        yield return new WaitForEndOfFrame();
    }

    IEnumerator FireCue(Cue cue)
    {
        yield return ChangePage(971);
        Press(948+134*(cue.pad%4),197+53*(cue.pad/4));
        cue.issued=Now;
        AssertLocal(cue);
        yield return ChangePage(1062);
        Press(1015+270*((cue.mode-1)%2),226+88*((cue.mode-1)/2));
        Press(948+134*cue.period,519);
        AssertLocal(cue);
        Log(string.Format("PASS UI {0}   {1}   {2}",recordingStart==0?"setup":$"+{Now-recordingStart:F2} s",cue.name,cue.Values()));
    }

    void AssertLocal(Cue cue)
    {
        Require(desk.show.Get(6)==128 && desk.show.Get(10)==cue.wireCue && desk.show.Get(24)==cue.shape &&
            desk.show.Get(28)==cue.mode && desk.show.Get(29)==cue.period && desk.show.Get(30)==cue.depth,
            "UI look mismatch for "+cue.name+". Expected "+cue.Values());
    }
    bool Matches(Cue cue)
    {
        return desk.Signal && desk.ReceivedCue==cue.wireCue && desk.ReceivedDance==cue.mode &&
            desk.ReceivedTurn==cue.period && desk.ReceivedDepth==cue.depth && desk.ReceivedShape==cue.shape;
    }
    string Received()
    {
        return string.Format("cue {0}, orbit {1}, {2} beats/turn, depth {3}%, sheet {4}, packet {5}",
            desk.ReceivedCue,desk.ReceivedDance,desk.ReceivedTurn<0?0:2<<desk.ReceivedTurn,
            desk.ReceivedDepth,desk.ReceivedShape,desk.ReceivedPackets);
    }
    void Observe(Cue cue)
    {
        if(cue.seenLive || !Matches(cue)) return;
        cue.seenLive=true;
        Log(string.Format("PASS HLS {0}   first matching frame after {1:F2} s   {2}",cue.name,Now-cue.issued,Received()));
    }

    Vector2 ScreenPoint(int x,int y)
    {
        float scale=Mathf.Min(Screen.width/1440f,Screen.height/810f);
        return new Vector2(Screen.width*.5f+(x-720)*scale,Screen.height*.5f+(405-y)*scale);
    }
    GameObject Click(Vector2 point)
    {
        Canvas.ForceUpdateCanvases();
        var evt=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};
        hits.Clear(); EventSystem.current.RaycastAll(evt,hits);
        Require(hits.Count>0,"No pointer hit at physical pixel "+point+" / "+Screen.width+"x"+Screen.height);
        GameObject hit=hits[0].gameObject;
        var target=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
        Require(target!=null,"First UI hit has no click handler: "+hit.name);
        ExecuteEvents.Execute(target,evt,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(target,evt,ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(target,evt,ExecuteEvents.pointerClickHandler);
        return target;
    }
    void Press(int x,int y)
    {
        var target=Click(ScreenPoint(x,y));
        Require(target.GetComponent<Button>()!=null,"Expected a button at "+x+","+y+", got "+target.name);
    }
    IEnumerator TypeField(int x,int y,string name,string value)
    {
        InputField field=null;
        float until=Now+2;
        while(field==null && Now<until)
        {
            foreach(var candidate in FindObjectsOfType<InputField>())
                if(candidate.name==name && candidate.interactable) {field=candidate;break;}
            if(field==null) yield return null;
        }
        Require(field!=null,"Visible input missing: "+name);
        var rect=(RectTransform)field.transform;
        var point=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
        Log("UI input "+name+" at "+point+" (reference "+ScreenPoint(x,y)+")");
        var target=Click(point);
        Require(target==field.gameObject,"Expected input "+name+", hit "+target.name);
        field.Select();
        field.text=value; // Invokes InputField.onValueChanged and the ordinary StudioLink binding.
        field.onEndEdit.Invoke(value);
        field.DeactivateInputField();
        Require(field.text==value,"Text entry failed: "+name);
    }
    static void Publish(string source,string destination)
    {
        PrismLive.Control.RecordingFile.Publish(source,destination,true);
    }
    void Log(string message) {File.AppendAllText(report,message+Environment.NewLine);}
    static void Require(bool ok,string message) {if(!ok) throw new InvalidOperationException(message);}
}

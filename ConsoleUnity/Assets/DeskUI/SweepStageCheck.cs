using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Acceptance through the current Windows player's live controls and Program render target.
public sealed class SweepStageCheck : MonoBehaviour
{
    const float TakeSeconds=20f, ChangeAt=8f;
    static readonly string[] VenueIds={"ExpoHall","WideHall","ClubLivehouse"};
    static readonly CultureInfo Numbers=CultureInfo.InvariantCulture;
    string output,takes;
    StudioLink link;
    readonly StringBuilder notes=new StringBuilder();
    readonly MaterialPropertyBlock values=new MaterialPropertyBlock();
    bool failed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-prism-sweep-check");
        if(i<0 || i+2>=args.Length)return;
        var task=new GameObject("Song section acceptance").AddComponent<SweepStageCheck>();
        task.output=args[i+1];
        task.takes=args[i+2];
    }
    void Expect(bool condition,string text)
    {
        if(condition)return;
        notes.AppendLine("FAIL "+text);
        failed=true;
    }
    Button Key(string name)
    {
        return FindObjectsOfType<Button>().FirstOrDefault(b=>b.name==name && b.interactable);
    }
    void Press(string name)
    {
        var b=Key(name);
        if(!b){Expect(false,"Control missing: "+name);return;}
        var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
        ExecuteEvents.Execute(b.gameObject,pointer,ExecuteEvents.pointerClickHandler);
        Canvas.ForceUpdateCanvases();
    }
    IEnumerator Start()
    {
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(takes);
        float until=Time.realtimeSinceStartup+20f;
        while(!Key("EASY") && Time.realtimeSinceStartup<until)yield return null;
        link=FindObjectOfType<StudioLink>();
        if(Key("EASY"))Press("EASY");
        if(!link || !Key("Song section 1")){Expect(false,"Studio did not initialize");Finish();yield break;}
        Expect(Application.productName=="ArmoniaWorldLight","Wrong operator storage profile");
        Press("EASY");Press("後方");Press("次の小節");Press("頭出し");Press("Song section 2");
        var status=link.show.ReadCueStatus();
        Expect(status.Stage==1 && status.Pending==14,"Chorus queue changed Program immediately");
        Expect(Key("Song section 2").GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("待機",StringComparison.Ordinal)),"Queued card state");
        Expect(Key("Song section 1").GetComponentsInChildren<Text>().Any(t=>t.text.Contains("本番中")),"Live card state");
        Press("予約取消  [Esc]");
        Expect(link.show.ReadCueStatus().Pending<0 && link.show.ReadCueStatus().Stage==1,"Cancel should keep Verse playing");
        Press("即時");Press("PRO");
        Expect(FindObjectsOfType<Slider>().Any(s=>s.name=="ムービング幅 Fader" && s.interactable),"PRO mover width unavailable");
        Press("EASY");
        notes.AppendLine("Windows player, Easy -> queue Chorus at next bar -> keep Verse on air -> cancel -> immediate, PRO mover zoom, Easy and Rear camera.");
        if(failed){Finish();yield break;}
        for(int i=0;i<VenueIds.Length;i++)yield return Record(i);
        Finish();
    }
    void Finish()
    {
        File.WriteAllText(Path.Combine(output,"StudioMotion.txt"),(failed?"FAIL":"PASS")+" / "+Application.productName+" / Unity "+Application.unityVersion+"\n"+notes);
        Application.Quit(failed?2:0);
    }
    sealed class Sample
    {
        public float gainMin=1e3f,gainMax=-1e3f,trussMin=1e3f,trussMax=-1e3f;
        public float minX=1e3f,maxX=-1e3f,spanMin=1e3f,spanMax=-1e3f,walk,laserMin=1e3f,laserMax=-1e3f;
        public float scannerError,planeError,sectionWeight;
        public Vector3 previous,normal;
        public Quaternion fixedScanner;
        public int seen;
    }
    void Observe(Sample sample,ArenaBankPreview rig,MeshRenderer optics,MeshRenderer sheet,bool chorus)
    {
        optics.GetPropertyBlock(values);
        float intensity=values.GetFloat("_Level");
        var sections=values.GetVector("_Section");
        sample.sectionWeight=chorus?sections.y:sections.x;
        sheet.GetPropertyBlock(values);
        Vector3 half=sheet.transform.TransformVector((Vector3)values.GetVector("_HalfSpan"));
        Vector3 normal=Vector3.Cross(sheet.transform.forward,half).normalized;
        Vector3 aim=rig.targets[0];
        float span=Mathf.Abs(aim.x-rig.targets[5].x);
        if(sample.seen==0){sample.previous=aim;sample.fixedScanner=sheet.transform.rotation;sample.normal=normal;}
        sample.walk+=Vector3.Distance(aim,sample.previous);sample.previous=aim;
        sample.minX=Mathf.Min(sample.minX,aim.x);sample.maxX=Mathf.Max(sample.maxX,aim.x);
        sample.spanMin=Mathf.Min(sample.spanMin,span);sample.spanMax=Mathf.Max(sample.spanMax,span);
        sample.gainMin=Mathf.Min(sample.gainMin,rig.gains[0]);sample.gainMax=Mathf.Max(sample.gainMax,rig.gains[0]);
        sample.trussMin=Mathf.Min(sample.trussMin,intensity);sample.trussMax=Mathf.Max(sample.trussMax,intensity);
        sample.laserMin=Mathf.Min(sample.laserMin,half.magnitude);sample.laserMax=Mathf.Max(sample.laserMax,half.magnitude);
        sample.scannerError=Mathf.Max(sample.scannerError,Quaternion.Angle(sample.fixedScanner,sheet.transform.rotation));
        sample.planeError=Mathf.Max(sample.planeError,Vector3.Angle(sample.normal,normal));
        sample.seen++;
    }
    void Summarize(string venue,string cue,Sample s)
    {
        notes.AppendLine(string.Format(Numbers,"{0} {1}: {2} samples, first mover floor X {3:F2}..{4:F2} m, lateral pair span {5:F2}..{6:F2} m, path {7:F2} m. Moving level {8:F4}..{9:F4}, truss level {10:F4}..{11:F4}, laser half-aperture {12:F3}..{13:F3} m, scanner drift {14:F4} deg, plane normal drift {15:F4} deg, rear score weight {16:F3}.",
            venue,cue,s.seen,s.minX,s.maxX,s.spanMin,s.spanMax,s.walk,s.gainMin,s.gainMax,s.trussMin,s.trussMax,s.laserMin,s.laserMax,s.scannerError,s.planeError,s.sectionWeight));
        Expect(s.seen>12 && s.gainMin>.05f && s.trussMin>.05f && s.gainMax-s.gainMin<.012f && s.trussMax-s.trussMin<.012f,venue+" "+cue+" steady levels");
        Expect(s.walk>.30f && s.sectionWeight>.95f,venue+" "+cue+" active mover score");
        Expect(s.scannerError<.10f && s.planeError<.10f && s.laserMax-s.laserMin>.008f,venue+" "+cue+" fixed plane with changing aperture");
    }
    IEnumerator Record(int venue)
    {
        string id=VenueIds[venue],dir=Path.Combine(takes,id);
        Directory.CreateDirectory(dir);
        Press("Song venue "+venue);Press("Song section 1");Press("後方");Press("頭出し");
        yield return new WaitForSecondsRealtime(1.8f);
        Expect(link.show.ReadCueStatus().Stage==3*venue+1,id+" Verse did not take");
        var camera=FindObjectsOfType<Camera>().Single(c=>c.targetTexture==(RenderTexture)link.Program);
        var rig=FindObjectOfType<ArenaBankPreview>();
        var optical=FindObjectsOfType<MeshRenderer>().Single(r=>r.name=="Truss optics");
        var sheet=FindObjectsOfType<MeshRenderer>().First(r=>r.name=="Laser membrane" && r.enabled);
        Vector3 cameraPosition=camera.transform.position;
        Quaternion cameraAim=camera.transform.rotation;
        var frame=new Texture2D(camera.targetTexture.width,camera.targetTexture.height,TextureFormat.RGB24,false);
        var times=new StringBuilder();
        var verse=new Sample();var chorus=new Sample();
        double start=Time.realtimeSinceStartupAsDouble,next=0,cut=0;
        int number=0;
        bool switched=false,verseSaved=false;
        byte[] openImage=null;
        float best=-1;
        while(Time.realtimeSinceStartupAsDouble-start<TakeSeconds)
        {
            double elapsed=Time.realtimeSinceStartupAsDouble-start;
            if(!switched && elapsed>=ChangeAt)
            {
                Press("Song section 2");cut=elapsed;switched=true;
                Expect(link.show.ReadCueStatus().Stage==3*venue+2,id+" Chorus did not take");
            }
            if(elapsed>=next)
            {
                camera.Render();
                var old=RenderTexture.active;RenderTexture.active=camera.targetTexture;
                frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0,false);
                frame.Apply(false);RenderTexture.active=old;
                var jpg=frame.EncodeToJPG(92);
                File.WriteAllBytes(Path.Combine(dir,number.ToString("D4")+".jpg"),jpg);
                times.AppendLine(elapsed.ToString("F6",Numbers));
                if(!switched && elapsed>=.2)
                {
                    Observe(verse,rig,optical,sheet,false);
                    if(!verseSaved && elapsed>3){File.WriteAllBytes(Path.Combine(output,id+"-verse.jpg"),jpg);verseSaved=true;}
                }
                else if(switched && elapsed-cut>2.1)
                {
                    Observe(chorus,rig,optical,sheet,true);
                    float span=Mathf.Abs(rig.targets[0].x-rig.targets[5].x);
                    if(span>best){best=span;openImage=jpg;}
                }
                number++;next=(Math.Floor(elapsed*24)+1)/24.0;
            }
            yield return null;
        }
        Destroy(frame);
        File.WriteAllText(Path.Combine(dir,"times.txt"),times.ToString());
        File.WriteAllText(Path.Combine(dir,"cut.txt"),cut.ToString("F6",Numbers));
        if(openImage!=null)File.WriteAllBytes(Path.Combine(output,id+"-chorus.jpg"),openImage);
        notes.AppendLine(string.Format(Numbers,"{0}: {1} native renders in 20 s, Chorus key at {2:F3} s, fixed rear camera at {3}.",id,number,cut,cameraPosition));
        Expect(Vector3.Distance(cameraPosition,camera.transform.position)<.001f && Quaternion.Angle(cameraAim,camera.transform.rotation)<.1f,id+" stationary camera");
        Summarize(id,"Verse",verse);Summarize(id,"Chorus",chorus);
        Expect(chorus.spanMax>verse.spanMax*1.15f && chorus.walk>verse.walk*1.2f,id+" clearly wider, more active Chorus");
        File.WriteAllText(Path.Combine(output,"StudioMotion.txt"),"CHECKING\n"+notes);
    }
}

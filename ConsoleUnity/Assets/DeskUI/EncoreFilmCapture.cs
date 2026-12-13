using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace PrismLive.Control
{
    internal sealed partial class Show
    {
        // The opt-in film mode runs in an isolated test profile with local playback.
        internal void SetFilmFrame(int frame)
        {
            lock(Gate)
            {
                clock.Stop();
                origin=clock.Elapsed.TotalSeconds;
                beatAtOrigin=frame*128d/3600d;
            }
        }
    }
}

// Render the real preview on the musical timeline, even when the encoder
// takes longer than the refresh interval to consume a frame.
public partial class LiveStagePreview
{
    internal void SampleFilmClock(double beat)
    {
        double now=Time.realtimeSinceStartupAsDouble;
        beatStamp=now;
        beatBase=beat;
        steadyBeat=beat;
        orbitStamp=now;
        if(!dark)AnimateStage(true);
    }
}

public sealed partial class AtelierDeskCheck
{
    const int FilmWidth=1920, FilmHeight=1080;
    int filmFrame;
    Camera filmDesk,filmStage;
    StreamWriter filmEvents;
    bool filmLegacy;
    static readonly int[] Stills={0,90,210,260,338,419,515,635,695,871,987,1100,1325,1440,1535,1622,
        1764,1844,1927,2052,2150,2257,2385,2530,2650,2807,2935,2988,3070,3410,3530,3602,3690,3812,3970,4049};

    IEnumerator RunEncoreFilm()
    {
        string[] args=Environment.GetCommandLineArgs();
        bool proof=args.Contains("-film-proof");
        int first=Array.IndexOf(args,"-film-first"),last=Array.IndexOf(args,"-film-last");
        int from=first>=0?int.Parse(args[first+1]):0;
        int count=last>=0?int.Parse(args[last+1]):4050;
        Time.captureFramerate=60;
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=-1;
        var canvas=desk.GetComponentInChildren<Canvas>();
        var stage=desk.GetComponent<LiveStagePreview>();
        filmStage=FindObjectsOfType<Camera>().Single(c=>c.targetTexture==desk.Program);
        filmStage.enabled=false;
        var stageTarget=new RenderTexture(FilmWidth,FilmHeight,24,RenderTextureFormat.ARGBHalf);
        stageTarget.Create();
        stage.target=filmStage.targetTexture=stageTarget;
        filmDesk=new GameObject("Desk capture").AddComponent<Camera>();
        filmDesk.enabled=false;
        filmDesk.transform.position=new Vector3(0,0,-500);
        filmDesk.clearFlags=CameraClearFlags.SolidColor;
        filmDesk.backgroundColor=Color.black;
        var stageOutput=FilmTarget(0);
        var deskOutput=FilmTarget(24);
        filmDesk.targetTexture=deskOutput;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=filmDesk;
        Canvas.ForceUpdateCanvases();
        filmLegacy=Key("Workspace 17")==null;
        if(filmLegacy && !proof && !args.Contains("-film-legacy-test"))
            throw new InvalidOperationException("The playback workspace is required for final capture.");
        string snapshots=Path.Combine(output,"Stills");
        Directory.CreateDirectory(snapshots);
        filmFrame=-1;
        if(!filmLegacy){FilmPress("Workspace 15");yield return null;}
        FilmPress("即時");
        FilmPress("Front stage view");
        FilmPress("Open fixture sheet");
        yield return null;
        string[] files={"歌・琥珀とミント","サビ・群青とコーラル"};
        string[] titles={"琥珀とミント","群青とコーラル"};
        for(int i=0;i<files.Length;i++)
        {
            var path=Path.Combine(Path.GetDirectoryName(Application.dataPath),"Presets","個灯仕込み",files[i]+".prismlook.json");
            desk.show.ApplyLook(PrismLive.Control.LookFile.Read(path));
            FilmPress("Read live program");
            FilmPress("Program slot "+i);
            FilmType("Motion cue name",titles[i]);
            FilmPress("Store motion cue");
            yield return null;
        }
        FilmPress("Workspace 15");
        yield return null;
        FilmType("Draft BPM","128");
        FilmPress("SET ・ 1拍目");
        if(!filmLegacy)FilmPress("Workspace 17");
        for(int i=0;i<72;i++){
            desk.show.SetFilmFrame(288-72+i);
            yield return null;
        }
        var readback=new Texture2D(FilmWidth,FilmHeight,TextureFormat.RGBA32,false);
        using(filmEvents=new StreamWriter(Path.Combine(output,"Events.tsv"),false,new UTF8Encoding(false)))
        using(var live=proof?null:new FilmPipe(Path.Combine(output,"Stage.mp4")))
        using(var deskImage=proof?null:new FilmPipe(Path.Combine(output,"Desk.mp4")))
        {
            filmEvents.AutoFlush=true;
            filmEvents.WriteLine("frame\taction\tx\ty\tw\th");
            byte[] buffer=new byte[FilmWidth*FilmHeight*4];
            for(filmFrame=0;filmFrame<count;filmFrame++)
            {
                bool still=Array.IndexOf(Stills,filmFrame)>=0;
                bool sample=(proof || filmFrame<from);
                desk.show.SetFilmFrame(filmFrame);
                bool acted=FilmAction();
                if(sample && !acted && !still && filmFrame%15!=0 && filmFrame<from-60)continue;
                if(proof && !acted && !still && filmFrame%15!=0)continue;
                yield return null;
                if(sample && !still && !acted)continue;
                stage.SampleFilmClock(desk.show.Beat);
                FilmShot();
                filmStage.Render();
                bool gamma=GL.sRGBWrite;
                GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;
                Graphics.Blit(stageTarget,stageOutput);
                GL.sRGBWrite=gamma;
                Canvas.ForceUpdateCanvases();
                filmDesk.Render();
                string prefix=filmFrame.ToString("D4");
                FilmRead(stageOutput,readback,buffer,filmFrame<from?null:live,
                    still?Path.Combine(snapshots,prefix+"-Stage.jpg"):null);
                FilmRead(deskOutput,readback,buffer,filmFrame<from?null:deskImage,
                    still || proof && acted?Path.Combine(snapshots,prefix+"-Desk.jpg"):null);
                if(filmFrame%180==0)File.WriteAllText(Path.Combine(output,"progress.txt"),filmFrame+" / "+count);
            }
        }
        Require(desk.show.Get(6)==128,"128 BPM. "+(count-from)+" timeline frames, 1920 x 1080, 60p. Proof "+proof+".");
    }

    static RenderTexture FilmTarget(int depth)
    {
        var target=new RenderTexture(FilmWidth,FilmHeight,depth,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        target.Create();
        return target;
    }

    void FilmShot()
    {
        // Dolly and track the actual program camera during the full-screen interludes.
        if(filmFrame<225 || filmFrame>=1800 && filmFrame<2250 || filmFrame>=3600)
        {
            desk.SetView(1);
            Transform eye=filmStage.transform;
            Vector3 pos=eye.localPosition;
            float distance=-pos.z;
            Vector3 mark=pos+eye.localRotation*Vector3.forward*(distance*1.12f);
            float t=filmFrame<225?filmFrame/225f:filmFrame<2250?(filmFrame-1800)/450f:(filmFrame-3600)/450f;
            float sweep=filmFrame<225?Mathf.Lerp(-.11f,0,t):filmFrame<2250?Mathf.Lerp(.21f,-.14f,t):Mathf.Lerp(-.15f,.09f,t);
            float reach=filmFrame<225?Mathf.Lerp(.14f,.0f,t):filmFrame<2250?.10f:Mathf.Lerp(.03f,.13f,t);
            pos+=new Vector3(sweep*distance,.024f*distance*Mathf.Sin(t*Mathf.PI),reach*distance);
            eye.localPosition=pos;
            eye.localRotation=Quaternion.LookRotation(mark-pos,Vector3.up);
        }
        else if(filmFrame==225 || filmFrame==2250)desk.SetView(1);
    }

    static void FilmRead(RenderTexture source,Texture2D texture,byte[] bytes,FilmPipe pipe,string still)
    {
        if(pipe==null && still==null)return;
        var old=RenderTexture.active;
        RenderTexture.active=source;
        texture.ReadPixels(new Rect(0,0,FilmWidth,FilmHeight),0,0,false);
        RenderTexture.active=old;
        if(still!=null)File.WriteAllBytes(still,texture.EncodeToJPG(96));
        if(pipe==null)return;
        texture.GetRawTextureData<byte>().CopyTo(bytes);
        pipe.Send(bytes);
    }

    PointerEventData FilmHit(RectTransform r,string label)
    {
        Canvas.ForceUpdateCanvases();
        var corners=new Vector3[4];
        r.GetWorldCorners(corners);
        Vector2 a=RectTransformUtility.WorldToScreenPoint(filmDesk,corners[0]);
        Vector2 b=RectTransformUtility.WorldToScreenPoint(filmDesk,corners[2]);
        Vector2 point=(a+b)*.5f;
        var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=point};
        hits.Clear();
        EventSystem.current.RaycastAll(e,hits);
        if(hits.Count==0 || !hits[0].gameObject.transform.IsChildOf(r))
            throw new InvalidDataException("Frame "+filmFrame+" "+r.name+" covered by "+(hits.Count==0?"nothing":hits[0].gameObject.name));
        if(filmFrame>=0)filmEvents.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "{0}\t{1}\t{2}\t{3}\t{4}\t{5}",filmFrame,label,Mathf.RoundToInt(point.x),FilmHeight-Mathf.RoundToInt(point.y),
            Mathf.RoundToInt(b.x-a.x),Mathf.RoundToInt(b.y-a.y)));
        return e;
    }

    void FilmPress(string id)
    {
        var b=Key(id);
        if(!b || !b.interactable)throw new Exception("Frame "+filmFrame+" missing or disabled "+id);
        var e=FilmHit((RectTransform)b.transform,id);
        ExecuteEvents.Execute(b.gameObject,e,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(b.gameObject,e,ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(b.gameObject,e,ExecuteEvents.pointerClickHandler);
        EventSystem.current.SetSelectedGameObject(null);
    }

    void FilmType(string id,string value)
    {
        var field=FindObjectsOfType<InputField>().Single(x=>x.name==id);
        var e=FilmHit((RectTransform)field.transform,id+" "+value);
        ExecuteEvents.Execute(field.gameObject,e,ExecuteEvents.pointerClickHandler);
        field.text=value;
        field.onEndEdit.Invoke(value);
        field.DeactivateInputField();
        EventSystem.current.SetSelectedGameObject(null);
    }

    sealed class FilmPipe : IDisposable
    {
        readonly Process encoder;
        readonly Stream pipe;
        readonly StreamWriter errors;
        public FilmPipe(string destination)
        {
            const string settings="-y -nostdin -hide_banner -loglevel error -f rawvideo -pix_fmt rgba -s 1920x1080 -r 60 -i pipe:0 "+
                "-vf vflip,scale=out_color_matrix=bt709:out_range=tv,format=yuv420p -an -c:v h264_nvenc -preset p4 -rc constqp "+
                "-qp 12 -g 60 -bf 0 -color_range tv -colorspace bt709 -color_primaries bt709 -color_trc bt709 -movflags +faststart ";
            errors=new StreamWriter(Path.ChangeExtension(destination,".log"));
            encoder=new Process{StartInfo=new ProcessStartInfo("ffmpeg.exe",settings+"\""+destination+"\"")
                {UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true}};
            encoder.ErrorDataReceived+=(s,e)=>{if(e.Data!=null){errors.WriteLine(e.Data);errors.Flush();}};
            encoder.Start();
            encoder.BeginErrorReadLine();
            pipe=encoder.StandardInput.BaseStream;
        }
        public void Send(byte[] data){pipe.Write(data,0,data.Length);}
        public void Dispose()
        {
            pipe.Close();
            encoder.WaitForExit();
            int exit=encoder.ExitCode;
            errors.Dispose();
            encoder.Dispose();
            if(exit!=0)throw new IOException("FFmpeg exit "+exit);
        }
    }
}

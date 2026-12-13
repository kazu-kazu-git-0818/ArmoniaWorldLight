using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class EncoreDeskCheck
{
    IEnumerator ArenaReplay(bool touring=false)
    {
        string prefix=touring?"tour":"arena";
        double length=touring?30:18;
        string movie=Path.Combine(folder,prefix+"-signal.mp4");
        Require(File.Exists(movie),"Missing the desk's validated PL4 concert recording.");
        Press(1329,103);yield return Painted();
        var field=Click(1110,595).GetComponent<InputField>();
        Require(field!=null && field.name=="受信URL","Monitor input missing.");
        field.text=movie;field.onEndEdit.Invoke(movie);field.DeactivateInputField();
        Press(962,641);Press(137,633);yield return Painted();
        float until=Now+10;
        while(!desk.Signal && Now<until) yield return null;
        Require(desk.MonitorOnly && desk.Signal && desk.ReceivedVersion==4,"The stage did not receive the PL4 recording.");
        Camera cam=null;
        foreach(var c in FindObjectsOfType<Camera>())if(c.targetTexture==desk.Program)cam=c;
        Require(cam!=null,"Program camera missing.");
        string id=Guid.NewGuid().ToString("N");
        string tmp=Path.Combine(Path.GetTempPath(),"PrismArenaReplay-"+id);
        Directory.CreateDirectory(tmp);
        var frame=new Texture2D(cam.targetTexture.width,cam.targetTexture.height,TextureFormat.RGB24,false);
        var times=new List<double>(480);
        double first=Time.realtimeSinceStartupAsDouble,next=first;
        bool hero=false;int oldCue=-1;
        try
        {
            while(Time.realtimeSinceStartupAsDouble-first<length)
            {
                int cue=desk.ReceivedCue;
                if(cue!=oldCue && cue>=0)
                {
                    int angle=cue==3||cue==1?3:cue==4||cue==2?1:0;
                    Press(137+78*angle,633);oldCue=cue;
                    Pass(string.Format(CultureInfo.InvariantCulture,"Program cut at {0:F3}s, received cue {1} density {2} pattern {3}.",
                        Time.realtimeSinceStartupAsDouble-first,cue,desk.ReceivedDensity,desk.ReceivedArenaLook));
                }
                if(!hero && cue==4 && Time.realtimeSinceStartupAsDouble-first>10.4)
                {
                    SaveHero(cam,1,prefix+"-studio-front.png");SaveHero(cam,3,prefix+"-studio-side.png");desk.SetView(1);hero=true;
                }
                double now=Time.realtimeSinceStartupAsDouble;
                if(now>=next)
                {
                    times.Add(now-first);
                    ReadProgram(cam,frame);
                    File.WriteAllBytes(Path.Combine(tmp,"f"+times.Count.ToString("D4")+".jpg"),frame.EncodeToJPG(91));
                    next=first+(Math.Floor((now-first)*24)+1)/24d;
                }
                yield return null;
            }
            Require(hero && times.Count>=200,"Insufficient stage capture frames or no stable chorus.");
            var list=new StringBuilder("ffconcat version 1.0\n");
            for(int i=0;i<times.Count;i++)
            {
                string name="f"+(i+1).ToString("D4")+".jpg";
                double duration=Math.Max(.001,(i+1<times.Count?times[i+1]:length)-(i==0?0:times[i]));
                list.Append("file ").Append(name).Append("\nduration ").Append(duration.ToString("F6",CultureInfo.InvariantCulture)).Append('\n');
            }
            list.Append("file f").Append(times.Count.ToString("D4")).Append(".jpg\n");
            File.WriteAllText(Path.Combine(tmp,"timings.ffconcat"),list.ToString(),new UTF8Encoding(false));
            string draft=Path.Combine(folder,"ArenaView-"+id+".mp4");
            var start=new System.Diagnostics.ProcessStartInfo{
                FileName=Path.Combine(Application.streamingAssetsPath,"ffmpeg.exe"),WorkingDirectory=tmp,UseShellExecute=false,CreateNoWindow=true,
                Arguments="-hide_banner -loglevel error -f concat -safe 1 -i timings.ffconcat -i "+Quote(movie)+
                    " -map 0:v:0 -map 1:a:0? -t "+length.ToString(CultureInfo.InvariantCulture)+" -vf fps=24,format=yuv420p -c:v libx264 -crf 18 -preset fast -c:a aac -movflags +faststart "+Quote(draft)
            };
            using(var process=System.Diagnostics.Process.Start(start))
            {
                until=Now+45;
                while(!process.HasExited && Now<until)yield return null;
                if(!process.HasExited){process.Kill();throw new TimeoutException("Stage movie encoding exceeded 45 seconds.");}
                Require(process.ExitCode==0 && File.Exists(draft),"Stage movie encoder failed.");
            }
            string destination=Path.Combine(folder,prefix+"-studio-stage.mp4");
            PrismLive.Control.RecordingFile.Publish(draft,destination,true);
            Pass("Actual program camera: "+times.Count+" timed captures across "+length+" seconds, delivered at 960x540 / 24 fps. Front and side stills use the same chorus at 1920x1080.");
        }
        finally
        {
            Destroy(frame);
            foreach(var f in Directory.GetFiles(tmp)) File.Delete(f);
            Directory.Delete(tmp);
        }
    }
    static string Quote(string value){return "\""+value.Replace("\"","\\\"")+"\"";}
    void SaveHero(Camera cam,int view,string filename)
    {
        desk.SetView(view);
        var original=cam.targetTexture;
        var target=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32);
        var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        try{cam.targetTexture=target;ReadProgram(cam,image);File.WriteAllBytes(Path.Combine(folder,filename),image.EncodeToPNG());}
        finally {cam.targetTexture=original;RenderTexture.ReleaseTemporary(target);Destroy(image);}
    }
    static void ReadProgram(Camera cam,Texture2D destination)
    {
        var original=RenderTexture.active;
        try
        {
            cam.Render();RenderTexture.active=cam.targetTexture;
            destination.ReadPixels(new Rect(0,0,destination.width,destination.height),0,0,false);destination.Apply(false);
        }
        finally {RenderTexture.active=original;}
    }
}

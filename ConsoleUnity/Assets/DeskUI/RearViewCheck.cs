using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

// Run the shipping Windows player with -prism-rear-check <absolute evidence folder>.
public partial class RearViewCheck : MonoBehaviour
{
    bool failed;
    string output;
    string takes;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-prism-rear-check");
        if(i<0 || i+1>=args.Length) return;
        var check=new GameObject("Rear view acceptance").AddComponent<RearViewCheck>();
        check.output=args[i+1];
        int movie=Array.IndexOf(args,"-prism-rear-takes");
        if(movie>=0 && movie+1<args.Length) check.takes=args[movie+1];
    }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(2);
        var link=FindObjectOfType<StudioLink>();
        Directory.CreateDirectory(output);
        var report=new StringBuilder();
        if(Application.productName!="ArmoniaWorldLight") { Fail("Unexpected operator profile"); yield break; }
        report.AppendLine("Independent operator profile: "+Application.productName);
        link.show.SetTiming(Show.CueTiming.Immediate);
        string[] ids={"ExpoHall","WideHall","ClubLivehouse"};
        for(int v=0;v<3;v++)
        {
            if(!link.looks.Select(link.show,v,2)) { Fail("Missing chorus"); yield break; }
            link.SetVenueView(v);
            var rear=FindObjectsOfType<Button>().FirstOrDefault(k=>k.GetComponentsInChildren<Text>().Any(t=>t.text=="後方"));
            if(!rear) { Fail("No rear camera key"); yield break; }
            rear.onClick.Invoke();
            yield return new WaitForSecondsRealtime(2.5f);
            var optics=FindObjectsOfType<MeshRenderer>().SingleOrDefault(r=>r.name=="Truss optics" && r.gameObject.activeInHierarchy);
            var wash=FindObjectsOfType<MeshRenderer>().SingleOrDefault(r=>r.name=="Audience side wash" && r.gameObject.activeInHierarchy);
            if(!optics || !wash || !wash.sharedMaterial.shader.isSupported){Fail("Rear rig or house wash missing");yield break;}
            var block=new MaterialPropertyBlock(); optics.GetPropertyBlock(block);
            float count=block.GetFloat("_Count"),level=block.GetFloat("_Level");
            wash.GetPropertyBlock(block);
            float washLevel=block.GetFloat("_Level");
            var camera=FindObjectsOfType<Camera>().Single(c=>c.targetTexture==(RenderTexture)link.Program);
            camera.Render();
            var on=Read(camera.targetTexture);
            string path=Path.Combine(output,ids[v]+"-studio-rear.jpg");
            File.WriteAllBytes(path,on.EncodeToJPG(94));
            optics.enabled=false; camera.Render();
            var off=Read(camera.targetTexture);
            optics.enabled=true;
            var a=on.GetPixels32(); var b=off.GetPixels32();
            int changed=0;
            for(int p=0;p<a.Length;p++)
                if(Mathf.Abs(a[p].r-b[p].r)+Mathf.Abs(a[p].g-b[p].g)+Mathf.Abs(a[p].b-b[p].b)>12) changed++;
            report.AppendLine(ids[v]+" truss channels "+count.ToString("F1")+" / level "+level.ToString("F2")+" / house wash level "+washLevel.ToString("F2")+" / optical pixel difference "+changed+" of "+a.Length);
            Destroy(on); Destroy(off);
            if(count<31.5f || level<.05f || washLevel<.05f || changed < 60) {Fail(report.ToString()); yield break;}
            if(!string.IsNullOrEmpty(takes)) yield return RecordCueChange(link,camera,v,ids[v]);
            yield return CheckOpticalSeparation(link,camera,v,ids[v],report);
            if (failed) yield break;
        }
        File.WriteAllText(Path.Combine(output,"StudioRearCheck.txt"),"PASS real desktop camera key, chorus and optical isolation\n"+report);
        Application.Quit(0);
    }

    IEnumerator RecordCueChange(StudioLink link, Camera camera, int venue, string id)
    {
        string folder=Path.Combine(takes,id);
        Directory.CreateDirectory(folder);
        link.looks.Select(link.show,venue,1);
        yield return new WaitForSecondsRealtime(1.2f);
        var timings=new StringBuilder();
        var frame=new Texture2D(camera.targetTexture.width,camera.targetTexture.height,TextureFormat.RGB24,false);
        double start=Time.realtimeSinceStartupAsDouble, next=0;
        bool chorus=false;
        int number=0;
        while(Time.realtimeSinceStartupAsDouble-start<6.0)
        {
            double elapsed=Time.realtimeSinceStartupAsDouble-start;
            if(elapsed>=2 && !chorus)
            {
                link.looks.Select(link.show,venue,2);
                chorus=true;
            }
            if(elapsed>=next)
            {
                camera.Render();
                var old=RenderTexture.active;
                RenderTexture.active=camera.targetTexture;
                frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0,false);
                frame.Apply(false);
                RenderTexture.active=old;
                File.WriteAllBytes(Path.Combine(folder,number.ToString("D4")+".jpg"),frame.EncodeToJPG(91));
                timings.AppendLine(elapsed.ToString("F6",System.Globalization.CultureInfo.InvariantCulture));
                number++;
                next=(Math.Floor(elapsed*24)+1.0)/24.0;
            }
            yield return null;
        }
        Destroy(frame);
        File.WriteAllText(Path.Combine(folder,"times.txt"),timings.ToString());
    }

    void Fail(string message)
    {
        failed = true;
        File.WriteAllText(Path.Combine(output,"StudioRearCheck.txt"),"FAIL "+message);
        Application.Quit(2);
    }

    static Texture2D Read(RenderTexture source)
    {
        var old=RenderTexture.active;
        RenderTexture.active=source;
        var frame=new Texture2D(source.width,source.height,TextureFormat.RGB24,false);
        frame.ReadPixels(new Rect(0,0,source.width,source.height),0,0);
        frame.Apply(); RenderTexture.active=old;
        return frame;
    }
}

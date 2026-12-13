using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.Udon;

// Rehearse through the venue's own console and rear-programme lens.
public static class HorizonAudienceCheck
{
    public static string Venue
    {
        get
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-venueId");
            string name = index >= 0 && index + 1 < args.Length ? args[index + 1] : "WideHall";
            if (!PrismVenueWorlds.Ids.Contains(name)) throw new ArgumentException(name);
            return name;
        }
    }
    public static string Scene => PrismVenueWorlds.ScenePath(Array.IndexOf(PrismVenueWorlds.Ids,Venue));
    public static void Run() { PrismPlayCheck.Run(); }

    static IEnumerator Settle(float seconds)
    {
        var end = Time.realtimeSinceStartupAsDouble + seconds;
        for (int frame=0; frame<5 || Time.realtimeSinceStartupAsDouble<end; frame++) yield return null;
    }

    static void Grab(Camera lens, string path, Vector3 position, Quaternion rotation, int width)
    {
        var pixels = PrismPlayCheck.Capture(null,position,position+rotation*Vector3.forward,lens.fieldOfView,rotation*Vector3.up,width);
        var capture = new Texture2D(width,width*9/16,TextureFormat.RGB24,false);
        try
        {
            capture.SetPixels32(pixels);capture.Apply();
            File.WriteAllBytes(path,capture.EncodeToJPG(95));
        }
        finally { UnityEngine.Object.DestroyImmediate(capture); }
    }

    // Difference two exposures at the same show time, then sample each optical face in screen space.
    static List<int> MeasureLenses(Camera lens, MeshRenderer row)
    {
        const int width=1600,height=900;
        var original=new MaterialPropertyBlock();
        row.GetPropertyBlock(original);
        var test=new MaterialPropertyBlock();
        row.GetPropertyBlock(test);
        Color32[] Exposure(float intensity)
        {
            test.SetVector("_Output",new Vector4(intensity,intensity,0,0));row.SetPropertyBlock(test);
            return PrismPlayCheck.Capture(null,lens.transform.position,lens.transform.position+lens.transform.forward,lens.fieldOfView,lens.transform.up,width);
        }
        Color32[] bright,dark;
        try { bright=Exposure(1);dark=Exposure(0); }
        finally { row.SetPropertyBlock(original); }
        var mesh=row.GetComponent<MeshFilter>().sharedMesh;
        var uv=new List<Vector2>();mesh.GetUVs(1,uv);
        var verts=mesh.vertices;
        var contrast=new List<int>();
        for(int i=0;i<uv.Count;i+=4)
        {
            if(!Mathf.Approximately(uv[i].y,1))continue;
            var centre=row.transform.TransformPoint((verts[i]+verts[i+2])*.5f);
            var viewport=lens.WorldToViewportPoint(centre);
            int x=Mathf.FloorToInt(viewport.x*width),y=Mathf.FloorToInt(viewport.y*height);
            int peak=0;
            if(viewport.z>0 && x>0 && y>0 && x<width-1 && y<height-1)
                for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                {
                    int id=(y+dy)*width+x+dx;
                    peak=Mathf.Max(peak,(bright[id].r-dark[id].r)+(bright[id].g-dark[id].g)+(bright[id].b-dark[id].b));
                }
            contrast.Add(peak);
        }
        return contrast;
    }

    public static IEnumerator Rehearse(Camera camera, UdonBehaviour desk)
    {
        string folder="QA/Horizon";
        string sequence="Library/HorizonWalk/"+Venue;
        Directory.CreateDirectory(sequence);
        var rear=UnityEngine.Object.FindObjectsOfType<Camera>(true).Single(c=>c.name=="Rear programme camera");
        var eye=rear.transform.position;
        var rotation=rear.transform.rotation;
        var op=new PrismArenaCheck.Op(desk,camera);
        op.Click("_InputLocal");
        op.Click("_LookVerse");
        var wait=Settle(1.4f);while(wait.MoveNext()) yield return null;
        camera.cullingMask=rear.cullingMask;
        camera.nearClipPlane=rear.nearClipPlane;
        camera.farClipPlane=rear.farClipPlane;
        Grab(rear,folder+"/"+Venue+"-Verse.jpg",eye,rotation,1600);
        camera.cullingMask |= 1<<5;
        new PrismArenaCheck.Op(desk,camera).Click("_LookChorus");
        wait=Settle(1.8f);while(wait.MoveNext()) yield return null;
        camera.cullingMask=rear.cullingMask;
        Grab(rear,folder+"/"+Venue+"-Chorus.jpg",eye,rotation,1600);
        var effect=PrismArenaCheck.Find("PrismStageEffects");
        var bank=(MeshRenderer)effect.GetProgramVariable("blinders");
        var wrap=(MeshRenderer)effect.GetProgramVariable("stageWashes");
        if(!wrap || !wrap.enabled || !wrap.sharedMaterial.shader.isSupported) throw new InvalidOperationException("Wash dark during chorus");
        var block=new MaterialPropertyBlock();
        wrap.GetPropertyBlock(block);
        var bankGain=block.GetVector("_BankGain");
        if(bankGain.w<=.001f) throw new InvalidOperationException("No live wash gain");
        var on=PrismPlayCheck.Capture(null,eye,eye+rotation*Vector3.forward,rear.fieldOfView,rotation*Vector3.up,960);
        var blank=bankGain;blank.w=0;block.SetVector("_BankGain",blank);wrap.SetPropertyBlock(block);
        var off=PrismPlayCheck.Capture(null,eye,eye+rotation*Vector3.forward,rear.fieldOfView,rotation*Vector3.up,960);
        block.SetVector("_BankGain",bankGain);wrap.SetPropertyBlock(block);
        int changed=0;
        for(int i=0;i<on.Length;i++)
            if(Mathf.Abs(on[i].r-off[i].r)+Mathf.Abs(on[i].g-off[i].g)+Mathf.Abs(on[i].b-off[i].b)>=8) changed++;
        if(changed<100) throw new InvalidOperationException("Wash visibility: only "+changed+" changed pixels in 960x540");
        var visible=MeasureLenses(rear,bank);
        File.WriteAllText(folder+"/"+Venue+"-Lenses.txt",string.Join(", ",visible));
        if(visible.Count(v=>v>18)!=16) throw new InvalidOperationException("Rear-camera contrast for 16 lenses: "+string.Join(", ",visible));
        var target=bank.bounds.center;
        var stage=eye+rotation*Vector3.forward*Vector3.Distance(eye,target);
        // Keep show time fixed across these exposure samples. Only the viewing position changes.
        float span=Mathf.Clamp(Vector3.Distance(eye,target)*.23f,2f,10f);
        // The club programme lens is on the small rear balcony, alongside the visitor return panel.
        if(Venue=="ClubLivehouse") span=1.15f;
        for(int i=0;i<60;i++)
        {
            float t=i/59f;
            Vector3 point=eye+rotation*Vector3.right*Mathf.Lerp(-span,span,t)
                +rotation*Vector3.forward*(Mathf.Sin(t*Mathf.PI)*span*.65f);
            Grab(rear,sequence+"/"+i.ToString("D3")+".jpg",point,Quaternion.LookRotation(stage-point,Vector3.up),960);
        }
        camera.cullingMask |= 1<<5;
        new PrismArenaCheck.Op(desk,camera).Click("_MixTab");
        yield return null;
        yield return null;
        var mixer=new PrismArenaCheck.Op(desk,camera);
        for(int i=0;i<10;i++)mixer.Click("_MixLevel1Less");
        wait=Settle(.4f);while(wait.MoveNext())yield return null;
        if(((int[])desk.GetProgramVariable("outMix"))[1]!=0)throw new InvalidOperationException("Wash fader did not reach 0");
        wrap.GetPropertyBlock(block);
        if(block.GetVector("_BankGain").w>.0001f)throw new InvalidOperationException("Wash optics did not mute");
        for(int i=0;i<10;i++)mixer.Click("_MixLevel1More");
        wait=Settle(.4f);while(wait.MoveNext())yield return null;
        if(((int[])desk.GetProgramVariable("outMix"))[1]!=100 || !wrap.enabled)throw new InvalidOperationException("Wash fader did not restore output");
        File.WriteAllText(folder+"/"+Venue+"-Audience.txt","Verse and chorus via canvas raycasts. Wash family 0 to 100. Rear lens "+rear.fieldOfView.ToString("F1")+" degrees / "+SystemInfo.graphicsDeviceName+". 60 frozen-cue exposures, moving audience viewpoint. New wash contribution: "+changed+" of "+on.Length+" pixels over RGB delta threshold 8.\n");
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.Udon;

public static class FocusOpticsCheck
{
    public static void Run(){ PrismPlayCheck.Run(); }

    static Color32[] Shoot(Camera c,Vector3 eye,Vector3 mark,float fov,string path,int w=1120,int h=630)
    {
        var initial=c.targetTexture;var old=RenderTexture.active;
        var target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var img=new Texture2D(w,h,TextureFormat.RGB24,false);
        try {
            c.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(mark-eye));
            c.fieldOfView=fov;c.aspect=(float)w/h;c.targetTexture=target;
            c.Render();RenderTexture.active=target;img.ReadPixels(new Rect(0,0,w,h),0,0);img.Apply();
            File.WriteAllBytes(path,img.EncodeToPNG());
            return img.GetPixels32();
        } finally {c.targetTexture=initial;RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);UnityEngine.Object.DestroyImmediate(img);}
    }
    static void Diagnose(Camera c,Vector3 eye,Vector3 aim,string label)
    {
        var dir=Path.GetFullPath("Library/FocusDiagnostic");
        Directory.CreateDirectory(dir);
        var all=UnityEngine.Object.FindObjectsOfType<MeshRenderer>().Where(r=>r.enabled && !r.forceRenderingOff && r.sharedMaterial && r.sharedMaterial.shader).ToArray();
        var groups=all.GroupBy(r=>r.sharedMaterial.shader.name=="PrismLive/Arena shafts" ? r.sharedMaterial.shader.name+" "+r.sharedMaterial.name : r.sharedMaterial.shader.name).Where(g=>g.Key.StartsWith("PrismLive/") || g.Key.Contains("ArmoniaWorldLight/") || g.Key.Contains("VRSL")).ToArray();
        foreach(var g in groups) {
            var name=string.Concat(g.Key.Select(ch=>char.IsLetterOrDigit(ch)?ch:'_'));
            foreach(var r in g)r.forceRenderingOff=true;
            try{Shoot(c,eye,aim,60,Path.Combine(dir,label+"-no-"+name+".png"),448,252);}
            finally{foreach(var r in g)r.forceRenderingOff=false;}
        }
        Shoot(c,eye,aim,60,Path.Combine(dir,label+"-all.png"),448,252);
    }
    static IEnumerator Rest(float sec)
    {
        double end=Time.realtimeSinceStartupAsDouble+sec;
        for(int n=0;n<4||Time.realtimeSinceStartupAsDouble<end;n++)yield return null;
    }
    static string Stats(Color32[] pixels)
    {
        int clip=0;double mean=0;foreach(var p in pixels){if(Math.Min(p.r,Math.Min(p.g,p.b))>245)clip++;mean+=.2126*p.r+.7152*p.g+.0722*p.b;}
        return "mean display luma="+(mean/pixels.Length).ToString("F2")+" /255; near-white="+clip+"/"+pixels.Length;
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        var dir=Path.GetFullPath("QA/Focus");Directory.CreateDirectory(dir);
        var id=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        var prefix=Path.Combine(dir,id+"-");
        var panel=PrismArenaCheck.Find("ConductorPanel");
        var rig=PrismArenaCheck.Find("PrismRig");
        var keys=new PrismArenaCheck.Op(panel,camera);
        var steps=new PrismArenaCheck.Op(desk,camera);
        // Honour prior QA page selection before pressing the real master/shape buttons.
        panel.SendCustomEvent("_Live");yield return null;
        steps=new PrismArenaCheck.Op(desk,camera);keys=new PrismArenaCheck.Op(panel,camera);
        steps.Click("_InputLocal");
        desk.SetProgramVariable("conductor",ConductorChannels.Defaults());
        desk.SetProgramVariable("manualPoseClock",0d);
        desk.SetProgramVariable("mixSettings",new int[]{100,100,100,100,100,100,0,1,60,8,8,12,4,0,0,0,100,0,70,35,55,100});
        steps.Click("_Restore");steps.Click("_LookVerse");
        var wait=Rest(1.4f);while(wait.MoveNext())yield return null;
        var src=UnityEngine.Object.FindObjectsOfType<Camera>(true).First(c=>c.name=="Rear programme camera");
        var go=new GameObject("Focus Optical Survey");
        var c=go.AddComponent<Camera>();c.CopyFrom(src);c.enabled=false;c.targetTexture=null;
        c.cullingMask&=~((1<<5)|(1<<9)|(1<<10)|(1<<18));c.nearClipPlane=.028f;
        c.depthTextureMode|=DepthTextureMode.Depth;
        ConductorBloom.OnCamera(c);
        var notes=new List<string>();
        var t=rig.transform;
        var lo=(Transform)rig.GetProgramVariable("deckMin");var hi=(Transform)rig.GetProgramVariable("deckMax");
        Vector3 low=lo.localPosition,high=hi.localPosition;
        float half=(high.x-low.x)*.5f,depth=high.z-low.z;
        Vector3 P(float x,float y,float z)=>t.TransformPoint(new Vector3((high.x+low.x)*.5f+half*x,high.y+y,low.z+depth*z));
        var origins=(Vector3[])rig.GetProgramVariable("nativeOrigins");
        try {
            foreach(string cue in new[]{"Verse","Chorus"}) {
                steps.Click(cue=="Verse"?"_LookVerse":"_LookChorus");
                // Downbeat and capture offset are identical for the previous build and the revision.
                steps.Click("_SetBpm");
                wait=Rest(1.35f);while(wait.MoveNext())yield return null;
                notes.Add(cue+" centre "+Stats(Shoot(c,P(0,1.0f,-1.25f),P(0,2.0f,.54f),53,prefix+cue+"-Centre.png")));
                notes.Add(cue+" wing "+Stats(Shoot(c,P(-.72f,1.28f,-.02f),P(.17f,2.30f,.54f),66,prefix+cue+"-Wing.png")));
                var source=t.TransformPoint(origins[2]);
                if(cue=="Chorus" && Environment.GetCommandLineArgs().Contains("-focusSurvey"))Diagnose(c,P(-.19f,1.58f,.04f),source+new Vector3(.4f,.12f,0),"Roof");
                notes.Add(cue+" roof "+Stats(Shoot(c,P(-.19f,1.58f,.04f),source+new Vector3(.4f,.12f,0),69,prefix+cue+"-Roof.png")));
            }
            // Use the actual stage footprint of a stationary profile. Other show lights
            // and the floor surface stay visible while the five FOH buttons are pressed.
            keys.Click("_Motion7");
            wait=Rest(.95f);while(wait.MoveNext())yield return null;
            var pools=(MeshRenderer[])rig.GetProgramVariable("goboPools");
            var pool=pools[2];
            var seen=new List<Color32[]>();
            var ink=new MaterialPropertyBlock();
            for(int i=0;i<5;i++){
                keys.Click("_Gobo"+i);wait=Rest(.16f);while(wait.MoveNext())yield return null;
                pool.GetPropertyBlock(ink);
                if(!pool.enabled||Mathf.Abs(ink.GetVector("_Gobo").x-i)>.1f)throw new IOException("Manual stage gobo failed "+i);
                float sz=Mathf.Clamp(pool.transform.lossyScale.x,.8f,5f);
                var pos=pool.transform.position;
                var data=Shoot(c,pos+new Vector3(-sz*.11f,sz*.76f,-sz*1.34f),pos,48,prefix+"Floor-"+i+".png",640,480);
                seen.Add(data);
                if(i==4 && Environment.GetCommandLineArgs().Contains("-focusSurvey"))Diagnose(c,pos+new Vector3(-sz*.11f,sz*.76f,-sz*1.34f),pos,"Gobo");
                notes.Add("Floor "+i+" field "+pool.transform.lossyScale.ToString("F2")+"; real stage material "+ink.GetVector("_Gobo")+"; "+Stats(data));
            }
            double minimum=999;
            foreach(var a in seen)foreach(var b in seen.Where(b=>!ReferenceEquals(a,b))){
                double d=0;for(int n=0;n<a.Length;n++)d+=(Math.Abs((int)a[n].r-b[n].r)+Math.Abs((int)a[n].g-b[n].g)+Math.Abs((int)a[n].b-b[n].b))/3d;
                minimum=Math.Min(minimum,d/a.Length);
            }
            notes.Add("Smallest pairwise stage RGB difference="+minimum.ToString("F2")+" /255");
            notes.Add(ArmoniaProjectionCheck.Run(pool.sharedMaterial,dir));
            File.WriteAllLines(prefix+"Optics.txt",notes);
            File.AppendAllText(prefix+"Optics.txt",FocusBeamSurvey.Run(dir)+Environment.NewLine);
            if(minimum<.4)throw new IOException("Five images not measurably distinct on the stage");
        } finally {UnityEngine.Object.DestroyImmediate(go);}
    }
}

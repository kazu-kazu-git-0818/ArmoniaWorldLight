using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.Udon;

public static class FocusAcceptance
{
    public static void Run(){PrismPlayCheck.Run();}
    static void DeskPhoto(Camera c,UdonBehaviour panel,string path)
    {
        var face=(RectTransform)panel.transform;
        var target=face.TransformPoint(face.rect.center);
        c.transform.SetPositionAndRotation(target-face.forward*1.42f,face.rotation);
        c.fieldOfView=55;c.cullingMask|=1<<5;
        ConductorAcceptance.Frame(c,path);
    }

    static IEnumerator Film(Camera rear,Camera camera,UdonBehaviour panel)
    {
        var keys=new PrismArenaCheck.Op(panel,camera);
        string dir="Library/FocusFilm";Directory.CreateDirectory(dir);
        keys.Click("_ShowLooks");yield return null;
        new PrismArenaCheck.Op(panel,camera).Click("_Focus6");yield return null;
        var list=new System.Collections.Generic.List<string>{"ffconcat version 1.0"};
        int frame=0;bool changed=false;
        double begin=Time.realtimeSinceStartupAsDouble,last=begin;
        while(Time.realtimeSinceStartupAsDouble-begin<7){
            double now=Time.realtimeSinceStartupAsDouble;
            if(now-last<1d/24d){yield return null;continue;}
            if(!changed && now-begin>3){
                keys.Click("_ShowLooks");yield return null;
                new PrismArenaCheck.Op(panel,camera).Click("_Focus12");changed=true;
            }
            string file=frame.ToString("D4")+".jpg";
            ConductorAcceptance.Frame(rear,dir+"/"+file,960,false);
            if(frame>0)list.Add("duration "+(now-last).ToString("F5",System.Globalization.CultureInfo.InvariantCulture));
            list.Add("file '"+file+"'");frame++;last=now;yield return null;
        }
        list.Add("file '"+(frame-1).ToString("D4")+".jpg'");
        File.WriteAllLines(dir+"/frames.txt",list);
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        var optics=FocusOpticsCheck.Exercise(camera,desk);
        while(optics.MoveNext())yield return optics.Current;
        var panel=PrismArenaCheck.Find("ConductorPanel");
        var op=new PrismArenaCheck.Op(desk,camera);
        var keys=new PrismArenaCheck.Op(panel,camera);
        op.Click("_InputLocal");
        int I(string n)=>(int)desk.GetProgramVariable(n);
        int[] A(string n)=>(int[])desk.GetProgramVariable(n);
        int bpm=I("outBpm"),avatar=A("outMix")[21];
        var rear=UnityEngine.Object.FindObjectsOfType<Camera>(true).Single(c=>c.name=="Rear programme camera");
        string prefix="QA/Focus/"+HorizonAudienceCheck.Venue;
        for(int id=0;id<FocusLooks.Count;id++){
            keys.Click("_ShowLooks");yield return null;
            if(id==0)DeskPhoto(camera,panel,prefix+"-DeskLibrary.jpg");
            new PrismArenaCheck.Op(panel,camera).Click("_Focus"+id);yield return null;
            if(I("outCue")!=FocusLooks.Cue(id) || bpm!=I("outBpm") || avatar!=A("outMix")[21])
                throw new InvalidDataException("Live recall "+id);
            for(int ch=0;ch<21;ch++)if(A("outMix")[ch]!=FocusLooks.Mix(id,ch))throw new InvalidDataException("Mix "+id+"/"+ch);
            for(int ch=0;ch<32;ch++)if(A("outConductor")[ch]!=FocusLooks.Control(id,ch))throw new InvalidDataException("Control "+id+"/"+ch);
            if(id==6 || id==12 || HorizonAudienceCheck.Venue=="WideHall"){
                bool atlas=HorizonAudienceCheck.Venue=="WideHall";
                if(atlas)Directory.CreateDirectory("QA/Focus/Looks");
                double end=Time.realtimeSinceStartupAsDouble+1.4;
                while(Time.realtimeSinceStartupAsDouble<end)yield return null;
                if(atlas)ConductorAcceptance.Frame(rear,"QA/Focus/Looks/"+(id+1).ToString("D2")+".jpg",800,false);
                if(id==6 || id==12)ConductorAcceptance.Frame(rear,prefix+(id==6?"-Pop":"-Cool")+".jpg");
            }
        }
        keys.Click("_OpenOptics");yield return null;
        var detail=(UnityEngine.UI.Slider[])panel.GetProgramVariable("opticalFaders");
        if(detail.Length!=11 || (int)detail[0].value!=FocusLooks.Mix(29,9))throw new InvalidDataException("Recall to optical faders");
        var detailKeys=new PrismArenaCheck.Op(panel,camera);
        detailKeys.Click("_Envelope2");yield return null;
        ConductorAcceptance.Drag(detail[4],.37f,camera);
        double rest=Time.realtimeSinceStartupAsDouble+.42;
        while(Time.realtimeSinceStartupAsDouble<rest)yield return null;
        if(A("outMix")[7]!=2 || Math.Abs(A("outMix")[8]-37)>5)throw new InvalidDataException("Physical detail fader");
        DeskPhoto(camera,panel,prefix+"-Details.jpg");
        new PrismArenaCheck.Op(panel,camera).Click("_CloseOptics");yield return null;
        keys.Click("_Gobo4");yield return null;
        if(A("outMix")[17]!=4)throw new InvalidDataException("Detail edit after preset");
        File.WriteAllText(prefix+"-Presets.txt","30 recalls from physical Unity world-space buttons; every optical and console channel checked. Manual gobo edit after recall. BPM and avatar trim preserved.");
        var wing=GameObject.Find("Extended wings and show bridge").transform;
        int venue=System.Array.IndexOf(PrismVenueWorlds.Ids,HorizonAudienceCheck.Venue);
        float wingX=venue==0?12.6f:venue==1?14.4f:5.98f;
        float back=venue==0?8.8f:venue==1?5.85f:5.1f;
        Vector3 at=wing.TransformPoint(new Vector3(wingX,venue==2?1.12f:2f,back+.54f));
        Vector3 eye=wing.TransformPoint(new Vector3(wingX-1.5f,1.55f,back-(venue==2?2.25f:4.3f)));
        var sensor=new GameObject("Wing photo").AddComponent<Camera>();
        sensor.CopyFrom(rear);sensor.enabled=false;sensor.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye));
        sensor.fieldOfView=52;sensor.targetTexture=null;ConductorBloom.OnCamera(sensor);
        ConductorAcceptance.Frame(sensor,prefix+"-Blade.jpg");
        UnityEngine.Object.Destroy(sensor.gameObject);
        if(HorizonAudienceCheck.Venue=="WideHall"){
            var film=Film(rear,camera,panel);
            while(film.MoveNext())yield return film.Current;
        }
        var motions=FocusMotionCheck.Exercise(camera,desk);
        while(motions.MoveNext())yield return motions.Current;

    }
}


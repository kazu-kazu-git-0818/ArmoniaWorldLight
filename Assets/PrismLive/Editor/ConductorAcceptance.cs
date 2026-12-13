using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

public static class ConductorAcceptance
{
    public static void Run(){PrismPlayCheck.Run();}
    static string Prefix=>"QA/Conductor/"+HorizonAudienceCheck.Venue+"-";
    static void Require(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    static IEnumerator Wait(float seconds)
    {
        double end=Time.realtimeSinceStartupAsDouble+seconds;
        for(int frame=0;frame<4 || Time.realtimeSinceStartupAsDouble<end;frame++)yield return null;
    }
    internal static Color32[] Frame(Camera cam, string path,int w=1440,bool readback=true)
    {
        int h=w*9/16;
        var savedTarget=cam.targetTexture;var savedActive=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var image=new Texture2D(w,h,TextureFormat.RGB24,false);
        try
        {
            cam.targetTexture=rt;cam.aspect=(float)w/h;
            cam.Render();RenderTexture.active=rt;
            image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply();
            File.WriteAllBytes(path,image.EncodeToJPG(95));
            return readback?image.GetPixels32():null;
        }
        finally{cam.targetTexture=savedTarget;RenderTexture.active=savedActive;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(image);}
    }
    internal static void Drag(Slider s,float fraction,Camera camera)
    {
        var board=s.GetComponentInParent<Canvas>();board.worldCamera=camera;
        RectTransform rect=(RectTransform)s.transform;
        var target=rect.TransformPoint(Mathf.Lerp(rect.rect.xMin+10,rect.rect.xMax-10,fraction),rect.rect.center.y,0);
        var eye=GameObject.Find("Venue FOH eye").transform.position;
        camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));camera.fieldOfView=65;
        Canvas.ForceUpdateCanvases();
        var pointer=new PointerEventData(EventSystem.current){position=camera.WorldToScreenPoint(target),button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
        Require(hits.Count>0 && hits[0].gameObject.GetComponentInParent<Slider>()==s,"Slider occluded: "+s.name);
        pointer.pointerPressRaycast=pointer.pointerCurrentRaycast=hits[0];
        ExecuteEvents.Execute(s.gameObject,pointer,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(s.gameObject,pointer,ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(s.gameObject,pointer,ExecuteEvents.pointerUpHandler);
    }
    static IEnumerator RecordTransition(Camera rear,PrismArenaCheck.Op op)
    {
        const string folder="Library/ConductorFilm";
        Directory.CreateDirectory(folder);
        var frames=new List<string>();var times=new List<double>();var clock=System.Diagnostics.Stopwatch.StartNew();
        op.Click("_LookVerse");
        double last=-1;bool chorus=false;
        while(clock.Elapsed.TotalSeconds<6.5 || frames.Count==0)
        {
            double now=clock.Elapsed.TotalSeconds;
            if(now-last<1d/24d){yield return null;continue;}
            if(!chorus && now>=3){op.Click("_LookChorus");chorus=true;}
            string name=frames.Count.ToString("D4")+".jpg";
            Frame(rear,folder+"/"+name,960,false);frames.Add(name);times.Add(now);last=now;
            yield return null;
        }
        var manifest=new List<string>{"ffconcat version 1.0"};
        for(int i=0;i<frames.Count;i++)
        {
            manifest.Add("file '"+frames[i]+"'");
            double next=i+1<times.Count?times[i+1]:clock.Elapsed.TotalSeconds;
            manifest.Add("duration "+(next-times[i]).ToString("F4",System.Globalization.CultureInfo.InvariantCulture));
        }
        manifest.Add("file '"+frames[frames.Count-1]+"'");
        File.WriteAllLines(folder+"/frames.txt",manifest);
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk,Canvas canvas)
    {
        var panel=PrismArenaCheck.Find("ConductorPanel");
        Require(panel && panel.HasDoneStart,"Conductor Udon not ready");
        var op=new PrismArenaCheck.Op(desk,camera);
        var keys=new PrismArenaCheck.Op(panel,camera);
        int[] Bank()=>(int[])desk.GetProgramVariable("outConductor");
        int I(string n)=>(int)desk.GetProgramVariable(n);
        double D(string n)=>(double)desk.GetProgramVariable(n);
        op.Click("_InputLocal");
        op.Click("_LookVerse");
        var settle=Wait(.8f);while(settle.MoveNext())yield return null;
        var rear=UnityEngine.Object.FindObjectsOfType<Camera>(true).Single(c=>c.name=="Rear programme camera");
        var layer=rear.GetComponent<PostProcessLayer>();
        Require(layer && layer.enabled && rear.allowHDR,"Saved rear camera missing HDR+Bloom");
        Frame(rear,Prefix+"Verse.jpg");
        op.Click("_LookChorus");settle=Wait(1.1f);while(settle.MoveNext())yield return null;
        var volume=UnityEngine.Object.FindObjectsOfType<PostProcessVolume>().Single(v=>v.sharedProfile && v.sharedProfile.name=="Concert Bloom");
        
        foreach(var index in new[]{0,2,4})
        {
            op.Click("_Bloom"+index);settle=Wait(.29f);while(settle.MoveNext())yield return null;
            Require(Mathf.Abs(volume.weight-I("outBloom")/100f)<.012f,"Final post bloom fader "+index+" expected "+I("outBloom")+" got "+volume.weight);
        }
        op.Click("_LookChorus");settle=Wait(1.1f);while(settle.MoveNext())yield return null;
        layer.enabled=false;
        Color32[] raw,post;
        try{raw=Frame(rear,Prefix+"Chorus-BloomOff.jpg");}
        finally{layer.enabled=true;}
        post=Frame(rear,Prefix+"Chorus-BloomOn.jpg");
        int shoulders=0,clip=0;double delta=0;
        for(int j=0;j<post.Length;j++)
        {
            int a=raw[j].r+raw[j].g+raw[j].b,b=post[j].r+post[j].g+post[j].b;
            if(a<525 && b-a>12)shoulders++;
            if(post[j].r>=250 && post[j].g>=250 && post[j].b>=250)clip++;
            delta+=b-a;
        }
        File.WriteAllText(Prefix+"Bloom.txt","Matched frame "+post.Length+" pixels, lifted nonwhite shoulders "+shoulders+", clipped white pixels "+clip+", mean RGB channel difference "+(delta/(post.Length*3)).ToString("F3")+"\n");
        Require(shoulders>200 && clip<post.Length*.08,"Bloom shoulders or clipped highlight count: "+shoulders+"/"+clip);
        if(HorizonAudienceCheck.Venue=="WideHall")
        {
            var film=RecordTransition(rear,op);while(film.MoveNext())yield return film.Current;
        }
        op.Click("_LookVerse");
        int active=I("outBpm");double origin=D("beatStamp");
        op.Click("_BpmUp");op.Click("_BpmUp");keys.Click("_TempoPlus10");
        Require(I("outBpm")==active && D("beatStamp")==origin && I("draftBpm")==active+12,"Uncommitted BPM changed the clock");
        op.Click("_SetBpm");
        Require(I("outBpm")==active+12 && D("beatBase")==0 && Math.Abs(Networking.GetServerTimeInSeconds()-D("beatStamp"))<.5,"SET did not establish beat zero");
        for(int i=0;i<7;i++)
        {
            keys.Click("_Group"+i);
            int prev=Bank()[0];keys.Click("_Power"+i);Require(Bank()[0]==(prev^(1<<i)),"Family power "+i);keys.Click("_Power"+i);
            prev=Bank()[1];keys.Click("_Strobe"+i);Require(Bank()[1]==(prev^(1<<i)),"Family shutter "+i);keys.Click("_Strobe"+i);
        }
        var sliders=(Slider[])panel.GetProgramVariable("faders");
        keys.Click("_Group1");
        int other=Bank()[2];
        for(int i=0;i<6;i++){Drag(sliders[i],.7f,camera);settle=Wait(.15f);while(settle.MoveNext())yield return null;}
        Require(((int[])desk.GetProgramVariable("outMix"))[1]>60 && Bank()[3]>60 && Bank()[10]>60 && Bank()[16]>18 && Bank()[18]>105 && Bank()[19]>105 && Bank()[2]==other,"Slider dispatch or family isolation");
        var baseRig=desk.GetProgramVariable("rig") as UdonBehaviour;
        var pivots=(Transform[])baseRig.GetProgramVariable("laserPivots");
        var sheets=(MeshRenderer[])baseRig.GetProgramVariable("fanSheets");
        var prop=new MaterialPropertyBlock();
        var laserAim=pivots[0].rotation;
        keys.Click("_Motion6");
        settle=Wait(.65f);while(settle.MoveNext())yield return null;
        sheets[0].GetPropertyBlock(prop);
        Require(Mathf.Abs(prop.GetFloat("_Ribs")-Bank()[16])<.01f,"Ray count did not reach the sheet renderer");
        Require(Quaternion.Angle(laserAim,pivots[0].rotation)<.12f,"Moving-head orbit also rotated planar laser");
        var span=pivots[0].rotation*(Vector3)prop.GetVector("_HalfSpan");
        Require(span.sqrMagnitude>.000001f && Mathf.Abs(span.normalized.y)<.008f,"Laser edges lifted out of the aperture plane");
        for(int i=0;i<8;i++){keys.Click("_Motion"+i);Require(Bank()[17]==i,"Motion "+i);}
        for(int i=0;i<5;i++){keys.Click("_Gobo"+i);Require(((int[])desk.GetProgramVariable("outMix"))[17]==i,"Gobo "+i);}
        for(int i=0;i<4;i++){keys.Click("_Count"+i);keys.Click("_Mode"+i);Require(Bank()[20]==i && Bank()[21]==i,"Palette "+i);}
        keys.Click("_Slot2");keys.Click("_Swatch1");Require(Bank()[28]==255 && Bank()[29]==59 && Bank()[30]==77,"Colour C");
        keys.Click("_Wash1");Require(Bank()[31]==1,"Odd-even wash");
        keys.Click("_Wash2");Require(Bank()[31]==2,"Left-right wash");
        op.Click("_AvatarLightLess");Require(((int[])desk.GetProgramVariable("outMix"))[21]<100,"Avatar receiver");
        keys.Click("_URL");yield return null;
        var link=PrismArenaCheck.Find("PrismVideoInput");
        var field=link.GetProgramVariable("urlField") as Component;
        Require(field && field.gameObject.activeInHierarchy && field.GetComponentInParent<Canvas>()==canvas,"iwaSync URL is not on main panel");
        keys.Click("_Banks");yield return null;
        Require(canvas.GetComponentsInChildren<Button>().Any(b=>b.name=="Key_Cue0"),"Cue page");
        keys.Click("_FX");yield return null;keys.Click("_Live");yield return null;
        op.Click("_Blackout");Require((bool)desk.GetProgramVariable("outBlackout"),"Blackout");op.Click("_Restore");
        var face=(RectTransform)canvas.transform;
        Vector3 target=face.TransformPoint(face.rect.center);
        // Straight-on operator reference for the complete 1.00 m high surface.
        camera.transform.SetPositionAndRotation(target-face.forward*1.42f,face.rotation);
        camera.fieldOfView=55;camera.cullingMask|=1<<5;
        Frame(camera,Prefix+"Desk.jpg");
        File.WriteAllText(Prefix+"Surface.txt","PASS real Unity ClientSim UGUI FOH click/raycast across 7 targets, all 6 faders, 8 motion settings, 5 gobos, 4 colour counts and 4 colour modes, RGB C, two wash exchanges, avatar receiver, staged BPM and SET, separate iwaSync page, both advanced pages and blackout recovery.\n");
        if(HorizonAudienceCheck.Venue=="ExpoHall")
        {
            var feed=ConductorWireAudit.Live(desk,link);
            while(feed.MoveNext())yield return feed.Current;
        }

    }
}

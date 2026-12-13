using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using static PrismArenaCheck;

// Runs on a saved full venue through the actual backing Udon programs and the FOH EventSystem.
public static class ArmoniaMixerCheck
{
    static void Set(UdonBehaviour desk,int channel,int value)
    {
        desk.SetProgramVariable("requestMixChannel",channel); desk.SetProgramVariable("requestMixValue",value);
        desk.SendCustomEvent("_SetMix");
    }
    static MaterialPropertyBlock Block(Renderer renderer)
    {
        var block=new MaterialPropertyBlock(); renderer.GetPropertyBlock(block); return block;
    }
    static double Beat(UdonBehaviour desk) =>
        Val<double>(desk,"beatBase")+(Networking.GetServerTimeInSeconds()-Val<double>(desk,"beatStamp"))*Val<int>(desk,"outBpm")/60d;

    static void Photo(string path)
    {
        var rear=Resources.FindObjectsOfTypeAll<Camera>().First(c=>c.name=="Rear programme camera" && c.gameObject.scene.IsValid());
        var t=rear.transform; const int width=1440;
        var pixels=PrismPlayCheck.Capture(null,t.position,t.position+t.forward*20f,rear.fieldOfView,t.up,width);
        var picture=new Texture2D(width,width*9/16,TextureFormat.RGB24,false);
        try { picture.SetPixels32(pixels); picture.Apply(); File.WriteAllBytes(path,picture.EncodeToJPG(93)); }
        finally {UnityEngine.Object.DestroyImmediate(picture);}
    }

    public static IEnumerator Exercise(Camera camera,string qa,UdonBehaviour desk,UdonBehaviour rig)
    {
        var output=Path.Combine(qa,"Armonia"); Directory.CreateDirectory(output);
        var report=new List<string>();
        var op=new Op(desk,camera);
        op.Click("_InputLocal"); op.Click("_LookChorus"); op.Click("_MixTab");
        // Newly activated CanvasRenderers participate in the engine raycaster on the next layout frame.
        yield return null;
        yield return null;
        op=new Op(desk,camera);
        for(int i=0;i<6;i++)
        {
            Set(desk,i,100); op.Click("_MixLevel"+i+"Less");
            Require(Val<int[]>(desk,"outMix")[i]==90,"physical family -10: "+i);
            op.Click("_MixLevel"+i+"More");
            Require(Val<int[]>(desk,"outMix")[i]==100,"physical family +10: "+i);
        }
        op.Click("_MixNext"); op.Click("_MixFineDown"); op.Click("_MixFineUp"); op.Click("_MixPrev");
        op.Click("_MixDown"); op.Click("_MixUp");
        Require(Val<int[]>(desk,"outMix").Take(6).All(v=>v==100),"coarse and fine controls");
        report.Add("PASS 12 independent FOH family keys + selector and coarse / fine range from operator eye");
        var arena=Find("PrismArenaRig"); var effects=Find("PrismStageEffects"); var rear=Find("PrismRearRig"); var cast=Find("PrismPerformerRig");
        var baseBeams=Val<MeshRenderer[]>(rig,"moverRenderers"); var aux=Val<MeshRenderer[]>(arena,"beams");
        var sheets=Val<MeshRenderer[]>(rig,"fanSheets"); var blinds=Val<MeshRenderer>(effects,"blinders");
        var bars=Val<MeshRenderer>(effects,"pixelBars"); var spots=Val<Light[]>(cast,"lamps"); var keys=Val<Light[]>(rig,"stageKeys");
        Require(blinds && blinds.sharedMaterial.shader.isSupported && blinds.GetComponent<MeshFilter>().sharedMesh.vertexCount>=200,"saved audience blinder geometry");
        var bank=Val<Renderer>(rear,"optics");
        var axes=Val<Transform[]>(rig,"laserPivots");
        double end;
        IEnumerator delay;
        Set(desk,15,0); Set(desk,6,4); Set(desk,16,100);
        delay=Wait(1.15f);while(delay.MoveNext())yield return null;
        Require(Block(aux[0]).GetColor("_Ink").b>Block(aux[0]).GetColor("_Ink").r,"blue mood landed on auxiliary beams");
        for(int channel=0;channel<6;channel++)
        {
            Set(desk,channel,0);
            delay=Wait(.35f);while(delay.MoveNext())yield return null;
            if(channel==0) Require(!baseBeams[3].enabled && baseBeams[4*5+3].enabled && !aux[0].enabled && aux[6].enabled && Block(bank).GetVector("_Family").x==0,"moving family did not isolate from wash");
            if(channel==1) Require(baseBeams[3].enabled && !baseBeams[4*5+3].enabled && aux[0].enabled && !aux[6].enabled && Block(bank).GetVector("_Family").y==0,"wash family did not isolate from moving");
            if(channel==2) Require(!sheets[0].enabled && !sheets[1].enabled && baseBeams[3].enabled,"laser-only mute");
            if(channel==3) Require(!bars.enabled && sheets[0].enabled,"bar-only mute");
            if(channel==4) Require(Block(blinds).GetVector("_Output").sqrMagnitude<.000001f && bars.enabled,"blinder-only mute");
            if(channel==5) Require(spots.All(x=>!x.enabled) && keys.All(x=>x.intensity<.001f) && baseBeams[3].enabled,"performer-only mute");
            Set(desk,channel,100);
        }
        report.Add("PASS six individual mutes on native and auxiliary beams, rear truss GPU family weights, both laser planes, LED bars, dedicated audience blinder bank and performer spots");
        Set(desk,7,2); Set(desk,8,0);
        delay=Wait(.24f);while(delay.MoveNext())yield return null;
        float min=Block(sheets[0]).GetVector("_HalfSpan").magnitude;
        Set(desk,8,100); delay=Wait(.24f);while(delay.MoveNext())yield return null;
        float max=Block(sheets[0]).GetVector("_HalfSpan").magnitude;
        Require(max>min+.04f,"receiver space for aperture");
        var orientation=axes[0].rotation;
        Set(desk,8,73);Set(desk,13,4);Set(desk,14,57);
        end=Time.realtimeSinceStartupAsDouble+1.65;
        float drift=0f, fixedError=0f;
        while(Time.realtimeSinceStartupAsDouble<end)
        {
            var sheet=Block(sheets[0]);
            fixedError=Mathf.Max(fixedError,Mathf.Abs(Mathf.InverseLerp(min,max,sheet.GetVector("_HalfSpan").magnitude)-.73f));
            drift=Mathf.Max(drift,Quaternion.Angle(orientation,axes[0].rotation));
            yield return null;
        }
        Require(fixedError<.035f && drift<.06f,"held aperture at 73%: error "+fixedError+" deg "+drift);
        var sample=Block(sheets[0]);
        Require(sample.GetFloat("_GrainKind")==4 && Mathf.Abs(sample.GetFloat("_GrainDepth")-.57f)<.001f,"turbulent texture and amount reach actual sheet");
        Set(desk,7,1);Set(desk,9,8);Set(desk,10,8);Set(desk,11,12);Set(desk,12,4);Set(desk,15,2);
        end=Time.realtimeSinceStartupAsDouble+60d/Val<int>(desk,"outBpm")*9.2;
        int samples=0, inOpen=0, inClosed=0;
        float low=1,high=0,minBlinder=1,maxBlinder=0,minWash=1,maxWash=0;
        while(Time.realtimeSinceStartupAsDouble<end)
        {
            yield return null;
            double beat=Beat(desk); float ticks=(float)((beat*4d)%32d);
            float opening=Mathf.InverseLerp(min,max,Block(sheets[0]).GetVector("_HalfSpan").magnitude);
            low=Mathf.Min(low,opening);high=Mathf.Max(high,opening);
            if (ticks>9f && ticks<15f && opening>.98f) inOpen++;
            if (ticks>29f && ticks<31.8f && opening<.03f) inClosed++;
            float blinder=Block(blinds).GetVector("_Output").x;
            float wash=Block(bank).GetVector("_Family").y;
            minBlinder=Mathf.Min(minBlinder,blinder);maxBlinder=Mathf.Max(maxBlinder,blinder);
            minWash=Mathf.Min(minWash,wash);maxWash=Mathf.Max(maxWash,wash);
            drift=Mathf.Max(drift,Quaternion.Angle(orientation,axes[0].rotation)); samples++;
        }
        Require(inOpen>0 && inClosed>0 && low<.03f && high>.98f && drift<.06f,"actual open/hold/close/rest samples "+inOpen+"/"+inClosed+", range "+low+".."+high);
        Require(minWash<.05f && maxWash>.95f && minBlinder<.05f && maxBlinder>.20f,"blinder/wash handoff on real optical receivers");
        report.Add("PASS "+samples+" real ClientSim frames across 2 / 2 / 3 / 1 beats: open plateau "+inOpen+" samples, closed plateau "+inClosed+" samples; held 73% error "+fixedError.ToString("F4")+", optical-axis drift "+drift.ToString("F3")+" degrees");
        report.Add("PASS audience/wash level spans "+minBlinder.ToString("F3")+".."+maxBlinder.ToString("F3")+" and "+minWash.ToString("F3")+".."+maxWash.ToString("F3")+", turbulence 57% reached actual GPU sheet");
        Set(desk,15,0);Set(desk,7,1);Set(desk,13,0);Set(desk,14,0);Set(desk,6,0);
        Set(desk,6,1); delay=Wait(1.15f);while(delay.MoveNext())yield return null;
        Photo(Path.Combine(output,"WorldAmber.jpg"));
        Set(desk,6,7); delay=Wait(1.15f);while(delay.MoveNext())yield return null;
        Photo(Path.Combine(output,"WorldNeon.jpg"));
        for(int c=0;c<6;c++)Set(desk,c,c==1?100:0);
        delay=Wait(.65f);while(delay.MoveNext())yield return null;
        Photo(Path.Combine(output,"WorldWash.jpg"));
        Set(desk,1,0); Set(desk,4,100);
        delay=Wait(.65f);while(delay.MoveNext())yield return null;
        Photo(Path.Combine(output,"WorldBlinder.jpg"));
        for(int c=0;c<6;c++)Set(desk,c,100);
        Set(desk,6,0);
        var pool=Val<MeshRenderer[]>(rig,"goboPools");var passes=Val<MeshRenderer[]>(rig,"moverRenderers");
        Require(pool.Length==8 && pool.All(x=>x && x.sharedMaterial.shader.isSupported),"8 world-bound floor optics");
        Require(Enumerable.Range(0,8).All(i=>!passes[i*5+4].GetComponent<MeshFilter>().sharedMesh),"all 8 native depth projectors stripped");
        var stageMirror=Val<MeshRenderer>(rig,"discoProjection");
        Require(stageMirror && stageMirror.sharedMaterial.shader.name=="PrismLive/Armonia Mirror Floor","mirror ball paints a dedicated stage mesh");
        op.Click("_LookVerse");Set(desk,6,1);
        Set(desk,17,4);Set(desk,18,100);Set(desk,19,48);Set(desk,20,75);
        delay=Wait(1.2f);while(delay.MoveNext())yield return null;
        Vector4 expected=new Vector4(4,1,.48f,.75f);
        Require(pool[0].enabled && pool[0].transform.lossyScale.x>.05f && (Block(pool[0]).GetVector("_Gobo")-expected).sqrMagnitude<.00001f,"native world gobo landed");
        Require((Block(Val<MeshRenderer[]>(arena,"footprints")[0]).GetVector("_Gobo")-expected).sqrMagnitude<.00001f &&
                (Block(bank).GetVector("_Gobo")-expected).sqrMagnitude<.00001f,"auxiliary and rear fixtures receive gobo");
        report.Add(ArmoniaProjectionCheck.Run(pool[0].sharedMaterial,output));
        var hit=pool[0].transform.position;var eye=hit+new Vector3(.14f,2.1f,-1.3f);
        var floorImage=PrismPlayCheck.Capture(null,eye,hit,60,Vector3.up,960);
        var photo=new Texture2D(960,540,TextureFormat.RGB24,false);
        try {photo.SetPixels32(floorImage);photo.Apply();File.WriteAllBytes(Path.Combine(output,"WorldFloorGobo.jpg"),photo.EncodeToJPG(94));}
        finally {UnityEngine.Object.DestroyImmediate(photo);}
        var original=Val<Light[]>(desk,"avatarSources");var copies=Val<Light[]>(desk,"avatarCopies");var fill=Val<Light>(desk,"avatarFill");
        Require(fill && original.Length>0 && copies.Length==original.Length,"avatar lighting circuit authored");
        Set(desk,21,100);op.Click("_AvatarLightLess");op.Click("_AvatarLightMore");
        Require(Val<int[]>(desk,"outMix")[21]==100,"FOH avatar gain buttons");
        Set(desk,21,35);delay=Wait(.24f);while(delay.MoveNext())yield return null;
        int idx=Array.FindIndex(original,l=>l && l.isActiveAndEnabled && l.intensity>.01f);
        Require(idx>=0 && copies[idx].enabled && Mathf.Abs(copies[idx].intensity-original[idx].intensity*.35f)<.04f,"isolated avatar key receives 35%");
        float stageBefore=Block(pool[0]).GetFloat("_Level");
        Set(desk,21,0);delay=Wait(.24f);while(delay.MoveNext())yield return null;
        Require(copies.All(l=>!l || !l.enabled) && !fill.enabled && pool[0].enabled && Mathf.Abs(Block(pool[0]).GetFloat("_Level")-stageBefore)<.02f,"avatar off leaves stage gobo powered");
        report.Add("PASS actual avatar trim keys, 35% level on independent actor key, zero switched off all cloned lights and avatar fill, active stage optical power preserved.");
        Set(desk,21,100);
        desk.SendCustomEvent("_Blackout");delay=Wait(.24f);while(delay.MoveNext())yield return null;
        Require(!pool[0].enabled && !fill.enabled && copies.All(l=>!l || !l.enabled),"blackout on projection and avatar circuit");
        desk.SendCustomEvent("_Restore");
        Set(desk,17,0);Set(desk,18,70);Set(desk,19,35);Set(desk,20,55);Set(desk,6,0);
        report.Add("Four images use the saved rear programme camera, same cue and master: amber, neon, wash-only families, blinders-only families. Venue scenic practicals remain active.");
        File.WriteAllLines(Path.Combine(output,"WorldMixer.txt"),report);
    }
}

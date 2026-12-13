using System;
using System.Collections;
using System.IO;
using System.Linq;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class AtelierDeskCheck
{
    bool armoniaCheck;

    IEnumerator RunArmonia()
    {
        var show=desk.show;
        Require(Application.productName=="ArmoniaWorldLight","Independent Windows product and settings identity");
        Require(desk.Program!=null && Key("Workspace 13")!=null,"Program monitor and persistent direct workspace navigation present");
        Press("Workspace 11");yield return null;
        var controls=FindObjectsOfType<Slider>();
        Require(controls.Count(s=>s.name.StartsWith("Family ") && s.name.EndsWith(" fader"))==6,"Mixer key opens six-family intensity mixer");
        foreach(var slider in controls.Where(s=>s.name=="Master fader" || s.name.StartsWith("Family ")))
            Pointer((RectTransform)slider.transform,.45f);
        Press("即時");Press("Quick cue 2");
        yield return new WaitForSecondsRealtime(1.4f);
        Require(show.ReadCueStatus().Stage>=0,"Chorus recalled from global cue row");

        Enter("Master value","72");
        int[] levels={78,66,85,41,54,86};
        for(int i=0;i<6;i++)Enter("Family "+i+" value",levels[i].ToString());
        Press("Patch choice 15 2");
        Require(show.Get(13)==72 && Enumerable.Range(0,6).All(i=>show.GetSpectrum(i)==levels[i]),"Seven independent typed dimmers");
        Require(show.GetSpectrum(15)==2,"Two-beat wash and blinder exchange selected");
        Press("Workspace 12");yield return null;Press("Mood 7");Enter("Saturation value","87");
        Require(show.GetSpectrum(6)==7 && show.GetSpectrum(16)==87,"Three-role Neon Rock gel and 87% saturation applied");
        yield return new WaitForSecondsRealtime(.5f);
        Capture("StudioPalette.jpg");
        Press("Workspace 11");yield return null;
        Capture("StudioMixer.jpg");

        Press("Workspace 13");yield return null;
        string[] times={"4","6","3.5","1"};int[] ticks={16,24,14,4};
        for(int i=0;i<4;i++)Enter("Phase "+i+" value",times[i]);
        Require(Enumerable.Range(0,4).All(i=>show.GetSpectrum(9+i)==ticks[i]),"Four independent beat values including half-beat release");
        Require(ArmoniaMix.Aperture(4,1,60,16,24,14,4)==1 && ArmoniaMix.Aperture(9.9,1,60,16,24,14,4)==1
            && ArmoniaMix.Aperture(13.8,1,60,16,24,14,4)==0,"Six-beat open plateau followed by closed rest");
        Press("Patch choice 13 3");Enter("Grain value","65");
        Enter("Held value","71");
        Require(show.GetSpectrum(7)==2 && show.GetSpectrum(8)==71,"Direct aperture entry selects held output");
        yield return new WaitForSecondsRealtime(.6f);
        var sheet=FindObjectsOfType<MeshRenderer>().First(r=>r.sharedMaterial && r.sharedMaterial.shader.name=="PrismLive/Laser fan membrane");
        var properties=new MaterialPropertyBlock();sheet.GetPropertyBlock(properties);
        Require(properties.GetFloat("_GrainKind")==3 && Mathf.Abs(properties.GetFloat("_GrainDepth")-.65f)<.001f,"Ripple amount reaches actual preview sheet material");
        var half=properties.GetVector("_HalfSpan");var aim=sheet.transform.rotation;
        yield return new WaitForSecondsRealtime(.8f);
        sheet.GetPropertyBlock(properties);
        Require(half.magnitude>.01f && (properties.GetVector("_HalfSpan")-half).magnitude<.005f && Quaternion.Angle(aim,sheet.transform.rotation)<.01f,
            "Fixed opening maintains width and flat aim across beats");
        var back=GameObject.Find("Audience blinders").GetComponent<MeshRenderer>();
        var parts=back.GetComponent<MeshFilter>().sharedMesh.uv2;
        Require(back.sharedMaterial.shader.name=="ArmoniaWorldLight/Audience blinders" &&
            parts.Count(p=>p.y==1f)==ArmoniaBlinderGeometry.Count*4,
            "Sixteen individual blinder lenses span the downstage row");
        if(Environment.GetCommandLineArgs().Contains("-horizon-qa"))
        {
            var trial=CheckHorizonWash();
            while(trial.MoveNext())yield return trial.Current;
        }
        Require(ArmoniaMix.Exchange(1,2,true,false)==0 && ArmoniaMix.Exchange(3,2,true,false)==1
            && ArmoniaMix.Exchange(1,2,false,false)==1 && ArmoniaMix.Exchange(3,2,false,false)==0,"Wash and blinders trade two-beat plateaus");
        Press("Patch choice 7 1");yield return null;Capture("StudioEnvelope.jpg");
        Press("Workspace 11");yield return null;
        Enter("Avatar value","0");yield return new WaitForSecondsRealtime(.2f);
        var front=GameObject.Find("Avatar FOH 1").GetComponent<Light>();
        var stageLamp=front.transform.parent.GetComponent<Light>();
        Require(stageLamp.intensity>0 && front.intensity==0 && !front.enabled &&
            (front.cullingMask & stageLamp.cullingMask)==0,"Zero avatar gain affects dedicated receiver light only");
        Enter("Avatar value","76");yield return new WaitForSecondsRealtime(.2f);
        Require(Mathf.Abs(front.intensity/stageLamp.intensity-.76f)<.002f &&
            show.GetSpectrum(5)==levels[5] && show.Get(13)==72,"Avatar light adjusts independently of spot and master");
        Press("Workspace 14");yield return null;
        Press("Patch choice 17 0");Enter("Gobo depth value","88");Enter("Core radius value","42");Enter("Core gain value","71");
        Press("Projection capture");yield return null;
        var plate=FindObjectsOfType<RawImage>().Single(r=>r.name=="床模様の確認画像");
        var first=PhotoPixels((RenderTexture)plate.texture,null);
        Press("Patch choice 17 4");yield return null;
        var held=PhotoPixels((RenderTexture)plate.texture,null);
        Require(first.SequenceEqual(held),"Displayed gobo proof stays frozen until shutter is pressed");
        Press("Projection capture");yield return null;
        var petals=PhotoPixels((RenderTexture)plate.texture,Path.Combine(output,"GoboPetals.png"));
        Require(Enumerable.Range(0,first.Length).Count(i=>Mathf.Abs(first[i].r-petals[i].r)>4)>300,
            "World GPU projection shader creates a different real inspected image for petals");
        Require(show.GetSpectrum(17)==4 && show.GetSpectrum(18)==88 && show.GetSpectrum(19)==42 && show.GetSpectrum(20)==71,
            "Projection settings reached live show");
        Capture("StudioProjection.jpg");
        var before=show.CopySpectrum();


        var ui=FindObjectOfType<LiveDeskUI>();
        Press("Workspace 5");yield return null;
        for(int i=0;i<6;i++)ui.midi.Rehearse(0xb0|((40+i)<<8)|((20+i*13)<<16));
        yield return null;yield return null;
        Require(ui.qaMidiProfile && Enumerable.Range(0,6).All(i=>show.GetSpectrum(i)==Mathf.RoundToInt((20+i*13)*100f/127f)),
            "CC40-45 through the native MIDI event queue independently control six banks using an isolated QA profile");
        Press("Workspace 11");yield return null;
        for(int i=0;i<6;i++)Enter("Family "+i+" value",levels[i].ToString());
        Press("Workspace 9");yield return null;
        string path=Path.Combine(temporary,Guid.NewGuid().ToString("N")+".prismlook.json");
        Enter("プリセットファイル",path);Press("現在の照明を保存");
        Require(File.Exists(path) && LookFile.Read(path).spectrum.SequenceEqual(before),"Preset screen saves all 22 fields");
        Press("Workspace 12");yield return null;Press("Mood 2");
        Press("Workspace 9");yield return null;Press("ファイルを読込");
        Require(show.CopySpectrum().SequenceEqual(before),"Named look round-trips mixer, mood, aperture, texture and exchange");
        Press("Song set 3");Press("呼び出す");
        Require(show.GetSpectrum(6)==3 && show.GetSpectrum(7)==2 && show.GetSpectrum(8)==38,
            "Native full-song preset browser loads Midnight Jazz and its exact held aperture");
        yield return null;Capture("StudioSongSets.jpg");
        var legacy=LookFile.Read(path);
        legacy.spectrum=legacy.spectrum.Take(17).ToArray();show.ApplyLook(legacy);
        Require(show.GetSpectrum(17)==0 && show.GetSpectrum(19)==35 && show.GetSpectrum(21)==100,"17-field preset keeps original mixer values and appends neutral projection/receiver defaults");
        legacy.spectrum=null;
        var oldPath=Path.Combine(temporary,"earlier.prismlook.json");legacy.Write(oldPath,true);
        show.ApplyLook(LookFile.Read(oldPath));
        Require(show.GetSpectrum(7)==0 && show.GetSpectrum(0)==100,"Pre-extension look restores its authored legacy envelope and full trim");
        show.ApplyLook(LookFile.Read(path));
        Press("Workspace 0");yield return null;
        Require(Key("Song section 1")!=null && !desk.Active,"Easy mode reachable; all tests use local preview");
    }

    IEnumerator CheckHorizonWash()
    {
        var wash=GameObject.Find("Stage washes").GetComponent<MeshRenderer>();
        Require(wash.sharedMaterial.shader.name=="ArmoniaWorldLight/Stage washes" && wash.sharedMaterial.shader.isSupported,
            "Deck, crossed side and back-wall wash shader supported by native player");
        var uv=new System.Collections.Generic.List<Vector4>();
        wash.GetComponent<MeshFilter>().sharedMesh.GetUVs(1,uv);
        int[] expected={ArmoniaWashGeometry.DeckCount,ArmoniaWashGeometry.CrossCount,ArmoniaWashGeometry.GrazeCount};
        for(int i=0;i<expected.Length;i++)
            Require(uv.Count(p=>p.x==i && p.z==3)==4*expected[i],"Active wash lens geometry "+i+" / "+expected[i]);

        var camera=FindObjectsOfType<Camera>().Single(c=>c.targetTexture==desk.Program);
        var block=new MaterialPropertyBlock();
        Press("Workspace 11");yield return null;
        Press("Patch choice 15 0");
        Enter("Family 1 value","0");yield return new WaitForSecondsRealtime(.3f);
        wash.GetPropertyBlock(block);
        Require(block.GetVector("_BankGain").w==0f,"Wash fader at zero mutes its independent bank");
        Enter("Family 1 value","100");yield return new WaitForSecondsRealtime(.35f);
        wash.GetPropertyBlock(block);
        Require(Mathf.Abs(block.GetVector("_BankGain").w-.72f)<.002f,"Wash fader at full follows master independently");
        var previous=desk.show.CaptureLook();
        string[] rooms={"Expo","Wide","Club"};
        for(int i=0;i<rooms.Length;i++)
        {
            Press("Workspace 0");yield return null;
            Press("Song venue "+i);Press("Song section 2");Press("後方");
            Press("Workspace 11");yield return null;
            Press("Patch choice 15 0");Enter("Family 1 value","100");
            yield return new WaitForSecondsRealtime(1.3f);
            Require(desk.looks.Bank==i && GameObject.Find("Concert preview "+i)!=null,
                rooms[i]+" selected via the operator's real venue and section buttons");
            camera.Render();
            var on=PhotoPixels(camera.targetTexture,Path.Combine(output,rooms[i]+"-wash-on.png"));
            wash.enabled=false;camera.Render();
            var off=PhotoPixels(camera.targetTexture,Path.Combine(output,rooms[i]+"-wash-off.png"));
            wash.enabled=true;
            int changed=0;
            for(int k=0;k<on.Length;k++)
                if(Mathf.Abs(on[k].r-off[k].r)+Mathf.Abs(on[k].g-off[k].g)+Mathf.Abs(on[k].b-off[k].b)>12)changed++;
            Require(changed>75,rooms[i]+" same-frame rear photo pixels changed by stage wash "+changed+" / "+on.Length);
        }
        Press("Workspace 0");yield return null;Press("Song venue 0");yield return null;
        desk.show.ApplyLook(previous);
        Press("Workspace 11");yield return null;
        Enter("Family 1 value","66");Press("Patch choice 15 2");
        Press("Workspace 13");yield return null;
    }

    static Color32[] PhotoPixels(RenderTexture photo,string path)
    {
        var previous=RenderTexture.active;RenderTexture.active=photo;
        var copy=new Texture2D(photo.width,photo.height,TextureFormat.RGB24,false);
        copy.ReadPixels(new Rect(0,0,photo.width,photo.height),0,0);copy.Apply();
        RenderTexture.active=previous;
        if(path!=null)File.WriteAllBytes(path,copy.EncodeToPNG());
        var pixels=copy.GetPixels32();Destroy(copy);return pixels;
    }
}

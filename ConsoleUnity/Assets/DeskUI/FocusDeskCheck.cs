using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class AtelierDeskCheck
{
    bool focusCheck;
    IEnumerator RunFocus()
    {
        var show=desk.show;
        var banks=FindObjectOfType<ArenaBankPreview>();
        var camera=FindObjectsOfType<Camera>().Single(c=>c.targetTexture==desk.Program);
        Press("即時"); Press("Quick cool");
        Require(show.Get(10)==FocusLooks.Cue(12),"Quick cool applies the live look to the stage");
        Press("Choose Focus");yield return null;Capture("StudioLooks.jpg");
        for(int id=0;id<FocusLooks.Count;id++)
        {
            if(id!=0)Press("Choose Focus");
            Press("Focus look "+id);
            Require(show.Get(10)==FocusLooks.Cue(id) && show.GetConductor(17)==FocusLooks.Control(id,17) &&
                show.GetSpectrum(17)==FocusLooks.Mix(id,17),"Recall "+(id+1)+" "+FocusLooks.Name(id));
        }
        Press("Quick pop");Press("Motion 2");Press("Continuous fan");
        Enter("Level 6 exact","72");Enter("Level 2 exact","84");Enter("Laser rays exact","14");
        yield return new WaitForSecondsRealtime(1.3f);
        Press("Mover hold");
        var held=show.Packet(39,null);
        var fixedCase=GameObject.Find("Fixed scanner chassis 0").transform;
        var fixedCaseOrientation=fixedCase.rotation;
        Require((held[68]&128)!=0 && held[66]==2 && ShowValid(held),"Hold sent with CRC and exact pose");
        string saved=Path.Combine(temporary,"pose.prismlook.json");
        show.CaptureLook().Write(saved,true);
        yield return new WaitForSecondsRealtime(.45f);
        var origin=banks.targets[3];
        // Stage is a separate rendering layer. Locate the two actual planar scanner sheets.
        var sheets=FindObjectsOfType<MeshRenderer>().Where(r=>r.enabled && r.sharedMaterial && r.sharedMaterial.shader.name=="PrismLive/Laser fan membrane").ToArray();
        if(sheets.Length==0)sheets=FindObjectsOfType<MeshRenderer>().Where(r=>r.enabled && r.sharedMaterial && r.sharedMaterial.HasProperty("_Ribs") && r.sharedMaterial.HasProperty("_GrainBeat")).ToArray();
        Require(sheets.Length>=2,"Both planar laser renderers active");
        var optical=new MaterialPropertyBlock();
        float minSpan=float.MaxValue,maxSpan=0;Quaternion axis=sheets[0].transform.parent.rotation;
        for(int i=0;i<10;i++)
        {
            yield return new WaitForSecondsRealtime(.095f);
            sheets[0].GetPropertyBlock(optical);
            float span=optical.GetVector("_HalfSpan").magnitude;
            minSpan=Mathf.Min(minSpan,span);maxSpan=Mathf.Max(maxSpan,span);
            Require(Vector3.Distance(origin,banks.targets[3])<.004f && Quaternion.Angle(axis,sheets[0].transform.parent.rotation)<.05f,
                "Held moving-head target and fixed fan axis, sample "+(i+1));
        }
        Require(Quaternion.Angle(fixedCaseOrientation,fixedCase.rotation)<.001f,"Scanner enclosure stays bolted to the pipe");
        Require(maxSpan-minSpan>.005f,"Fan opening continues while moving heads hold: "+(maxSpan-minSpan).ToString("F3")+" m");
        Enter("Tilt exact","22");
        yield return new WaitForSecondsRealtime(.35f);
        var corrected=banks.targets[3];
        Require(Vector3.Distance(corrected,origin)>.14f,"Manual tilt changes the held pose at the same beat");
        yield return new WaitForSecondsRealtime(.30f);
        Require(Vector3.Distance(corrected,banks.targets[3])<.004f,"Edited hold stays at the new bearing");
        Enter("Tilt exact","0");yield return new WaitForSecondsRealtime(.20f);
        Press("Quick cool");Press("Motion 7");yield return new WaitForSecondsRealtime(.20f);
        var restaged=banks.targets[3];
        Require((show.GetConductor(0)&128)!=0 && Vector3.Distance(restaged,origin)>.14f,"Taking a new look explicitly updates held aim and preserves hold");
        yield return new WaitForSecondsRealtime(.26f);
        Require(Vector3.Distance(restaged,banks.targets[3])<.004f,"New look stays at the common held beat");
        Press("Motion 2");yield return null;
        var later=show.Packet(41,null);
        Require(held[100]==later[100] && held[101]==later[101] && (held[8]!=later[8] || held[9]!=later[9]),"Immutable held pose, live beat still advancing");
        var ui=FindObjectOfType<LiveDeskUI>();
        ui.midi.Rehearse(0x90|(86<<8)|(127<<16));yield return null;yield return null;
        Require((show.GetConductor(0)&128)==0 && ui.qaMidiProfile,"MIDI note 86 resumes from held position");
        yield return new WaitForSecondsRealtime(.84f);
        Require(Vector3.Distance(origin,banks.targets[3])>.025f,"Movers advance after resume");
        show.ApplyLook(PrismLive.Control.LookFile.Read(saved));
        var restored=show.Packet(40,null);
        Require(restored[100]==held[100] && restored[101]==held[101] && restored[66]==2,"Portable look restores exact frozen pose, including late-join clock word");
        Press("Mover hold");Press("Quick cool");Press("Motion 2");Press("Canopy view");
        yield return new WaitForSecondsRealtime(1.6f);
        camera.Render();
        var canopy=DisplayPhoto(camera.targetTexture,Path.Combine(output,"Canopy.png"));
        var active=FindObjectsOfType<MeshRenderer>().Where(r=>r.enabled && r.sharedMaterial && r.gameObject.layer==29).ToArray();
        foreach(var group in active.GroupBy(r=>r.sharedMaterial.shader.name))
        {
            foreach(var r in group)r.enabled=false;
            camera.Render();
            var solo=DisplayPhoto(camera.targetTexture,null);
            foreach(var r in group)r.enabled=true;
            long sum=0;
            for(int px=0;px<solo.Length/7;px++)sum+=Mathf.Max(0,canopy[px].b-solo[px].b);
            if(sum>50000)notes.AppendLine("Canopy foreground blue channel from "+group.Key+" = "+sum);
        }
        Press("Quick pop");Press("Motion 7");Press("Footprint view");Press("Direct gobo 1");
        yield return new WaitForSecondsRealtime(1.4f);Press("Mover hold");
        camera.Render();DisplayPhoto(camera.targetTexture,Path.Combine(output,"FloorRing.png"));
        Press("Direct gobo 4");yield return null;yield return null;
        camera.Render();DisplayPhoto(camera.targetTexture,Path.Combine(output,"FloorPetals.png"));
        Press("Direct gobo 1");yield return null;
        Press("投影を画像で確認");yield return null;yield return null;Press("Projection capture");
        var photo=FindObjectsOfType<UnityEngine.UI.RawImage>().Single(g=>g.name=="床模様の確認画像");
        var ring=PhotoPixels((RenderTexture)photo.texture,Path.Combine(output,"Ring.png"));
        Press("Patch choice 17 4");Press("Projection capture");
        var flower=PhotoPixels((RenderTexture)photo.texture,Path.Combine(output,"Petals.png"));
        int changed=Enumerable.Range(0,ring.Length).Count(i=>Mathf.Abs(ring[i].r-flower[i].r)+Mathf.Abs(ring[i].g-flower[i].g)+Mathf.Abs(ring[i].b-flower[i].b)>15);
        Require(changed>2000,"Ring/petals differ on "+changed+" actual projected pixels");
        Press("Workspace 15");yield return null;Press("Mover hold");Press("Quick cool");Press("Motion 3");
        yield return new WaitForSecondsRealtime(.9f);
        var fixedTarget=banks.targets[2];
        yield return new WaitForSecondsRealtime(.65f);
        Require(Vector3.Distance(fixedTarget,banks.targets[2])<.015f,"Left-to-right chase uses a fixed aim");
        Press("Quick cool");Press("Continuous fan");Press("Front stage view");
        yield return new WaitForSecondsRealtime(1.5f);
        camera.Render();DisplayPhoto(camera.targetTexture,Path.Combine(output,"Cool.png"));
        Capture("StudioLiveDesk.jpg");
        Press("Quick pop");
        yield return new WaitForSecondsRealtime(1.5f);
        camera.Render();DisplayPhoto(camera.targetTexture,Path.Combine(output,"Pop.png"));

        // Exercise the very same lossy optical route used by the operator monitor.
        Press("Mover hold");
        var word=show.Packet(0,null);
        string movie=Path.Combine(output,"FocusSignal.mp4");
        using(var encoder=new PrismLive.Control.Output(show))
        {
            encoder.Start("",false,"",movie,30);
            encoder.WaitRecording();
        }
        int decoded=0;
        var rgb=new byte[SignalMonitor.Width*SignalMonitor.Height*3];
        var packet=new byte[PrismLive.Control.Show.ConductorColumns];
        using(var receiver=new SignalMonitor(movie))
        {
            float deadline=Time.realtimeSinceStartup+8;
            while(!receiver.Ended && Time.realtimeSinceStartup<deadline)
            {
                if(receiver.Next(rgb) && SignalMonitor.Decode(rgb,packet,false) && packet[66]==2 && packet[100]==word[100] && packet[101]==word[101])decoded++;
                yield return null;
            }
        }
        Require(decoded>=3,"FFmpeg H.264 round trip successfully decoded "+decoded+" checksummed CD2 frames with identical hold position");
        Press("Rear stage view");Press("Mover hold");
        foreach(int look in new[]{9,23}) {
            var exercise=AudienceGobos(look,camera);
            while(exercise.MoveNext())yield return exercise.Current;
        }
    }

    IEnumerator AudienceGobos(int id,Camera camera)
    {
        Press("Choose Focus");yield return null;Press("Focus look "+id);
        var sample=desk.show.CaptureLook();
        sample.conductor[0]|=128;
        var pools=FindObjectsOfType<MeshRenderer>().Where(r=>r.name=="Floor pool" && r.sharedMaterial.shader.name=="PrismLive/Armonia Projection").ToArray();
        Require(pools.Length==8,"Eight native calibrated floor receivers");
        var inks=new MaterialPropertyBlock[pools.Length];
        for(int i=0;i<inks.Length;i++)inks[i]=new MaterialPropertyBlock();
        float best=-1,bestBeat=0;
        for(int frame=0;frame<32;frame++) {
            sample.poseClock=frame*.5f;desk.show.ApplyLook(sample);
            yield return new WaitForSecondsRealtime(.085f);
            float reach=0;
            for(int i=0;i<pools.Length;i++) {
                pools[i].GetPropertyBlock(inks[i]);
                if(!pools[i].enabled || inks[i].GetVector("_HouseSource").w<.5f)continue;
                reach+=pools[i].transform.localScale.y;
            }
            if(reach>best){best=reach;bestBeat=(float)sample.poseClock;}
        }
        sample.poseClock=bestBeat;desk.show.ApplyLook(sample);yield return new WaitForSecondsRealtime(.2f);
        camera.Render();
        string label="HouseLook"+(id+1);
        var after=DisplayPhoto(camera.targetTexture,Path.Combine(output,label+".png"));
        for(int i=0;i<pools.Length;i++) {
            pools[i].GetPropertyBlock(inks[i]);
            var noAttenuation=new MaterialPropertyBlock();
            pools[i].GetPropertyBlock(noAttenuation);
            noAttenuation.SetVector("_HouseSource",Vector4.zero);
            pools[i].SetPropertyBlock(noAttenuation);
        }
        camera.Render();
        var before=DisplayPhoto(camera.targetTexture,Path.Combine(output,label+"-Before.png"));
        for(int i=0;i<pools.Length;i++)pools[i].SetPropertyBlock(inks[i]);
        long difference=0;int affected=0;
        for(int i=0;i<before.Length;i++) {
            int reduction=before[i].r+before[i].g+before[i].b-after[i].r-after[i].g-after[i].b;
            if(reduction>3){affected++;difference+=reduction;}
        }
        notes.AppendLine(label+" grazing phase "+bestBeat+" / changed pixels "+affected+" / mean reduction "+(affected==0?0:difference/(3*affected))+" / footprint "+best);
        Require(best>0 && affected>50,label+" audience-floor projection attenuates verified by same-frame A/B");
        Press("Mover hold");
    }

    // Match the real Canvas back buffer: the programme monitor stores linear HDR.
    static Color32[] DisplayPhoto(RenderTexture programme,string path)
    {
        var target=RenderTexture.GetTemporary(programme.width,programme.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var previousTarget=RenderTexture.active;
        bool previous=GL.sRGBWrite;
        try
        {
            GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;
            Graphics.Blit(programme,target);
            return PhotoPixels(target,path);
        }
        finally
        {
            RenderTexture.active=previousTarget;GL.sRGBWrite=previous;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    static bool ShowValid(byte[] p){return PrismLive.Control.Show.ValidConductorFrame(p);}
}


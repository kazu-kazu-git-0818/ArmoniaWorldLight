using System;
using System.Collections;
using System.IO;
using System.Linq;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class AtelierDeskCheck
{
    bool washCheck;

    IEnumerator RunWashDesk()
    {
        var show=desk.show;
        var stage=FindObjectOfType<LiveStagePreview>();
        var camera=FindObjectsOfType<Camera>().Single(c=>c.targetTexture==desk.Program);
        Press("即時");
        Press("Main cue 1");
        Press("Front stage view");
        Press("Motion 1");
        Enter("Draft BPM","137");
        yield return new WaitForSecondsRealtime(1f);
        var original=show.Packet(12,64);
        int liveTempo=show.Get(6);
        foreach(int mode in new[]{1,2,3,4,5,0})
        {
            Press("Wash alternate "+mode);
            yield return null;
            var packet=show.Packet(12,64);
            for(int i=0;i<103;i++)
                if(i!=99 && packet[i]!=original[i])throw new InvalidDataException("Unexpected change in channel "+i);
            Require(Show.ValidConductorFrame(packet) && packet[99]==mode && show.DraftTempo==137 &&
                show.Get(6)==liveTempo,"Wash "+mode+" selected from main desk; 102 protected wire bytes and tempo draft retained.");
            Require(Key("Wash alternate "+mode).image.color!=Key("Wash alternate "+((mode+1)%6)).image.color,
                "Selection marker follows actual wash mode "+mode);
        }
        for(int period=2;period<=3;period++)
        {
            int beats=PrismShowMotion.SectionBeats(1,period);
            Press("Verse floor "+beats);
            yield return null;
            var packet=show.Packet(12,64);
            for(int i=0;i<103;i++)
            {
                if(i==28 || i==29 || i==31 || i==62 || i==63 || i==85 || i==102)continue;
                if(packet[i]!=original[i])throw new InvalidDataException("Verse floor changed channel "+i);
            }
            Require(show.Get(28)==2 && show.Get(29)==period && show.GetConductor(17)==0 &&
                show.DraftTempo==137 && show.Get(6)==liveTempo && Key("Verse floor "+beats).GetComponentInChildren<Text>().text.Contains("秒"),
                "Verse floor "+beats+" beats, optical mix, BPM, aperture, gobo, avatar and wash retained.");
        }
        Press("Wash alternate 3");yield return null;
        Capture("LiveDesk.jpg");
        Press("Main cue 2");yield return new WaitForSecondsRealtime(.55f);
        Require(!Key("Verse floor 32").interactable && !Key("Verse floor 64").interactable,
            "Verse-only controls unavailable in chorus");
        Press("Wash alternate 4");yield return null;
        var saved=Path.Combine(temporary,"CentreWave.prismlook.json");
        show.CaptureLook().Write(saved,true);
        Press("Wash alternate 0");
        show.ApplyLook(LookFile.Read(saved));yield return null;
        Require(show.GetConductor(31)==4,"Centre-out wave restored from saved look");
        Press("Wash alternate 3");yield return null;
        Press("Choose palette");yield return null;
        Press("Palette card 3");Press("Close palette");
        Press("Mover hold");
        show.SetArenaDensity(3);
        // Isolate the wash so changes from the other five families do not obscure the travel measurement.
        for(int family=0;family<6;family++)if(family!=1)Press("Enable "+family);
        yield return new WaitForSecondsRealtime(.85f);
        var banks=FindObjectOfType<ArenaBankPreview>();
        var ink=new MaterialPropertyBlock();
        float first=0f,last=0f;
        // Prevent the live studio link from replacing the fixed-beat frames during the four readbacks.
        desk.enabled=false;
        for(int phase=0;phase<4;phase++)
        {
            stage.ShowFrame(show.Packet(21,16d+phase));
            yield return new WaitForSecondsRealtime(.04f);
            float weighted=0f,total=0f;
            for(int i=0;i<banks.hardware.Length;i++)
            {
                if(i/6!=1 && i/6!=3)continue;
                banks.hardware[i].GetPropertyBlock(ink);
                float level=ink.GetFloat("_Level");
                weighted+=banks.origins[i].x*level;
                total+=level;
            }
            if(total<.01f)throw new InvalidDataException("Wash heads were unlit");
            float centre=weighted/total;
            if(phase==0)first=centre;
            if(phase==3)last=centre;
            notes.AppendLine("Wash beat "+phase+"; weighted lit position "+centre.ToString("F2")+" m");
            camera.Render();
            DisplayPhoto(camera.targetTexture,Path.Combine(output,"WaveBeat"+phase+".png"));
        }
        Require(last-first>1.0f,"Visible wash moves from left to right: "+(last-first).ToString("F2")+" m");
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-wash-film")>=0)
        {
            const int fps=24;
            int frames=Mathf.RoundToInt(8*60f/liveTempo*fps);
            var directory=Path.Combine(temporary,"WashFilm");
            Directory.CreateDirectory(directory);
            int index=0;
            for(int mode=3;mode<=5;mode++)
            {
                Press("Wash alternate "+mode);
                for(int frame=0;frame<frames;frame++)
                {
                    stage.ShowFrame(show.Packet(index,64d+frame*liveTempo/(60d*fps)));
                    yield return null;
                    camera.Render();
                    DisplayPhoto(camera.targetTexture,Path.Combine(directory,(index++).ToString("D4")+".png"));
                }
            }
            File.WriteAllText(Path.Combine(directory,"segments.txt"),frames.ToString()+"\n"+liveTempo.ToString());
        }
        desk.enabled=true;
    }
}

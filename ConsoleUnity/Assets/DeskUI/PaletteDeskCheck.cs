using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using PrismLive.Control;

public sealed partial class AtelierDeskCheck
{
    bool paletteCheck;

    IEnumerator RunPaletteShelf()
    {
        var show=desk.show;
        var camera=FindObjectsOfType<Camera>().Single(c=>c.targetTexture==desk.Program);
        Press("即時");Press("Quick cool");Press("Front stage view");Press("Mover hold");
        Enter("Draft BPM","137");
        yield return new WaitForSecondsRealtime(.7f);
        Press("Choose palette");yield return null;
        var fan=FindObjectsOfType<MeshRenderer>().First(r=>r.enabled && r.sharedMaterial && r.sharedMaterial.HasProperty("_Ribs") && r.sharedMaterial.HasProperty("_GrainBeat"));
        var ink=new MaterialPropertyBlock();
        var original=show.Packet(12,32);
        int bpm=show.Get(6);
        for(int id=0;id<ShowPalettes.Count;id++) {
            Press("Palette card "+id);
            yield return new WaitForSecondsRealtime(.17f);
            var packet=show.Packet(12,32);
            var snapshot=show.CaptureLook();
            for(int i=0;i<103;i++) {
                if(i>=88 && i<=98)continue;
                if(original[i]!=packet[i])throw new InvalidDataException("Channel "+i+" changed when recalling "+id);
            }
            Require(show.DraftTempo==137 && show.Get(6)==bpm && show.PaletteMatch==id && Show.ValidConductorFrame(packet),"Patch "+(id+1)+" "+ShowPalettes.Name(id)+" / all non-color fields and pending BPM retained");
            var seen=FindObjectsOfType<Text>().Single(t=>t.name=="Palette on air");
            Require(seen.text.Contains(ShowPalettes.Name(id)),"On-air name follows actual RGB values");
            for(int slot=0;slot<3;slot++) {
                int at=90+slot*3;
                int rgb=(packet[at]<<16)|(packet[at+1]<<8)|packet[at+2];
                if(rgb!=ShowPalettes.RGB(id,slot))throw new InvalidDataException("Wrong CD swatch "+id+" slot "+slot);
            }
            fan.GetPropertyBlock(ink);
            float beat=ink.GetFloat("_GrainBeat");
            var expected=ConductorOptics.Tint(snapshot.conductor,Color.white,0,3,beat);
            var actual=ink.GetColor("_Emission");
            var delta=actual-expected;
            Require(Mathf.Abs(delta.r)+Mathf.Abs(delta.g)+Mathf.Abs(delta.b)<.025f,"Laser takes desk gel over legacy cue");
            if(ShowPalettes.Mode(id)==3) {
                Require(ink.GetVector("_DeskRainbow").x>.5f,"Laser fan and impact use continuous full-spectrum A-anchored hue");
                Color next=ConductorOptics.Tint(snapshot.conductor,Color.white,1,3,beat);
                Require(Mathf.Abs(next.r-expected.r)+Mathf.Abs(next.g-expected.g)+Mathf.Abs(next.b-expected.b)>.4f,"Rainbow spans multiple hues from a single anchor");
            } else Require(ink.GetVector("_DeskRainbow").x<.5f,"Legacy spectrum released for manual swatches");
            if(id==1 || id==3 || id==11 || id==15 || id==19 || id==20 || id==ShowPalettes.Count-1) {
                camera.Render();DisplayPhoto(camera.targetTexture,Path.Combine(output,"Stage-"+(id+1)+".png"));
            }
            if(id==14)Capture("PaletteShelf.jpg");
        }
        string saved=Path.Combine(temporary,"PaletteShelf.prismlook.json");
        var savedLook=show.CaptureLook();savedLook.Write(saved,true);
        Press("Close palette");yield return null;
        Enter("RGB 0","#7356A1");yield return null;
        Require(show.PaletteMatch==-1,"Hand-entered color displays Custom");
        Press("Choose palette");yield return null;
        Require(FindObjectsOfType<Text>().Single(t=>t.name=="Palette on air").text.Contains("カスタム"),"Custom readout appears inside shelf");
        Press("Palette card 0");yield return null;
        show.ApplyLook(LookFile.Read(saved));yield return new WaitForSecondsRealtime(.2f);
        Require(show.PaletteMatch==ShowPalettes.Count-1,"Portable save and restore preserves all three RGB slots and mode");
        Press("Palette card 12");yield return null;
        Press("Close palette");yield return null;
        Capture("LiveDeskPalette.jpg");
        var word=show.Packet(0,null);
        string movie=Path.Combine(output,"PaletteSignal.mp4");
        using(var encoder=new PrismLive.Control.Output(show)) {
            encoder.Start("",false,"",movie,30);
            encoder.WaitRecording();
        }
        int verified=0;
        var rgbFrame=new byte[SignalMonitor.Width*SignalMonitor.Height*3];
        var packetBuffer=new byte[Show.ConductorColumns];
        using(var receiver=new SignalMonitor(movie)) {
            float deadline=Time.realtimeSinceStartup+8;
            while(!receiver.Ended && Time.realtimeSinceStartup<deadline) {
                if(receiver.Next(rgbFrame) && SignalMonitor.Decode(rgbFrame,packetBuffer,false) && Show.ValidConductorFrame(packetBuffer) &&
                    Enumerable.Range(88,11).All(n=>packetBuffer[n]==word[n]))verified++;
                yield return null;
            }
        }
        Require(verified>=3,verified+" checksummed H.264 frames reproduce exact RGB and color motion");
        Press("Quick cool");Press("Choose palette");yield return null;Press("Palette card 15");
        Press("Close palette");yield return null;
        Press("Palette count 0");yield return null;
        Require(show.PaletteMatch<0 && show.GetConductor(20)==0,"Cue colors can be restored independently");
    }
}


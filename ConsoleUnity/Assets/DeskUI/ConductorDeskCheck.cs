using System;
using System.Collections;
using System.IO;
using System.Linq;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class AtelierDeskCheck
{
    bool conductorCheck;
    IEnumerator RunConductor()
    {
        var show=desk.show;
        Require(Key("Motion 7")!=null && Key("Workspace 15")!=null,"Launch shows complete live desk");
        Press("即時");Press("Main cue 2");
        for(int i=0;i<7;i++)
        {
            Press("Enable "+i);Require((show.GetConductor(0)&(1<<i))==0,"Disable channel "+i);
            Press("Enable "+i);Press("Strobe "+i);Require((show.GetConductor(1)&(1<<i))!=0,"Strobe channel "+i);
            Press("Strobe "+i);
            foreach(string kind in new[]{"Level ","Noise ","Width "})
            {
                var s=FindObjectsOfType<Slider>().Single(f=>f.name==kind+i);
                var e=Pointer((RectTransform)s.transform,kind=="Noise "?.31f:.71f);
                ExecuteEvents.Execute(s.gameObject,e,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(s.gameObject,e,ExecuteEvents.pointerUpHandler);
            }
            Require(show.GetConductor(2+i)>0 && show.GetConductor(9+i)>50,"Physical fader drag channel "+i);
        }
        for(int i=0;i<8;i++){Press("Motion "+i);Require(show.GetConductor(17)==i,"Motion button "+i);}
        Enter("Noise 1 exact","63");Enter("Tilt exact","-12");Enter("Laser rays exact","19");
        Require(show.GetConductor(3)==63 && show.GetConductor(19)==78 && show.GetConductor(16)==19,"Exact noise, signed angle and laser ray count entry");
        Enter("Tilt exact","0");
        var ui=FindObjectOfType<LiveDeskUI>();
        ui.midi.Rehearse(0xb0|(61<<8)|(80<<16));
        ui.midi.Rehearse(0x90|(71<<8)|(127<<16));yield return null;yield return null;
        Require(show.GetConductor(3)==63 && (show.GetConductor(0)&1)==0 && ui.qaMidiProfile,"Native MIDI queue maps noise CC and channel gate");
        Press("Enable 0");
        Press("Motion 6");Press("Direct gobo 3");Press("Palette count 3");Press("Palette mode 1");
        Press("Swatch 1");yield return null;Press("Gel 7");yield return null;Require(show.GetConductor(25)==0x59,"One-click physical gel swatch picker");
        Enter("RGB 0","#58EFE7");Enter("RGB 1","#535FFC");Enter("RGB 2","#FF71C3");
        Press("Wash alternate 1");
        int previous=show.Get(6);double beat=show.Beat;
        Enter("Draft BPM","137");
        Require(show.Get(6)==previous && show.DraftTempo==137 && show.Beat>=beat,"Editing 137 BPM leaves live clock running");
        Press("SET ・ 1拍目");Require(show.Get(6)==137 && show.Beat<.5,"SET applies draft and restarts beat zero");
        yield return new WaitForSecondsRealtime(1.25f);
        EventSystem.current.SetSelectedGameObject(null);
        Capture("StudioLiveDesk.jpg");
        var bloom=FindObjectOfType<ConductorBloom>();var camera=bloom.GetComponent<Camera>();
        float original=bloom.amount;
        bloom.amount=0;camera.Render();var noBloom=PhotoPixels(camera.targetTexture,Path.Combine(output,"BloomOff.png"));
        bloom.amount=.85f;camera.Render();var withBloom=PhotoPixels(camera.targetTexture,Path.Combine(output,"Bloom85.png"));
        bloom.amount=original;
        int brightened=Enumerable.Range(0,noBloom.Length).Count(i=>
            withBloom[i].r+withBloom[i].g+withBloom[i].b>noBloom[i].r+noBloom[i].g+noBloom[i].b+6);
        Require(brightened>100,"Same-frame bloom A/B: "+brightened+" output pixels brightened by >6 RGB steps");
        Enter("Draft BPM","151");yield return null;
        Capture("StudioPendingTempo.jpg");
        Require(FindObjectOfType<ConductorBloom>().enabled,"Final optical bloom on programme camera");
        byte[] packet=show.Packet(73,12.75);
        Require(packet.Length>=104 && Show.ValidConductorFrame(packet) && packet[85]==6 && packet[88]==3 && packet[90]==88,"Bound 104-column frame includes selected motion and gel");
        string path=Path.Combine(temporary,"desk.prismlook.json");show.CaptureLook().Write(path,true);
        show.SetConductor(17,1);show.ApplyLook(LookFile.Read(path));
        Require(show.GetConductor(17)==6 && show.GetConductor(22)==88,"Portable preset restores complete desk");
        Press("配信・URL設定");yield return null;
        Require(FindObjectsOfType<InputField>().Any(f=>f.name.Contains("URL")||f.name.Contains("RTMP")),"Dedicated URL page reachable");
        Press("Workspace 15");yield return null;
        string movie=Path.Combine(output,"ConductorSignal.mp4");
        using(var encoder=new Output(show))
        {
            encoder.Start("",false,"",movie,24);
            encoder.WaitRecording();
        }
        Require(File.Exists(movie) && new FileInfo(movie).Length>6000,"Encoded composite supplied to external decode check");
    }
}
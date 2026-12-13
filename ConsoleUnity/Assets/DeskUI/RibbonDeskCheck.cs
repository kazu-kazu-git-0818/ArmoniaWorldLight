using System;
using System.Collections;
using System.IO;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class EncoreDeskCheck
{
    IEnumerator CheckRibbon()
    {
        Directory.CreateDirectory(folder);
        report=Path.Combine(folder,"ribbon-desk.txt");
        File.WriteAllText(report,"Prism Live Ribbon / Windows desk / "+DateTime.UtcNow.ToString("u")+Environment.NewLine);
        while((desk=FindObjectOfType<StudioLink>())==null || GameObject.Find("Prism Live control surface")==null)yield return null;
        ui=FindObjectOfType<LiveDeskUI>();
        yield return new WaitForSecondsRealtime(1.5f);
        ArenaCodecCheck();
        RibbonCodec();
        yield return RibbonMidi();
        // Set the recording path through the live output page.
        string pending=Path.Combine(folder,"RibbonTake-"+Guid.NewGuid().ToString("N")+".mp4");
        Press(1329,103);yield return Painted();
        var input=Click(1110,485).GetComponent<InputField>();
        Require(input!=null && input.name=="録画先","Recording input unreachable.");
        input.text=pending;input.onEndEdit.Invoke(pending);input.DeactivateInputField();
        Press(294,33);yield return Painted();
        Pad(4);Press(1195,476);
        Press(1130,103);yield return Painted();
        Press(1290,367);
        Require(desk.show.Get(17)==1 && desk.show.Get(23)==65 && desk.show.Get(21)==14 && desk.show.Get(22)==78,"Twin membrane preset failed.");
        Press(1318,33);
        Require(desk.Active,"Windows encoder did not start: "+desk.Status);
        yield return Received(()=>desk.ReceivedVersion==5 && desk.ReceivedLaser==1 && desk.ReceivedBarMode==0,"PL5 two-core/steady");
        yield return RibbonScreen("ribbon-laser-desk");
        for(int n=2;n<=4;n++)
        {
            Press(934+n*106,405);
            int desired=n;
            yield return Received(()=>desk.ReceivedLaser==desired,"laser cores per scanner "+(1<<n));
        }
        Press(294,33);yield return Painted();Press(1105,151);yield return Painted();
        for(int n=1;n<=3;n++)
        {
            int desired=n;
            Press(945+n*134,196);
            Press(945+n*134,458);
            Press(935+n*107,352);
            Require(desk.show.BarMode==n && desk.show.colorScheme==n && desk.show.Bloom==n*25,"Pointer choice did not reach bar/color/bloom.");
            yield return Received(()=>desk.ReceivedBarMode==desired && desk.ReceivedBloom==desired*25 && desk.ReceivedScheme==desired,"bar / color / bloom "+n);
            if(n==3)yield return RibbonScreen("ribbon-bars-desk");
        }
        Press(1000,254);
        Require((desk.show.Packet(6,null)[25]&16)!=0,"One-shot did not start.");
        yield return Received(()=>desk.ReceivedFlash,"single white override");
        yield return Received(()=>!desk.ReceivedFlash && desk.ReceivedBarMode==3,"flash returned to vertical chase");
        Press(945,196);
        Press(935,352);
        Press(945,458);
        yield return Received(()=>desk.ReceivedScheme==0 && desk.ReceivedBarMode==0 && desk.ReceivedBloom==0,"steady / glow off");
        Press(1318,33);
        Require(File.Exists(pending) && new FileInfo(pending).Length>100000,"H.264 recording not finalized: "+desk.Status);
        RecordingFile.Publish(pending,Path.Combine(folder,"ribbon-signal.mp4"),true);
        Pass("All selections and flash were operated through uGUI pointer raycasts and independently received from compressed HLS. ribbon-signal.mp4 is the corresponding published video.");
        Pass("VERDICT PASS");
    }

    IEnumerator RibbonScreen(string name)
    {
        yield return new WaitForEndOfFrame();
        // Hidden-player QA must explicitly render the real program camera before the Canvas.
        Camera stageCamera=null;
        foreach(var cam in FindObjectsOfType<Camera>()) if(cam.targetTexture==desk.Program)stageCamera=cam;
        Require(stageCamera!=null,"Program camera missing.");
        stageCamera.Render();
        Texture2D image=CaptureDisplay();
        try
        {
            int lit=0;
            for(int x=80;x<800;x+=10)
                for(int y=250;y<615;y+=10)
                    if(image.GetPixel(x*image.width/1440,y*image.height/810).maxColorComponent>.24f)lit++;
            Require(lit>30,"Operator image lacks visible stage optics ("+lit+" samples).");
            File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());
        }
        finally {Destroy(image);}
    }

    IEnumerator RibbonMidi()
    {
        var saved=new string[28];
        for(int i=0;i<saved.Length;i++)saved[i]=ui.MidiKey(i).ToString();
        var restored=LiveDeskUI.ReadMidiBindings(string.Join(",",saved));
        Require(restored!=null && restored.Length==LiveDeskUI.MidiActions.Length,"Old MIDI profile failed to migrate.");
        for(int i=0;i<saved.Length;i++)Require(restored[i]==ui.MidiKey(i),"Lost MIDI mapping "+i);
        ui.midi.Rehearse(0xB0|(24<<8)|(127<<16));ui.midi.Rehearse(0xB0|(25<<8)|(127<<16));
        ui.midi.Rehearse(0xB0|(26<<8)|(127<<16));ui.midi.Rehearse(0xB0|(27<<8)|(127<<16));
        ui.midi.Rehearse(0x90|(64<<8)|(110<<16));
        yield return null;yield return null;
        var show=desk.show;
        Require(show.BarMode==3 && show.Bloom==100 && show.colorScheme==3 && show.Get(17)==4 && (show.Packet(6,null)[25]&16)!=0,
            "WinMM rehearsal queue did not reach the new controls.");
        show.SetBarMode(0);show.SetBloom(50);show.SetColorScheme(0);
        yield return new WaitForSecondsRealtime(.25f);
        Require((show.Packet(7,null)[25]&16)==0,"Flash latch remained asserted.");
        Pass("28 inherited MIDI mappings retained; synthetic Note64 and CC24–27 traversed production input queue.");
    }

    void RibbonCodec()
    {
        var show=new Show();
        var rgb=new byte[SignalMonitor.Width*SignalMonitor.Height*3];
        var decoded=new byte[32];
        for(int bar=0;bar<4;bar++)
        for(int scheme=0;scheme<4;scheme++)
        for(int glow=0;glow<=100;glow+=5)
        {
            show.SetBarMode(bar);show.SetColorScheme(scheme);show.SetBloom(glow);
            show.Put(12,4);show.Put(25,3);
            byte[] packet=show.Packet(glow,0);
            Require(DecodeFixture(packet,rgb,decoded) && decoded[4]==5 && decoded[12]==((glow/5)<<3|4) &&
                decoded[25]==(scheme<<5|bar<<2|3),"PL5 lost a legal field.");
        }
        byte[] bad=show.Packet(99,0);
        bad[12]=168;
        Require(!DecodeFixture(bad,rgb,decoded),"Out-of-range bloom accepted with valid CRC.");
        bad[12]=0;bad[25]=128;
        Require(!DecodeFixture(bad,rgb,decoded),"Reserved PL5 bit accepted.");
        bad[25]=0;
        Require(DecodeFixture(bad,rgb,decoded),"Fresh valid fixture failed.");
        // Flip a CRC bit at its actual cell in the decoded RGB raster.
        int x=(2*31+1)*SignalMonitor.Width/256, y=SignalMonitor.Height/144;
        int k=(y*SignalMonitor.Width+x)*3+1;
        rgb[k]=(byte)(255-rgb[k]);
        Require(!SignalMonitor.Decode(rgb,decoded,false),"Corrupt CRC accepted.");
        Pass("336 PL5 combinations independently decoded; legacy PL1–4, reserved bits, excessive bloom and corrupted CRC checked.");
    }
}

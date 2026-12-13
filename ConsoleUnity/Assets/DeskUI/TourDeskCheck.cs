using System;
using System.Collections;
using System.IO;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class EncoreDeskCheck
{
    IEnumerator CheckTour()
    {
        Directory.CreateDirectory(folder);
        report=Path.Combine(folder,tourViews?"tour-stage-view.txt":feedOnly?"tour-feed.txt":"tour-desk.txt");
        File.WriteAllText(report,"Prism Live Studio Tour / Windows / "+DateTime.UtcNow.ToString("u")+Environment.NewLine);
        while((desk=FindObjectOfType<StudioLink>())==null || GameObject.Find("Prism Live control surface")==null)yield return null;
        ui=FindObjectOfType<LiveDeskUI>();
        yield return new WaitForSecondsRealtime(1.5f);
        if(tourViews){yield return ArenaReplay(true);Pass("VERDICT PASS");yield break;}
        if(feedOnly){yield return TourFeed();yield break;}
        VerifyTourSchedule();
        Pass("515 fixed musical samples from beat 0 through the held finale. Every one of the 32 wire bytes including CRC matched after independently disturbing and restarting the show twice.");
        ArenaCodecCheck();yield return CheckArenaMidi();
        Tempo(137);
        Press(722,100);yield return Painted();
        Press(1013,631);yield return Painted();
        Require(!desk.Active && desk.show.ReadTour().Playing && desk.show.Get(6)==137,"Desk rehearsal failed to retain entered tempo.");
        Press(809,101);
        Require(!desk.show.ReadTour().Playing && desk.show.Get(10)==0,"Manual takeover changed current stage look.");
        Press(1013,631);Press(1132,33);
        Require(!desk.show.ReadTour().Playing && desk.show.Get(27)==1,"Blackout left automated cues running.");
        Press(1132,33);
        Press(294,33);yield return Painted();
        Tempo(128);
        for(int take=0;take<2;take++)
        {
            string pending=Path.Combine(folder,"TourTake-"+Guid.NewGuid().ToString("N")+".mp4");
            Press(1329,103);yield return Painted();
            var field=Click(1110,485).GetComponent<InputField>();
            Require(field!=null && field.name=="録画先","Record path did not receive a pointer event.");
            field.text=pending;field.onEndEdit.Invoke(pending);field.DeactivateInputField();
            Press(722,100);yield return Painted();
            Press(606,101);
            Require(desk.Active && desk.show.ReadTour().Playing && desk.show.Beat<.5,"One-button live start did not reset the show clock.");
            double started=Time.realtimeSinceStartupAsDouble;
            var seen=new bool[Show.TourPads.Length];bool shot=false;
            BeginAimCapture();
            while(Time.realtimeSinceStartupAsDouble-started<30.5)
            {
                RecordAim(take);
                for(int i=0;i<seen.Length;i++)
                {
                    if(!seen[i] && desk.Signal && desk.ReceivedVersion==4 && desk.ReceivedCue==Show.TourPads[i])
                    {seen[i]=true;Pass(string.Format("Take {0}, {1:F3} s H.264 return cue {2}.",take+1,Time.realtimeSinceStartupAsDouble-started,desk.ReceivedCue));}
                }
                if(take==0 && !shot && desk.show.ReadTour().Row==3 && seen[3])
                {shot=true;yield return ScreenShot("tour-studio");}
                yield return null;
            }
            foreach(bool found in seen)Require(found,"Missing received chapter on pass "+(take+1));
            Require(desk.show.ReadTour().Finished && !desk.show.ReadTour().Playing && desk.show.Get(10)==5,"The finale did not hold after 64 beats.");
            Press(1318,33);
            Require(File.Exists(pending) && new FileInfo(pending).Length>1000000,"Encoder failed to close the live recording: "+desk.Status);
            string name=take==0?"tour-signal.mp4":"tour-repeat.mp4";
            RecordingFile.Publish(pending,Path.Combine(folder,name),true);
            Pass("Live Windows output committed "+name+" after the full 16-bar score.");
        }
        VerifyAimReplay();
        // Manual pad selection must also cancel the automatic score when quantization is enabled.
        Press(1013,631);Press(293,33);yield return Painted();
        Press(375,789);Pad(6);
        Require(!desk.show.ReadTour().Playing && desk.show.ReadCueStatus().Pending==6,"A manual cue failed to take over.");
        Press(1087,790);
        Require(desk.show.ReadCueStatus().Current==6 && desk.show.ReadCueStatus().Pending<0,"Manual GO failed.");
        Pass("Real controls: chosen BPM preserved, desk-only rehearsal, manual takeover, immediate blackout, quantized pad override and GO.");
        File.AppendAllText(report,"VERDICT PASS"+Environment.NewLine);
    }

    static void VerifyTourSchedule()
    {
        var show=new Show();
        byte[][] reference=null;
        for(int pass=0;pass<2;pass++)
        {
            show.Put(6,147);show.SetArenaDensity(3);show.SetArenaLook(5);show.ToggleFx(2);
            show.ChoosePad(11);show.Put(27,1);show.StartTour();
            var data=new byte[64*8+3][];
            for(int i=0;i<data.Length;i++)
            {
                double beat=i/8d;
                var packet=show.Packet(i,beat);data[i]=packet;
                int row=0;
                while(row+1<Show.TourBeats.Length && beat>=Show.TourBeats[row+1])row++;
                Require(packet[4]==4 && packet[6]==147 && packet[10]==Show.TourPads[row] &&
                    (packet[27]&1)==0 && (packet[24]>>4)==0 && (packet[28]>>3)==0,
                    "Tour packet mismatch at beat "+beat);
                if(reference!=null)
                    for(int n=0;n<32;n++)Require(reference[i][n]==packet[n],"Restarts differed at beat "+beat+", channel "+n);
            }
            reference=data;
        }
    }

    IEnumerator TourFeed()
    {
        string control=Path.Combine(folder,"tour-feed-control.txt");
        File.WriteAllText(control,"opening");
        Press(293,33);yield return Painted();
        Tempo(128);Pad(0);Press(1318,33);
        Require(desk.Active,"Could not open the native test feed.");
        yield return Received(()=>desk.ReceivedVersion==4 && desk.ReceivedCue==0,"tour PL4 opening ready on port 17850");
        string last="opening";int prior=-1;
        while(true)
        {
            string command=File.ReadAllText(control).Trim();
            if(command=="stop")break;
            if(command!=last)
            {
                if(command.StartsWith("go",StringComparison.Ordinal))Press(606,101);
                else if(command=="manual")Press(809,101);
                else if(command=="blackout")Press(1132,33);
                last=command;
                Pass("Native request "+command+" at "+DateTime.Now.ToString("HH:mm:ss.fff"));
            }
            if(desk.Signal && desk.ReceivedCue!=prior){prior=desk.ReceivedCue;Pass("HLS received cue "+prior+" at "+DateTime.Now.ToString("HH:mm:ss.fff"));}
            yield return new WaitForSecondsRealtime(.05f);
        }
        Press(1318,33);Pass("Native HLS feed closed.");
    }
}

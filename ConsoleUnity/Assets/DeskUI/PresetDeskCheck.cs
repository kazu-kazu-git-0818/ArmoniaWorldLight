using System;
using System.Collections;
using System.IO;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class EncoreDeskCheck
{
    bool presetCheck;

    void LookField(string path)
    {
        var field=Click(1101,448).GetComponent<InputField>();
        Require(field && field.name=="プリセットファイル","Preset path field unavailable.");
        field.text=path;field.onEndEdit.Invoke(path);field.DeactivateInputField();
    }

    static bool EqualLooks(LookFile first,LookFile second)
    {
        foreach(var pair in first.settings)
            if(!second.settings.TryGetValue(pair.Key,out int v) || pair.Value!=v)return false;
        return first.settings.Count==second.settings.Count;
    }

    IEnumerator CheckSectionHandoffs()
    {
        var show=desk.show;
        Require(show.ReadCueStatus().Timing==Show.CueTiming.NextBar,"Startup should use the next bar.");
        Press(805,733);
        Press(968,266);
        Require(show.ReadCueStatus().Pending==12 && desk.looks.Slot==1,"Intro failed to queue from Verse.");
        Press(1328,266);
        Require(show.ReadCueStatus().Pending==14 && show.ReadCueStatus().Stage==1,"Chorus failed to replace pending Intro.");
        yield return RibbonScreen("showflow-studio-standby");
        Press(1310,788);
        Require(show.ReadCueStatus().Pending<0 && show.ReadCueStatus().Stage==1,"Cancel changed live Verse.");
        Press(805,733);Press(968,266);
        float limit=Now+3f;
        while(show.ReadCueStatus().Stage==1 && Now<limit)yield return null;
        Require(show.ReadCueStatus().Stage==0 && show.Beat>=4d && show.Beat<4.7d,"Intro did not take on the downbeat.");
        yield return new WaitForSecondsRealtime(.55f);
        Press(275,788);Press(805,733);
        ui.midi.Rehearse(0x90|(67<<8)|(110<<16));
        yield return null;yield return null;
        Require(show.ReadCueStatus().Pending==14,"MIDI Note 67 failed to queue Expo chorus.");
        limit=Now+1.2f;
        while(show.ReadCueStatus().Stage==0 && Now<limit)yield return null;
        Require(show.ReadCueStatus().Stage==2 && show.Beat>=1d && show.Beat<1.7d,"MIDI did not take on next beat.");
        yield return new WaitForSecondsRealtime(.12f);
        int atCut=show.Packet(1,null)[13];
        Press(1148,266);Press(1083,788);
        Require(show.ReadCueStatus().Stage==1 && show.ReadCueStatus().Pending<0 &&
            Mathf.Abs(atCut-show.Packet(2,null)[13])<=3,"GO/re-take jumped levels or kept song pending.");
        yield return new WaitForSecondsRealtime(.58f);
        Require(show.Packet(3,null)[13]==desk.looks.Get(0,1).settings["level"],"Rapid retake did not settle on the new level.");
        Pass("EASY pad replacement/cancel, next-bar downbeat, next-beat MIDI Note 67, GO and interrupted fade verified on the shipped Windows canvas.");
        Press(173,788);Press(1328,266);yield return new WaitForSecondsRealtime(.65f);
        var bank=FindObjectOfType<ArenaBankPreview>();var stage=desk.GetComponent<LiveStagePreview>();
        var fixedFan=stage.deckMin.root.Find("Fixed laser 1");
        Quaternion initialFan=fixedFan.localRotation;
        Vector3 first=bank.targets[0];float travelled=0,drift=0;float steady=bank.gains[0],variation=0;
        limit=Now+1.95f;
        while(Now<limit){
            travelled=Mathf.Max(travelled,Vector3.Distance(first,bank.targets[0]));
            drift=Mathf.Max(drift,Quaternion.Angle(initialFan,fixedFan.localRotation));
            variation=Mathf.Max(variation,Mathf.Abs(bank.gains[0]-steady));
            yield return null;
        }
        Require(bank.activeCount==24 && travelled>1f && drift<.04f && variation<.001f,"Chorus movement / still fan / steady trim failed.");
        Pass("Expo chorus preview active 8 heads + "+bank.activeCount+" beams; auxiliary 1 displaced "+travelled.ToString("F2")+" m, scanner drift "+drift.ToString("F3")+" deg, fixture level range "+variation.ToString("F4")+".");
        yield return RibbonScreen("showflow-studio-chorus");
        Press(1148,266);yield return new WaitForSecondsRealtime(.65f);
    }

    IEnumerator CheckScenery(Transform stage,int room)
    {
        var current=stage.Find("Concert preview "+room);
        Require(current && current.gameObject.activeInHierarchy,"Inactive concert set in venue "+room);
        int visible=0;
        foreach(Animator motor in stage.GetComponentsInChildren<Animator>())
            if(motor.name.StartsWith("Concert preview ",StringComparison.Ordinal))visible++;
        int panels=current.GetComponentsInChildren<MeshRenderer>().Length;
        int expected=room==0?5:room==1?7:11;
        Require(visible==1 && panels==expected,"Wrong scenic assembly or renderer count in venue "+room);
        var parts=current.Find("Concert set");
        var angles=new Quaternion[parts.childCount];
        for(int i=0;i<angles.Length;i++)angles[i]=parts.GetChild(i).localRotation;
        float maximum=0f,limit=Now+1.35f;
        while(Now<limit)
        {
            for(int i=0;i<angles.Length;i++)
                maximum=Mathf.Max(maximum,Quaternion.Angle(angles[i],parts.GetChild(i).localRotation));
            yield return null;
        }
        Require(maximum>1f,"Stationary scenic assemblies in venue "+room);
        Pass("Live "+StageLookLibrary.Venues[room]+" set: one active controller, "+panels+" renderers; scenic rotation moved "+maximum.ToString("F1")+" degrees.");
    }

    IEnumerator CheckPreset()
    {
        Directory.CreateDirectory(folder);
        report=Path.Combine(folder,"graded-studio.txt");
        File.WriteAllText(report,"Prism Live Studio Showflow / Windows player / "+DateTime.UtcNow.ToString("u")+Environment.NewLine);
        while((desk=FindObjectOfType<StudioLink>())==null || GameObject.Find("Prism Live control surface")==null)yield return null;
        ui=FindObjectOfType<LiveDeskUI>();
        yield return new WaitForSecondsRealtime(1.4f);
        string presets=Path.Combine(Application.streamingAssetsPath,"Presets");
        var legacy=LookFile.Read(Path.Combine(presets,"Flat-hold.prismlook.json"));
        var grades=new LookFile[3];
        for(int i=0;i<grades.Length;i++)grades[i]=LookFile.Read(Path.Combine(presets,StageLookLibrary.Files[0][i]+".prismlook.json"));
        Require(EqualLooks(grades[1],desk.show.CaptureLook()),"Cold start does not match Verse.");
        Pass("All 31 startup values match the shipping Verse portable file.");
        string sandbox=Path.Combine(Path.GetTempPath(),"Prism-Showflow-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sandbox);
        string exported=Path.Combine(sandbox,"保存テスト.prismlook.json"), copied=Path.Combine(sandbox,"他会場.prismlook.json"), broken=Path.Combine(sandbox,"invalid.prismlook.json");
        string pending=Path.Combine(folder,"GradedTake-"+Guid.NewGuid().ToString("N")+".mp4");
        try
        {
            yield return CheckSectionHandoffs();
            for(int room=0;room<3;room++)
            {
                Press(970+room*180,190);yield return Painted();
                var monitor=desk.GetComponent<LiveStagePreview>();
                var rig=FindObjectOfType<ArenaBankPreview>();
                var deck=monitor.deckMin.root.Find("Main deck");
                Vector3 mouth=Vector3.up*PrismVenueMounts.DeckHeight[room];
                Require(deck!=null && Mathf.Abs(deck.localScale.x-PrismVenueMounts.Width[room])<.001f &&
                    Mathf.Abs((monitor.deckMax.localPosition-monitor.deckMin.localPosition).x-PrismVenueMounts.Width[room])<.001f &&
                    Mathf.Abs(deck.localScale.z-PrismVenueMounts.Depth[room])<.001f,"Preview deck dimensions "+room);
                for(int i=0;i<8;i++)Require(Vector3.Distance(monitor.nativeOrigins[i],mouth+PrismVenueMounts.Native(room,i))<.001f,"Native mount "+i);
                for(int i=0;i<24;i++)Require(Vector3.Distance(rig.pivots[i].localPosition,mouth+PrismVenueMounts.Auxiliary(room,i))<.001f,"Auxiliary mount "+i);
                for(int i=0;i<2;i++)Require(Vector3.Distance(deck.parent.Find("Fixed laser "+(i+1)).localPosition,mouth+PrismVenueMounts.Scanner(room,i))<.001f,"Scanner mount "+i);
                for(int i=0;i<3;i++)
                {
                    Press(968+i*180,266);yield return new WaitForSecondsRealtime(.68f);
                    var file=LookFile.Read(Path.Combine(presets,StageLookLibrary.Files[room][i]+".prismlook.json"));
                    Require(EqualLooks(file,desk.show.CaptureLook()),"EASY failed to recall all fields for "+room+"/"+i);
                }
                yield return CheckScenery(deck.parent,room);
                yield return RibbonScreen("graded-studio-venue-"+room);
            }
            Press(970,190);Press(1148,266);yield return new WaitForSecondsRealtime(.6f);
            yield return RibbonScreen("graded-studio-easy");
            Pass("All nine EASY parts matched all 31 fields of their shipping files. Three deck sizes and all 102 native/auxiliary/scanner mount positions confirmed.");
            Press(1351,151);yield return Painted();Press(1350,155);Press(1150,199);Press(465,731);
            Press(1004,599);
            var custom=desk.show.CaptureLook();
            var reopened=new StageLookLibrary(presets,desk.stageProfilePath,error=>{throw new Exception(error);});
            Require(EqualLooks(reopened.Get(2,1),custom) && EqualLooks(reopened.Get(0,1),grades[1]),"Venue-slot persistence or isolation failed.");
            Press(1350,599);Press(1350,599);
            Require(!desk.looks.Modified && desk.show.Get(25)==2,"Restoring the factory slot failed.");
            string renamed=Path.Combine(sandbox,"別会場の開演.prismlook.json");
            File.Copy(Path.Combine(presets,StageLookLibrary.Files[1][0]+".prismlook.json"),renamed);
            LookField(renamed);Press(1014,504);yield return Painted();
            Require(desk.looks.Bank==1 && desk.looks.Slot==0 && Mathf.Abs(desk.GetComponent<LiveStagePreview>().deckMax.localPosition.x-13f)<.001f,"Renamed portable venue didn't select stage geometry.");
            File.Delete(renamed);
            Pass("Renamed Wide intro file selected its own venue geometry and slot on import; metadata is filename independent.");
            Press(1074,155);Press(294,33);yield return Painted();
            Pass("Custom club slot saved on disk, reloaded through a fresh library and recalled. Factory restored by explicit twice-pressed control. Other venues retained original data.");
            Tempo(150);
            Press(1250,103);yield return Painted();Press(1350,271);Press(1150,530);Press(1285,392);
            Press(1132,33);Press(294,33);yield return Painted();
            double before=desk.show.Beat;
            Press(968,266);yield return Painted();
            Require(desk.show.Get(27)==1 && desk.show.Get(6)==150 && desk.show.Beat>=before &&
                desk.show.performers.Formation==3 && desk.show.performers.Solo==3 && desk.show.performers.Tracking,
                "Lighting recall changed blackout, beat clock, BFS tempo or five-performer setup.");
            Pass("EASY lighting recall preserved blackout, operator 150 BPM, running beat, five performers, solo 3 and tracking.");
            Press(1351,151);yield return Painted();
            Press(1150,199);LookField(exported);Press(1288,504);
            var saved=LookFile.Read(exported);
            Require(EqualLooks(saved,desk.show.CaptureLook()),"Saved lighting differs from live desk.");
            File.Copy(exported,copied);
            Press(1322,199);Press(1288,504);
            Require(EqualLooks(saved,LookFile.Read(exported)),"Unconfirmed file overwrite.");
            Press(1288,504);
            Require(EqualLooks(desk.show.CaptureLook(),LookFile.Read(exported)),"Confirmed overwrite failed.");
            LookField(copied);Press(1014,504);
            Require(desk.show.Get(27)==1 && EqualLooks(saved,desk.show.CaptureLook()),"Full-file recall changed blackout or lost fields.");
            string json=File.ReadAllText(copied);
            File.WriteAllText(broken,json.Replace("\"minimumWidth\": 12","\"minimumWidth\": 99"));
            Require(File.ReadAllText(broken)!=json,"Invalid-file injection failed.");
            LookField(broken);Press(1014,504);
            Require(EqualLooks(saved,desk.show.CaptureLook()),"Invalid file changed live state.");
            LookField(Path.Combine(presets,"Flat-hold.prismlook.json"));Press(1014,504);
            Require(EqualLooks(legacy,desk.show.CaptureLook()) && desk.show.Get(27)==1,"Legacy v1 file mismatch.");
            Pass("Confirmed v1 Flat-hold import, five-person file copies, overwrite confirmation, range validation and latched blackout.");
            LookField(Path.Combine(presets,StageLookLibrary.Files[0][1]+".prismlook.json"));Press(1014,504);Press(1132,33);
            yield return Painted();yield return RibbonScreen("graded-studio-presets");
            Press(1329,103);yield return Painted();
            var input=Click(1110,485).GetComponent<InputField>();
            Require(input && input.name=="録画先","Actual recording path missing.");
            input.text=pending;input.onEndEdit.Invoke(input.text);input.DeactivateInputField();
            Press(294,33);yield return Painted();Press(968,266);yield return new WaitForSecondsRealtime(.68f);Press(1318,33);
            Require(desk.Active,"Local H.264 encoder failed to start: "+desk.Status);Pass("Actual HLS listener: "+desk.Url);
            for(int i=0;i<3;i++)
            {
                int index=i;
                if(i!=0)Press(968+i*180,266);
                var s=grades[i].settings;
                yield return Received(()=>desk.ReceivedVersion==5 && desk.ReceivedCue==s["cue"] &&
                    desk.ReceivedShape==12 && desk.ReceivedLaser==s["laserCountMode"] &&
                    desk.ReceivedDensity==s["extraBeams"] && desk.ReceivedBloom==s["bloom"] && desk.ReceivedScheme==s["colourScheme"],
                    "H.264 return "+StageLookLibrary.Titles[0][index]);
                yield return new WaitForSecondsRealtime((2<<s["division"])*60f/s["bpm"]+.35f);
            }
            Press(1318,33);
            Require(File.Exists(pending) && new FileInfo(pending).Length>150000,"Actual recorded video missing.");
            RecordingFile.Publish(pending,Path.Combine(folder,"graded-studio-signal.mp4"),true);
            Pass("All three live looks returned through real local PL5/H.264 output and recorded for the VRChat receiver.");
            Pass("VERDICT PASS");
        }
        finally
        {
            foreach(string file in new[]{exported,copied,broken,pending})if(File.Exists(file))File.Delete(file);
            if(Directory.Exists(sandbox))Directory.Delete(sandbox);
        }
    }
}

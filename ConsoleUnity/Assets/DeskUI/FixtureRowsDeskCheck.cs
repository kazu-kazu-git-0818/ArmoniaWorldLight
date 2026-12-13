using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class AtelierDeskCheck
{
    static bool RefRow(byte[] rows,int id,params int[] expected)
    {
        for(int k=0;k<7;k++)if(rows[(id-1)*7+k]!=expected[k])return false;
        return true;
    }
    static bool DemoRows(byte[] raw)
    {
        return RefRow(raw,1,15,52,112,255,0,0,30) && RefRow(raw,2,15,126,73,0,0,255,80)
            && RefRow(raw,34,12,0,0,255,104,200,0) && Enumerable.Range(2,31).All(id=>raw[id*7]==0);
    }
    IEnumerator RunFixtureRows()
    {
        var show=desk.show;
        Press("即時");Press("Main cue 2");yield return new WaitForSecondsRealtime(.7f);
        Press("Open fixture sheet");yield return null;
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-fixture-rows-resume")>=0){
            Press("Executor surface");yield return null;Press("Exec bank 0");Press("Exec pad 1");yield return null;
            Require(DemoRows(show.FixtureRowsCopy()) && show.PatchCopy()[6]==14,"Fresh Windows process / executor A1 replays all 34 attributes, fixture 34 at explicit zero and fade 1.4s.");
            Press("Fixture sheet surface");yield return null;Press("Sheet ID 2");
            Require(FindObjectsOfType<InputField>().Single(f=>f.name=="Fixture sheet value 6").text=="80","Restored cue values follow the fixture being edited.");
            yield break;
        }
        int[] oldProgram=show.ProgramCopy(),oldPatch=show.PatchCopy();
        var untouched=show.FixtureRowsCopy();
        Require(untouched.All(v=>v==0),"Clean show starts with every fixture following its existing look.");
        Press("Sheet ID 1");Enter("Fixture sheet value 1","-38");Enter("Fixture sheet value 2","22");
        Enter("Fixture sheet value 3","255");Enter("Fixture sheet value 4","0");Enter("Fixture sheet value 5","0");Enter("Fixture sheet value 6","30");
        Press("Sheet ID 2");Enter("Fixture sheet value 1","36");Enter("Fixture sheet value 2","-17");
        Enter("Fixture sheet value 3","0");Enter("Fixture sheet value 4","0");Enter("Fixture sheet value 5","255");Enter("Fixture sheet value 6","80");
        Press("Sheet ID 34");Press("Sheet swatch 7");Enter("Fixture sheet value 6","0");
        Press("Sheet ID 1");
        Require(FindObjectsOfType<InputField>().Single(f=>f.name=="Fixture sheet value 1").text=="-38" && FindObjectsOfType<InputField>().Single(f=>f.name=="Fixture sheet value 6").text=="30","Reselecting FIX 01 restores its own aim/dimmer, independent of FIX 02 and 34.");
        Enter("Fixture sheet fade","1.4");
        Press("Program slot 0");Enter("Motion cue name","紅と蒼の対面");Press("Store motion cue");
        Require(show.FixtureRowsCopy().SequenceEqual(untouched) && show.ProgramCopy().SequenceEqual(oldProgram) && show.PatchCopy().SequenceEqual(oldPatch),"In BLIND, selection, separate edits, cue fade and RECORD leave live motion, address and all fixture rows unchanged.");
        var shelf=new MotionCueShelf(Path.Combine(temporary,"MotionCues"));
        Require(DemoRows(shelf.Slots[0].fixtureRows) && shelf.Slots[0].label=="紅と蒼の対面" && shelf.Slots[0].patch[6]==14,"One slot persists two distinct aims and RGB+dimmer values, rear ID34 override at 0%, and 1.4s fade.");
        Press("Executor surface");yield return null;Press("Exec pad 1");yield return null;
        Require(DemoRows(show.FixtureRowsCopy()) && show.ProgramCopy().SequenceEqual(oldProgram) && show.PatchCopy()[6]==14,"Executor A1 GO restores per-head programming without activating an unrelated group trajectory.");
        Press("Fixture sheet surface");yield return null;Press("Sheet ID 2");
        EventSystem.current.SetSelectedGameObject(null);yield return new WaitForSecondsRealtime(1.65f);Capture("個灯仕込み.jpg");
        Press("Desk live");Press("Sheet ID 1");Press("Sheet ID 34");
        Press("Executor surface");yield return null;Press("Exec bank 1");Press("Exec pad 7");yield return new WaitForSecondsRealtime(.18f);
        Require(Key("Sheet ID 1")!=null && Key("Exec pad 7")==null,"An assigned FIX 01 opens the fixture sheet directly.");
        if(!DemoRows(show.FixtureRowsCopy()) || !show.PatchCopy().Take(6).SequenceEqual(oldPatch.Take(6)) || !show.ProgramCopy().SequenceEqual(oldProgram)){
            notes.AppendLine("Rows differing from recorded: "+string.Join(",", Enumerable.Range(0,238).Where(i=>show.FixtureRowsCopy()[i]!=shelf.Slots[0].fixtureRows[i]).Select(i=>i+"="+show.FixtureRowsCopy()[i]+"/"+shelf.Slots[0].fixtureRows[i])));
            notes.AppendLine("Output patch "+string.Join(",",show.PatchCopy())+" initial "+string.Join(",",oldPatch)+"; program "+string.Join(",",show.ProgramCopy())+" initial "+string.Join(",",oldProgram));
        }
        Require(DemoRows(show.FixtureRowsCopy()) && show.PatchCopy().Take(6).SequenceEqual(oldPatch.Take(6)) && show.ProgramCopy().SequenceEqual(oldProgram),"Sheet selection and executor FIX 01 remain output-inert in LIVE.");
        Press("Fixture surface");yield return null;Press("Fixture ID 34");yield return new WaitForSecondsRealtime(.15f);
        Require(show.PatchCopy().Take(6).SequenceEqual(oldPatch.Take(6)),"Traditional fixture IDs also select without output while LIVE.");
        Press("Fixture sheet surface");yield return null;Press("Sheet ID 1");Press("Sheet mask 4");yield return new WaitForSecondsRealtime(.18f);
        var released=show.FixtureRowsCopy();
        Require(released[0]==11 && released[6]==30 && RefRow(released,2,15,126,73,0,0,255,80) && released[33*7+6]==0 && oldPatch.Take(6).SequenceEqual(show.PatchCopy().Take(6)),
            "LIVE release of only fixture 01 COLOR leaves 01 position/dimmer, 02 blue at 80%, 34 at zero and the group patch intact.");
        Press("Sheet ID 2");Enter("Fixture sheet value 6","45");yield return new WaitForSecondsRealtime(.15f);
        Require(show.FixtureRowsCopy()[13]==45 && show.FixtureRowsCopy()[6]==30,"LIVE dimmer is cumulative and affects only the edited fixture.");
        Press("Desk blind");Press("Go motion cue");yield return null;
        Press("暗転");Require(show.Get(27)!=0 && DemoRows(show.FixtureRowsCopy()),"Blackout keeps recorded fixture values for restoration.");
        Press("暗転");Require(show.Get(27)==0 && DemoRows(show.FixtureRowsCopy()),"Releasing blackout restores with fixture programming intact.");
        Press("Sheet ID 1");Press("Sheet release fixture");
        Press("Store motion cue");
        Require(DemoRows(new MotionCueShelf(Path.Combine(temporary,"MotionCues")).Slots[0].fixtureRows),"First RECORD on occupied slot requires confirmation and preserves existing cue.");
        Press("Edit motion cue");yield return null;Press("Go motion cue");
        Press("Program slot 1");Press("Sheet release fixture");Press("Sheet ID 2");Press("Sheet release fixture");Press("Sheet ID 34");Press("Sheet release fixture");Enter("Motion cue name","引渡し");Press("Store motion cue");Press("Go motion cue");
        Require(Enumerable.Range(0,34).All(i=>show.FixtureRowsCopy()[i*7]==0),"Recorded release cue hands all attributes back to the underlying show.");
        Press("Executor surface");yield return null;Press("Exec bank 0");Press("Exec pad 1");
        Require(DemoRows(show.FixtureRowsCopy()),"Switching from release cue back to executor A1 replays independent fixtures together.");
        string previous=Path.Combine(temporary,"OldProgram"),next=Path.Combine(temporary,"MigratedProgram");Directory.CreateDirectory(previous);
        var old=new MotionCueShelf(previous);old.Store(0,"old",oldProgram,0,oldPatch);
        string legacy=Path.Combine(previous,"cue-01.json");var json=File.ReadAllText(legacy);
        var noRows=System.Text.RegularExpressions.Regex.Replace(json,",?\"fixtureRows\"\\s*:\\s*(?:\\[[^\\]]*\\]|\"[^\"]*\")","");
        noRows=noRows.Replace("{,","{");File.WriteAllText(legacy,noRows);
        var copy=new MotionCueShelf(next,previous);
        Require(copy.Slots[0]!=null && copy.Slots[0].fixtureRows.All(x=>x==0) && File.ReadAllText(legacy)==noRows,"A pre-fixture cue missing the extension restores a clean 34-row sheet from read-only storage.");
        Press("Fixture sheet surface");yield return null;Press("Sheet ID 1");Press("Program view 1");
        var look=show.CaptureLook();
        // Show the recorded pair at the front-of-house camera with the remaining heads and wash parked for focus.
        var isolate=show.FixtureRowsCopy();for(int id=2;id<34;id++){isolate[id*7]|=8;isolate[id*7+6]=0;}
        show.SetConductor(0,65);show.ApplyFixtureRows(isolate,0);yield return new WaitForSecondsRealtime(.35f);
        EventSystem.current.SetSelectedGameObject(null);Capture("二灯フォーカス.jpg");
        show.ApplyLook(look);
        FindObjectOfType<LiveStagePreview>().VerifyFixtureChannels(output);
        Press("Workspace 9");yield return null;
        string sample=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Presets","個灯仕込み","赤と青のクロス.prismlook.json"));
        Enter("プリセットファイル",sample);Press("ファイルを読込");yield return null;
        byte[] imported=show.FixtureRowsCopy();
        Require(RefRow(imported,1,15,61,75,255,0,0,30) && RefRow(imported,2,15,128,110,0,0,255,80) && imported.Skip(14).All(v=>v==0) && show.PatchCopy()[6]==12,
            "Native Presets -> File input opens the bundled red 30% / blue 80% cross at -29/-15 and +38/+20 degrees, fade 1.2 s.");
        string portable=Path.Combine(temporary,"再保存.prismlook.json");
        Enter("プリセットファイル",portable);Press("現在の照明を保存");
        show.ApplyFixtureRows(new byte[238],0);Press("ファイルを読込");
        Require(show.MatchesFixtureRows(imported) && show.PatchCopy()[6]==12,"Native save and reload round-trip the complete handheld look with all 238 fixture bytes and cue fade.");
        Require(!desk.Active,"Native desk checks did not start external stream output.");
    }
}
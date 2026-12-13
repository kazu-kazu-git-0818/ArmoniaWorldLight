using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class AtelierDeskCheck
{
    IEnumerator RunExecutorKeys()
    {
        var show=desk.show;
        var ui=FindObjectOfType<LiveDeskUI>();
        string profile=Path.Combine(temporary,"Operator","Executors.awlexec.json");
        Press("即時");Press("Main cue 2");
        yield return new WaitForSecondsRealtime(1f);
        Press("Open motion programmer");yield return null;
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-executor-bad")>=0){
            Press("Executor surface");yield return null;Press("Exec bank 1");
            Press("Exec pad 2");Require((show.GetConductor(0)&128)!=0,"Unusable profile starts with factory B2 HOLD.");
            Press("Exec pad 3");Require((show.GetConductor(0)&128)==0,"Factory B3 RESUME available after invalid profile.");
            yield break;
        }
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-executor-resume")>=0){
            Press("Executor surface");yield return null;
            Require(Key("Exec pad 1").GetComponentsInChildren<Text>().Any(t=>t.text=="奥の一灯"),"Fresh process restores custom key name.");
            Press("Exec pad 1");Press("Executor surface");yield return null;Press("Exec bank 1");Press("Exec pad 4");
            Require(show.PatchCopy().SequenceEqual(new[]{0,0,0,128,0,1,3}),"Fresh process runs the exact stored single fixture 32 assignment via B4 TAKE.");
            Press("Exec pad 8");Require(show.Program(9)==21,"Fresh process runs custom B8 cue 01.");
            yield break;
        }
        Press("Executor surface");yield return null;Press("Exec example");
        Require(ExecutorProfile.Read(profile).actions[0]==201,"First use loads performance pads directly from the rack in one click.");
        Press("Exec pad 1");Require(show.ActiveFocus==0,"First-run A1 actually lights the venue with no custom movement cues.");
        var reset=Path.Combine(temporary,"Default-keys.awlexec.json");ExecutorProfile.Defaults().Write(reset,true);
        Press("Exec files");yield return null;Enter("Executor file path",reset);Press("Exec import");Press("Exec close files");
        Press("Fixture surface");yield return null;
        // Record two distinct live cues through the existing shelf controls.
        Press("Fixture recipe 0");Enter("Motion cue name","歌の床掃き");Press("Store motion cue");
        Press("Program slot 1");Press("Fixture recipe 1");Enter("Motion cue name","サビの旋回");Press("Store motion cue");
        Press("Executor surface");yield return null;
        Press("Exec pad 1");Require(show.Program(9)==21,"Default A1 recalls cue 01.");
        Press("Exec pad 2");Require(show.Program(9)==56,"Default A2 recalls cue 02.");
        Press("Exec edit");yield return null;
        Press("Exec pad 1");
        Require(show.Program(9)==56,"Selecting assigned A1 in ASSIGN does not recall cue 01.");
        Press("Exec type 2");yield return null;Press("Exec action 132");
        Enter("Executor label","奥の一灯");Press("Exec save");
        var loaded=ExecutorProfile.Read(profile);
        Require(loaded.actions[0]==132 && loaded.labels[0]=="奥の一灯" && show.Program(9)==56,"Saved A1 as named fixture 32 without changing stage.");
        Press("Exec bank 1");yield return null;Press("Exec pad 8");Press("Exec type 1");yield return null;Press("Exec action 1");
        Enter("Executor label","歌へ戻る");Press("Exec save");Press("Exec edit");yield return null;
        Press("Exec pad 8");Require(show.Program(9)==21,"User-assigned B8 fires cue 01.");
        Press("Exec pad 1");Require(show.Program(9)==56,"GO NEXT advances from recalled cue 01 to 02.");
        Press("Exec pad 2");Press("Exec pad 2");Require((show.GetConductor(0)&128)!=0,"HOLD remains held on repeated presses.");
        Press("Exec pad 3");Press("Exec pad 3");Require((show.GetConductor(0)&128)==0,"RESUME remains released on repeated presses.");
        Press("Exec pad 6");Require(show.Program(5)!=0,"BLIND LOCATE stages the reference without a take.");
        Press("Exec pad 4");Require(show.Program(5)==0 && show.Program(6)==0,"B4 TAKE commits LOCATE.");
        Press("Exec pad 5");Require(show.Program(0)==0,"RELEASE hands back motion.");
        Press("Precision surface");yield return null;Press("Program choice 1 1");Press("Apply motion");
        Press("Executor surface");yield return null;Press("Exec bank 0");yield return null;Press("Exec pad 1");
        Require(show.Program(1)==1 && show.PatchCopy()[5]==0,"BLIND single-fixture key preserves the currently output group and patch.");
        Press("Executor surface");yield return null;Press("Exec bank 1");Press("Exec pad 4");
        Require(show.Program(1)==0 && show.PatchCopy().SequenceEqual(new[]{0,0,0,128,0,1,3}),"Assigned fixture 32 clears prior group and THRU state and takes only ID 32.");
        Press("Exec files");yield return null;
        string exported=Path.Combine(temporary,"Tour-keys.awlexec.json");
        Enter("Executor file path",exported);Press("Exec export");
        Require(ExecutorProfile.Read(exported).actions.SequenceEqual(ExecutorProfile.Read(profile).actions),"Portable 16-action file exported with version and labels.");
        var portable=ExecutorProfile.Read(exported);portable.actions[1]=134;portable.labels[1]="最後方";portable.Write(exported,true);
        Press("Exec import");Require(ExecutorProfile.Read(profile).actions[1]==134,"Portable import activated and persisted from the UI.");
        string bad=Path.Combine(temporary,"Broken.awlexec.json");
        File.WriteAllText(bad,"{\"format\":\"ArmoniaWorldLight.Executors\",\"version\":1,\"actions\":[999],\"labels\":[]}");
        Enter("Executor file path",bad);Press("Exec import");Require(ExecutorProfile.Read(profile).actions[1]==134,"Invalid import leaves existing operative bank intact.");
        Press("Exec close files");yield return null;
        Press("Exec bank 0");Press("Exec pad 2");Press("Executor surface");yield return null;Press("Exec bank 1");Press("Exec pad 4");
        Require(show.PatchCopy()[4]==2,"Imported A2 command selects the real fixture 34 after TAKE.");
        Press("Exec pad 8");yield return new WaitForSecondsRealtime(.65f);
        EventSystem.current.SetSelectedGameObject(null);Capture("Executor-Playback.jpg");
        Press("Workspace 5");yield return null;Press("EXEC B");yield return null;Press("Learn motion MIDI 110");
        ui.midi.Rehearse(0x90|(59<<8)|(110<<16));yield return null;yield return null;
        Press("Workspace 16");yield return null;Press("Exec bank 0");Press("Exec pad 3");
        Press("Exec bank 1");Press("Exec pad 1");
        Require(show.Program(9)==56,"Control case starts on chorus.");
        Press("Exec edit");yield return null;
        ui.midi.Rehearse(0x90|(59<<8)|(110<<16));yield return null;yield return null;
        Require(show.Program(9)==56 && FindObjectsOfType<InputField>().Single(f=>f.name=="Executor label").text=="歌へ戻る","MIDI pad selects B8 during ASSIGN without firing it.");
        Press("Exec bank 0");Press("Exec pad 1");yield return null;EventSystem.current.SetSelectedGameObject(null);Capture("Executor-Assign.jpg");
        Press("Exec edit");yield return null;
        ui.midi.Rehearse(0x90|(59<<8)|(110<<16));yield return null;yield return null;
        Require(ui.MidiLastAction==110 && show.Program(9)==21,"Same learned MIDI B8 pad executes cue 01 in performance mode.");
        var originalBank=ExecutorProfile.Read(profile);
        string restore=Path.Combine(temporary,"Recovery.awlexec.json");originalBank.Write(restore,true);
        Press("Exec edit");yield return null;
        int[] kinds={3,4,5,6},actions={230,264,305,314},nextPages={3,2,0,0};
        int pose=show.Program(9);
        for(int key=0;key<4;key++){
            Press("Exec bank 0");Press("Exec pad "+(key+3));Press("Exec type "+kinds[key]);yield return null;
            for(int n=0;n<nextPages[key];n++){Press("Next exec list "+kinds[key]);yield return null;}
            Press("Exec action "+actions[key]);Enter("Executor label","");Press("Exec save");
        }
        Require(show.Program(9)==pose && ExecutorProfile.Read(profile).actions.Skip(2).Take(4).SequenceEqual(actions),"Saved look, palette, gobo and wash via their function picker without altering stage output.");
        Press("Exec edit");yield return null;Press("Exec pad 3");
        Require(show.ActiveFocus==29 && show.Get(10)==FocusLooks.Cue(29) && show.GetConductor(17)==FocusLooks.Control(29,17) && show.GetSpectrum(17)==FocusLooks.Mix(29,17),
            "A3 takes complete factory look 30 including cue, optical patch and motion controls.");
        var before=show.Packet(14,32);var motion=show.ProgramCopy();var patch=show.PatchCopy();
        Press("Exec pad 4");var after=show.Packet(14,32);
        bool untouched=true;
        for(int i=0;i<103;i++)if(i<88 || i>98)untouched&=before[i]==after[i];
        Require(untouched && show.ProgramCopy().SequenceEqual(motion) && show.PatchCopy().SequenceEqual(patch) && show.PaletteMatch==23,
            "A4 takes palette 24 while retaining all unrelated live controls, fixture selection and movement.");
        var oldLook=show.CaptureLook();
        Press("Exec pad 5");var gobo=show.CaptureLook();
        Require(gobo.spectrum[17]==4 && oldLook.spectrum.Where((v,i)=>i!=17 && i!=18).SequenceEqual(gobo.spectrum.Where((v,i)=>i!=17 && i!=18)) && oldLook.conductor.SequenceEqual(gobo.conductor),
            "A5 takes gobo petals; other optical channels and full conductor stay equal.");
        Press("Exec pad 6");var wash=show.CaptureLook();
        Require(wash.conductor[31]==3 && wash.spectrum.SequenceEqual(gobo.spectrum) && wash.conductor.Take(31).SequenceEqual(gobo.conductor.Take(31)) && show.ProgramCopy().SequenceEqual(motion),
            "A6 starts the wash left-to-right chase independently from color, motion, laser and gobo.");
        Press("Exec files");yield return null;
        Press("Exec tour");Require(ExecutorProfile.Read(profile).actions[0]==132,"Bundled show layout asks for confirmation before replacing custom keys.");
        Press("Exec tour");var tour=ExecutorProfile.Read(profile);
        Require(tour.actions[0]==201 && tour.actions[7]==230 && tour.actions[8]==241 && tour.actions[13]==314 && tour.actions[14]==10 && tour.actions[15]==11,"Factory performance example loaded with real look, palette, gobo, wash and HOLD/RESUME.");
        Press("Exec close files");yield return null;Press("Exec bank 0");Press("Exec pad 5");
        Require(show.ActiveFocus==17,"Factory A5 works before recording any operator cue.");
        yield return new WaitForSecondsRealtime(.8f);EventSystem.current.SetSelectedGameObject(null);Capture("Executor-LiveLooks.jpg");
        Press("Exec bank 1");Press("Exec pad 2");Press("Exec pad 4");Press("Exec pad 6");Press("Exec pad 7");
        Require(show.PaletteMatch==6 && show.GetSpectrum(17)==1 && show.GetConductor(31)==3 && (show.GetConductor(0)&128)!=0,"Bundled B-bank changes palette, gobo, wash and mover hold at once on independent channels.");
        Press("Exec pad 8");
        desk.monitorUrl="http://127.0.0.1:19837/stage";desk.Watch();
        Press("Exec pad 1");Press("Exec pad 5");Press("Exec pad 7");Press("Exec bank 0");Press("Exec pad 1");
        Require(desk.MonitorOnly && show.ActiveFocus==17 && show.PaletteMatch==6 && show.GetSpectrum(17)==1 && (show.GetConductor(0)&128)==0,
            "Receiver mode locks real preset, color, gobo and movement output keys and preserves source authority.");
        desk.UseLocalPreview();
        Press("Exec edit");Press("Exec bank 0");Press("Exec pad 5");yield return null;
        EventSystem.current.SetSelectedGameObject(null);Capture("Executor-AssignLook.jpg");
        Press("Exec files");yield return null;Enter("Executor file path",restore);Press("Exec import");Press("Exec close files");yield return null;
        Require(!desk.Active,"Acceptance used local preview and an isolated operator profile.");
    }
}
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed partial class AtelierDeskCheck
{
    bool EnsembleSample(byte[] m,byte[] e)
    {
        bool Span(int at,params int[] values){for(int i=0;i<values.Length;i++)if(e[at+i]!=values[i])return false;return true;}
        return m[0]==15 && m[1]==66 && m[2]==79 && m[3]==255 && m[4]==0 && m[5]==0 && m[6]==38
            && Span(0,3,0,255,255,72) && Span(325,3,255,104,200,51) && Span(395,3,255,166,61,64)
            && Span(400,7,0,0,255,85,38) && Span(412,7,150,85,141) && Span(416,6,0,88,130)
            && Span(420,4,0,0,74) && Span(424,4,0,0,115)
            && !EnsembleChannels.Included(e,0,3) && !EnsembleChannels.Included(e,1,65) && EnsembleChannels.Included(e,3,0);
    }
    IEnumerator RunEnsemble()
    {
        var show=desk.show;
        bool resume=Array.IndexOf(Environment.GetCommandLineArgs(),"-ensemble-resume")>=0;
        Press("即時");Press("Main cue 2");yield return new WaitForSecondsRealtime(.6f);
        Press("Open fixture sheet");yield return null;
        if(resume){
            Press("Executor surface");yield return null;Press("Exec bank 0");Press("Exec pad 1");yield return null;
            Require(EnsembleSample(show.FixtureRowsCopy(),show.EnsembleCopy()) && show.PatchCopy()[6]==12,"Restarted player restored four families, excluded group members, laser aperture and fade from A1.");
            yield break;
        }
        var before=show.FixtureRowsCopy();var previous=show.EnsembleCopy();var oldProgram=show.ProgramCopy();
        Press("Sheet ID 1");Enter("Fixture sheet value 1","-24");Enter("Fixture sheet value 2","-11");Press("Sheet swatch 0");Enter("Fixture sheet value 6","38");
        Press("Ensemble family 1");yield return null;Press("Ensemble address 0");Press("Ensemble swatch 4");Enter("Ensemble value 4","72");
        Press("Ensemble next");yield return null;Press("Ensemble next");yield return null;Press("Ensemble address 1");Press("Ensemble swatch 7");Enter("Ensemble value 4","51");Press("Ensemble membership");
        Press("Ensemble family 2");yield return null;Press("Ensemble address 13");Press("Ensemble swatch 1");Enter("Ensemble value 4","64");
        Press("Ensemble family 3");yield return null;Press("Ensemble address 0");Press("Ensemble swatch 5");Enter("Ensemble value 4","85");Enter("Ensemble value 5","38");
        Press("Ensemble group");yield return null;Enter("Group value 2","115");
        Press("Ensemble family 2");yield return null;Enter("Group value 2","74");
        Press("Ensemble family 1");yield return null;Enter("Group value 1","88");Enter("Group value 2","130");
        Press("Ensemble family 0");yield return null;Press("Ensemble address 3");Enter("Group value 0","45");Enter("Group value 1","85");Enter("Group value 2","140");
        var knob=FindObjectsOfType<CueLabEncoder>().Single(w=>w.name=="Group knob 2");
        var ev=Pointer(knob.rectTransform);ev.scrollDelta=new Vector2(0,1);
        ExecuteEvents.Execute(knob.gameObject,ev,ExecuteEvents.scrollHandler);
        Enter("Fixture sheet fade","1.2");Press("Program slot 0");Enter("Motion cue name","海色のクロス");Press("Store motion cue");
        Require(show.MatchesEnsemble(previous) && show.MatchesFixtureRows(before) && show.ProgramCopy().SequenceEqual(oldProgram),"BLIND family/fixture edits, rotary gesture, membership and RECORD kept prior stage output.");
        var saved=new MotionCueShelf(Path.Combine(temporary,"MotionCues")).Slots[0];
        Require(saved!=null && EnsembleSample(saved.fixtureRows,saved.ensemble) && saved.patch[6]==12,"Single cue stores M01, W01, W66, B14, L01 aperture, four group trims and two excluded IDs.");
        Press("Executor surface");yield return null;Press("Exec bank 0");Press("Exec pad 1");yield return null;
        Require(EnsembleSample(show.FixtureRowsCopy(),show.EnsembleCopy()) && show.PatchCopy()[6]==12 && show.ProgramCopy().SequenceEqual(oldProgram),"One A1 playback restored fixture values, groups and fade together.");
        Press("Fixture sheet surface");yield return null;Press("Ensemble family 0");yield return null;Press("Ensemble group");yield return null;yield return new WaitForSecondsRealtime(1.3f);
        EventSystem.current.SetSelectedGameObject(null);Capture("グループノブ.jpg");
        Press("Ensemble individual");yield return null;Press("Ensemble family 3");yield return null;EventSystem.current.SetSelectedGameObject(null);Capture("レーザー個灯.jpg");
        var en=show.EnsembleCopy();
        Press("Desk live");Press("Ensemble family 2");yield return null;Press("Ensemble address 12");Press("Ensemble group");yield return null;Press("Ensemble family 1");yield return null;
        yield return new WaitForSecondsRealtime(.12f);
        Require(show.MatchesEnsemble(en) && show.MatchesFixtureRows(saved.fixtureRows),"LIVE selection, changing fixture family and opening the group page did not write any values.");
        Press("Ensemble individual");yield return null;Press("Ensemble family 3");yield return null;Press("Ensemble address 0");Enter("Ensemble value 5","0");yield return new WaitForSecondsRealtime(.16f);
        var after=show.EnsembleCopy();NeedOneByte(en,after,405,0);
        Require((after[400]&4)!=0,"Aperture zero is a real closed-fan override rather than an inherited value.");
        Press("Desk blind");Press("Go motion cue");yield return null;
        Require(show.MatchesEnsemble(en),"GO restores the laser angle with all other rows and group controls untouched.");
        Press("Ensemble group");yield return null;Press("Group reset 2");Press("Apply motion");yield return null;
        Require((show.EnsembleCopy()[424]&4)==0 && (show.EnsembleCopy()[412]&7)==7,"Resetting the laser width knob leaves moving group controls intact.");
        Press("Go motion cue");yield return null;
        string dir=Path.Combine(temporary,"LegacyMotion");Directory.CreateDirectory(dir);
        string input=Path.Combine(dir,"cue-01.json");
        File.WriteAllText(input,"{\"version\":1,\"label\":\"旧キュー\",\"program\":["+string.Join(",",oldProgram)+"]}");
        var old=new MotionCueShelf(dir).Slots[0];Require(old!=null && old.ensemble.All(n=>n==0),"Legacy cue files release all advanced channels to neutral with every member included.");
        Press("Workspace 9");yield return null;
        string file=Path.Combine(output,"海色のクロス.prismlook.json");
        Enter("プリセットファイル",file);Press("現在の照明を保存");yield return null;
        show.ApplyFixtureRows(new byte[238],0,new byte[EnsembleChannels.Length]);
        Press("ファイルを読込");yield return null;
        Require(EnsembleSample(show.FixtureRowsCopy(),show.EnsembleCopy()) && show.PatchCopy()[6]==12,"The native preset page saved and reloaded all mixed cue fixture/group attributes from disk.");
        var ui=FindObjectOfType<LiveDeskUI>();
        Press("MIDI");yield return null;Press("灯種ノブ");yield return null;
        Press("Learn motion MIDI 113");ui.midi.Rehearse(0xb0 | (107<<8) | (80<<16));yield return null;yield return null;
        ui.midi.Rehearse(0xb0 | (107<<8) | (63<<16));yield return null;yield return null;
        Require(ui.MidiLastAction==113 && show.MatchesEnsemble(en),"Learned a real MIDI CC through the input queue; BLIND left the running cue intact.");
        Press("Workspace 16");yield return null;Press("Apply motion");yield return null;
        var midiRows=show.EnsembleCopy();NeedOneByte(en,midiRows,415,99);
        Require(!desk.Active,"No external stream output started during UI acceptance.");
    }
    void NeedOneByte(byte[] original,byte[] updated,int index,int value)
    {
        for(int i=0;i<original.Length;i++)if(i!=index && original[i]!=updated[i])throw new InvalidOperationException("Unrelated cell changed at "+i);
        Require(updated[index]==value,"Isolated attribute update changed only the requested member or group value at "+index+".");
    }
}

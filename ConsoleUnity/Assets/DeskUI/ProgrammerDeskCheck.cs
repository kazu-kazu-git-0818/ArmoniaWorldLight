using System;
using System.Collections;
using System.IO;
using System.Linq;
using PrismLive.Control;
using UnityEngine;

public sealed partial class AtelierDeskCheck
{
    bool programmerCheck;

    IEnumerator RunProgrammer()
    {
        var show=desk.show;
        var ui=FindObjectOfType<LiveDeskUI>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-motion-resume")>=0){
            Require(show.Program(0)==0,"Cold start plays the regular stage, with motion shelf restored independently.");
            Press("Open motion programmer");yield return null;
            Press("Program slot 0");Press("Go motion cue");
            Require(show.Program(7)==73 && show.Program(9)==48 && show.Program(14)==64,"Fresh process recalled the overwritten verse cue.");
            Press("Next motion cue");Require(show.Program(9)==56 && show.Program(2)==2,"Fresh process recalled the next saved chorus.");
            yield break;
        }
        Press("即時");Press("Main cue 2");
        Enter("Draft BPM","137");
        yield return new WaitForSecondsRealtime(1.2f);
        Press("Open motion programmer");yield return null;
        Press("Precision surface");yield return null;
        Press("Program view 4");Press("Program recipe 0");
        var initial=show.Packet(7,12.0);
        Require(show.Program(0)==0,"Opening programmer and editing a recipe leaves live movement untouched.");
        Press("Program choice 1 1");Press("Program choice 2 1");
        Enter("Program value 3","2");Enter("Program value 4","2");
        Enter("Program value 7","-17");Enter("Program value 8","11");
        Enter("Program value 9","47");Enter("Program value 10","19");
        Enter("Program value 11","16");Enter("Program value 12","8");
        Enter("Program value 13","270");Enter("Program value 14","90");
        Enter("Program value 15","180");
        Press("Program less 7");Press("Program more 7");
        Press("Program choice 5 2");Press("Program choice 6 3");
        Enter("Program value 0","76");
        Enter("Motion cue name","歌・左の床掃き");
        Press("Program dwell more");Press("Program dwell more");
        Press("Store motion cue");
        int[] a={76,1,1,2,2,2,3,73,101,47,19,5,4,191,64,128};
        Require(show.Program(0)==0,"Storing a motion cue leaves the active show untouched.");
        Press("Apply motion");yield return null;
        Require(show.ProgramCopy().SequenceEqual(a),"Numeric pan/tilt units, separate waveforms, period, phase, blocks and wings reach the output.");
        byte[] after=show.Packet(7,12.0);
        Require(after.Take(104).SequenceEqual(initial.Take(104)) && Show.ValidProgramFrame(after) && after.Skip(108).Take(16).Select(v=>(int)v).SequenceEqual(a),
            "All 104 pre-existing video command bytes preserved at the same fixed beat; appended programmer frame verified.");
        Require(show.DraftTempo==137,"Pending tempo stayed at 137 BPM while programming.");
        Press("Program slot 2");Press("Program recipe 1");Enter("Motion cue name","サビ・両袖から旋回");
        Press("Store motion cue");Press("Go motion cue");
        var b=show.ProgramCopy();
        Require(b[0]==100 && b[2]==2 && b[9]==56,"Selected stored chorus cue plays.");
        yield return new WaitForSecondsRealtime(.85f);
        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        Capture("MotionProgrammer-Rear.jpg");
        Press("Program view 1");yield return new WaitForSecondsRealtime(.35f);
        Capture("MotionProgrammer-Front.jpg");
        Press("Program slot 0");Press("Edit motion cue");
        Require(show.ProgramCopy().SequenceEqual(b),"Loading verse to the editor leaves chorus live.");
        Press("Go motion cue");
        Require(show.ProgramCopy().SequenceEqual(a),"GO takes verse from cue 01.");
        Press("Next motion cue");
        Require(show.ProgramCopy().SequenceEqual(b),"GO NEXT skips empty cue 02 and takes cue 03.");
        Press("Program slot 0");Press("Go motion cue");Press("Program follow");
        yield return new WaitForSecondsRealtime(1.45f);
        Require(show.ProgramCopy().SequenceEqual(b),"FOLLOW advances after the recorded two beats to the next occupied cue.");
        yield return new WaitForSecondsRealtime(.85f);
        Require(show.ProgramCopy().SequenceEqual(b),"Zero dwell parks cue 03 until a manual GO.");
        Press("Release motion");
        Require(show.Program(0)==0,"RELEASE hands movement back to the existing cue.");
        var reopened=new MotionCueShelf(ui.MotionCueDirectory);
        Require(reopened.Slots[0].label=="歌・左の床掃き" && reopened.Slots[0].program.SequenceEqual(a)
            && reopened.Slots[0].followBeats==2 && reopened.Slots[1]==null
            && reopened.Slots[2].program.SequenceEqual(b),"Named movement cues and FOLLOW dwell survive shelf reload.");
        Press("Program slot 0");Press("Edit motion cue");Press("Program more 9");
        Press("Store motion cue");
        Require(new MotionCueShelf(ui.MotionCueDirectory).Slots[0].program[9]==47,"First store to an occupied cue leaves its file intact.");
        Press("Store motion cue");
        Require(new MotionCueShelf(ui.MotionCueDirectory).Slots[0].program[9]==48,"Explicit overwrite commits the changed state.");
        Press("Program to main");yield return null;
        Require(Key("Open motion programmer")!=null,"Original live desk is one press away.");
        Press("Open motion programmer");yield return null;Press("Program slot 2");Press("Go motion cue");
        Press("Workspace 5");yield return null;Press("動きキュー");yield return null;Press("Learn motion MIDI 86");
        ui.midi.Rehearse(0x90|(30<<8)|(110<<16));yield return null;yield return null;
        ui.midi.Rehearse(0x90|(30<<8)|(110<<16));yield return null;yield return null;
        Require(ui.MidiLastAction==86 && show.Program(9)==48,"MIDI Learn and new Note On execute GO NEXT even away from programmer.");
        Press("Workspace 15");yield return null;Press("Wash alternate 3");
        Require(show.Program(9)==48 && show.Program(0)>0,"Editing wash preserves active profile motion.");
        Press("Motion 2");Require(show.Program(0)==0 && show.GetConductor(17)==2,"Simple motion pads take back control immediately.");
        Press("Open motion programmer");yield return null;Press("Program slot 2");Press("Go motion cue");
        Press("Program to main");yield return null;Press("Main cue 1");
        Require(show.Program(0)==0,"Standard song cue takes over movement from the programmer.");
        string legacy=Path.Combine(temporary,"LegacyQA"),migrated=Path.Combine(temporary,"MigratedQA");
        Directory.CreateDirectory(legacy);
        string legacyLook=Path.Combine(legacy,"02-Blue-hour.prismlook.json"),newLook=Path.Combine(migrated,"02-Blue-hour.prismlook.json");
        show.CaptureLook().Write(legacyLook,true);
        string before=File.ReadAllText(legacyLook);
        StageLookLibrary.InheritUserLooks(legacy,migrated);
        Require(File.ReadAllText(newLook)==before,"Old venue overrides copied once into a dedicated new profile.");
        File.Delete(newLook);
        StageLookLibrary.InheritUserLooks(legacy,migrated);
        Require(!File.Exists(newLook) && File.ReadAllText(legacyLook)==before,"Restoring new profile does not affect or reimport a legacy setting.");
        var invalidShelf=Path.Combine(temporary,"InvalidCueQA");
        Directory.CreateDirectory(invalidShelf);
        File.WriteAllText(Path.Combine(invalidShelf,"cue-01.json"),new string('x',4500));
        Require(new MotionCueShelf(invalidShelf).ReadError!=null,"Damaged cue file is reported without breaking startup or other slots.");
        int film=Array.IndexOf(Environment.GetCommandLineArgs(),"-motion-film");
        if(film>=0)
        {
            string folder=Environment.GetCommandLineArgs()[film+1];
            Directory.CreateDirectory(folder);
            var stage=FindObjectOfType<LiveStagePreview>();
            var originalOutput=output;
            output=folder;
            Press("Main cue 2");yield return new WaitForSecondsRealtime(.8f);
            Press("Open motion programmer");yield return null;
            Press("Program view 1");Press("Program slot 0");Press("Go motion cue");
            desk.enabled=false;
            for(int frame=0;frame<600;frame++){
                if(frame==150)Press("Program slot 2");
                if(frame==210)Press("Edit motion cue");
                if(frame==285)Press("Go motion cue");
                if(frame==460)Press("Program view 4");
                stage.ShowFrame(show.Packet(frame,8d+(frame/60d)*show.Get(6)/60d));
                yield return null;
                Capture(frame.ToString("D4")+".jpg");
            }
            desk.enabled=true;output=originalOutput;
            notes.AppendLine("Captured 600 actual stage and operator frames for the 10-second FHD/60p demonstration.");
        }
        Require(!desk.Active,"No publishing or external network output used during acceptance.");
    }
}
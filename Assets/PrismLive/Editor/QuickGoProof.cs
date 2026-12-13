using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;

public static class QuickGoProof
{
    public static void Run()
    {
        if (Environment.GetCommandLineArgs().Contains("-installQuickGo")) ShowDeskPad.InstallAndVerify();
        PrismPlayCheck.Run();
    }

    private static IEnumerator Settle(float seconds)
    {
        double until = Time.realtimeSinceStartupAsDouble + seconds;
        while (Time.realtimeSinceStartupAsDouble < until) yield return null;
    }

    private static void Check(bool value, string reason)
    {
        if (!value) throw new InvalidDataException(reason);
    }

    private static T Read<T>(UdonBehaviour desk, string key) => (T)desk.GetProgramVariable(key);

    public static IEnumerator Exercise(Camera camera, UdonBehaviour desk)
    {
        const string directory = "QA/Encore/Venue/";
        string venue = HorizonAudienceCheck.Venue;
        var board = GameObject.Find("ArmoniaWorldLight • Quick GO");
        Check(board != null, "Quick GO not installed");
        var canvas = board.GetComponent<Canvas>();
        var root = (RectTransform)canvas.transform;
        var panel = board.GetComponent<UdonBehaviour>();
        var marker = GameObject.Find("Venue FOH eye").transform;
        var keys = board.GetComponentsInChildren<Button>();
        Check(keys.Length == 17, "Expected 17 playback keys on the small desk.");
        Button Key(string id) => keys.Single(b => b.name == id);
        void Click(string id) { PrismPlayCheck.Click(Key(id), id); }
        int Axis() => Read<int[]>(desk,"outProgram")[7];
        void Record(int id)
        {
            desk.SetProgramVariable("requestProgramChannel", 7);
            desk.SetProgramVariable("requestProgramValue", 60 + id * 8);
            desk.SendCustomEvent("_SetProgram");
            desk.SetProgramVariable("requestProgramSlot", id);
            desk.SendCustomEvent("_StoreProgramSlot");
        }
        var wait = Settle(.5f);
        while(wait.MoveNext())yield return null;
        Check(panel && panel.HasDoneStart, "Readout failed to initialize.");
        var status = Read<Text>(panel, "status");
        var labels = Read<Text[]>(panel, "labels");
        Click("_InputVideo");
        yield return null;
        Check(Read<bool>(desk,"externalMode"), "Video source not selected.");
        Click("_InputLocal");
        yield return null;
        Check(!Read<bool>(desk,"externalMode"), "Takeover failed.");
        foreach (var look in new[]{"_LookIntro","_LookVerse","_LookChorus"})
        {
            Click(look);
            yield return null;
            int index = look == "_LookIntro" ? 0 : look == "_LookVerse" ? 1 : 2;
            var library = Read<int[]>(desk, "stageLooks");
            Check(Read<int>(desk,"outCue")==library[index*(library.Length/3)], look + " did not recall the stage profile.");
        }
        Click("_MotionHold");
        yield return null;
        Check((Read<int[]>(desk,"outConductor")[0] & 128) != 0, "HOLD did not freeze motion.");
        Click("_MotionHold");
        yield return null;
        Check((Read<int[]>(desk,"outConductor")[0] & 128) == 0, "RESUME did not release motion.");
        Click("_Blackout");
        wait = Settle(.4f);
        while(wait.MoveNext())yield return null;
        Check(Read<bool>(desk,"outBlackout") && status.text.Contains("暗転中"), "Blackout or readout failed.");
        Click("_Restore");
        yield return null;
        Check(!Read<bool>(desk,"outBlackout"), "Restore failed.");

        for(int i=0; i<5; i++) Record(i);
        wait = Settle(.5f);
        while(wait.MoveNext())yield return null;
        Check(!Key("_Executor7").interactable, "Empty slot enabled.");
        Click("_Executor1");
        yield return null;
        camera.cullingMask |= (1 << 5) | (1 << board.layer);
        var prefix = "Encore/Venue/" + venue;
        var center = root.TransformPoint(root.rect.center);
        wait=Settle(.42f);
        while(wait.MoveNext())yield return null;
        Check(labels[1].text=="再生中", "CUE 02 not marked live.");
        PrismPlayCheck.Capture(prefix+"-Before",center-root.forward*.99f,center,47f,root.up,1920);
        Check(Axis()==68, "Quick key 2 did not commit the stored patch.");
        Click("_FixtureNext");
        wait = Settle(.5f);
        while(wait.MoveNext())yield return null;
        Check(Axis()==76 && labels[2].text=="再生中", "GO NEXT or playback label failed.");
        Check(status.text.Contains("会場操作") && status.text.Contains("BPM"), "Source/tempo indicator stale.");
        PrismPlayCheck.Capture(prefix+"-QuickGO",center-root.forward*.99f,center,47f,root.up,1920);
        var behind = marker.position + new Vector3(.66f,.18f,-.5f);
        PrismPlayCheck.Capture(prefix+"-FOH",behind,behind+new Vector3(0,-.26f,2.3f),66f,Vector3.up,1920);
        PrismPlayCheck.Capture(prefix+"-Back",center+root.forward*1.8f+Vector3.up*.15f,center-Vector3.up*.44f,57f,Vector3.up,1920);

        for(int i=5; i<8; i++) Record(i);
        wait = Settle(.45f);
        while(wait.MoveNext())yield return null;
        for(int i=0; i<8; i++)
        {
            Click("_Executor"+i);
            yield return null;
            Check(Axis()==60+i*8, "Wrong stored PAN after cue " + (i+1));
        }
        Click("_FixtureNext");
        yield return null;
        Check(Axis()==60, "GO NEXT did not wrap from 8 to 1.");
        File.WriteAllText(directory+venue+"-Operator.txt","PASS 17 physical Quick GO button targets in ClientSim. Source Video/Local, stage Intro/Verse/Chorus, Hold/Resume, blackout readout/restore, empty pad blocked, eight distinct stored PAN values, highlighted operator cue 3, GO NEXT and wrap. Operator eye " + marker.position + ", panel centre " + center + ".");
    }
}

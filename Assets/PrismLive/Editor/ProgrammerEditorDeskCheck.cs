using System;
using System.Collections;
using System.IO;
using System.Linq;
using HarmonyLib;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using VRC.Udon;

// Only the isolated batch Editor is allowed to create this temporary IMGUI host.
// Sending events to this host never sends a physical mouse or keyboard event.
public sealed class ProgrammerEditorDeskCheck : EditorWindow
{
    ArmoniaEditorMixer mixer;
    UdonBehaviour subject;
    int draws;
    Rect foldout;
    EventType queuedPointer=EventType.Ignore;
    static ProgrammerEditorDeskCheck rendering;
    string inputTrace="";
    Event repaintAfterInput;
    static void ObserveFoldout(Rect position,GUIContent content,out Event __state)
    {
        __state=null;
        if(!rendering || content==null || content.text!="精密モーション" || Event.current.type!=EventType.Repaint)return;
        rendering.foldout=position;
        if(rendering.queuedPointer==EventType.Ignore)return;
        var phase=rendering.queuedPointer;
        rendering.queuedPointer=EventType.Ignore;
        __state=Event.current;
        Event.current=new Event{type=phase,button=0,clickCount=1,mousePosition=position.center};
        rendering.inputTrace+=" "+phase+"("+GUIUtility.hotControl;
    }
    static void EndFoldout(Event __state,bool __result)
    {
        if(__state==null)return;
        rendering.inputTrace+="→"+GUIUtility.hotControl+" "+__result+")";
        // Keep the consumed mouse event for the remaining layout branch. On
        // opening, the additional controls receive their first real Layout next frame.
        rendering.repaintAfterInput=__state;
    }
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    void OnGUI()
    {
        if(!subject || mixer==null)return;
        bool repaint=Event.current.type==EventType.Repaint;
        rendering=this;
        try
        {
            mixer.Draw(subject,true,ArmoniaEditorMixer.MotionLocked(subject),position.width,position.height,null);
            if(repaint)draws++;
        }
        finally
        {
            if(repaintAfterInput!=null){Event.current=repaintAfterInput;repaintAfterInput=null;}
            rendering=null;
        }
    }
    static int[] Output(UdonBehaviour desk)=>(int[])desk.GetProgramVariable("outProgram");
    static void Check(bool valid,string why){if(!valid)throw new InvalidDataException("Unity rehearsal desk: "+why);}
    // Replay the two IMGUI events inside the same GUIView with the exact rect Unity allocated.
    // Batchmode's EditorWindow.SendEvent may use screen coordinates and never routes native pointer focus.
    static IEnumerator Pointer(ProgrammerEditorDeskCheck window,EventType phase)
    {
        window.queuedPointer=phase;
        double until=Time.realtimeSinceStartupAsDouble+4;
        while(window.queuedPointer!=EventType.Ignore && Time.realtimeSinceStartupAsDouble<until)
        {window.Repaint();yield return null;}
        Check(window.queuedPointer==EventType.Ignore,"batch host did not repaint "+phase);
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run rehearsal UI validation in the isolated batch Editor.");
        desk.SendCustomEvent("_InputLocal");
        int[] before=(int[])Output(desk).Clone();
        var probe=CreateInstance<ProgrammerEditorDeskCheck>();
        probe.titleContent=new GUIContent("Programmer rehearsal validation");
        probe.mixer=new ArmoniaEditorMixer();
        probe.subject=desk;
        var type=typeof(ArmoniaEditorMixer);
        var draft=(int[])type.GetField("motionDraft",Private).GetValue(probe.mixer);
        var dirty=type.GetField("motionDirty",Private);
        var expanded=type.GetField("programPage",Private);
        var settings=new[]{79,2,3,5,2,1,2,104,78,42,21,4,3,0,64,170};
        string guiEvidence="";
        var harmony=new Harmony("armonia.programmer.batch.rehearsal");
        var renderer=typeof(EditorGUI).GetMethod("FoldoutInternal",BindingFlags.Static|BindingFlags.NonPublic);
        var observer=typeof(ProgrammerEditorDeskCheck).GetMethod("ObserveFoldout",BindingFlags.NonPublic|BindingFlags.Static);
        var end=typeof(ProgrammerEditorDeskCheck).GetMethod("EndFoldout",BindingFlags.NonPublic|BindingFlags.Static);
        harmony.Patch(renderer,prefix:new HarmonyMethod(observer),postfix:new HarmonyMethod(end));
        try
        {
            probe.position=new Rect(30,60,720,560);
            probe.Show();
            double until=Time.realtimeSinceStartupAsDouble+6;
            while((probe.draws<2 || probe.foldout.width<=0) && Time.realtimeSinceStartupAsDouble<until)
            {probe.Repaint();yield return null;}
            Check(probe.foldout.width>0,"could not measure production foldout rect");
            var down=Pointer(probe,EventType.MouseDown);
            while(down.MoveNext())yield return null;
            var up=Pointer(probe,EventType.MouseUp);
            while(up.MoveNext())yield return null;
            for(int i=0;i<3;i++)yield return null;
            Check((bool)expanded.GetValue(probe.mixer),"native foldout did not open at "+probe.foldout+probe.inputTrace);
            Check(draft.SequenceEqual(before),"opening did not read all 16 on-air channels");
            guiEvidence="Production IMGUI foldout opened at measured "+probe.foldout+probe.inputTrace+" with mouse down/up in its own batch GUIView. All 16 on-air controls matched.";
            Array.Copy(settings,draft,settings.Length);
            dirty.SetValue(probe.mixer,true);
            Check(Output(desk).SequenceEqual(before),"draft leaked on air");
            Check(ArmoniaEditorMixer.SendMotion(desk,draft,false) && Output(desk).SequenceEqual(settings),"apply 16 edited settings");
            Check(ArmoniaEditorMixer.SendMotion(desk,null,true) && Output(desk)[0]==0 && Output(desk).Skip(1).SequenceEqual(settings.Skip(1)),"release");
            // Earlier video tests leave a valid frame resident. Drive both external states explicitly.
            desk.SendCustomEvent("_InputVideo");
            desk.SetProgramVariable("videoLive",true);
            Check(ArmoniaEditorMixer.MotionLocked(desk) && !ArmoniaEditorMixer.SendMotion(desk,draft,false),"stream lock");
            desk.SetProgramVariable("videoLive",false);desk.SetProgramVariable("videoHold",true);
            Check(ArmoniaEditorMixer.MotionLocked(desk) && !ArmoniaEditorMixer.SendMotion(desk,null,true),"held stream lock");
            desk.SendCustomEvent("_InputLocal");
            Check(ArmoniaEditorMixer.SendMotion(desk,before,false),"restore prior motion");
            File.WriteAllText("QA/Programmer/UnityRehearsal.txt","PASS "+guiEvidence+
                "\nLive ClientSim rehearsal bindings verified: draft isolation, exact 16-channel atomic apply, weight release, live/held source lock and local takeover.\n");
        }
        finally
        {
            // Batch mode exits after this run. Leave any unrelated Editor windows alone.
            harmony.Unpatch(renderer,HarmonyPatchType.All,harmony.Id);
            probe.subject=null;
            desk.SendCustomEvent("_InputLocal");
            ArmoniaEditorMixer.SendMotion(desk,before,false);
        }
    }
}

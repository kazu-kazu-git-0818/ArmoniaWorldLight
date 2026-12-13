using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VRC.Udon;

public static class FixtureConsoleAcceptance
{
    public static void Run(){PrismPlayCheck.Run();}
    public static void Prepare()
    {
        PaletteBuild.Install();
        CueLabWireAudit.Run();
        CuePatchMotionCheck.Run();
        ExecutorLayoutAcceptance.Run();
        File.WriteAllText("Library/CueLabSource.frozen","Verified fixture surfaces and production shader / evaluator.");
    }
    static T Read<T>(UdonBehaviour b,string tag)=>(T)b.GetProgramVariable(tag);
    static void Require(bool ok,string why){if(!ok)throw new InvalidDataException("Fixture console: "+why);}
    static IEnumerator Settle(float seconds)
    {
        double deadline=Time.realtimeSinceStartupAsDouble+seconds;
        do{yield return null;}while(Time.realtimeSinceStartupAsDouble<deadline);
    }

    static void PushFader(Camera camera,Slider slider,float fraction)
    {
        var canvas=slider.GetComponentInParent<Canvas>();
        canvas.worldCamera=camera;
        // Use an operator ray into the physical fader, including hit-test and drag.
        var rect=(RectTransform)slider.transform;
        Vector3 target=rect.TransformPoint(new Vector3(rect.rect.center.x+3,Mathf.Lerp(rect.rect.yMin,rect.rect.yMax,fraction)));
        var face=(RectTransform)canvas.transform;
        Vector3 eye=face.TransformPoint(face.rect.center)-face.forward*1.5f;
        camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,face.up));
        camera.fieldOfView=58;Canvas.ForceUpdateCanvases();
        var pointer=new PointerEventData(EventSystem.current){position=camera.WorldToScreenPoint(target),button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>();canvas.GetComponent<GraphicRaycaster>().Raycast(pointer,hits);
        Require(hits.Count>0 && hits[0].gameObject.GetComponentInParent<Slider>()==slider,"fader hit was obstructed");
        pointer.pointerCurrentRaycast=pointer.pointerPressRaycast=hits[0];pointer.pressPosition=pointer.position;
        ExecuteEvents.Execute(slider.gameObject,pointer,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(slider.gameObject,pointer,ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(slider.gameObject,pointer,ExecuteEvents.pointerUpHandler);
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        string venue=HorizonAudienceCheck.Venue, dir="QA/CueLab/";
        var panel=PrismArenaCheck.Find("ConductorPanel");
        var top=new PrismArenaCheck.Op(panel,camera);
        var old=new PrismArenaCheck.Op(desk,camera);
        var main=Read<GameObject>(panel,"livePage").transform.Find("Programmer");
        PrismPlayCheck.Click(main.Find("_InputLocal").GetComponent<Button>(),"local");old.Click("_LookVerse");yield return null;
        int[] Start()=> (int[])Read<int[]>(desk,"outProgram").Clone();
        int[] Patch()=> (int[])Read<int[]>(desk,"outPatch").Clone();
        var before=Start();var original=Patch();
        top.Click("_OpenFixtureDesk");yield return null;var k=new PrismArenaCheck.Op(panel,camera);
        var sliders=Read<Slider[]>(panel,"axisFaders");
        k.Click("_Fixture6");k.Click("_FixtureThru");k.Click("_Fixture8");
        k.Click("_FixtureRemove");k.Click("_Fixture7");k.Click("_FixtureLocate");
        PushFader(camera,sliders[0],.65f);PushFader(camera,sliders[5],.26f);
        k.Click("_DeskAxis5");k.Click("_FixtureFine");k.Click("_FixturePlus");
        k.Click("_Executor0");k.Click("_FixtureStore");yield return null;
        Require(Start().SequenceEqual(before)&&Patch().SequenceEqual(original),"BLIND edits or RECORD changed output");
        k.Click("_FixtureTake");yield return null;
        var first=Start();var firstPatch=Patch();
        Require(first[0]==100 && first[5]==0 && first[6]==0 && first[7]>97,"actual pan fader/locate");
        Require(firstPatch[0]==160 && firstPatch[1]==0 && firstPatch[5]==1 && firstPatch[6]>=15 && firstPatch[6]<=36,"THRU, removing 07, fade fader");
        k.Click("_FixtureArm");k.Click("_FixtureAdd");k.Click("_Fixture34");
        var delay=Settle(.25f);while(delay.MoveNext())yield return null;
        Require(Patch()[4]==2 && Patch()[0]==160,"LIVE edits did not transmit");
        k.Click("_Executor1");k.Click("_FixtureStore");k.Click("_Executor0");k.Click("_FixtureGo");yield return null;
        Require(Start().SequenceEqual(first)&&Patch().SequenceEqual(firstPatch),"GO snapshot lost motion/mask/fade");
        k.Click("_Executor1");k.Click("_FixtureNext");yield return null;Require(Patch()[4]==2,"GO NEXT");
        k.Click("_FixtureArm");k.Click("_FixtureClear");k.Click("_FixtureTake");yield return null;
        Require(Patch()[5]==1 && Patch().Take(5).All(x=>x==0),"empty selection should select nothing");
        k.Click("_Executor0");k.Click("_FixtureGo");
        var screen=(RectTransform)panel.transform;var center=screen.TransformPoint(screen.rect.center);
        camera.transform.SetPositionAndRotation(center-screen.forward*1.42f,screen.rotation);camera.fieldOfView=55;camera.cullingMask|=1<<5;
        ConductorAcceptance.Frame(camera,dir+venue+"-FixtureConsole.jpg");
        k.Click("_FixtureDetails");yield return null;
        var detail=new PrismArenaCheck.Op(panel,camera);detail.Click("_ProField9");detail.Click("_ProUp");detail.Click("_ProApply");
        Require(Patch().SequenceEqual(firstPatch),"waveform page discarded selected fixtures");
        detail.Click("_ClosePro");top.Click("_OpenFixtureDesk");yield return null;
        k.Click("_FixtureAdd");k.Click("_Fixture12");
        var keep=(int[])Read<int[]>(panel,"cuePatch").Clone();
        k.Click("_FixtureRelease");yield return null;
        Require(Start()[0]==0 && Read<int[]>(panel,"cuePatch").SequenceEqual(keep),"RELEASE discarded blind edits");
        k.Click("_FixtureRead");k.Click("_FixtureAll");
        Require(Read<int[]>(panel,"cuePatch").Take(5).SequenceEqual(new[]{255,255,255,255,3}),"ALL incomplete mask");
        var hold=Read<Button>(panel,"fixtureHoldButton");int holdFlags=Read<int[]>(desk,"outConductor")[0];
        PrismPlayCheck.Click(hold,"physical HOLD");yield return null;
        Require(((Read<int[]>(desk,"outConductor")[0]^holdFlags)&128)!=0,"HOLD did not reach rig");
        PrismPlayCheck.Click(hold,"physical RESUME");yield return null;
        k.Click("_FixtureExit");yield return null;Require(!Read<GameObject>(panel,"fixtureDesk").activeSelf,"return to preferred live surface");
        if(venue=="WideHall")
        {
            var windows=ExecutorLayoutFile.Read("QA/CueLab/Executors/WindowsTour.awlexec.json");
            Require(windows.actions.Contains(134),"Windows export lost fixture 34");
            string unityExport=dir+"Executors/UnityTour.awlexec.json";
            windows.Write(unityExport);
            var reopened=ExecutorLayoutFile.Read(unityExport);
            Require(windows.actions.SequenceEqual(reopened.actions) && windows.labels.SequenceEqual(reopened.labels),"Unity/Windows assignment interchange");
            File.WriteAllText(dir+"Executors/Interchange.txt","PASS actual Windows-authored fixture 34 operator profile read in Unity, written back and reopened. All sixteen actions and operator labels matched.");
            int[] edit=(int[])first.Clone();edit[7]=74;int[] pick=(int[])firstPatch.Clone();pick[6]=42;
            Require(ArmoniaEditorMixer.SendDeskMotion(desk,edit,pick)&&Patch().SequenceEqual(pick),"Unity rehearsal patched GO");
            var editor=ProgrammerEditorDeskCheck.Exercise(camera,desk);
            while(editor.MoveNext())yield return editor.Current;
        }
        File.WriteAllText(dir+venue+"-FixtureConsole.txt","PASS World-space button and fader raycasts. 06 THRU 08 minus 07, 34 added in LIVE, pan position, FINE, fade, blind RECORD, empty mask, atomic TAKE, GO/NEXT and RELEASE. Precision editor retained patch. Single client.");
    }
}

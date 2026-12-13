using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VRC.Udon;

public static class IndividualCueAcceptance
{
    public static void Run(){PrismPlayCheck.Run();}
    public static void Prepare(){PaletteBuild.Install();FixtureWireAudit.Run();File.WriteAllText("Library/IndividualDeskBaked.txt","Serialized verified per-fixture sheets in all venues and prefabs.");}
    static T Read<T>(UdonBehaviour b,string key)=>(T)b.GetProgramVariable(key);
    static void Need(bool v,string msg){if(!v)throw new InvalidDataException("Individual desk: "+msg);}
    internal static void Click(GameObject root,string id)
    {
        var key=root.GetComponentsInChildren<Button>(true).Single(x=>x.name==id);
        Need(key.gameObject.activeInHierarchy,id+" hidden");PrismPlayCheck.Click(key,id);
    }
    internal static void Drag(Camera camera,Slider f,int value)
    {
        var canvas=f.GetComponentInParent<Canvas>();canvas.worldCamera=camera;
        var rect=(RectTransform)f.handleRect.parent;
        var target=rect.TransformPoint(new Vector3(Mathf.Lerp(rect.rect.xMin,rect.rect.xMax,value/f.maxValue),rect.rect.center.y));
        var face=(RectTransform)canvas.transform;var eye=face.TransformPoint(face.rect.center)-face.forward*1.5f;
        camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,face.up));
        Canvas.ForceUpdateCanvases();
        var pointer=new PointerEventData(EventSystem.current){position=camera.WorldToScreenPoint(target),button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>();canvas.GetComponent<GraphicRaycaster>().Raycast(pointer,hits);
        Need(hits.Count>0 && hits[0].gameObject.GetComponentInParent<Slider>()==f,"encoder obstructed "+f.name);
        pointer.pointerCurrentRaycast=pointer.pointerPressRaycast=hits[0];pointer.pressPosition=pointer.position;
        ExecuteEvents.Execute(f.gameObject,pointer,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(f.gameObject,pointer,ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(f.gameObject,pointer,ExecuteEvents.pointerUpHandler);
        Need(Mathf.RoundToInt(f.value)==value,"encoder "+f.name+" requested "+value+" read "+f.value);
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        var venue=HorizonAudienceCheck.Venue;var dir="QA/FixtureCue/";Directory.CreateDirectory(dir);
        var panel=PrismArenaCheck.Find("ConductorPanel");
        panel.SendCustomEvent("_Live");
        var home=Read<GameObject>(panel,"livePage").transform.Find("Programmer").gameObject;
        Click(home,"_InputLocal");Click(home,"_IndividualOpen");yield return null;
        var sheet=Read<GameObject>(panel,"individualPage");var deck=Read<GameObject>(panel,"executorDeck");
        byte[] Output()=>(byte[])Read<byte[]>(desk,"outFixtureRows").Clone();
        var initial=Output();var baseline=(int[])Read<int[]>(desk,"outProgram").Clone();
        var f=Read<Slider[]>(panel,"individualFaders");
        Click(sheet,"_IndividualRow0");Drag(camera,f[0],61);Drag(camera,f[1],75);Click(sheet,"_IndividualRed");Drag(camera,f[5],30);
        Click(sheet,"_IndividualRow1");Drag(camera,f[0],128);Drag(camera,f[1],110);Click(sheet,"_IndividualBlue");Drag(camera,f[5],80);
        Drag(camera,f[6],12);Click(sheet,"_IndividualSlot1");Click(sheet,"_IndividualStore");
        if(Read<int>(panel,"proConfirm")==1)Click(sheet,"_IndividualStore");
        Need(Output().SequenceEqual(initial) && Read<int[]>(desk,"outProgram").SequenceEqual(baseline),"BLIND/RECORD touched the live output");
        Click(sheet,"_IndividualTake");yield return null;
        var recalled=Output();Need(recalled.Take(14).SequenceEqual(new byte[]{15,61,75,255,0,0,30,15,128,110,0,0,255,80}),"01/02 did not retain independent values");
        Need(recalled.Skip(14).SequenceEqual(initial.Skip(14)) && Read<int[]>(desk,"outPatch")[6]==12,"unselected fixtures or fade changed");
        Need(Read<int[]>(desk,"outProgram").SequenceEqual(baseline),"an individual TAKE enabled global motion");
        Click(sheet,"_IndividualArm");Click(sheet,"_IndividualRow0");yield return null;
        Need(Output().SequenceEqual(recalled),"LIVE selection moved the rig");
        var rect=(RectTransform)panel.transform;var center=rect.TransformPoint(rect.rect.center);
        camera.transform.SetPositionAndRotation(center-rect.forward*1.42f,rect.rotation);camera.fieldOfView=55;camera.cullingMask|=1<<5;
        ConductorAcceptance.Frame(camera,dir+venue+"-FOH.jpg");
        Click(sheet,"_IndividualZero");double t=Time.realtimeSinceStartupAsDouble+.4;while(Time.realtimeSinceStartupAsDouble<t)yield return null;
        Need(Output()[6]==0 && (Output()[0]&8)!=0 && Output().Skip(7).SequenceEqual(recalled.Skip(7)),"LIVE zero or isolation");
        Click(sheet,"_IndividualPads");yield return null;Click(deck,"_ExecutorBankA");Click(deck,"_ExecutorPad2");yield return null;
        Need(Output().SequenceEqual(recalled),"A2 failed to restore both fixtures or inherited entries");
        // Reassign A8 to cue 2, then restore the entire show from that physical key.
        Click(deck,"_ExecutorAssign");yield return null;Click(deck,"_ExecutorPad8");Click(deck,"_ExecutorCueList");
        Click(deck,"_ExecutorChoice2");Click(deck,"_ExecutorSave");Click(deck,"_ExecutorClose");
        var group=Read<GameObject>(panel,"fixtureDesk");Click(group,"_IndividualOpen");yield return null;
        Click(sheet,"_IndividualRow1");Click(sheet,"_IndividualWhite");Click(sheet,"_IndividualTake");
        Need(Output()[10]==255,"TAKE did not change the blue fixture to white");
        Click(sheet,"_IndividualPads");yield return null;Click(deck,"_ExecutorPad8");yield return null;
        Need(Output().SequenceEqual(recalled),"reassigned A8 failed to restore full stored cue");
        File.WriteAllText(dir+venue+"-Operator.txt","PASS Physical UGUI: 01 red pan -29 tilt -15 dim 30%; 02 blue pan +38 tilt +20 dim 80%; fade 1.2 s. Selection in LIVE and BLIND inert. Other heads and global motion unchanged. STORE in blind, TAKE, explicit zero, GO A2 and reassigned A8 restored exact 238-byte snapshot.");
        Click(deck,"_ExecutorClose");Click(group,"_FixtureExit");yield return null;
    }
}

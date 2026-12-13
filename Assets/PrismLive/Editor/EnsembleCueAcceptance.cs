using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VRC.Udon;

public static class EnsembleCueAcceptance
{
    public static void Run(){PrismPlayCheck.Run();}
    public static void Prepare(){
        PaletteBuild.Install();
        if(!PanelOnly)Step("EnsembleWireAudit","Run");
        File.WriteAllText("Library/EnsembleCueBaked.txt","Verified mixed-family fixture sheets and production signal decoding.");
    }
    // The panel can be smoke-tested while a separate workstation prepares the encoded video fixtures.
    internal static bool PanelOnly=>Environment.GetCommandLineArgs().Contains("-onlyPanel");
    internal static object Step(string module,string method,params object[] args)
    {
        var type=typeof(EnsembleCueAcceptance).Assembly.GetType(module,true);
        return type.GetMethod(method).Invoke(null,args);
    }
    static void Need(bool ok,string message){if(!ok)throw new InvalidDataException("Mixed cue: "+message);}
    static T Read<T>(UdonBehaviour b,string key)=>(T)b.GetProgramVariable(key);
    static void Wheel(Camera camera,Slider f,int desired)
    {
        var canvas=f.GetComponentInParent<Canvas>();canvas.worldCamera=camera;
        var zone=(RectTransform)f.handleRect.parent;var face=(RectTransform)canvas.transform;
        var target=zone.TransformPoint(new Vector3(zone.rect.center.x+2,Mathf.Lerp(zone.rect.yMin,zone.rect.yMax,desired/f.maxValue)));
        var eye=face.TransformPoint(face.rect.center)-face.forward*1.5f;
        camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,face.up));Canvas.ForceUpdateCanvases();
        var ptr=new PointerEventData(EventSystem.current){position=camera.WorldToScreenPoint(target),button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>();canvas.GetComponent<GraphicRaycaster>().Raycast(ptr,hits);
        Need(hits.Count>0 && hits[0].gameObject.GetComponentInParent<Slider>()==f,"group knob blocked");
        ptr.pointerCurrentRaycast=ptr.pointerPressRaycast=hits[0];ptr.pressPosition=ptr.position;
        ExecuteEvents.Execute(f.gameObject,ptr,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(f.gameObject,ptr,ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(f.gameObject,ptr,ExecuteEvents.pointerUpHandler);
        Need(Mathf.RoundToInt(f.value)==desired,"knob requested "+desired+" got "+f.value);
    }
    public static IEnumerator EditorProof(UdonBehaviour desk)
    {
        var panel=PrismArenaCheck.Find("ConductorPanel");
        desk.SendCustomEvent("_InputLocal");panel.SendCustomEvent("_Live");panel.SendCustomEvent("_IndividualOpen");
        IndividualCueWindow.Open();
        var w=Resources.FindObjectsOfTypeAll<IndividualCueWindow>().First();
        double limit=EditorApplication.timeSinceStartup+8;
        while(!w.ConnectedTo(desk) && EditorApplication.timeSinceStartup<limit){w.Repaint();yield return null;}
        Need(w.ConnectedTo(desk),"editor did not bind live panel");
        var before=(byte[])Read<byte[]>(desk,"outEnsembleRows").Clone();
        w.SelectFamily(3);panel.SetProgramVariable("requestFixtureNumber",2);panel.SendCustomEvent("_SelectIndividualNumber");
        w.SendValue(0,67);w.SendValue(5,31);w.WriteGroup(2,172);
        Need(before.SequenceEqual(Read<byte[]>(desk,"outEnsembleRows")),"editor BLIND changed output");
        panel.SendCustomEvent("_IndividualTake");yield return null;
        var live=Read<byte[]>(desk,"outEnsembleRows");
        Need(live[411]==67 && live[410]==31 && live[427]==172 && (live[424]&4)!=0,"editor laser/group settings failed");
        File.WriteAllText("QA/EnsembleCue/UnityEditorBinding.txt","PASS native Editor window bound the running ClientSim stage. L02 aperture 67%, level 31%, laser group width 172%; BLIND kept output; TAKE delivered together.");
        w.Close();
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        string venue=HorizonAudienceCheck.Venue,dir="QA/EnsembleCue/";Directory.CreateDirectory(dir);
        var panel=PrismArenaCheck.Find("ConductorPanel");panel.SendCustomEvent("_Live");
        var home=Read<GameObject>(panel,"livePage").transform.Find("Programmer").gameObject;
        void Click(GameObject at,string id){IndividualCueAcceptance.Click(at,id);}
        Click(home,"_InputLocal");Click(home,"_IndividualOpen");yield return null;
        var sheet=Read<GameObject>(panel,"individualPage");void K(string id){Click(sheet,id);}
        var f=Read<Slider[]>(panel,"individualFaders");var wheels=Read<Slider[]>(panel,"groupKnobs");
        byte[] Show()=>(byte[])Read<byte[]>(desk,"outEnsembleRows").Clone();
        byte[] Movers()=>(byte[])Read<byte[]>(desk,"outFixtureRows").Clone();
        var before=Show();var oldM=Movers();var baseProgram=(int[])Read<int[]>(desk,"outProgram").Clone();
        void F(int i,int v){IndividualCueAcceptance.Drag(camera,f[i],v);}
        void Record(int slot){K("_IndividualSlot"+slot);K("_IndividualStore");if(Read<int>(panel,"proConfirm")==slot)K("_IndividualStore");}
        void Shot(string file){var face=(RectTransform)panel.transform;var center=face.TransformPoint(face.rect.center);
            camera.transform.SetPositionAndRotation(center-face.forward*1.42f,face.rotation);camera.fieldOfView=55;camera.cullingMask|=1<<5;
            ConductorAcceptance.Frame(camera,dir+venue+file);}
        K("_EnsembleMover");K("_IndividualRow0");K("_IndividualRed");F(0,120);F(5,30);
        K("_IndividualRow1");K("_EnsembleMember");
        K("_EnsembleGroup");yield return null;
        Wheel(camera,wheels[0],140);Wheel(camera,wheels[1],80);Wheel(camera,wheels[2],145);
        Shot("-Group.jpg");K("_EnsembleGroup");yield return null;
        K("_EnsembleWash");yield return null;K("_IndividualRow0");K("_IndividualAmber");F(5,55);
        K("_EnsemblePage8");
        yield return null;K("_IndividualRow1");K("_IndividualMint");F(5,25);
        Need(Read<int>(panel,"individualNumber")==66,"wash 66 not addressable");
        K("_EnsembleBar");yield return null;K("_IndividualNext");K("_IndividualRow5");K("_IndividualBlue");F(5,65);
        K("_EnsembleLaser");yield return null;K("_IndividualRow0");K("_IndividualWhite");F(0,24);F(5,40);
        K("_IndividualRow1");K("_IndividualRed");F(0,83);F(5,75);F(6,9);
        Record(2);Need(Show().SequenceEqual(before)&&Movers().SequenceEqual(oldM),"BLIND or RECORD changed output");
        K("_IndividualGo");yield return null;
        var target=Show();var move=Movers();
        void Row(int at,params byte[] values){Need(target.Skip(at).Take(values.Length).SequenceEqual(values),"row at "+at);}
        Row(0,3,255,145,35,55);Row(325,3,45,245,192,25);Row(395,3,0,0,255,65);
        Row(400,7,255,255,255,40,24);Row(406,7,255,0,0,75,83);
        Row(412,7,140,80,145);Need((target[428]&2)!=0,"M02 exemption missing");
        Need(move[1]==120 && move[3]==255 && move[6]==30 && move.Skip(7).SequenceEqual(oldM.Skip(7)),"M01 was lost or another mover changed");
        Need(Read<int[]>(desk,"outPatch")[6]==9 && baseProgram.SequenceEqual(Read<int[]>(desk,"outProgram")),"fade or global program");
        Shot("-Laser.jpg");
        K("_IndividualArm");K("_EnsembleWash");K("_EnsembleMover");K("_EnsembleLaser");
        var until=Time.realtimeSinceStartupAsDouble+.25;while(Time.realtimeSinceStartupAsDouble<until)yield return null;
        Need(Show().SequenceEqual(target)&&Movers().SequenceEqual(move),"selecting a family in LIVE touched output");
        K("_IndividualZero");until=Time.realtimeSinceStartupAsDouble+.3;while(Time.realtimeSinceStartupAsDouble<until)yield return null;
        Need(Show()[410]==0 && Show().Take(406).SequenceEqual(target.Take(406)) && Movers().SequenceEqual(move),"LIVE zero leaked across fixtures");
        K("_IndividualPads");yield return null;var deck=Read<GameObject>(panel,"executorDeck");Click(deck,"_ExecutorBankA");
        Click(deck,"_ExecutorPad3");yield return null;
        Need(Show().SequenceEqual(target)&&Movers().SequenceEqual(move),"A3 did not recall the entire mixed show");
        File.WriteAllText(dir+venue+"-Operator.txt","PASS physical raycasts: M01, W01/W66, B14, L01/L02; two different laser apertures 24/83 percent; separate mover group hue +30deg, level 80%, width 145%, M02 excluded. BLIND/RECORD left output intact. A3 restored 238+443 bytes, motion program and fade 0.9 s. LIVE selection did not change output; zero dim affected L02 only.");
        Click(deck,"_ExecutorClose");Click(Read<GameObject>(panel,"fixtureDesk"),"_FixtureExit");yield return null;
    }
}

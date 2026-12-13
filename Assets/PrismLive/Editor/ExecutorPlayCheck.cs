using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;
using VRC.Udon;

public static class ExecutorPlayCheck
{
    static T Read<T>(UdonBehaviour b,string key)=>(T)b.GetProgramVariable(key);
    static void Check(bool ok,string msg){if(!ok)throw new InvalidDataException("Executor operator: "+msg);}
    static void Click(GameObject surface,string name)
    {
        var button=surface.GetComponentsInChildren<Button>(true).Single(b=>b.name==name);
        Check(button.gameObject.activeInHierarchy,name+" hidden");
        try{PrismPlayCheck.Click(button,name);}
        catch(System.InvalidOperationException ex)
        {
            var canvas=button.GetComponentInParent<Canvas>();
            Vector3 target=button.GetComponent<RectTransform>().TransformPoint(button.GetComponent<RectTransform>().rect.center);
            var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){position=canvas.worldCamera.WorldToScreenPoint(target)};
            var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointer,hits);
            string summary=string.Join(" / ",hits.Take(7).Select(h=>h.gameObject.name+"#"+h.depth));
            throw new InvalidDataException(ex.Message+" targetGraphic depth="+button.targetGraphic.depth+" canvas "+canvas.name+" hits "+summary,ex);
        }
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour panel)
    {
        if(!(panel.GetProgramVariable("executorDeck") is GameObject))panel=PrismArenaCheck.Find("ConductorPanel");
        var desk=PrismArenaCheck.Find("PrismDesk");
        string dir="QA/CueLab/Executors", venue=HorizonAudienceCheck.Venue;
        Directory.CreateDirectory(dir);
        panel.SendCustomEvent("_Live");
        var home=Read<GameObject>(panel,"livePage").transform.Find("Programmer");
        Click(home.gameObject,"_InputLocal");Click(home.gameObject,"_OpenFixtureDesk");yield return null;
        var fixture=Read<GameObject>(panel,"fixtureDesk");
        var deck=Read<GameObject>(panel,"executorDeck");
        int[] Patch()=>(int[])Read<int[]>(desk,"outPatch").Clone();
        int[] Program()=>(int[])Read<int[]>(desk,"outProgram").Clone();
        bool Held()=>(Read<int[]>(desk,"outConductor")[0]&128)!=0;
        var startingPatch=Patch();var startingProgram=Program();
        Click(fixture,"_FixtureRead");Click(fixture,"_FixtureClear");Click(fixture,"_FixtureReplace");
        Click(fixture,"_Fixture3");Click(fixture,"_FixtureLocate");Click(fixture,"_Executor0");Click(fixture,"_FixtureStore");
        if(Read<int>(panel,"proConfirm")==0)Click(fixture,"_FixtureStore");
        Check(startingPatch.SequenceEqual(Patch()) && startingProgram.SequenceEqual(Program()),"blind cue preparation changed output");
        Click(fixture,"_ExecutorOpen");yield return null;Click(deck,"_ExecutorBankA");
        var keys=Read<int[]>(panel,"executorMap");Check(keys.Take(8).SequenceEqual(Enumerable.Range(1,8)),"A bank defaults");
        Click(deck,"_ExecutorPad1");yield return null;Check(Patch()[0]==4 && Program()[0]==100,"A1 direct cue");
        Click(deck,"_ExecutorBankB");
        Check(keys.Skip(8).Take(8).SequenceEqual(new[]{9,10,11,12,13,14,101,0}),"B bank defaults");
        Click(deck,"_ExecutorPad2");Click(deck,"_ExecutorPad2");Check(Held(),"HOLD toggled on second press");
        Click(deck,"_ExecutorPad3");Click(deck,"_ExecutorPad3");Check(!Held(),"RESUME toggled on second press");
        var bankBefore=Patch();var proBefore=Program();
        Click(deck,"_ExecutorPad8");Check(Patch().SequenceEqual(bankBefore) && Program().SequenceEqual(proBefore),"empty pad wrote output");
        Click(deck,"_ExecutorAssign");yield return null;Click(deck,"_ExecutorPad8");Click(deck,"_ExecutorFixtureList");
        for(int i=0;i<4;i++)Click(deck,"_ExecutorFollowing");
        Click(deck,"_ExecutorChoice2");Click(deck,"_ExecutorCancel");
        Check(Read<int[]>(panel,"executorMap")[15]==0,"Cancel stored binding");
        Click(deck,"_ExecutorAssign");yield return null;Click(deck,"_ExecutorPad8");Click(deck,"_ExecutorFixtureList");
        for(int i=0;i<4;i++)Click(deck,"_ExecutorFollowing");
        Click(deck,"_ExecutorChoice2");
        var rect=(RectTransform)panel.transform;Vector3 center=rect.TransformPoint(rect.rect.center);
        void Shot(string suffix){camera.transform.SetPositionAndRotation(center-rect.forward*1.42f,rect.rotation);camera.fieldOfView=55;camera.cullingMask|=1<<5;ConductorAcceptance.Frame(camera,dir+"/"+venue+suffix+".jpg");}
        Shot("-Assign");
        Click(deck,"_ExecutorSave");Check(Read<int[]>(panel,"executorMap")[15]==134,"commit fixture 34 to B8");
        Check(Patch().SequenceEqual(bankBefore) && Program().SequenceEqual(proBefore),"assign action reached stage");
        bool persisted=Read<bool>(panel,"playerMapRestored");
        if(persisted)
        {
            var personal=PlayerData.GetBytes(Networking.LocalPlayer,"ArmoniaWorldLight.CueLab.Keys.v1");
            Check(personal!=null && personal.Length==35 && personal[0]==2 && personal[33]==134 && (personal[2]&128)!=0,"PlayerData record absent");
        }
        Click(deck,"_ExecutorPad8");yield return null;
        var sheet=Read<GameObject>(panel,"individualPage");
        Check(sheet.activeSelf && Read<int>(panel,"individualNumber")==34 && Patch().SequenceEqual(bankBefore),"B8 should select 34 without output");
        Click(sheet,"_IndividualArm");Click(sheet,"_IndividualPads");yield return null;
        Click(deck,"_ExecutorPad7");yield return null;
        Check(sheet.activeSelf && Read<int>(panel,"individualNumber")==1 && Patch().SequenceEqual(bankBefore),"selecting fixture 01 changed output");
        Click(sheet,"_IndividualPads");yield return null;
        Click(deck,"_ExecutorPad5");yield return null;Check(Program()[0]==0,"B5 RELEASE");
        Click(deck,"_ExecutorPad6");Check(Read<int[]>(panel,"proDraft")[5]==0 && Program()[0]==0,"B6 LOCATE during BLIND");
        Click(deck,"_ExecutorBankA");Click(deck,"_ExecutorPad1");Click(deck,"_ExecutorBankB");Click(deck,"_ExecutorPad1");
        yield return null;Check(Read<int>(panel,"playingSlot")>=0,"B1 GO NEXT did not recall");
        int[] ArrayOf(string symbol)=>(int[])Read<int[]>(desk,symbol).Clone();
        int[] currentPro=Program(),currentPatch=Patch(),currentMix=ArrayOf("outMix"),currentControls=ArrayOf("outConductor");
        Click(deck,"_ExecutorAssign");yield return null;Click(deck,"_ExecutorExample");Click(deck,"_ExecutorCancel");
        Check(Read<int[]>(panel,"executorMap")[15]==134,"previewing example changed bank");
        Click(deck,"_ExecutorAssign");yield return null;Click(deck,"_ExecutorExample");Click(deck,"_ExecutorSave");
        Check(Read<int[]>(panel,"executorMap").SequenceEqual(new[]{201,202,207,214,218,220,225,230,241,247,261,302,305,314,10,11}),"sample map");
        Check(Program().SequenceEqual(currentPro) && Patch().SequenceEqual(currentPatch) && ArrayOf("outMix").SequenceEqual(currentMix)
            && ArrayOf("outConductor").SequenceEqual(currentControls),"assigning example reached stage");
        int bpm=Read<int>(desk,"outBpm"),avatar=currentMix[21];
        Click(deck,"_ExecutorBankA");Click(deck,"_ExecutorPad3");yield return null;
        Check(Read<int>(desk,"outCue")==FocusLooks.Cue(6) && ArrayOf("outMix").Take(21).SequenceEqual(Enumerable.Range(0,21).Select(i=>FocusLooks.Mix(6,i)))
            && bpm==Read<int>(desk,"outBpm") && avatar==ArrayOf("outMix")[21],"assigned show look or BPM/avatar preservation");
        currentPro=Program();currentPatch=Patch();currentMix=ArrayOf("outMix");currentControls=ArrayOf("outConductor");
        Click(deck,"_ExecutorBankB");Click(deck,"_ExecutorPad2");yield return null;ShowPalettes.Apply(currentControls,6);
        Check(ArrayOf("outConductor").SequenceEqual(currentControls) && ArrayOf("outMix").SequenceEqual(currentMix),"assigned palette changed other channels");
        Click(deck,"_ExecutorPad5");yield return null;currentMix[17]=4;
        Check(ArrayOf("outMix").SequenceEqual(currentMix) && ArrayOf("outConductor").SequenceEqual(currentControls),"gobo #305 not petals");
        Click(deck,"_ExecutorPad6");yield return null;currentControls[31]=3;
        Check(ArrayOf("outConductor").SequenceEqual(currentControls) && ArrayOf("outMix").SequenceEqual(currentMix)
            && Program().SequenceEqual(currentPro) && Patch().SequenceEqual(currentPatch),"wash #314 or unrelated channels");
        Shot("-Play");
        // Inject the same two ownership flags as a held stream. Scope is the pad gate.
        bool mode=Read<bool>(desk,"externalMode"),hold=Read<bool>(desk,"videoHold");
        desk.SetProgramVariable("externalMode",true);desk.SetProgramVariable("videoHold",true);
        Click(deck,"_ExecutorPad4");Click(deck,"_ExecutorPad1");Click(deck,"_ExecutorBankA");Click(deck,"_ExecutorPad1");
        Check(ArrayOf("outMix").SequenceEqual(currentMix) && ArrayOf("outConductor").SequenceEqual(currentControls),"show commands ignored external lock");
        desk.SetProgramVariable("externalMode",mode);desk.SetProgramVariable("videoHold",hold);
        // Use the SDK event name/argument exactly as ClientSimPlayer.CheckPlayerRestored.
        // Reset only this operator interface to model rejoining without creating a remote user.
        if(persisted)
        {
            void ResetOperator()
            {
                Click(deck,"_ExecutorClose");panel.SetProgramVariable("mapInitialized",false);
                panel.SetProgramVariable("playerMapRestored",false);panel.SetProgramVariable("overriddenKeys",0);
                panel.SetProgramVariable("earlyKeys",0);Click(fixture,"_ExecutorOpen");
            }
            ResetOperator();yield return null;
            Click(deck,"_ExecutorBankB");Click(deck,"_ExecutorAssign");yield return null;Click(deck,"_ExecutorPad8");Click(deck,"_ExecutorGoboList");
            Click(deck,"_ExecutorChoice1");Click(deck,"_ExecutorSave");
            var saved=PlayerData.GetBytes(Networking.LocalPlayer,"ArmoniaWorldLight.CueLab.Keys.v1");
            Check(saved.Length==35 && (saved[33]|(saved[34]<<8))==11,"joining edit wrote before restore");
            panel.RunEvent(UdonManager.UDON_EVENT_ONPLAYERRESTORED,("player",Networking.LocalPlayer));
            var recovered=Read<int[]>(panel,"executorMap");saved=PlayerData.GetBytes(Networking.LocalPlayer,"ArmoniaWorldLight.CueLab.Keys.v1");
            Check(recovered[12]==305 && recovered[13]==314 && recovered[15]==301 && (saved[33]|(saved[34]<<8))==301,"high-ID restore and joining edit merge");
            var legacy=new byte[19];legacy[0]=1;legacy[2]=128;legacy[18]=133;
            PlayerData.SetBytes("ArmoniaWorldLight.CueLab.Keys.v1",legacy);ResetOperator();
            panel.RunEvent(UdonManager.UDON_EVENT_ONPLAYERRESTORED,("player",Networking.LocalPlayer));
            Check(Read<int[]>(panel,"executorMap")[15]==133 && Read<int[]>(panel,"executorMap")[0]==1,"v1 personal key restore");
        }
        Click(deck,"_ExecutorAssign");yield return null;Click(deck,"_ExecutorVenue");Click(deck,"_ExecutorSave");
        Check(Read<int[]>(panel,"executorMap").SequenceEqual(Read<int[]>(panel,"executorDefaults")),"confirmed return to venue map");
        Click(deck,"_ExecutorClose");Click(fixture,"_FixtureExit");
        File.WriteAllText(dir+"/"+venue+"-World.txt","PASS ClientSim operator raycasts. Direct CUE, next, idempotent hold/resume, release, locate, take, empty. Canceled and confirmed fixture assignment 34; BLIND and LIVE. Canceled and loaded both sample banks; actual Look 07, Color 07, Gobo 305, Wash 314, retained BPM/avatar, isolated effect channels, and held-stream ownership flags. Venue defaults restored. Local PlayerData v1/v2 restore, high IDs and pre-restore edit merge exercised: "+persisted+".");
    }
}

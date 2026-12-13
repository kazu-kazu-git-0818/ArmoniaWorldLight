using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;

public static class ProgrammerAcceptance
{
    public static void Run(){PrismPlayCheck.Run();}
    public static void Rehearsal(){PrismPlayCheck.Run();}
    static void Check(bool yes,string name){if(!yes)throw new InvalidDataException(name);}
    static T Read<T>(UdonBehaviour b,string key)=>(T)b.GetProgramVariable(key);
    static IEnumerator Wait(float seconds)
    {
        double end=Time.realtimeSinceStartupAsDouble+seconds;
        for(int i=0;i<3 || Time.realtimeSinceStartupAsDouble<end;i++)yield return null;
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        string venue=HorizonAudienceCheck.Venue,dir="QA/Programmer/";
        var panel=PrismArenaCheck.Find("ConductorPanel");
        var keys=new PrismArenaCheck.Op(panel,camera);
        var baseKeys=new PrismArenaCheck.Op(desk,camera);
        var live=Read<GameObject>(panel,"livePage").transform.Find("Programmer");
        void Source(string id){PrismPlayCheck.Click(live.Find(id).GetComponent<Button>(),id);}
        int[] Output()=>(int[])Read<int[]>(desk,"outProgram").Clone();
        int[] Mix()=>(int[])Read<int[]>(desk,"outMix").Clone();
        int[] Console()=>(int[])Read<int[]>(desk,"outConductor").Clone();
        Source("_InputLocal");baseKeys.Click("_LookVerse");yield return null;
        var plain=Output();var mix=Mix();var console=Console();
        Check(plain[0]==0,"legacy cue should use native motion");
        keys.Click("_OpenPro");yield return null;
        var page=Read<GameObject>(panel,"programPage");
        Check(page.activeInHierarchy,"open from live panel");
        var controls=new PrismArenaCheck.Op(panel,camera);
        controls.Click("_ProFloor");controls.Click("_ProField9");controls.Click("_ProUp10");controls.Click("_ProUp");
        Check(Output().SequenceEqual(plain),"editing leaked live");
        controls.Click("_ProApply");yield return null;
        var floor=Output();
        Check(floor[0]==100 && floor[9]==32 && floor[11]==6,"apply draft with fine and coarse increment");
        Check(console.SequenceEqual(Console()) && mix.SequenceEqual(Mix()),"affected dimmer, color, optics or laser");
        controls.Click("_ProSlot1");controls.Click("_ProStore");
        controls.Click("_ProOrbit");controls.Click("_ProApply");yield return null;
        var orbit=Output();Check(orbit[2]==2 && orbit[9]==56 && orbit[11]==3,"orbit");
        controls.Click("_ProSlot3");controls.Click("_ProStore");
        controls.Click("_ProSlot1");controls.Click("_ProStore"); // first click must only arm overwrite
        controls.Click("_ProGo");yield return null;
        Check(Output().SequenceEqual(floor),"GO or overwrite protection");
        controls.Click("_ProSlot3");controls.Click("_ProGo");yield return null;
        Check(Output().SequenceEqual(orbit),"GO did not restore second motion");
        var wait=Wait(.45f);while(wait.MoveNext())yield return null;
        var rear=Object.FindObjectsOfType<Camera>(true).Single(c=>c.name=="Rear programme camera");
        ConductorAcceptance.Frame(rear,dir+venue+"-Orbit.jpg",1440,false);
        if(venue=="WideHall")
        {
            var face=(RectTransform)panel.transform;
            var at=face.TransformPoint(face.rect.center);
            camera.transform.SetPositionAndRotation(at-face.forward*1.42f,face.rotation);
            camera.fieldOfView=55;camera.cullingMask|=1<<5;
            ConductorAcceptance.Frame(camera,dir+"Venue-Programmer.jpg");
        }
        controls.Click("_ProRelease");yield return null;
        Check(Output()[0]==0 && console.SequenceEqual(Console()) && mix.SequenceEqual(Mix()),"release or family isolation");
        controls.Click("_ClosePro");yield return null;
        Check(!page.activeSelf,"return to live");
        keys.Click("_OpenPro");controls.Click("_ProSlot3");controls.Click("_ProGo");controls.Click("_ClosePro");
        keys.Click("_Motion2");yield return null;
        Check(Output()[0]==0,"explicit simple motion did not take control");
        baseKeys.Click("_LookChorus");yield return null;
        Check(Output()[0]==0,"user's regular live cues");
        // Feed the receiver's validated snapshot; H.264 and shader decode have a separate wire test.
        var packet=new int[32];packet[4]=5;packet[5]=63;packet[6]=144;packet[8]=18;
        packet[10]=1;packet[13]=61;packet[14]=37;packet[15]=42;packet[21]=30;packet[22]=55;
        desk.SetProgramVariable("videoPacket",packet);
        desk.SetProgramVariable("videoProgram",(int[])floor.Clone());
        desk.SetProgramVariable("videoConductor",Console());
        desk.SetProgramVariable("videoMix",Mix());
        desk.SendCustomEvent("_ApplyVideo");Source("_InputVideo");yield return null;
        keys.Click("_OpenPro");yield return null;panel.SendCustomEvent("_Poll");
        Check(Output().SequenceEqual(floor) && !controls.Button("_ProApply").interactable,"stream reflection / input lock");
        panel.SendCustomEvent("_ProRelease");Check(Output().SequenceEqual(floor),"release overrode stream");
        desk.SendCustomEvent("_VideoLost");yield return null;
        Check(Output().SequenceEqual(floor),"lost signal");
        controls.Click("_ClosePro");Source("_InputLocal");yield return null;
        Check(Output().SequenceEqual(floor),"takeover lost motion");
        File.WriteAllText(dir+venue+"-Operator.txt","PASS Real world-space raycasts: open, edit without leaking, fine and coarse increments, apply, store two motions, guard overwrite, GO, release, existing chorus, stream lock, signal hold and takeover. Non-position optics, mix and family values were checked. Single-client Unity ClientSim.");
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

public static class WashAcceptance
{
    public static void Run() { PrismPlayCheck.Run(); }

    static T Value<T>(UdonBehaviour obj,string field) => (T)obj.GetProgramVariable(field);
    static void Require(bool ok,string label) { if(!ok) throw new InvalidDataException(label); }
    static IEnumerator Settle(float duration)
    {
        double end=Time.realtimeSinceStartupAsDouble+duration;
        for(int i=0;i<3 || Time.realtimeSinceStartupAsDouble<end;i++) yield return null;
    }

    static IEnumerator Shoot(Camera camera, UdonBehaviour panel,UdonBehaviour desk, Camera rear, string venue)
    {
        var keys=new PrismArenaCheck.Op(panel,camera);
        ConductorAcceptance.Frame(rear,"QA/Wash/"+venue+"-Song.jpg",1280,false);
        var face=(RectTransform)panel.transform;
        var at=face.TransformPoint(face.rect.center);
        camera.transform.SetPositionAndRotation(at-face.forward*1.42f,face.rotation);
        camera.fieldOfView=55;camera.cullingMask |=1<<5;
        ConductorAcceptance.Frame(camera,"QA/Wash/"+venue+"-Desk.jpg");
        if(venue!="WideHall")yield break;
        Directory.CreateDirectory("QA/Wash/Frames");
        // Isolate the wash family with the real power keys so movement in the film
        // describes the wash's phase rather than any overlapping moving profile.
        int flags=Value<int[]>(desk,"outConductor")[0];
        for(int family=0;family<6;family++)
            if(((flags>>family)&1)!=(family==1?1:0))keys.Click("_Power"+family);
        keys.Click("_OpenPalettes");yield return null;
        new PrismArenaCheck.Op(panel,camera).Click("_Palette2");yield return null;
        foreach(int mode in new[]{3,4,5})
        {
            keys.Click("_Wash"+mode);
            var wait=Settle(.45f);while(wait.MoveNext())yield return wait.Current;
            for(int i=0;i<16;i++)
            {
                double clock=Networking.GetServerTimeInSeconds();
                double beat=32+i*.25;
                desk.SetProgramVariable("manualBeatBase",beat);
                desk.SetProgramVariable("manualBeatStamp",clock);
                desk.SetProgramVariable("beatBase",beat);
                desk.SetProgramVariable("beatStamp",clock);
                yield return null;
                yield return null;
                ConductorAcceptance.Frame(rear,"QA/Wash/Frames/"+mode+"-"+i.ToString("D2")+".jpg",1024,false);
            }
        }
    }

    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        string venue=HorizonAudienceCheck.Venue;
        var panel=PrismArenaCheck.Find("ConductorPanel");
        var keys=new PrismArenaCheck.Op(panel,camera);
        var live=new PrismArenaCheck.Op(desk,camera);
        Transform program=Value<GameObject>(panel,"livePage").transform.Find("Programmer");
        void DeskKey(string id) {PrismPlayCheck.Click(program.Find(id).GetComponent<Button>(),id);}
        int[] Controls()=>Value<int[]>(desk,"outConductor");
        int[] Mix()=>Value<int[]>(desk,"outMix");
        int Number(string name)=>Value<int>(desk,name);
        DeskKey("_InputLocal");live.Click("_LookVerse");yield return null;
        desk.SetProgramVariable("draftBpm",128);desk.SendCustomEvent("_SetBpm");
        keys.Click("_Motion1"); yield return null;
        int[] startMix=(int[])Mix().Clone(),expected=(int[])Controls().Clone();
        int level=Number("outLevel"),fog=Number("outFog"),laser=Number("outLaser");
        DeskKey("_Floor32");yield return null;
        expected[17]=0;
        Require(Number("outTurn")==2 && Number("outDance")==2 && expected.SequenceEqual(Controls()),"32-beat floor cue");
        DeskKey("_Floor64");yield return null;
        Require(Number("outTurn")==3 && Number("outBpm")==128 && Mix().SequenceEqual(startMix),"64-beat floor cue");
        var wash=Value<Image[]>(panel,"washKeys");
        foreach(int mode in new[]{1,2,3,4,5,0,3})
        {
            keys.Click("_Wash"+mode);
            yield return null;
            expected[31]=mode;
            Require(expected.SequenceEqual(Controls()) && Mix().SequenceEqual(startMix) &&
                Number("outLevel")==level && Number("outFog")==fog && Number("outLaser")==laser,"isolated wash "+mode);
            Require(wash[mode].color==Value<Color>(panel,"chosen"),"accepted key "+mode);
        }
        var rear=UnityEngine.Object.FindObjectsOfType<Camera>(true).Single(c=>c.name=="Rear programme camera");
        var photo=Shoot(camera,panel,desk,rear,venue);while(photo.MoveNext())yield return photo.Current;
        live.Click("_LookChorus");yield return null;
        panel.SendCustomEvent("_Poll");
        Require(!program.Find("_Floor32").GetComponent<Button>().interactable,"floor key unavailable in chorus");
        var chorusWait=Settle(.65f);while(chorusWait.MoveNext())yield return chorusWait.Current;
        // Restore the full rig for the chorus audience view.
        int mask=Controls()[0];for(int i=0;i<6;i++)if((mask&(1<<i))==0)keys.Click("_Power"+i);
        var fullWait=Settle(.35f);while(fullWait.MoveNext())yield return fullWait.Current;
        ConductorAcceptance.Frame(rear,"QA/Wash/"+venue+"-Chorus.jpg",1280,false);

        // Feed the existing validated packet entry point and use the saved physical takeover key.
        var packet=new int[32];packet[4]=5;packet[5]=63;packet[6]=144;packet[8]=18;
        packet[10]=1;packet[13]=61;packet[14]=37;packet[15]=42;packet[21]=30;packet[22]=55;
        var wire=(int[])Controls().Clone();wire[31]=4;wire[9]=78;wire[18]=94;
        var wireMix=(int[])Mix().Clone();wireMix[1]=67;wireMix[21]=43;
        desk.SetProgramVariable("videoConductor",wire);desk.SetProgramVariable("videoMix",wireMix);
        desk.SetProgramVariable("videoPacket",packet);desk.SendCustomEvent("_ApplyVideo");
        DeskKey("_InputVideo");yield return null;panel.SendCustomEvent("_Poll");
        Require(Controls()[31]==4 && !wash[0].GetComponent<Button>().interactable,"external display and input lock");
        panel.SendCustomEvent("_Wash0");
        Require(Controls()[31]==4,"receiver retained its wash");
        double beat=Value<double>(desk,"beatBase"),stamp=Value<double>(desk,"beatStamp");
        desk.SendCustomEvent("_VideoLost");yield return null;panel.SendCustomEvent("_Poll");
        Require(Value<bool>(desk,"videoHold") && !Value<bool>(desk,"videoLive") && Controls()[31]==4 &&
            Number("outBpm")==144 && Mix().SequenceEqual(wireMix),"signal loss keeps received look");
        // Returning signal resumes automatically. Drop once more to verify manual capture during an outage.
        desk.SendCustomEvent("_ApplyVideo");yield return null;
        Require(Value<bool>(desk,"videoLive") && !Value<bool>(desk,"videoHold"),"wire recovered");
        desk.SendCustomEvent("_VideoLost"); yield return null;
        beat=Value<double>(desk,"beatBase");stamp=Value<double>(desk,"beatStamp");
        DeskKey("_InputLocal");yield return null;panel.SendCustomEvent("_Poll");
        Require(!Value<bool>(desk,"externalMode") && Number("outBpm")==144 && Number("outLevel")==61 &&
            Controls().SequenceEqual(wire) && Mix().SequenceEqual(wireMix),"local takeover preserves current output");
        Require(Math.Abs(Value<double>(desk,"beatBase")-beat)<.005 && Math.Abs(Value<double>(desk,"beatStamp")-stamp)<.005,
            "local takeover preserves the external beat anchor");
        Require(wash[5].GetComponent<Button>().interactable,"local input received");
        keys.Click("_Wash5");yield return null;
        Require(Controls()[31]==5 && Mix()[21]==43,"new venue input after capture");
        DeskKey("_InputVideo");yield return null;
        desk.SendCustomEvent("_ApplyVideo");yield return null;
        Require(Controls()[31]==4 && Number("outLevel")==61,"return to stream");
        File.WriteAllText("QA/Wash/"+venue+"-Operability.txt",
            "PASS six wash keys via real world-space raycast; mode highlight and family isolation; 32/64 beat floor on song; disabled in chorus. External receiver lock, local takeover of 32 controls, 22 mixes, tempo and phase, new local wash, return to stream. Single-client Unity ClientSim.");
    }
}

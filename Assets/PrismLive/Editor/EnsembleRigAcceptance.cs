using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.Udon;

public static class EnsembleRigAcceptance
{
    static T Read<T>(UdonBehaviour b,string key)=>(T)b.GetProgramVariable(key);
    static void Need(bool ok,string why){if(!ok)throw new InvalidDataException("Mixed fixture optics: "+why);}
    static void Put(byte[] sheet,int family,int fixture,byte r,byte g,byte b,byte dim,byte aperture=0)
    {
        int pos=EnsembleChannels.Offset(family,fixture-1);sheet[pos]=(byte)(family==3?7:3);sheet[pos+1]=r;sheet[pos+2]=g;sheet[pos+3]=b;sheet[pos+4]=dim;
        if(family==3)sheet[pos+5]=aperture;
    }
    static IEnumerator Settle(float seconds)
    {
        double end=Time.realtimeSinceStartupAsDouble+seconds;
        for(int i=0;i<4 || Time.realtimeSinceStartupAsDouble<end;i++)yield return null;
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        string dir="QA/EnsembleCue/Optics";Directory.CreateDirectory(dir);
        var native=Read<UdonBehaviour>(desk,"rig");var arena=PrismArenaCheck.Find("PrismArenaRig");
        var rear=PrismArenaCheck.Find("PrismRearRig");var fx=PrismArenaCheck.Find("PrismStageEffects");
        var fans=Read<MeshRenderer[]>(native,"fanSheets");var emitters=Read<MeshRenderer[]>(native,"laserLaunch");
        var scanners=Read<Transform[]>(native,"laserPivots");var movers=Read<Transform[]>(native,"moverTargets");
        var beams=Read<MeshRenderer[]>(arena,"beams");var vrsl=Read<MeshRenderer[]>(native,"moverRenderers");
        var washes=Read<MeshRenderer>(fx,"stageWashes");var bars=Read<MeshRenderer>(fx,"pixelBars");var walls=Read<MeshRenderer>(rear,"houseWash");
        var block=new MaterialPropertyBlock();
        Vector4 V(Renderer r,string tag){r.GetPropertyBlock(block);return block.GetVector(tag);}
        float F(Renderer r,string tag){r.GetPropertyBlock(block);return block.GetFloat(tag);}
        Vector4 Row(Renderer r,string tag,int i){r.GetPropertyBlock(block);return block.GetVectorArray(tag)[i];}
        var oldMov=(byte[])Read<byte[]>(desk,"outFixtureRows").Clone();var old=(byte[])Read<byte[]>(desk,"outEnsembleRows").Clone();
        int oldFade=Read<int[]>(desk,"outPatch")[6];
        desk.SendCustomEvent("_InputLocal");desk.SendCustomEvent("_Restore");desk.SendCustomEvent("_LookChorus");
        byte[] mov=new byte[238];mov[0]=15;mov[1]=72;mov[2]=102;mov[3]=255;mov[6]=61;
        void Take(byte[] sheet,int fade){desk.SetProgramVariable("requestFixtureRows",(byte[])mov.Clone());desk.SetProgramVariable("requestFixtureFade",fade);desk.SetProgramVariable("requestEnsembleRows",(byte[])sheet.Clone());desk.SendCustomEvent("_ApplyEnsembleRows");}
        var rows=new byte[443];Put(rows,1,1,8,235,92,65);Put(rows,1,25,255,0,0,77);Put(rows,1,37,255,140,0,28);Put(rows,1,53,0,0,255,42);Put(rows,1,65,0,255,0,70);
        Put(rows,2,14,255,20,180,54);Put(rows,3,1,0,255,255,90,12);Put(rows,3,2,255,0,20,30,82);
        Take(rows,0);var wait=Settle(.65f);while(wait.MoveNext())yield return null;
        Need(Row(washes,"_EnsembleAttr",34).x>.64f && Row(washes,"_EnsembleTint",34).y>.79f,"W01 not received by stage wash lens/beam/pool shader");
        Need(Row(bars,"_EnsembleAttr",113).x>.53f && Row(bars,"_EnsembleAttr",112).y==0,"B14 bank isolation");
        Need(Row(walls,"_EnsembleTint",86).z>.99f && Row(Read<MeshRenderer>(rear,"optics"),"_EnsembleAttr",70).y>.99f,"rear W37 / architectural W53 outputs");
        beams[6].GetPropertyBlock(block);var auxGel=block.GetColor("_Ink");
        Need(beams[6].enabled && auxGel.r>3f*auxGel.g && F(beams[6],"_Level")>0,"W25 auxiliary not emitting");
        Need(vrsl[4*5+3].enabled && F(vrsl[4*5+3],"_Level")>0,"W65 VRSL not emitting");
        float small=V(fans[0],"_HalfSpan").magnitude,wide=V(fans[1],"_HalfSpan").magnitude;float laserLevel=F(fans[0],"_Level");
        Need(laserLevel>.01f && F(fans[1],"_Level")>0 && V(emitters[0],"_EmitterRGB").y>.99f && V(fans[1],"_EmitterRGB").x>.99f,"two scanner RGB/dim not independent");
        var held=scanners.Select(t=>t.localRotation).ToArray();var origin=native.transform.TransformPoint(Read<Vector3[]>(native,"nativeOrigins")[0]);var aimed=movers[0].position-origin;
        rows[405]=88;rows[411]=10;int g=EnsembleChannels.Group(1);rows[g]=7;rows[g+1]=160;rows[g+2]=50;rows[g+3]=140;
        int ordinal=EnsembleChannels.Ordinal(1,24);rows[428+ordinal/8]|=(byte)(1<<(ordinal%8));
        g=EnsembleChannels.Group(0);rows[g]=4;rows[g+3]=40;
        Take(rows,0);wait=Settle(.35f);while(wait.MoveNext())yield return null;
        float opened=V(fans[0],"_HalfSpan").magnitude,closed=V(fans[1],"_HalfSpan").magnitude;
        Need(opened>small*1.1f && closed<wide*.95f,"independent scanner apertures "+small+" -> "+opened+" / "+wide+" -> "+closed);
        Need(Quaternion.Angle(held[0],scanners[0].localRotation)<.1f && Quaternion.Angle(held[1],scanners[1].localRotation)<.1f,"flat aperture changed scanner aim");
        var afterAim=movers[0].position-origin;float aimError=Vector3.Angle(aimed,afterAim);
        Need(aimError<.08f,"manual pan/tilt rotation "+aimError+" degrees before="+aimed+" after="+afterAim);
        var group=Row(washes,"_EnsembleTrim",34);Need(group.x>.16f && group.y<-.49f && group.z>.39f && Row(washes,"_EnsembleTrim",ordinal)==Vector4.zero,"group or excluded W25 incorrect");
        rows[404]=0;Take(rows,0);wait=Settle(.14f);while(wait.MoveNext())yield return null;
        Need(!fans[0].enabled && fans[1].enabled,"explicit L01 zero affected adjacent scanner");
        desk.SendCustomEvent("_Blackout");wait=Settle(.20f);while(wait.MoveNext())yield return null;
        Need(!fans[1].enabled && !beams[6].enabled && !bars.enabled,"master blackout did not cover all addressed families");
        desk.SendCustomEvent("_Restore");mov=oldMov;Take(old,oldFade);
        Read<MeshRenderer>(rear,"heads").GetPropertyBlock(block);string rearProof=EnsembleRearAimProbe.Measure(block.GetVector("_Plot"));
        File.WriteAllText(dir+"/"+HorizonAudienceCheck.Venue+"-Mixed.txt",FormattableString.Invariant($"PASS real fixture outputs W01, W25, W37, W53, W65, B14, L01/L02, M01 manual aim. Independent planar half spans {small:F3} -> {opened:F3} / {wide:F3} -> {closed:F3} m. Group hue/level/zoom, W25 exclusion, explicit zero, master blackout. M01 axis change {aimError:F5} deg; target-marker range {aimed.magnitude:F3} -> {afterAim.magnitude:F3} m. {rearProof}"));
    }
}

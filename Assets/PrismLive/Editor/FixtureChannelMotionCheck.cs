using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.Udon;

public static class FixtureChannelMotionCheck
{
    static T Read<T>(UdonBehaviour udon,string key)=>(T)udon.GetProgramVariable(key);
    static void Check(bool ok,string text){if(!ok)throw new InvalidDataException("Individual fixture optics: "+text);}
    static IEnumerator Frames(float seconds)
    {
        double end=Time.realtimeSinceStartupAsDouble+seconds;
        for(int n=0;n<3 || Time.realtimeSinceStartupAsDouble<end;n++)yield return null;
    }
    static void Put(byte[] rows,int id,int pan,int tilt,byte r,byte g,byte b,byte dim)
    {
        int p=(id-1)*7;rows[p]=15;rows[p+1]=(byte)(pan+90);rows[p+2]=(byte)(tilt+90);
        rows[p+3]=r;rows[p+4]=g;rows[p+5]=b;rows[p+6]=dim;
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        string dir="QA/FixtureCue/Optics",venue=HorizonAudienceCheck.Venue;
        Directory.CreateDirectory(dir);
        var native=Read<UdonBehaviour>(desk,"rig");var arena=PrismArenaCheck.Find("PrismArenaRig");var rear=PrismArenaCheck.Find("PrismRearRig");
        var pools=Read<MeshRenderer[]>(native,"goboPools");var passes=Read<MeshRenderer[]>(native,"moverRenderers");
        var targets=Read<Transform[]>(native,"moverTargets");var scans=Read<Transform[]>(native,"laserPivots");
        var beams=Read<MeshRenderer[]>(arena,"beams");var heads=Read<MeshRenderer[]>(arena,"hardware");var hits=Read<MeshRenderer[]>(arena,"footprints");
        Renderer optics=Read<Renderer>(rear,"optics");var mb=new MaterialPropertyBlock();
        float F(Renderer r,string key){r.GetPropertyBlock(mb);return mb.GetFloat(key);}
        Color C(Renderer r,string key){r.GetPropertyBlock(mb);return mb.GetColor(key);}
        desk.SendCustomEvent("_InputLocal");desk.SendCustomEvent("_Restore");desk.SendCustomEvent("_LookVerse");
        if((Read<int[]>(desk,"outConductor")[0]&128)==0)desk.SendCustomEvent("_MotionHold");
        var initial=(byte[])Read<byte[]>(desk,"outFixtureRows").Clone();int initialFade=Read<int[]>(desk,"outPatch")[6];
        void Apply(byte[] value,int fade){desk.SetProgramVariable("requestFixtureRows",(byte[])value.Clone());desk.SetProgramVariable("requestFixtureFade",fade);desk.SendCustomEvent("_ApplyFixtureRows");}
        var rows=new byte[238];Apply(rows,0);
        var wait=Frames(.8f);while(wait.MoveNext())yield return null;
        var nativeRest=targets.Select(t=>t.position).ToArray();var auxRest=(Vector3[])Read<Vector3[]>(arena,"targets").Clone();
        float washLevel=F(passes[4*5+3],"_Level");var scan=scans.Select(t=>t.rotation).ToArray();
        int avatar=Read<int[]>(desk,"outMix")[21];
        Put(rows,1,14,2,255,0,0,88);Put(rows,7,-18,0,0,255,0,73);Put(rows,34,3,1,0,0,255,100);Apply(rows,0);
        wait=Frames(.2f);while(wait.MoveNext())yield return null;
        Check(Vector3.Distance(targets[0].position,nativeRest[0])>.18f && Vector3.Distance(Read<Vector3[]>(arena,"targets")[0],auxRest[0])>.18f,"native or auxiliary angle");
        Check(Vector3.Distance(targets[1].position,nativeRest[1])<.08f && Vector3.Distance(targets[4].position,nativeRest[4])<.08f &&
            Mathf.Abs(F(passes[4*5+3],"_Level")-washLevel)<.03f,"unselected native/wash drift");
        Check(scans.Select((t,i)=>Quaternion.Angle(t.rotation,scan[i])).Max()<.1f && avatar==Read<int[]>(desk,"outMix")[21],"laser/performer drift");
        Check(passes[3].enabled && beams[0].enabled && C(passes[0],"_Emission").r>.95f && C(passes[3],"_Ink").g<.002f &&
            C(pools[0],"_Ink").r>.95f,"native lens, beam or projection color");
        Check(C(heads[0],"_Ink").g>.95f && C(beams[0],"_Ink").r<.002f && C(hits[0],"_Ink").g>.95f,"auxiliary lens, beam or projection color");
        var rearColor=FixtureChannelGpuProbe.Measure(optics,31,dir+"/"+venue+"-034-Blue.png");
        Check(rearColor.b>.001f && rearColor.b>4*(rearColor.r+.00001f),"actual rear GPU blue "+rearColor.ToString("F4"));
        float full=F(passes[3],"_Level");rows[6]=44;Apply(rows,0);wait=Frames(.08f);while(wait.MoveNext())yield return null;
        float half=F(passes[3],"_Level");Check(full>.001f && Mathf.Abs(half/full-.5f)<.025f,"linear field dimmer "+half+"/"+full);
        rows[6]=0;Apply(rows,10);wait=Frames(.3f);while(wait.MoveNext())yield return null;
        float mid=F(passes[3],"_Level");Check(mid>0 && mid<half*.98f,"fade entered intermediate output "+mid);
        rows[6]=100;Apply(rows,10);
        float after=F(passes[3],"_Level");Check(Mathf.Abs(after-mid)<.03f,"fade interruption jumped");
        wait=Frames(1.1f);while(wait.MoveNext())yield return null;
        Check(F(passes[3],"_Level")>half*1.9f,"interrupted fade endpoint");
        rows[6]=0;Apply(rows,0);wait=Frames(.08f);while(wait.MoveNext())yield return null;
        Check(!passes[3].enabled && F(passes[0],"_GlobalIntensity")<.0001f && beams[0].enabled,"individual zero / unaffected neighbour");
        desk.SendCustomEvent("_Blackout");wait=Frames(.10f);while(wait.MoveNext())yield return null;
        optics.GetPropertyBlock(mb);Check(!beams[0].enabled && mb.GetFloat("_Level")<.001f,"grand blackout");
        desk.SendCustomEvent("_Restore");Apply(initial,initialFade);
        if((Read<int[]>(desk,"outConductor")[0]&128)!=0)desk.SendCustomEvent("_MotionHold");
        File.WriteAllText(dir+"/"+venue+"-Individual.txt",FormattableString.Invariant($"PASS Native 01 red, aux 07 green, rear 34 blue measured in actual renderer and isolated GPU lens. Native emitted gain at 88% / 44% = {full:F4} / {half:F4}, interrupted 1 s fade before / after retarget {mid:F4} / {after:F4}. Head-off and master blackout, wash, laser, avatar trim checked. GPU mean blue RGB {rearColor.ToString("F4")}."));
    }
}

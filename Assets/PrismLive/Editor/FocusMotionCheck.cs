using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

public static class FocusMotionCheck
{
    static void Require(bool pass,string message)
    {
        if(!pass)throw new InvalidDataException("Focus motion: "+message);
    }

    static T V<T>(UdonBehaviour component,string name) => (T)component.GetProgramVariable(name);
    static double TimeNow => Time.realtimeSinceStartupAsDouble;

    static IEnumerator Settle(float seconds)
    {
        double end=TimeNow+seconds;
        for(int i=0;i<3 || TimeNow<end;i++)yield return null;
    }

    static void Channel(UdonBehaviour desk,int channel,int value,bool optical=false)
    {
        string prefix=optical?"requestMix":"requestConductor";
        desk.SetProgramVariable(prefix+"Channel",channel);
        desk.SetProgramVariable(prefix+"Value",value);
        desk.SendCustomEvent(optical?"_SetMix":"_SetConductor");
    }

    static float Elevation(Vector3 ray)
    {
        return Mathf.Atan2(ray.y,-ray.z)*Mathf.Rad2Deg;
    }

    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        var panel=PrismArenaCheck.Find("ConductorPanel");
        panel.SendCustomEvent("_Live");yield return null;
        var live=new PrismArenaCheck.Op(panel,camera);
        var op=new PrismArenaCheck.Op(desk,camera);
        var rig=V<UdonBehaviour>(desk,"rig");
        var arena=PrismArenaCheck.Find("PrismArenaRig");
        var targets=V<Transform[]>(rig,"moverTargets");
        var origins=V<Vector3[]>(rig,"nativeOrigins");
        var sheets=V<MeshRenderer[]>(rig,"fanSheets");
        var hardware=V<MeshRenderer[]>(rig,"moverRenderers");
        var scanners=V<Transform[]>(rig,"laserPivots");
        var cases=rig.transform.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Scanner body").ToArray();
        Require(cases.Length==2,"expected two scanner cases");
        var starts=cases.Select(t=>t.rotation).ToArray();
        op.Click("_InputLocal");op.Click("_LookChorus");
        Channel(desk,0,127);Channel(desk,1,0);Channel(desk,16,12);
        Channel(desk,18,90);Channel(desk,19,90);
        Channel(desk,7,1,true);Channel(desk,9,12,true);Channel(desk,10,0,true);
        Channel(desk,11,12,true);Channel(desk,12,0,true);Channel(desk,2,100,true);
        desk.SetProgramVariable("draftBpm",200);desk.SendCustomEvent("_SetBpm");
        live.Click("_Motion2");
        var settle=Settle(.55f);while(settle.MoveNext())yield return null;
        float lowest=180,highest=-180,sideways=0,disagreement=0;
        int frames=0;double until=TimeNow+5.05;
        while(TimeNow<until)
        {
            Vector3 ray=(rig.transform.InverseTransformPoint(targets[0].position)-origins[0]).normalized;
            lowest=Mathf.Min(lowest,Elevation(ray));highest=Mathf.Max(highest,Elevation(ray));
            sideways=Mathf.Max(sideways,Mathf.Abs(ray.x));
            var marks=V<Vector3[]>(arena,"targets");var mounts=V<Vector3[]>(arena,"origins");
            disagreement=Mathf.Max(disagreement,Vector3.Angle(ray,marks[0]-mounts[0]));
            frames++;yield return null;
        }
        Require(frames>8 && lowest<4 && highest>96 && highest<101 && sideways<.01f,
            $"vertical excursion {lowest:F2} to {highest:F2} / sideways {sideways:F4}");
        live.Click("_Motion3");
        settle=Settle(.6f);while(settle.MoveNext())yield return null;
        var baseAim=targets.Select(t=>t.position).ToArray();
        var peak=new float[4];var peakBeat=new double[4];var block=new MaterialPropertyBlock();
        float wander=0;
        until=TimeNow+2.75;
        while(TimeNow<until)
        {
            double beat=V<double>(rig,"mixBeat");
            for(int i=0;i<4;i++)
            {
                wander=Mathf.Max(wander,Vector3.Distance(baseAim[i],targets[i].position));
                hardware[5*i].GetPropertyBlock(block);float output=block.GetFloat("_GlobalIntensity");
                if(output>peak[i]){peak[i]=output;peakBeat[i]=beat;}
            }
            yield return null;
        }
        for(int i=0;i<4;i++)
        {
            float error=Mathf.Abs(Mathf.DeltaAngle((float)(peakBeat[i]%8d)*45,i*90))/45;
            Require(peak[i]>.01f && error<.93f,$"chase lane {i}: peak {peak[i]:F3}, phase error {error:F3} beats");
        }
        Require(wander<.012f,"chase moved aim "+wander);
        live.Click("_Motion6");settle=Settle(.55f);while(settle.MoveNext())yield return null;
        op.Click("_MotionHold");
        Require((V<int[]>(desk,"outConductor")[0]&128)!=0,"hold key failed");
        settle=Settle(.13f);while(settle.MoveNext())yield return null;
        var held=targets.Select(t=>t.position).ToArray();
        var arenaHeld=V<Vector3[]>(arena,"targets").ToArray();
        Quaternion axis=scanners[0].rotation;
        float drift=0,arenaDrift=0,axisDrift=0,planeError=0,min=100,max=0;
        until=TimeNow+1.96;
        while(TimeNow<until)
        {
            for(int i=0;i<held.Length;i++)drift=Mathf.Max(drift,Vector3.Distance(held[i],targets[i].position));
            var marks=V<Vector3[]>(arena,"targets");
            for(int i=0;i<marks.Length;i++)arenaDrift=Mathf.Max(arenaDrift,Vector3.Distance(arenaHeld[i],marks[i]));
            axisDrift=Mathf.Max(axisDrift,Quaternion.Angle(axis,scanners[0].rotation));
            sheets[0].GetPropertyBlock(block);
            var span=scanners[0].rotation*(Vector3)block.GetVector("_HalfSpan");
            min=Mathf.Min(min,span.magnitude);max=Mathf.Max(max,span.magnitude);
            planeError=Mathf.Max(planeError,Mathf.Abs(span.normalized.y));
            yield return null;
        }
        Require(drift<.015f && arenaDrift<.02f && axisDrift<.12f && planeError<.003f && max-min>.03f,
            $"held native {drift:F3} arena {arenaDrift:F3} / laser {min:F3}..{max:F3} axis {axisDrift:F3} out of plane {planeError:F3}");
        live.Click("_Motion2");Channel(desk,18,117);
        settle=Settle(.18f);while(settle.MoveNext())yield return null;
        var edited=targets.Select(t=>t.position).ToArray();
        var bank=V<int[]>(desk,"outConductor");
        double heldBeat=V<double>(desk,"manualPoseClock");
        var low=V<Vector3>(rig,"deckLow");var high=V<Vector3>(rig,"deckHigh");
        var expected=ConductorOptics.Aim(bank,origins[0],Vector3.zero,low,high,-1f,0,(float)(heldBeat%4096d));
        float editedError=Vector3.Distance(edited[0],rig.transform.TransformPoint(expected));
        Require(editedError<.015f && Vector3.Distance(edited[0],held[0])>.2f,"explicit held angle did not take: "+editedError);
        var editedArena=V<Vector3[]>(arena,"targets").ToArray();
        var rear=PrismArenaCheck.Find("PrismRearRig");var actor=V<Renderer>(rear,"heads");
        actor.GetPropertyBlock(block);
        Require(Mathf.Abs(block.GetVector("_ConductorPose").y-27)<.001f && block.GetFloat("_PoseHold")<.001f &&
            Mathf.Abs(block.GetVector("_ConductorBlend").y-1f)<.001f,"rear truss read an outgoing pose in HOLD");
        // Reconstruct from the already-held, already-edited public state with no outgoing rig history.
        // This is a cold-renderer replay, not a claim of two networked headsets.
        rig.SetProgramVariable("poseReady",false);rig.SetProgramVariable("previouslyHeld",false);
        arena.SetProgramVariable("primed",false);arena.SetProgramVariable("previouslyHeld",false);
        rear.SetProgramVariable("poseMemoryReady",false);rear.SetProgramVariable("currentMode",-1);
        rear.SetProgramVariable("fade",Vector4.zero);rear.SetProgramVariable("sections",Vector4.zero);
        settle=Settle(.17f);while(settle.MoveNext())yield return null;
        float replay=edited.Select((p,i)=>Vector3.Distance(p,targets[i].position)).Max();
        var coldArena=V<Vector3[]>(arena,"targets");
        replay=Mathf.Max(replay,editedArena.Select((p,i)=>Vector3.Distance(p,coldArena[i])).Max());
        actor.GetPropertyBlock(block);
        Require(replay<.015f && Mathf.Abs(block.GetFloat("_PoseBeat")-(float)(heldBeat%4096d))<.006f &&
            block.GetFloat("_PoseHold")<.001f,"cold held pose diverged: "+replay);
        live.Click("_Motion6");Channel(desk,18,90);
        settle=Settle(.12f);while(settle.MoveNext())yield return null;
        held=targets.Select(t=>t.position).ToArray();
        op.Click("_MotionHold");yield return null;
        float resumeJump=Vector3.Distance(held[0],targets[0].position);
        settle=Settle(.5f);while(settle.MoveNext())yield return null;
        Require(resumeJump<2.5f && Vector3.Distance(held[0],targets[0].position)>.1f,"pose did not continue");
        desk.SendCustomEvent("_Target3");yield return null;
        float shellTurn=cases.Select((t,i)=>Quaternion.Angle(t.rotation,starts[i])).Max();
        Require(shellTurn<.12f,"scanner case rotated "+shellTurn);
        Directory.CreateDirectory("QA/Focus");
        string report=FormattableString.Invariant($"PASS / actual ClientSim output / {frames} sampled vertical frames: {lowest:F2}..{highest:F2} deg, lateral component {sideways:F4}, native vs arena max {disagreement:F2} deg. Left to right: 4 actual fixture gain peaks, fixed aim drift {wander:F4} m. Held 8 VRSL and 24 arena heads: max drift {drift:F4}/{arenaDrift:F4} m. Explicit held tilt/azimuth edit error {editedError:F4} m, history-free 32 CPU head replay drift {replay:F4} m; GPU pose block read directly. Resume first-frame distance {resumeJump:F3} m. Laser half width {min:F3}..{max:F3} m through hold; scanner aim drift {axisDrift:F3} deg; membrane vertical component {planeError:F4}; housing rotation across aim change {shellTurn:F3} deg.");
        File.WriteAllText("QA/Focus/"+HorizonAudienceCheck.Venue+"-Motion.txt",report+Environment.NewLine);
        Debug.Log(report);
        op.Click("_LookChorus");
    }
}

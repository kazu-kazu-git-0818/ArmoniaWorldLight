using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Udon;

public static class ProgrammerMotionCheck
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidDataException("Motion programmer: " + message);
    }

    private static int[] Default()
    {
        return Enumerable.Range(0, ProgrammerChannels.Count).Select(ProgrammerChannels.Default).ToArray();
    }

    private static void Report(string name, string body)
    {
        Directory.CreateDirectory("QA/Programmer");
        File.WriteAllText("QA/Programmer/" + name + ".txt", body + Environment.NewLine);
        Debug.Log(body);
    }

    public static void Run()
    {
        int[] p = Default();
        int[] sizes = { 8, 24, 32 };
        int[] selected = sizes.Select((n, rig) => Enumerable.Range(0,n).Count(i => MotionProgram.Profile(rig,i))).ToArray();
        Check(selected.SequenceEqual(new[]{6,12,16}), "fixture patch");
        int checks = 0;
        for (int group=0; group<7; group++)
        for (int order=0; order<4; order++)
        for (int block=1; block<=8; block++)
        for (int wings=1; wings<=4; wings++)
        {
            p[1]=group; p[2]=order; p[3]=block; p[4]=wings;
            for (int rig=0; rig<3; rig++)
            for (int i=0; i<sizes[rig]; i++)
            {
                float lane=MotionProgram.Lane(p,rig,i);
                Check(lane==-1f || lane>=0f && lane<=1f && MotionProgram.Profile(rig,i), "selection");
                checks++;
            }
        }
        p=Default();
        Check(MotionProgram.Lane(p,1,0)==0 && MotionProgram.Lane(p,1,5)==1, "left-to-right order");
        p[2]=1;
        Check(MotionProgram.Lane(p,1,0)==1 && MotionProgram.Lane(p,1,5)==0, "reverse order");
        p[2]=0; p[4]=2;
        Check(MotionProgram.Lane(p,1,0)==MotionProgram.Lane(p,1,5), "wings");
        p[3]=2; p[4]=1;
        Check(MotionProgram.Lane(p,1,0)==MotionProgram.Lane(p,1,1), "blocks");

        p=Default(); p[0]=100; p[13]=0; p[14]=0; p[11]=1; p[12]=3; p[15]=0;
        Vector4 one=MotionProgram.Sample(p,0,.25);
        Check(Mathf.Abs(one.x-35)<.001f && Mathf.Abs(one.y-16*Mathf.Sin(Mathf.PI/8))<.001f, "independent clocks");
        Check((MotionProgram.Sample(p,0,65536.25)-one).sqrMagnitude<.00001f,"beat counter wrap");
        p[15]=128;
        Check(Mathf.Abs(MotionProgram.Sample(p,1,.25).x+35)<.01f,"phase spread");
        for(int w=0;w<6;w++)
        for(int i=-200;i<400;i++)
        {
            float v=MotionProgram.Wave(w,i*.01f);
            Check(v>=-1.00001f && v<=1.00001f,"wave range");
        }
        var old=new int[16]; var from=new Vector4[8]; var output=new Vector4[8]; var lanes=new float[8];
        bool ready=false; float at=0;
        p[0]=0;
        MotionProgram.Tick(p,old,0,lanes,from,output,0d,0,ref ready,ref at);
        p[0]=100;
        MotionProgram.Tick(p,old,0,lanes,from,output,0d,2,ref ready,ref at);
        MotionProgram.Tick(p,old,0,lanes,from,output,0d,2.15f,ref ready,ref at);
        Check(Mathf.Abs(output[0].z-.5f)<.001f && output[4].z==0f,"takeover half fade");
        p[0]=0;
        MotionProgram.Tick(p,old,0,lanes,from,output,0d,2.15f,ref ready,ref at);
        Check(Mathf.Abs(output[0].z-.5f)<.001f,"interrupted fade");
        MotionProgram.Tick(p,old,0,lanes,from,output,0d,2.46f,ref ready,ref at);
        Check(output.All(v=>v.z==0),"release");
        var emitter=new Vector3(0,5,0);
        var deckLo=new Vector3(-5,0,0); var deckHi=new Vector3(5,0,8);
        Vector3 before=MotionProgram.HeadUp(new Vector4(0,0,1,0),emitter,new Vector3(0,-1,.001f),deckLo,deckHi,0,Vector3.up);
        Vector3 after=MotionProgram.HeadUp(new Vector4(0,0,1,0),emitter,new Vector3(0,-1,-.001f),deckLo,deckHi,0,Vector3.up);
        Check(Vector3.Angle(before,after)<.2f,"tilt axle flips across nadir");
        string[] shaders={"RearTrussAir","RearTrussHead"};
        foreach(string name in shaders)
        {
            Shader shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/PrismLive/Shaders/"+name+".shader");
            Check(shader!=null,"missing "+name);
            var errors=ShaderUtil.GetShaderMessages(shader).Where(m=>m.severity.ToString()=="Error");
            Check(!errors.Any(),name+" "+string.Join("; ",errors.Select(m=>m.message)));
        }
        Report("MotionEvaluator","PASS: "+checks+" fixture rank combinations, independent periods/phase, stable beat wrap, continuous yoke through nadir, block and wing ordering, interrupted 0.30 s take and RELEASE. Profile fixture patch: 6 native, 12 auxiliary and 16 overhead.");
    }

    private static T Read<T>(UdonBehaviour b,string key) => (T)b.GetProgramVariable(key);
    private static IEnumerator Wait(float seconds)
    {
        double end=Time.realtimeSinceStartupAsDouble+seconds;
        for(int i=0;i<3 || Time.realtimeSinceStartupAsDouble<end;i++) yield return null;
    }

    private static void Apply(UdonBehaviour desk,int[] values)
    {
        desk.SetProgramVariable("requestProgram",values);
        desk.SendCustomEvent("_ApplyProgram");
    }

    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        var rig=Read<UdonBehaviour>(desk,"rig");
        var arena=PrismArenaCheck.Find("PrismArenaRig");
        var rear=PrismArenaCheck.Find("PrismRearRig");
        var heads=Read<Transform[]>(rig,"moverTargets");
        var origins=Read<Vector3[]>(rig,"nativeOrigins");
        var scanners=Read<Transform[]>(rig,"laserPivots");
        var rearMesh=Read<Renderer>(rear,"heads");
        var ink=new MaterialPropertyBlock();
        desk.SendCustomEvent("_InputLocal"); desk.SendCustomEvent("_EaseHold");
        int[] p=Default(); Apply(desk,p);
        if((Read<int[]>(desk,"outConductor")[0]&128)==0)desk.SendCustomEvent("_MotionHold");
        IEnumerator wait=Wait(.9f); while(wait.MoveNext()) yield return null;
        Vector3[] baseline=heads.Select(t=>t.position).ToArray();
        Vector3[] arenaBase=(Vector3[])Read<Vector3[]>(arena,"targets").Clone();
        Quaternion[] laserBase=scanners.Select(t=>t.rotation).ToArray();
        p[0]=100; p[1]=1; p[5]=0; p[6]=0; p[7]=134; p[8]=104;
        Apply(desk,p);
        wait=Wait(.6f); while(wait.MoveNext()) yield return null;
        Check(Read<int[]>(desk,"outProgram").SequenceEqual(p),"desk output");
        float drift=0, selectedAngle=0, arenaMotion=0;
        for(int i=0;i<heads.Length;i++)
        {
            Vector3 origin=rig.transform.TransformPoint(origins[i]);
            if(MotionProgram.Lane(p,0,i)>=0)
                selectedAngle=Mathf.Max(selectedAngle,Vector3.Angle(baseline[i]-origin,heads[i].position-origin));
            else drift=Mathf.Max(drift,Vector3.Distance(baseline[i],heads[i].position));
        }
        var arenaMarks=Read<Vector3[]>(arena,"targets");
        for(int i=0;i<arenaMarks.Length;i++)
        {
            float delta=Vector3.Distance(arenaBase[i],arenaMarks[i]);
            if(MotionProgram.Lane(p,1,i)>=0) arenaMotion=Mathf.Max(arenaMotion,delta);
            else drift=Mathf.Max(drift,delta);
        }
        Check(selectedAngle>12 && arenaMotion>.3f && drift<.065f,$"selected travel {selectedAngle}, {arenaMotion}, unselected drift {drift}");
        rearMesh.GetPropertyBlock(ink);
        var gpu=ink.GetVectorArray("_ProgramFixture");
        Check(gpu!=null && gpu.Length==32 && Enumerable.Range(0,32).All(i=>Mathf.Abs(gpu[i].z-(MotionProgram.Lane(p,2,i)>=0?1:0))<.001f),"GPU optical patch");
        float laserDrift=scanners.Select((t,i)=>Quaternion.Angle(t.rotation,laserBase[i])).Max();
        Check(laserDrift<.2f,"laser axis "+laserDrift);
        p[0]=0; Apply(desk,p);
        wait=Wait(.6f); while(wait.MoveNext()) yield return null;
        float release=heads.Select((t,i)=>Vector3.Distance(t.position,baseline[i])).Max();
        Check(release<.065f,"native release error "+release);
        rearMesh.GetPropertyBlock(ink);
        Check(ink.GetVectorArray("_ProgramFixture").All(v=>v.z==0),"GPU release");
        if((Read<int[]>(desk,"outConductor")[0]&128)!=0)desk.SendCustomEvent("_MotionHold");
        Report(HorizonAudienceCheck.Venue+"-MotionHeads",FormattableString.Invariant(
            $"PASS: actual VRSL target change {selectedAngle:F2} deg, auxiliary throw change {arenaMotion:F3} m, nonselected/wash drift {drift:F4} m, laser axis drift {laserDrift:F3} deg, release error {release:F4} m, all 32 overhead fixture GPU slots sampled."));
    }
}

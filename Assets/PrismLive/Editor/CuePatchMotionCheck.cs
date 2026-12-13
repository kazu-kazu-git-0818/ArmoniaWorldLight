using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.Udon;

public static class CuePatchMotionCheck
{
    private static readonly int[] Counts = {8, 24, 32};

    private static void Require(bool pass, string context)
    {
        if (!pass) throw new InvalidDataException("Cue patch: " + context);
    }

    private static int[] Defaults() => Enumerable.Range(0, 16).Select(ProgrammerChannels.Default).ToArray();
    private static int[] Mask(params int[] numbers)
    {
        int[] patch = {0,0,0,0,0,1,0};
        foreach (int number in numbers) patch[(number-1)/8] |= 1 << ((number-1)%8);
        return patch;
    }

    private static void Record(string name, string report)
    {
        Directory.CreateDirectory("QA/CueLab");
        File.WriteAllText("QA/CueLab/"+name+".txt", report+Environment.NewLine);
        Debug.Log(report);
    }

    public static void Run()
    {
        int[][] profileSlots = {
            new[]{0,1,2,3,5,6}, new[]{0,1,2,3,4,5,12,13,14,15,16,17},
            new[]{1,2,5,6,9,10,13,14,16,19,20,23,24,27,28,31}
        };
        int number=1;
        for(int r=0; r<3; r++)
        for(int i=0; i<Counts[r]; i++)
        {
            int expected=profileSlots[r].Contains(i) ? number++ : 0;
            Require(MotionProgram.FixtureNumber(r,i)==expected,"fixture "+r+"/"+i);
        }
        Require(number==35 && MotionProgram.FixtureNumber(2,32)==0 && MotionProgram.FixtureNumber(0,-1)==0,"address bounds");
        int[] p=Defaults();
        for(int solo=1;solo<=34;solo++)
        {
            int[] mask=Mask(solo);
            for(int family=0;family<7;family++)
            {
                p[1]=family;
                for(int r=0;r<3;r++)
                for(int i=0;i<Counts[r];i++)
                {
                    bool live=MotionProgram.LaneForPatch(p,r,i,mask)>=0f;
                    bool allowed=MotionProgram.FixtureNumber(r,i)==solo && MotionProgram.Lane(p,r,i)>=0f;
                    Require(live==allowed,"ID/group intersection "+solo+"/"+family);
                }
            }
        }
        p[1]=0;
        var two=Mask(1,3);
        Require(MotionProgram.LaneForPatch(p,0,0,two)==0f && MotionProgram.LaneForPatch(p,0,2,two)==1f,"selection-local phase");
        var none=Mask();
        Require(MotionProgram.LaneForPatch(p,0,0,none)<0f,"empty explicit mask");
        none[5]=0;
        Require(MotionProgram.LaneForPatch(p,0,0,none)==0f,"disabled mask");

        var lanes=new float[8];var from=new Vector4[8];var output=new Vector4[8];
        var last=new int[16];var oldPatch=new int[7];var patch=Mask(1);bool ready=false;float at=0f;
        Action<float> write=now=>MotionProgram.TickPatched(p,last,patch,oldPatch,0,lanes,from,output,0,now,ref ready,ref at);
        p[5]=p[6]=0;p[0]=0;write(0f);
        p[0]=100;patch[6]=100;write(2f);write(7f);
        Require(Mathf.Abs(output[0].z-.5f)<.0001f && output[1].z==0f,"10 s GO half pose");
        Vector4 shown=output[0];p[7]=150;patch[6]=20;write(7f);
        Require((output[0]-shown).sqrMagnitude<.000001f,"interrupted fade jump");
        write(8f);
        Require(Mathf.Abs(output[0].z-.75f)<.0001f && Mathf.Abs(output[0].x-30f)<.0001f,"retarget from displayed angles");
        patch[0]=2;patch[6]=0;
        Require(MotionProgram.PendingSnap(p,last,patch,oldPatch),"mask-only snap not detected");
        write(8f);
        Require(output[0].z==0f && output[1].z==1f && output[1].x==60f,"same-frame take");
        patch[0]=0;write(8f);
        Require(output.All(v=>v.z==0f),"empty release in same frame");
        patch[5]=0;
        write(8f);
        Require(output.Count(v=>v.z>0f)==6,"disabled mask restores all eligible native profiles");
        p[0]=0;patch[6]=20;write(8f);write(9f);
        Require(Mathf.Abs(output[0].z-.5f)<.0001f,"release time");
        write(10f);Require(output.All(v=>v.z==0f),"release completion");

        // Existing PG1 packet without CP1 and legacy APIs must produce the same samples.
        p=Defaults();var neutral=new[]{255,255,255,255,3,0,3};
        var lastNeutral=new int[7];var former=new int[16];var newer=new int[16];
        var priorFrom=new Vector4[8];var nextFrom=new Vector4[8];var prior=new Vector4[8];var next=new Vector4[8];
        bool a=false,b=false;float aAt=0,bAt=0;var aLanes=new float[8];var bLanes=new float[8];
        for(int frame=0;frame<72;frame++)
        {
            if(frame==4 || frame==42)p[0]=100;
            if(frame==20)p[0]=0;
            if(frame==44)p[1]=2;
            float now=frame/60f;
            MotionProgram.Tick(p,former,0,aLanes,priorFrom,prior,now*2,now,ref a,ref aAt);
            MotionProgram.TickPatched(p,newer,neutral,lastNeutral,0,bLanes,nextFrom,next,now*2,now,ref b,ref bAt);
            Require(prior.SequenceEqual(next),"legacy drift frame "+frame);
        }
        Record("FixturePatchEvaluator","PASS: 34 unique physical IDs and 30 excluded wash heads, all 15,232 solo/group/fixture comparisons; selection-local phase; 10 s takeover, interrupted 2 s edit/release, same-frame zero-time GO and empty mask; 72 consecutive legacy frames exactly matched.");
    }

    private static T Get<T>(UdonBehaviour b,string field)=>(T)b.GetProgramVariable(field);
    private static IEnumerator Settle(float duration)
    {
        double start=Time.realtimeSinceStartupAsDouble;
        for(int n=0;n<3 || Time.realtimeSinceStartupAsDouble-start<duration;n++) yield return null;
    }
    private static void Apply(UdonBehaviour desk,int[] program,int[] patch)
    {
        desk.SetProgramVariable("requestProgram",program);
        desk.SetProgramVariable("requestPatch",patch);
        desk.SendCustomEvent("_ApplyMotionCue");
    }

    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        var rig=Get<UdonBehaviour>(desk,"rig");
        var arena=PrismArenaCheck.Find("PrismArenaRig");
        var rear=PrismArenaCheck.Find("PrismRearRig");
        var native=Get<Transform[]>(rig,"moverTargets");
        var rearHeads=Get<Renderer>(rear,"heads");
        var scanners=Get<Transform[]>(rig,"laserPivots");
        var ink=new MaterialPropertyBlock();
        desk.SendCustomEvent("_InputLocal");desk.SendCustomEvent("_EaseHold");
        int[] p=Defaults(),patch=Mask();
        Apply(desk,p,patch);
        if((Get<int[]>(desk,"outConductor")[0]&128)==0) desk.SendCustomEvent("_MotionHold");
        IEnumerator wait=Settle(.85f);while(wait.MoveNext())yield return null;
        var nativeBase=native.Select(x=>x.position).ToArray();
        var arenaBase=(Vector3[])Get<Vector3[]>(arena,"targets").Clone();
        var laserBase=scanners.Select(x=>x.rotation).ToArray();
        patch=Mask(6,18,34);
        p[0]=100;p[5]=p[6]=0;p[7]=143;p[8]=108;
        Apply(desk,p,patch);
        wait=Settle(.15f);while(wait.MoveNext())yield return null;
        Require(Get<int[]>(desk,"outPatch").SequenceEqual(patch),"active patch");
        rearHeads.GetPropertyBlock(ink);
        var gpu=ink.GetVectorArray("_ProgramFixture");
        Require(gpu.Length==32 && gpu[31].z==1f && gpu.Count(v=>v.z>0f)==1,"rear ID 34");
        float nativeThrow=Vector3.Distance(native[6].position,nativeBase[6]);
        float auxThrow=Vector3.Distance(Get<Vector3[]>(arena,"targets")[17],arenaBase[17]);
        float idleDrift=0;
        for(int i=0;i<native.Length;i++)
            if(i!=6)idleDrift=Mathf.Max(idleDrift,Vector3.Distance(native[i].position,nativeBase[i]));
        for(int i=0;i<arenaBase.Length;i++)
            if(i!=17)idleDrift=Mathf.Max(idleDrift,Vector3.Distance(Get<Vector3[]>(arena,"targets")[i],arenaBase[i]));
        float scannerDrift=scanners.Select((s,i)=>Quaternion.Angle(s.rotation,laserBase[i])).Max();
        Require(nativeThrow>.3f && auxThrow>.3f && idleDrift<.065f && scannerDrift<.2f,
            $"isolated throws {nativeThrow}/{auxThrow}; untouched {idleDrift}/{scannerDrift}");

        // While the beat is frozen, physical GO timing continues in real seconds.
        var allOff=Mask();allOff[6]=20;
        Apply(desk,p,allOff);
        double start=Time.realtimeSinceStartupAsDouble;
        bool sawPartial=false;
        float elapsed=0,weight=1;
        while(Time.realtimeSinceStartupAsDouble-start<2.6)
        {
            yield return null;
            rearHeads.GetPropertyBlock(ink);
            weight=ink.GetVectorArray("_ProgramFixture")[31].z;
            if(weight>.05f && weight<.95f)sawPartial=true;
            if(weight<.12f && sawPartial)
            {
                elapsed=(float)(Time.realtimeSinceStartupAsDouble-start);
                break;
            }
        }
        Require(sawPartial && elapsed>1.25f && elapsed<2.6f,"real-time 2s fade "+elapsed+" / "+weight);
        allOff[6]=0;Apply(desk,p,allOff);
        wait=Settle(.15f);while(wait.MoveNext())yield return null;
        rearHeads.GetPropertyBlock(ink);
        Require(ink.GetVectorArray("_ProgramFixture").All(v=>v.z==0f),"empty GPU mask");
        float restore=native.Select((t,i)=>Vector3.Distance(t.position,nativeBase[i])).Max();
        Require(restore<.065f,"empty mask restore "+restore);
        Apply(desk,Defaults(),new[]{255,255,255,255,3,0,3});
        if((Get<int[]>(desk,"outConductor")[0]&128)!=0) desk.SendCustomEvent("_MotionHold");
        Record(HorizonAudienceCheck.Venue+"-FixturePatch",FormattableString.Invariant(
           $"PASS: native 006 and auxiliary 018 moved {nativeThrow:F3}/{auxThrow:F3} m, overhead 034 was the sole active GPU slot. Other heads/washes drifted {idleDrift:F4} m; scanner drift {scannerDrift:F3} deg. Two-second fade traversed partial weights on a held beat, reached 12% after {elapsed:F3} s. Empty-mask restore {restore:F4} m."));
    }
}

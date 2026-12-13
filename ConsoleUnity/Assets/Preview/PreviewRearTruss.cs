using UnityEngine;

public partial class LiveStagePreview
{
    readonly GameObject[] extraRigs = new GameObject[3];
    readonly Renderer[] extraHeads = new Renderer[3], extraOptics = new Renderer[3], houseWashes = new Renderer[3];
    private int[] trussProgramPrevious = new int[16];
    private int[] trussProgramPreviousPatch = new int[7];
    private float[] trussProgramLanes = new float[32];
    private Vector4[] trussProgramSource = new Vector4[32], trussProgramOutput = new Vector4[32];
    private bool trussProgramReady;
    private float trussProgramChangedAt;
    MaterialPropertyBlock trussInk;
    int priorTrussMode=-1,currentTrussMode=-1;
    float trussModeFade,poseBlend=1f;
    bool poseMemoryReady;
    readonly Vector4[] poseMemory=new Vector4[4];
    Vector4 trussFade, trussSections;
    Color trussA, trussB, trussC;

    void FitRearTruss(int id,Vector3 lip)
    {
        for (int i=0;i<extraRigs.Length;i++) if (extraRigs[i]) extraRigs[i].SetActive(i==id);
        if (extraRigs[id]) return;
        var holder=new GameObject("Overhead show bank");
        holder.transform.SetParent(stage,false); holder.transform.localPosition=lip; extraRigs[id]=holder;
        FitHouse(id, holder.transform);
        var meshes=PrismRearGeometry.Build(id);
        var wash=PrismRearGeometry.HouseWash(id);
        for(int i=0;i<3;i++)
        {
            var shader=Resources.Load<Shader>(i==0?"RearTruss/RearTrussHead":i==1?"RearTruss/RearTrussAir":"RearTruss/RearHouseWash");
            var finish=new Material(shader); transientMaterials.Add(finish);
            var renderer=PrismRearGeometry.Part(holder.transform,i==2?wash:meshes[i],finish,Layer);
            if(i==0) extraHeads[id]=renderer; else if (i==1) extraOptics[id]=renderer; else houseWashes[id]=renderer;
        }
    }

    private int[] trussFixtureLast=new int[128];
    private float[] trussFixtureStarted=new float[256];
    private Vector4[] trussFixtureFrom=new Vector4[128],trussFixtureShown=new Vector4[128];
    private bool trussFixtureReady;
    private Vector4[] channelAxes=new Vector4[32],channelTints=new Vector4[32],channelLevels=new Vector4[32];
    int rearEnRevision=-1;
    void DrawRearTruss()
    {
        if(!extraHeads[venue] || !previousFrame) return;
        double beat=beatBase+(Time.realtimeSinceStartupAsDouble-beatStamp)*bpm/60d;
        int density=state[4]>=4?(state[28]>>6)&3:0;
        int scheme=state[4]>=5?(state[25]>>5)&3:0;
        float halo=state[4]>=5?(state[12]>>3)*.05f:.45f;
        PrismRearScore.Apply(trussInk,PrismRearGeometry.Plot(venue),beat,look,density,dance,turn,danceDepth,strength,spread,tempo,
            focus,palette,scheme,halo,fog,dark,1f-Mathf.Exp(-Time.deltaTime*bpm/60f*3.5f),
            ref trussFade,ref trussSections,ref trussA,ref trussB,ref trussC,mix,conductor[31]);
        if(currentTrussMode!=conductor[17])
        {
            priorTrussMode=currentTrussMode<0?conductor[17]:currentTrussMode;currentTrussMode=conductor[17];trussModeFade=0;
        }
        bool held=(conductor[0]&128)!=0;
        trussModeFade=held?1f:Mathf.Min(1f,trussModeFade+Time.deltaTime*bpm/60f);
        if(held)ConductorOptics.HeldScore(trussInk,look,dance,turn,tempo,danceDepth);
        ConductorOptics.Rear(trussInk,conductor,(float)(beat%4096d),Time.realtimeSinceStartupAsDouble,priorTrussMode,Mathf.SmoothStep(0,1,trussModeFade));
        if(FixtureChannelOutput.Tick(fixtureRows,fixturePatch,2,Time.unscaledTime,trussFixtureLast,trussFixtureStarted,trussFixtureFrom,trussFixtureShown,ref trussFixtureReady))
            FixtureChannelOutput.Upload(trussInk,trussFixtureShown,channelAxes,channelTints,channelLevels);
        double pose=ArmoniaPreviewPatch.Pose(poseFrame,beat);
        if (MotionProgram.TickPatched(program, trussProgramPrevious, fixturePatch, trussProgramPreviousPatch, 2, trussProgramLanes, trussProgramSource, trussProgramOutput, pose, Time.unscaledTime, ref trussProgramReady, ref trussProgramChangedAt))
            trussInk.SetVectorArray("_ProgramFixture", trussProgramOutput);
        trussInk.SetVector("_EnsembleProgramCentre",new Vector4(program[7]-90,program[8]-90,MotionProgram.HasTravel(program)?1f:0f,0));
        trussInk.SetFloat("_PoseBeat",(float)(pose%4096d));
        trussInk.SetFloat("_Phase",(float)(pose%64d)/64f);
        ConductorOptics.PoseMemory(trussInk,held,Time.deltaTime*bpm/60f,ref poseMemoryReady,ref poseBlend,poseMemory);
        if(rearEnRevision!=ensemble.revision){EnsembleOptics.Upload(trussInk,ensemble.tint,ensemble.attr,ensemble.trim);rearEnRevision=ensemble.revision;}
        trussInk.SetFloat("_WashFamilyMaster",mix[1]*.01f*ConductorOptics.Gate(conductor,1,Time.realtimeSinceStartupAsDouble));
        extraHeads[venue].SetPropertyBlock(trussInk);
        extraOptics[venue].SetPropertyBlock(trussInk);
        houseWashes[venue].SetPropertyBlock(trussInk);
    }
}

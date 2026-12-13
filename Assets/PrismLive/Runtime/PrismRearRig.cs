using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class PrismRearRig : UdonSharpBehaviour
{
    public PrismDesk desk;
    public Vector4 plot;
    public Renderer heads, optics, houseWash;
    private int[] programPrevious = new int[16];
    private int[] programPreviousPatch = new int[7];
    private float[] programLanes = new float[32];
    private Vector4[] programSource = new Vector4[32], programOutput = new Vector4[32];
    private bool programReady;
    private float programChangedAt;
    private int[] trussFixtureLast=new int[128];
    private float[] trussFixtureStarted=new float[256];
    private Vector4[] trussFixtureFrom=new Vector4[128],trussFixtureShown=new Vector4[128];
    private bool trussFixtureReady,fixtureFade;
    private int fixtureVersion=-1;
    private bool UpdateFixtureRows()
    {
        if(!fixtureFade && fixtureVersion==desk.fixtureRevision)return false;
        fixtureVersion=desk.fixtureRevision;
        fixtureFade=FixtureChannelOutput.Tick(desk.outFixtureRows,desk.outPatch,2,Time.unscaledTime,trussFixtureLast,trussFixtureStarted,trussFixtureFrom,trussFixtureShown,ref trussFixtureReady);
        return fixtureFade;
    }
    private Vector4[] channelAxes=new Vector4[32],channelTints=new Vector4[32],channelLevels=new Vector4[32];
    private MaterialPropertyBlock ink;
    private Vector4 fade, sections;
    private bool poseMemoryReady;
    private float poseBlend=1f;
    private Vector4[] poseMemory=new Vector4[4];
    private int currentMode=-1, priorMode;
    private float modeFade=1f;
    private Color a = Color.black, b = Color.black, c = Color.black;
    private int enRevision=-1;
    private void LateUpdate()
    {
        if (ink == null) ink = new MaterialPropertyBlock();
        double beat=desk.beatBase+(Networking.GetServerTimeInSeconds()-desk.beatStamp)*desk.outBpm/60d;
        float smooth=1f-Mathf.Exp(-Time.deltaTime*desk.outBpm/60f*3.5f);
        PrismRearScore.Apply(ink,plot,beat,desk.outCue,desk.outArenaDensity,desk.outDance,desk.outTurn,desk.outDepth*.01f,desk.outLevel*.01f,desk.outWidth*.01f,
            desk.outSpeed*.01f,desk.outTarget,desk.outPalette,desk.outColorScheme,desk.outBloom*.01f,desk.outFog,
            desk.outBlackout,smooth,ref fade,ref sections,ref a,ref b,ref c,desk.outMix,desk.outConductor[31]);
        int[] live=desk.outConductor;
        if(currentMode!=live[17]){priorMode=currentMode<0?live[17]:currentMode;currentMode=live[17];modeFade=0f;}
        bool held=(live[0]&128)!=0;
        modeFade=held ? 1f : Mathf.Min(1f,modeFade+Time.deltaTime*desk.outBpm/60f);
        if(held)ConductorOptics.HeldScore(ink,desk.outCue,desk.outDance,desk.outTurn,desk.outSpeed*.01f,desk.outDepth*.01f);
        ConductorOptics.Rear(ink,live,(float)(beat%4096d),Networking.GetServerTimeInSeconds(),priorMode,Mathf.SmoothStep(0f,1f,modeFade));
        if(UpdateFixtureRows())
            FixtureChannelOutput.Upload(ink,trussFixtureShown,channelAxes,channelTints,channelLevels);
        double pose=desk.PoseBeat(beat);
        if (MotionProgram.TickPatched(desk.outProgram, programPrevious, desk.outPatch, programPreviousPatch, 2, programLanes, programSource, programOutput, pose, Time.unscaledTime, ref programReady, ref programChangedAt))
            ink.SetVectorArray("_ProgramFixture", programOutput);
        ink.SetVector("_EnsembleProgramCentre",new Vector4(desk.outProgram[7]-90,desk.outProgram[8]-90,MotionProgram.HasTravel(desk.outProgram)?1f:0f,0));
        ink.SetFloat("_PoseBeat",(float)(pose%4096d));
        ink.SetFloat("_Phase",(float)((pose%64d)/64d));
        ConductorOptics.PoseMemory(ink,held,Time.deltaTime*desk.outBpm/60f,ref poseMemoryReady,ref poseBlend,poseMemory);
        desk._SampleEnsembleOptics();
        if(enRevision!=desk.ensembleOpticRevision){EnsembleOptics.Upload(ink,desk.ensembleTint,desk.ensembleAttr,desk.ensembleTrim);enRevision=desk.ensembleOpticRevision;}
        ink.SetFloat("_WashFamilyMaster",desk.outMix[1]*.01f*ConductorOptics.Gate(live,1,Networking.GetServerTimeInSeconds()));
        heads.SetPropertyBlock(ink);
        optics.SetPropertyBlock(ink);
        if (houseWash != null) houseWash.SetPropertyBlock(ink);
    }
}

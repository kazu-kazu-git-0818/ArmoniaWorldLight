using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Built-in-pipeline lighting monitor. Its camera and lights are isolated
// from the console UI on their own layer and never publish into the video feed.
public partial class LiveStagePreview : MonoBehaviour
{
    public RenderTexture target;
    const int Layer = 29;
    internal const int AvatarLayer=28;
    const string ResourcesRoot = "PLView/";
    Transform stage, ballPivot;
    PerformerStagePreview performerSpots;
    readonly EnsemblePreviewFrame ensemble=new EnsemblePreviewFrame();
    private int ensembleLightRevision=-1;
    PrismEffectPreview stageEffects;
    ArenaBankPreview arenaBanks;
    Camera viewCamera;
    ConductorBloom finalBloom;
    RenderTexture ownedTarget;
    MeshRenderer ballProjector, haze;
    Material screen, accentLamp;
    Texture cleanFeed, defaultArt;
    readonly List<Material> transientMaterials = new List<Material>();
    readonly Transform[] moverTargets = new Transform[8];
    readonly Renderer[][] moverPasses = new Renderer[8][];
    readonly Transform[] laserPivots=new Transform[2],laserHousings=new Transform[2];
    readonly MeshRenderer[] laserRenderers = new MeshRenderer[2], fanSheets = new MeshRenderer[2];
    readonly MeshRenderer[] laserLaunch=new MeshRenderer[2],laserContact=new MeshRenderer[2],laserGuide=new MeshRenderer[2];
    readonly float[] laserMeshDepth=new float[2],laserMeshRadius=new float[2],laserThrow=new float[2];
    readonly Light[] keys = new Light[2], avatarKeys=new Light[2];
    Light avatarFill;
    readonly Color[] gels = new Color[2];
    readonly float[] gelHues = new float[2];
    readonly byte[] state = new byte[32];
    byte[] poseFrame;
    readonly int[] mix=new int[ArmoniaMix.Channels];
    double mixBeat;
    MaterialPropertyBlock block;
    readonly int[] conductor=new int[32];
    readonly int[] program = new int[16];
    readonly int[] fixturePatch = new int[7];
    private int[] programPrevious = new int[16];
    private int[] programPreviousPatch = new int[7];
    private float[] programLanes = new float[8];
    private Vector4[] programSource = new Vector4[8], programOutput = new Vector4[8];
    private bool programReady;
    private float programChangedAt;

    int look, focus, pattern, lasers, noise, mirror, fog, palette, morphology, division, bpm=128, viewIndex;
    float strength, spread, tempo, openingMin, openingMax, membraneFill, colourNoise;
    double beatBase, beatStamp, lastShape;
    bool previousFrame, dark, started;
    readonly Color[] mainColors = { new Color(1.5f,.55f,.12f),new Color(1.65f,.09f,.35f),
        new Color(.2f,.52f,1.65f),new Color(.54f,.18f,1.55f),new Color(.04f,1.13f,.98f),new Color(1.3f,1.3f,1.3f) };
    readonly Color[] accentColors = {new Color(1.55f,1.04f,.53f),new Color(1.35f,.58f,.24f),
        new Color(.50f,1.11f,1.52f),new Color(.99f,.30f,.85f),new Color(.14f,.44f,1.35f),new Color(.91f,1.10f,1.30f)};

    public void Init()
    {
        if (started) return;
        block=new MaterialPropertyBlock();
        scenicInk=new MaterialPropertyBlock();
        trussInk=new MaterialPropertyBlock();
        if (!target)
        {
            ownedTarget = new RenderTexture(960,540,24,RenderTextureFormat.ARGBHalf)
                {name="Live stage preview",filterMode=FilterMode.Bilinear,antiAliasing=1};
            ownedTarget.Create();
            target=ownedTarget;
        }
        else if (!target.IsCreated()) target.Create();

        stage = new GameObject("Prism 窶｢ preview stage").transform;
        stage.position=new Vector3(1600,0,1600);
        stage.gameObject.layer=Layer;
        BuildRoom();
        BuildFixtures();
        for(int i=0;i<keys.Length;i++)avatarKeys[i]=AvatarReceiver(keys[i],"Avatar FOH "+(i+1));
        avatarFill=Child(stage,"Avatar fill",Vector3.zero).gameObject.AddComponent<Light>();
        avatarFill.type=LightType.Directional;avatarFill.cullingMask=1<<AvatarLayer;
        avatarFill.color=new Color(1,.87f,.75f);avatarFill.shadows=LightShadows.None;
        avatarFill.transform.localRotation=Quaternion.Euler(39,-24,0);
        performerSpots=stage.gameObject.AddComponent<PerformerStagePreview>();
        performerSpots.Init(stage,Layer);
        stageEffects=stage.gameObject.AddComponent<PrismEffectPreview>();stageEffects.ensemble=ensemble;
        stageEffects.Init(stage,Layer);
        arenaBanks=stage.gameObject.AddComponent<ArenaBankPreview>();arenaBanks.ensemble=ensemble;
        arenaBanks.Init(stage,Layer);
        var bounds=stage.Find("Arena optical banks/Aim surfaces");
        deckMin=bounds.Find("Deck min");deckMax=bounds.Find("Deck max");
        ceilingMin=bounds.Find("Ceiling min");ceilingMax=bounds.Find("Ceiling max");
        viewCamera = Child(stage,"Lighting monitor camera",Vector3.zero).gameObject.AddComponent<Camera>();
        viewCamera.clearFlags=CameraClearFlags.SolidColor;
        viewCamera.backgroundColor=new Color(.014f,.018f,.032f);
        viewCamera.cullingMask=(1<<Layer)|(1<<AvatarLayer);
        viewCamera.nearClipPlane=.10f;
        viewCamera.farClipPlane=155;
        viewCamera.depthTextureMode=DepthTextureMode.Depth;
        viewCamera.renderingPath=RenderingPath.Forward;
        viewCamera.allowHDR=true;
        finalBloom=viewCamera.gameObject.AddComponent<ConductorBloom>();
        viewCamera.targetTexture=target;
        viewCamera.depth=-10;
        started=true;
        SetView(viewIndex);
        byte[] first = {0,255,80,76,1,0,128,0,0,0,4,3,2,85,48,65,1,4,1,1,1,17,82,58,0,1,12,0,0,0,0,0};
        ShowFrame(first);
        SetVideo(cleanFeed);
    }

    public void SetVideo(Texture clean)
    {
        cleanFeed=clean;
        if (screen) screen.mainTexture=clean ? clean : defaultArt;
    }

    public void SetView(int index)
    {
        viewIndex=Mathf.Clamp(index,0,6);
        if (!viewCamera) return;
        float width=PrismRearGeometry.Plot(venue).x*2f,depth=PrismVenueMounts.Depth[venue];
        float height=PrismVenueMounts.Front[venue].y+PrismVenueMounts.DeckHeight[venue];
        Vector3 eye,aim=new Vector3(0,height*.44f,depth*.43f),up=Vector3.up;
        float fov=40f;
        viewCamera.orthographic=false;
        switch(viewIndex)
        {
            case 5:
                eye=new Vector3(-width*.12f,1.65f,-depth*.58f);
                aim=new Vector3(width*.035f,height*.84f,depth*.30f);
                fov=72f;
                break;
            case 6:
                eye=new Vector3(-width*.24f,PrismVenueMounts.DeckHeight[venue]+3.8f,-depth*.12f);
                aim=new Vector3(-width*.08f,PrismVenueMounts.DeckHeight[venue],depth*.46f);
                fov=49f;
                break;
            case 4:
                eye=venue==0?new Vector3(9,1.65f,-72):venue==1?new Vector3(7.4f,1.65f,-18.8f):new Vector3(.6f,4.5f,-8.80f);
                aim=new Vector3(0,height*.54f,depth*.39f);
                // Fit both side towers and the full overhead row, including the near corners
                // of the stage seen obliquely from the rear of the audience.
                Quaternion toLens=Quaternion.Inverse(Quaternion.LookRotation(aim-eye));
                float halfAngle=0;
                float top=PrismVenueMounts.DeckHeight[venue]+new[]{8.9f,6.7f,4.8f}[venue];
                for(int corner=0;corner<8;corner++)
                {
                    var point=new Vector3((corner&1)==0?-width*.5f:width*.5f,(corner&2)==0?0:top,(corner&4)==0?0:depth);
                    var local=toLens*(point-eye);
                    halfAngle=Mathf.Max(halfAngle,Mathf.Abs(local.y)/local.z,Mathf.Abs(local.x)/(viewCamera.aspect*local.z));
                }
                fov=2f*Mathf.Rad2Deg*Mathf.Atan(halfAngle*1.10f);
                break;
            case 1: eye=new Vector3(0,height*.31f,-width*.80f);break;
            case 2: aim=new Vector3(0,0,depth*.4f);eye=aim+Vector3.up*(height+width);
                up=Vector3.forward;viewCamera.orthographic=true;
                viewCamera.orthographicSize=Mathf.Max(width*.345f,depth*.72f);break;
            case 3: eye=new Vector3(width*.38f,height*.59f,-width*.45f);fov=52f;break;
            default: eye=new Vector3(-width*.29f,height*.55f,-width*.76f);break;
        }
        foreach(var roof in cutawayRoofs) roof.enabled=viewIndex!=2;
        viewCamera.fieldOfView=fov;
        viewCamera.transform.localPosition=eye;
        viewCamera.transform.localRotation=Quaternion.LookRotation(aim-eye,up);
    }

    private int[] fixtureLast=new int[32];
    private float[] fixtureStarted=new float[64];
    private Vector4[] fixtureFrom=new Vector4[32],fixtureShown=new Vector4[32];
    private bool fixtureReady;
    private byte[] fixtureRows=new byte[238];
    internal static bool ReadChangedFixtureRows(byte[] packet,byte[] destination)
    {
        bool valid=PrismLive.Control.Show.HasFixtureHeader(packet);
        bool changed=false;
        for(int i=0;i<destination.Length;i++)
        {
            byte value=valid?packet[PrismLive.Control.Show.FixturePayload+i]:(byte)0;
            if(destination[i]!=value){changed=true;destination[i]=value;}
        }
        return changed;
    }
    public void ShowFrame(byte[] packet)
    {
        if (packet==null || packet.Length<28 || packet[2]!=80 || packet[3]!=76 || packet[4]<1 || packet[4]>5) return;
        if(!started) Init();
        poseFrame=packet;
        ArmoniaPreviewPatch.ReadProgram(packet, program);
        ArmoniaPreviewPatch.ReadPatch(packet, fixturePatch);
        int priorRender=ensemble.revision;ensemble.Read(packet,fixturePatch[6]);
        bool individualChanged=ReadChangedFixtureRows(packet,fixtureRows);
        bool settingsChanged=conductor[1]!=0 || !previousFrame || state[4]!=packet[4];
        settingsChanged |= ArmoniaPreviewPatch.ReadConductor(packet,conductor);
        finalBloom.amount=packet[4]==5?(packet[12]>>3)*.05f:.45f;
        for(int j=0;j<mix.Length;j++)
        {
            int value=ArmoniaPreviewPatch.At(packet,j);
            if(mix[j]!=value)settingsChanged=true;
            mix[j]=value;
        }
        for(int j=10;j<=30;j++)
            if(state[j]!=(j<packet.Length?packet[j]:0))settingsChanged=true;
        for(int j=packet.Length;j<state.Length;j++)state[j]=0;
        if(!previousFrame || state[5]!=packet[5] || state[7]!=packet[7] || state[8]!=packet[8] || state[9]!=packet[9] || state[6]!=packet[6])
        {
            beatStamp=Time.realtimeSinceStartupAsDouble;
            beatBase=packet[7]*256+packet[8]+packet[9]/256d;
        }
        Array.Copy(packet,state,Math.Min(state.Length,packet.Length));
        previousFrame=true;
        bpm=Mathf.Clamp((int)packet[6],40,240);
        performerSpots.Apply(packet);
        stageEffects.Apply(packet);
        arenaBanks.Apply(packet);
        if (!settingsChanged)
        {
            if(individualChanged || priorRender!=ensemble.revision){AnimateStage(true);DrawRearTruss();}
            return;
        }
        look=Mathf.Clamp((int)packet[10],0,5);focus=Mathf.Clamp((int)packet[11],0,5);
        pattern=Mathf.Clamp(packet[12]&7,0,4);strength=Mathf.Clamp01(packet[13]/100f);
        spread=Mathf.Clamp01(packet[14]/100f);tempo=Mathf.Clamp01(packet[15]/100f);
        palette=Mathf.Clamp((int)packet[16],0,5);lasers=Mathf.Clamp((int)packet[17],0,4);
        mirror=Mathf.Clamp((int)packet[18],0,2);noise=Mathf.Clamp((int)packet[19],0,2);
        fog=Mathf.Clamp((int)packet[20],0,2);openingMin=Mathf.Clamp01(packet[21]/100f);
        openingMax=Mathf.Clamp(packet[22]/100f,openingMin,1);membraneFill=Mathf.Clamp01(packet[23]/100f);
        morphology=Mathf.Clamp(packet[24]&15,0,packet[4]==5 ? PrismAperture.HoldShape : 11);division=packet[25]&3;
        colourNoise=Mathf.Clamp01(packet[26]/100f);dark=(packet[27]&1)!=0 || strength<=0 || (conductor[0]&64)==0;
        dance=packet.Length>28?Mathf.Clamp(packet[28]&7,0,4):0;
        turn=packet.Length>29?Mathf.Clamp((int)packet[29],0,3):0;
        danceDepth=packet.Length>30?Mathf.Clamp01(packet[30]*.01f):0f;
        
        ApplyLook();
        AnimateStage(true);
    }

    void ApplyLook()
    {
        SelectGels(palette,bpm);
        Color primary=shownGel[0], accent=shownGel[1];
        ApplyMoverLight(false);
        for(int i=0;i<2;i++)
        {
            bool on = !dark && (lasers > 0 || conductor[16]>0) && mix[2]>0;
            laserRenderers[i].enabled = false;
            fanSheets[i].enabled = on;
            laserLaunch[i].enabled = on;
            laserGuide[i].enabled = false;
            laserContact[i].enabled = on;
            keys[i].color=Color.Lerp(ConductorOptics.Tint(conductor,i==0?primary:accent,i,2,(float)mixBeat),Color.white,.83f);
            keys[i].intensity=dark?0:ConductorOptics.Gate(conductor,5,Time.realtimeSinceStartupAsDouble)*Mathf.Sqrt(strength)*(i==0?2f:1.35f)*mix[5]*.01f;
            keys[i].spotAngle=Mathf.Clamp(Mathf.Lerp(35f,64f,spread)*ConductorOptics.Width(conductor,5),2f,165f);
            keys[i].transform.LookAt(stage.TransformPoint(new Vector3(focus==1?-3.3f:focus==2?3.3f:0,1.6f,3.35f)));
        }
        avatarFill.intensity=dark?0:.29f*strength*ConductorOptics.Gate(conductor,6,Time.realtimeSinceStartupAsDouble)*mix[21]*.01f;
        for(int i=0;i<keys.Length;i++)MatchAvatar(avatarKeys[i],keys[i],mix[21]*.01f);
        ApplyScenic(primary,accent);
    }

    void ApplyMoverLight(bool washOnly)
    {
        for(int i=0;i<8;i++)
        {
            bool wash=i==4 || i==7;
            if(washOnly && !wash)continue;
            float dimmer=dark?0:strength*FixtureWeight(i)*mix[wash?1:0]*.01f;
            dimmer*=ConductorOptics.Gate(conductor,wash?1:0,Time.realtimeSinceStartupAsDouble);
            if(!wash || conductor[31] < 3) dimmer*=ConductorOptics.Chase(conductor,(float)mixBeat,(i%4-1.5f)/1.5f);
            if(wash) {
                if(conductor[31] < 3) dimmer*=ArmoniaMix.Exchange(mixBeat,mix[15],false,i==7);
                dimmer*=ConductorOptics.WashGroup(conductor,(float)(mixBeat%4096d),i==7?1:-1,i);
            }
            Color fixtureGel=ArmoniaMix.Gel(mix[6],mix[16],wash?1:i<4?0:2,ShowGel(i,8,shownGel[i<4?0:1]));
            fixtureGel=ConductorOptics.Tint(conductor,fixtureGel,i,8,(float)mixBeat);
            fixtureGel=FixtureChannelOutput.Tint(fixtureGel,fixtureShown[4*i+2]);
            dimmer=FixtureChannelOutput.Level(dimmer,dark?0f:strength*mix[0]*.01f*ConductorOptics.Gate(conductor,0,Time.realtimeSinceStartupAsDouble),fixtureShown[4*i+3]);
            int ordinal=EnsembleOptics.Ordinal(0,i);
            fixtureGel=EnsembleOptics.Gel(fixtureGel,ensemble.tint[ordinal],ensemble.trim[ordinal]);
            dimmer=EnsembleOptics.Gain(dimmer,dark?0f:strength*mix[wash?1:0]*.01f*ConductorOptics.Gate(conductor,wash?1:0,Time.realtimeSinceStartupAsDouble),ensemble.attr[ordinal],ensemble.trim[ordinal]);
            SpotLook(i,fixtureGel,dimmer);
            foreach(Renderer r in moverPasses[i])
            {
                bool air=r.name.Contains("Volumetric"), proj=r.name.Contains("Projection");
                if (air||proj) continue;
                r.GetPropertyBlock(block);
                block.SetFloat("_EnableAudioLink",0);block.SetColor("_Emission",fixtureGel);
                block.SetFloat("_ConeWidth",Mathf.Lerp(.45f,4.75f,spread)*ConductorOptics.Width(conductor,wash?1:0));
                block.SetFloat("_ConeLength",.23f);block.SetFloat("_MaxConeLength",i==4||i==7?3.1f:3.85f);
                block.SetFloat("_GlobalIntensity",air?Mathf.Sqrt(dimmer):dimmer);
                block.SetFloat("_FinalIntensity",proj?(look==2||focus==5?.34f:.57f):1f);
                block.SetInt("_EnableSpin",0);block.SetInt("_ProjectionSelection",1);
                r.SetPropertyBlock(block);
            }
        }
    }
    void ApplyScenic(Color primary,Color accent)
    {
        ballProjector.enabled=!dark&&mirror>0;
        ballProjector.GetPropertyBlock(block);
        block.SetFloat("_EnableAudioLink",0);block.SetFloat("_RotationSpeed",0);
        block.SetColor("_Emission",ConductorOptics.Tint(conductor,ShowGel(1,3,Color.Lerp(accent,Color.white,.55f)),1,3,(float)mixBeat));
        block.SetFloat("_GlobalIntensity",strength);block.SetFloat("_FinalIntensity",.8f);
        ballProjector.SetPropertyBlock(block);
        haze.enabled=fog>0&&!dark;
        RefreshScenicHue(ShowGel(0,3,primary),ShowGel(2,3,accent));
        screen.color=dark?new Color(.035f,.035f,.045f):Color.white;
    }

    void RefreshScenicHue(Color primary,Color accent)
    {
        haze.GetPropertyBlock(block);block.SetColor("_Tint",ConductorOptics.Tint(conductor,primary,0,3,(float)mixBeat));block.SetFloat("_Density",(fog==2?.28f:.12f)*strength);haze.SetPropertyBlock(block);
        primary=ArmoniaMix.Gel(mix[6],mix[16],0,primary);
        accent=ArmoniaMix.Gel(mix[6],mix[16],2,accent);
        accentLamp.color=dark?Color.black:ConductorOptics.Tint(conductor,accent,2,3,(float)mixBeat)*Mathf.Lerp(.25f,.75f,strength);
    }

    private Color ShowGel(int index, int count, Color original)
    {
        return PrismColors.Gel(palette,state[4]>=5 ? (state[25]>>5)&3 : 0,index,count,original);
    }

    void UpdatePreviewGels()
    {
        SampleGels(Time.time);
        ApplyMoverLight(false);
        for(int i=0;i<2;i++)
        {
            keys[i].color=Color.Lerp(ConductorOptics.Tint(conductor,shownGel[i],i,2,(float)mixBeat),Color.white,.83f);
            avatarKeys[i].color=keys[i].color;
        }
        if(ballProjector.enabled)
        {
            ballProjector.GetPropertyBlock(block);
            block.SetColor("_Emission",ConductorOptics.Tint(conductor,ShowGel(1,3,Color.Lerp(shownGel[1],Color.white,.55f)),1,3,(float)mixBeat));
            ballProjector.SetPropertyBlock(block);
        }
        RefreshScenicHue(ShowGel(0,3,shownGel[0]),ShowGel(2,3,shownGel[1]));
    }

    void Update()
    {
        if (!started) return;
        int beforeEnsemble=ensemble.revision;ensemble.Tick();
        if(beforeEnsemble!=ensemble.revision && poseFrame!=null)stageEffects.Apply(poseFrame);
        UpdateConcertPreview();
        DrawRearTruss();
        if(viewCamera.targetTexture!=target) viewCamera.targetTexture=target;
        if(!dark && (fadingGel || (conductor[20]>0 && conductor[21]!=0)) && Time.time>=nextGelSample)UpdatePreviewGels();
        if(!dark) AnimateStage(false);
    }

    void AnimateStage(bool force)
    {
        double now=Time.realtimeSinceStartupAsDouble;
        bool changedRows=FixtureChannelOutput.Tick(fixtureRows,fixturePatch,0,Time.unscaledTime,fixtureLast,fixtureStarted,fixtureFrom,fixtureShown,ref fixtureReady);
        changedRows|=ensembleLightRevision!=ensemble.revision;ensembleLightRevision=ensemble.revision;
        if(!force && !changedRows && (dance==0 || danceDepth==0f) && now-lastShape<.015 && !MotionProgram.PendingSnap(program, programPrevious, fixturePatch, programPreviousPatch)) return;
        lastShape=now;
        double beat=beatBase+(now-beatStamp)*bpm/60d;
        mixBeat=beat;
        if(changedRows || conductor[1]!=0 || conductor[20]!=0 || conductor[31]!=0 || conductor[17]==3)ApplyMoverLight(false);
        else if(mix[15]!=0)ApplyMoverLight(true);
        float aperture=morphology==PrismAperture.HoldShape ? Mathf.Lerp(openingMin,openingMax,PrismAperture.Envelope(beat,division)) : 0f;
        if(mix[7]!=0)aperture=Mathf.Lerp(openingMin,openingMax,ArmoniaMix.Aperture(beat,mix[7],mix[8],mix[9],mix[10],mix[11],mix[12]));
        beat=AdvanceOrbit(beat,now,bpm);
        double pose=ArmoniaPreviewPatch.Pose(poseFrame,beat);
        orbitPhase=ClockPhase(pose/(2<<turn));
        BeginMoverFrame(pose);
        MotionProgram.TickPatched(program, programPrevious, fixturePatch, programPreviousPatch, 0, programLanes, programSource, programOutput, pose, Time.unscaledTime, ref programReady, ref programChangedAt);
        double duration=division==0?.5d:division==1?1:division==2?2:4;
        double cycles=beat/duration, floor=Math.Floor(cycles);
        float progress=(float)(cycles-floor);
        float phase=ClockPhase(tempo>0f ? pose/(tempo<.34f?16d:tempo<.67f?8d:4d) : 0d);
        for(int i=0;i<8;i++)
        {
            Vector3 mark=MoverMark(i,new Vector3(0,PrismVenueMounts.DeckHeight[venue]+1.23f,MarkDepth[venue]),phase,pose);
            mark=MotionProgram.Aim(programOutput[i],nativeOrigins[i],mark,deckLow,deckHigh,(i%4-1.5f)/1.5f);
            int ordinal=EnsembleOptics.Ordinal(0,i);
            bool swing=ordinal<34 && conductor[17]!=7 && (programOutput[i].z>0f?MotionProgram.HasTravel(program):(conductor[17]>0 || dance>0 && danceDepth>0));
            if(swing && Mathf.Abs(ensemble.trim[ordinal].z)>.0001f){
                Vector3 home=new Vector3(Mathf.Lerp(deckLow.x,deckHigh.x,.5f+.18f*(i%4-1.5f)/1.5f),deckHigh.y+.018f,Mathf.Lerp(deckLow.z,deckHigh.z,.44f));
                if(programOutput[i].z>0f)home=MotionProgram.Aim(new Vector4(program[7]-90,program[8]-90,1,0),nativeOrigins[i],home,deckLow,deckHigh,(i%4-1.5f)/1.5f);
                mark=EnsembleOptics.Swing(mark,home,ensemble.trim[ordinal].z,true);
            }
            Vector4 individual=FixtureChannelOutput.Axes(fixtureShown,i);
            mark=FixtureChannelOutput.Aim(individual,nativeOrigins[i],mark,deckLow,deckHigh,(i%4-1.5f)/1.5f);
            moverTargets[i].position=stage.TransformPoint(mark);
            {
                Quaternion orientation=stage.rotation;
                if(conductor[17]==2 && programOutput[i].z<=0f)
                {
                    Vector3 axle=Quaternion.AngleAxis(conductor[18]-90,Vector3.up)*Vector3.right;
                    Vector3 up=Vector3.Cross(axle,mark-nativeOrigins[i]).normalized;
                    if(up.sqrMagnitude>.5f)orientation=stage.rotation*Quaternion.LookRotation(Vector3.Cross(axle,up),up);
                }
                if (programOutput[i].z>0f)
                {
                    Vector3 axis=mark-nativeOrigins[i];
                    Vector3 prior=Quaternion.Inverse(stage.rotation)*(orientation*Vector3.up);
                    Vector3 up=MotionProgram.HeadUp(programOutput[i],nativeOrigins[i],axis,deckLow,deckHigh,(i%4-1.5f)/1.5f,prior);
                    orientation=stage.rotation*Quaternion.LookRotation(axis,up);
                }
                moverTargets[i].rotation=orientation;
            }
            AimSpot(i,mark);
        }
        for(int i=0;i<2 && !dark;i++)
        {
            if(!EnableEmitter(i))continue;
            AimLaser(i,LaserMark(i,0f,false));
            AnimateLaserShape(i,progress,(float)(floor%1024d),laserThrow[i],aperture);
        }
        if(mirror>0)
        {
            double turns=beat/(mirror==1?64d:16d);
            ballProjector.GetPropertyBlock(block);block.SetFloat("_MirrorPhase",(float)(turns%1d));ballProjector.SetPropertyBlock(block);
            ballPivot.localRotation=Quaternion.Euler(0,ClockPhase(turns)*Mathf.Rad2Deg,0);
        }
    }

    void OnDestroy()
    {
        if(stage)Destroy(stage.gameObject);
        if(ribbon)Destroy(ribbon);
        if(ownedTarget){ownedTarget.Release();Destroy(ownedTarget);}
        foreach(var mat in transientMaterials) if(mat)Destroy(mat);
    }
}

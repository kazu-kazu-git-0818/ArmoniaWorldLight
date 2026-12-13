using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class PrismRig : UdonSharpBehaviour
{
    public PrismDesk desk;
    public Transform[] moverTargets;
    public MeshRenderer[] goboPools;
    // The builder stores the five VRSL render passes of each mover together.
    public MeshRenderer[] moverRenderers;
    public Transform[] laserPivots;
    public MeshRenderer[] laserRenderers;
    public MeshRenderer[] fanSheets;
    public MeshRenderer[] laserLaunch, laserContact, laserGuide;
    public float[] laserMeshDepth, laserMeshRadius;
    public float[] laserThrow=new float[2];
    public Transform discoPivot;
    public MeshRenderer discoProjection;
    public Light[] stageKeys;
    public Color[] mainColors;
    public Color[] accentColors;

    private int[] fixtureLast=new int[32];
    private float[] fixtureStarted=new float[64];
    private Vector4[] fixtureFrom=new Vector4[32],fixtureShown=new Vector4[32];
    private bool fixtureReady,fixtureFade;
    private int fixtureVersion=-1;
    private bool UpdateFixtureRows()
    {
        if(!fixtureFade && fixtureVersion==desk.fixtureRevision)return false;
        fixtureVersion=desk.fixtureRevision;
        fixtureFade=FixtureChannelOutput.Tick(desk.outFixtureRows,desk.outPatch,0,Time.unscaledTime,fixtureLast,fixtureStarted,fixtureFrom,fixtureShown,ref fixtureReady);
        return fixtureFade;
    }
    private int[] programPrevious = new int[16];
    private int[] programPreviousPatch = new int[7];
    private float[] programLanes = new float[8];
    private Vector4[] programSource = new Vector4[8], programOutput = new Vector4[8];
    private bool programReady;
    private float programChangedAt;
    private MaterialPropertyBlock block;
    private bool ready;
    private bool dark;
    private int look, focus, pattern, lasers, mirror, noise, morphology, division;
    private float strength, spread, tempo, openingMin, openingMax, membraneFill, colourNoise;
    private Color[] gels = new Color[2];
    private float[] gelHues = new float[2];
    private float nextUpdate, settleUntil, lastUpdate;
    private int trackedId = -1;
    private VRCPlayerApi performer;
    private float nextPlayerLookup;


    // PL1 supplies a 16-bit beat counter and an 8-bit within-beat phase.
    // Free-run on every rendered frame. A bounded phase correction can vary
    // velocity by 24%, but can never reverse a turn at a delayed packet.
    private int dance, turn;
    private float danceDepth, orbitPhase;
    private bool orbitReady;

    public Transform deckMin, deckMax, ceilingMin, ceilingMax;
    // Resolved in the luminous rig's frame from the actual installed receive panels.
    public Vector3[] venueWing = new Vector3[0];
    public Vector3[] venueArch = new Vector3[0];
    public float wingClearance = .86f, archClearance = 2.23f;
    public float floorClearance = 3.30f;
    public float volumetricTrim = 1f;
    public Vector3[] nativeOrigins = new Vector3[8];
    private Vector3 deckLow, deckHigh, roofLow, roofHigh;
    private bool measured,poseReady;
    private int poseKey=-1;
    private double gateClock;
    private double transitionBeat;
    private Vector3[] displayed=new Vector3[8],previousMarks=new Vector3[8];
    private double steadyBeat,orbitStamp;
    private bool resetPose,previouslyHeld;

    private double AdvanceOrbit(double rawBeat,double now,int bpm) {
        double raw=rawBeat%65536d; if(raw<0)raw+=65536d;
        double dt=now-orbitStamp;
        double prediction=steadyBeat+dt*bpm/60d;
        double error=(raw-prediction)%65536d;
        if(error>32768d)error-=65536d;
        if(error< -32768d)error+=65536d;
        resetPose=!orbitReady || dt<0 || dt>1d || error>1d || error< -1d || (raw<.32d && steadyBeat>raw+.3d);
        if(resetPose) {
            steadyBeat=raw;
        } else {
            // Extrapolate between media frames, converge to the shared timecode. 
            double step=dt*bpm/60d;
            float weight=1f-Mathf.Exp(-10f*(float)dt);
            steadyBeat=prediction+Mathf.Clamp((float)error*weight,(float)-step*.55f,(float)step*.55f);
        }
        orbitReady=true;orbitStamp=now;
        return steadyBeat;
    }
    private void BeginMoverFrame(double beat) {
        if(!measured) {
            deckLow=deckMin!=null?deckMin.localPosition:new Vector3(-8,0,.5f);
            deckHigh=deckMax!=null?deckMax.localPosition:new Vector3(8,.8f,8.8f);
            roofLow=ceilingMin!=null?ceilingMin.localPosition:new Vector3(-12.5f,8.675f,-13.9f);
            roofHigh=ceilingMax!=null?ceilingMax.localPosition:new Vector3(12.5f,8.925f,9.1f);
            if (discoProjection && discoProjection.transform.parent==transform) {
                var mirrorFloor=discoProjection.transform;
                mirrorFloor.localPosition=new Vector3((deckLow.x+deckHigh.x)*.5f,deckHigh.y+.028f,(deckLow.z+deckHigh.z)*.5f);
                mirrorFloor.localRotation=Quaternion.Euler(90,0,0);
                mirrorFloor.localScale=new Vector3(deckHigh.x-deckLow.x,deckHigh.z-deckLow.z,1);
            }
            measured=true;
        }
        int key=(((look*6+focus)*5+dance)*5+pattern)*4+turn;
        key = (key*8+desk.outConductor[17]);
        if(!poseReady || resetPose)transitionBeat=beat-2d;
        else if(key!=poseKey || (previouslyHeld && (desk.outConductor[0]&128)==0)) {
            for(int i=0;i<8;i++)previousMarks[i]=displayed[i];
            transitionBeat=beat;
        }
        poseKey=key;poseReady=true;
    }
    private Vector3 MoverMark(int i,Vector3 chest,float panPhase,double beat) {
        bool rear=i<4;
        float lane=((i%4)-1.5f)/1.5f, side=lane<0?-1:1;
        float u=0, v=0;
        float fan=focus==3 ? .81f : look==2 ? .19f : .54f;
        float home=lane*fan;
        float a=orbitPhase;
        float energy=danceDepth;
        bool hold = morphology == PrismAperture.HoldShape;
        bool movingHold = hold && dance != 0 && danceDepth > 0f;
        if(hold) {
            energy=0f;
        } else if(dance==1) {
            a=a*side+(rear?0f:1.1f)+lane*.37f;
            u= .65f*Mathf.Cos(a); v=.88f*Mathf.Sin(a);
        } else if(dance==2) {
            a=a*(rear?1f:-1f)+(i%4)*1.19f;
            u=.92f*Mathf.Cos(a);v=.78f*Mathf.Sin(a)+.15f*Mathf.Sin(2f*a);
        } else if(dance==3) {
            a=a*side+lane*.52f+(rear?0f:1.2f);
            u=.85f*Mathf.Sin(a);v=.83f*Mathf.Sin(2*a);
        } else if(dance==4) {
            a=a-(i%4)*.84f+(rear?0f:2.05f);
            u=.86f*Mathf.Cos(a);v=.86f*Mathf.Sin(a);
        } else {
            energy=1f;
            if(pattern==1){u=.72f*Mathf.Sin(panPhase+(rear?0:.72f));v=.25f*Mathf.Cos(panPhase);}
            if(pattern==2){u=-lane*(.40f+.55f*Mathf.Sin(panPhase));v=side*.60f*Mathf.Cos(panPhase);}
            if(pattern==3){u=lane*(.44f+.40f*Mathf.Sin(panPhase));v=.55f*Mathf.Cos(panPhase);}
            if(pattern==4){float b=panPhase-(i%4)*1.02f+(rear?0f:1.58f);u=.65f*Mathf.Sin(b);v=.7f*Mathf.Cos(b);}
        }
        // Spend the first half of each phrase in tighter focus, then open to
        // the full arc. Common envelope, opposite hands and row phase offsets.
        float breath=.5f-.5f*Mathf.Cos(ClockPhase(beat/16d));
        float amt=energy*(.71f+.29f*breath);
        float x=home*(1f-.65f*amt)+u*amt;
        float z=.5f+(rear?-.13f:.13f)*(1f-.55f*amt)+v*.325f*amt;
        bool section = PrismShowMotion.IsSection(look,dance);
        if (section) {
            Vector2 markXZ = PrismShowMotion.SectionFloor(look,lane,rear ? 0f : 1f,turn,danceDepth,tempo,beat);
            x=markXZ.x; z=markXZ.y;
        } else if (movingHold) {
            Vector2 score = PrismShowMotion.Floor(dance,turn,danceDepth,tempo,beat,i,false);
            x=score.x; z=score.y;
        }
        if(focus==1 || focus==2)x=x*.44f+(focus==1?-.50f:.50f);
        float centreX=(deckLow.x+deckHigh.x)*.5f;
        float half=(deckHigh.x-deckLow.x)*.455f;
        Vector3 mark=new Vector3(centreX+half*x,deckHigh.y+.018f,Mathf.Lerp(deckLow.z,deckHigh.z,z));
        if(focus==4) {
            float depth=deckHigh.z-deckLow.z;
            float front=Mathf.Max(roofLow.z+.55f,deckLow.z-depth*1.03f);
            float back=Mathf.Min(roofHigh.z-.55f,deckLow.z-depth*.21f);
            mark.y=roofLow.y-.025f;mark.z=Mathf.Lerp(front,back,z);
        }
        if(focus==5)mark=chest+new Vector3(lane*.17f,rear?.055f:-.055f,rear?.07f:-.07f);
        mark=ConductorOptics.Aim(desk.outConductor,nativeOrigins[i],mark,deckLow,deckHigh,lane,rear?0:1,(float)(beat%4096d));
        float t = Mathf.Clamp01((float)(beat-transitionBeat));
        if(t<1f && !resetPose && (desk.outConductor[0]&128)==0) {
            float eased=t*t*(3f-2f*t);
            // Floor-to-floor interpolation keeps the footprint on the deck.
            if((section || hold) && focus < 4 && Mathf.Abs(previousMarks[i].y-mark.y)<.1f)
                mark=Vector3.Lerp(previousMarks[i],mark,eased);
            else {
                Vector3 source=nativeOrigins[i];
                mark=source+Vector3.Slerp(previousMarks[i]-source,mark-source,eased);
            }
        }
        displayed[i]=mark;
        return mark;
    }

    // The axis meets a physical receiver. All open/close movement stays in the plane
    // through this axis and the receiver's horizontal edge. Only changing focus re-aims it.
    private Vector3 LaserMark(int i, float performerX, bool tracking)
    {
        float side = i == 0 ? -1f : 1f;
        float width = deckHigh.x - deckLow.x;
        float center = (deckLow.x + deckHigh.x) * .5f;
        float floorY = deckHigh.y + .018f;
        float z = Mathf.Lerp(deckLow.z, deckHigh.z, .68f);
        if (focus == 1 || focus == 2)
            return new Vector3(center + width * ((focus == 1 ? -.28f : .28f) + side * .030f),
                floorY, Mathf.Lerp(deckLow.z, deckHigh.z, i == 0 ? .37f : .56f));
        if (focus == 3) return venueWing != null && venueWing.Length == 2 ? venueWing[i] : new Vector3(-side * 6.56f, 3.85f, 7.677f);
        if (focus == 4) return venueArch != null && venueArch.Length == 2 ? venueArch[i] : new Vector3(-side * 1.72f, 6.62f, -3.293f);
        if (focus == 5)
        {
            float x = tracking ? Mathf.Clamp(performerX, center - width * .22f, center + width * .22f) : center;
            return new Vector3(x + side * .093f * width, floorY, Mathf.Lerp(deckLow.z, deckHigh.z, .79f));
        }
        return new Vector3(center - side * width * .115f, floorY, z);
    }

    private void AimLaser(int i, Vector3 mark)
    {
        Transform pivot = laserPivots[i];
        Vector3 receiverCentre=mark;
        Vector3 origin=pivot.localPosition;
        mark=ConductorOptics.LaserAim(desk.outConductor,origin,mark);
        Vector3 ray=mark-origin;
        bool wall=focus==3 || (focus==4 && (venueArch==null || venueArch.Length!=2));
        bool landed=true;
        if(desk.outConductor[18]!=90 || desk.outConductor[19]!=90)
        {
            Vector3 direction=ray.normalized;
            float cosine=wall?direction.z:direction.y;
            float intercept=Mathf.Abs(cosine)<.001f ? -1f :
                (wall?receiverCentre.z-origin.z:receiverCentre.y-origin.y)/cosine;
            landed=intercept>.05f && intercept<ray.magnitude*3f;
            if(landed)
            {
                mark=origin+direction*intercept;ray=mark-origin;
                if(focus==3 || focus==4)
                {
                    float available=focus==3?wingClearance:archClearance;
                    landed=Mathf.Abs(mark.x-receiverCentre.x)<available && Mathf.Abs(wall?mark.y-receiverCentre.y:mark.z-receiverCentre.z)<available;
                }
                else landed=mark.x>deckLow.x && mark.x<deckHigh.x && mark.z>deckLow.z && mark.z<deckHigh.z;
            }
        }
        laserContact[i].enabled=landed && !dark && desk.outMix[2]>0;
        pivot.localRotation = Quaternion.LookRotation(ray, Vector3.up);
        laserThrow[i] = ray.magnitude;
        Transform contact = laserContact[i].transform;
        contact.localPosition = mark;
        contact.localRotation = focus == 3 || (focus == 4 && (venueArch == null || venueArch.Length != 2)) ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f);
    }

    private float EmitterLevel(int i)
    {
        if(dark)return 0f;
        float full=strength * desk.outMix[2] * .01f * ConductorOptics.Gate(desk.outConductor,2,gateClock);
        return EnsembleOptics.Gain(lasers>0 || desk.outConductor[16]>0?full:0f,full,desk.ensembleAttr[114+i],desk.ensembleTrim[114+i]);
    }
    private bool EnableEmitter(int i)
    {
        bool lit=EmitterLevel(i)>.0001f;
        if(fanSheets[i].enabled!=lit)fanSheets[i].enabled=lit;
        if(laserLaunch[i].enabled!=lit)laserLaunch[i].enabled=lit;
        if(laserContact[i].enabled!=lit)laserContact[i].enabled=lit;
        return lit;
    }
    private void LightLaserPorts(int i, Color gel, Color centerGel, Color companion, int scheme, float rootHue, int ribs,
        float halfWidth, float ink, float spectrum, Vector4 rainbow)
    {
        laserLaunch[i].GetPropertyBlock(block);
        block.SetVector("_DeskRainbow",rainbow);
        block.SetFloat("_Impact", 0f);
        block.SetFloat("_Level",EmitterLevel(i));
        block.SetVector("_EmitterRGB",desk.ensembleTint[114+i]);block.SetVector("_EmitterTrim",desk.ensembleTrim[114+i]);
        block.SetColor("_Emission", scheme >= 2 ? centerGel : gel);
        laserLaunch[i].SetPropertyBlock(block);
        var receiver = laserContact[i];
        float patchWidth = 2f * halfWidth + .14f;
        receiver.transform.localScale = new Vector3(patchWidth, .13f, 1f);
        receiver.GetPropertyBlock(block);
        block.SetVector("_DeskRainbow",rainbow);
        block.SetFloat("_Impact", 1f);
        block.SetFloat("_Level",EmitterLevel(i));
        block.SetVector("_EmitterRGB",desk.ensembleTint[114+i]);block.SetVector("_EmitterTrim",desk.ensembleTrim[114+i]);
        block.SetFloat("_Span", 2f * halfWidth / patchWidth);
        block.SetFloat("_Ribs", ribs);
        block.SetFloat("_PatchWidth", patchWidth);
        block.SetFloat("_Fill", membraneFill);
        block.SetColor("_Emission", gel);
        block.SetColor("_TintB", companion);
        block.SetColor("_CenterGel", centerGel);
        block.SetFloat("_Scheme", scheme);
        block.SetFloat("_RootHue", rootHue);
        block.SetFloat("_ColorMix", ink);
        block.SetFloat("_Spectrum", spectrum);
        receiver.SetPropertyBlock(block);
    }

    private int previousLightingKey = -1;
    private float fadeStart, fadeSeconds, nativeMix = 1f;
    private float[] gainFrom = new float[8], gainShown = new float[8];
    private Color[] tintFrom = new Color[8], tintShown = new Color[8];
    private Color[] fanFrom = new Color[6], fanShown = new Color[6];
    private float[] fanWidthFrom = new float[2], fanWidthShown = new float[2];
    private float rawStrength, rawSpread, sourceStrength, sourceSpread;
    private bool mixing;
    private float nextMixSample;

    private double mixBeat;
    private float nextWashSample;

    private void BeginLightMix()
    {
        int key = ((look * 6 + desk.outPalette) * 4 + desk.outColorScheme) * 5 + lasers;
        key = (key * 9 + desk.outMix[6]) * 101 + desk.outMix[16];
        if (!ready || dark) { mixing=false; nativeMix=1f; }
        else if (key != previousLightingKey)
        {
            for (int i=0;i<8;i++) { gainFrom[i]=gainShown[i]; tintFrom[i]=tintShown[i]; }
            for (int i=0;i<6;i++) fanFrom[i]=fanShown[i];
            for (int i=0;i<2;i++) fanWidthFrom[i]=fanWidthShown[i];
            sourceStrength=strength; sourceSpread=spread;
            fadeStart=Time.unscaledTime; fadeSeconds=60f/Mathf.Clamp(desk.outBpm,40,240);
            mixing=true; nativeMix=0f;
        }
        previousLightingKey=key;
        SampleLightMix();
    }

    private void SampleLightMix()
    {
        if(mixing)
        {
            float t=Mathf.Clamp01((Time.unscaledTime-fadeStart)/fadeSeconds);
            nativeMix=t*t*(3f-2f*t); mixing=t<1f;
        }
        strength=nativeMix==1f ? rawStrength : Mathf.Lerp(sourceStrength,rawStrength,nativeMix);
        spread=nativeMix==1f ? rawSpread : Mathf.Lerp(sourceSpread,rawSpread,nativeMix);
        nextMixSample=Time.unscaledTime+.024f;
    }

    private void Start()
    {
        _Render();
        // VRSL's own Start initializes its renderer blocks. Reapply the desk
        // once all fixture behaviours have received their first frame.
        SendCustomEventDelayedFrames(nameof(_Render), 2);
    }

    private bool mountsReady;
    private void FixScannerMounts()
    {
        // The two steering mirrors redirect the optical fan inside bolted cases.
        // Keep the saved installation angle even when the operator changes target.
        for(int i=0;i<laserPivots.Length;i++)
        {
            Transform pivot=laserPivots[i];
            if(pivot==null)continue;
            Transform casing=pivot.Find("Scanner body");
            Transform barrel=pivot.Find("Aperture barrel");
            if(casing!=null)casing.SetParent(pivot.parent,true);
            if(barrel!=null)barrel.SetParent(pivot.parent,true);
            if(laserLaunch[i]!=null && laserLaunch[i].transform.parent==pivot)
                laserLaunch[i].transform.SetParent(pivot.parent,true);
        }
    }

    public void _Render()
    {
        if (desk == null || moverTargets == null || moverTargets.Length == 0) return;
        if(!mountsReady){FixScannerMounts();mountsReady=true;}
        if (block == null) block = new MaterialPropertyBlock();
        look = Mathf.Clamp(desk.outCue, 0, 5);
        focus = Mathf.Clamp(desk.outTarget, 0, 5);
        trackedId = desk.performerId;
        performer = null;
        nextPlayerLookup = 0f;
        pattern = Mathf.Clamp(desk.outMotion, 0, 4);
        dance = Mathf.Clamp(desk.outDance, 0, 4);
        turn = Mathf.Clamp(desk.outTurn, 0, 3);
        danceDepth = Mathf.Clamp01(desk.outDepth*.01f);

        gateClock=Networking.GetServerTimeInSeconds();
        lasers = desk.outConductor[16]>0 ? Mathf.Max(1,desk.outLaser) : Mathf.Clamp(desk.outLaser, 0, 4);
        mirror = Mathf.Clamp(desk.outBall, 0, 2);
        noise = Mathf.Clamp(desk.outNoise, 0, 2);
        rawStrength = Mathf.Clamp01(desk.outLevel * .01f);
        rawSpread = Mathf.Clamp01(desk.outWidth * .01f);
        tempo = Mathf.Clamp01(desk.outSpeed * .01f);
        dark = desk.outBlackout || rawStrength < .001f;
        UpdateFixtureRows();
        BeginLightMix();
        morphology = Mathf.Clamp(desk.outShape,0,PrismAperture.HoldShape);
        division = Mathf.Clamp(desk.outDivision,0,3);
        openingMin = Mathf.Clamp01(desk.outMin * .01f);
        openingMax = Mathf.Max(openingMin,Mathf.Clamp01(desk.outMax * .01f));
        membraneFill = Mathf.Clamp01(desk.outFill * .01f);
        colourNoise = Mathf.Clamp01(desk.outColorNoise * .01f);
        int palette = Mathf.Clamp(desk.outPalette, 0, mainColors.Length - 1);
        SelectGels(palette,desk.outBpm);
        DrawNative(false);
        Color primary=shownGel[0], accent=shownGel[1];
        for (int i = 0; i < laserRenderers.Length; i++)
        {
            bool on = !dark && lasers > 0 && desk.outMix[2] > 0;
            laserRenderers[i].enabled = false;
            fanSheets[i].enabled = on;
            laserLaunch[i].enabled = on;
            laserGuide[i].enabled = false;
            laserContact[i].enabled = on;
        }
        discoProjection.enabled = !dark && mirror > 0;
        if (discoProjection.enabled)
        {
            discoProjection.GetPropertyBlock(block);
            block.SetFloat("_EnableAudioLink", 0f);
            block.SetColor("_Emission", MirrorColor());
            block.SetFloat("_GlobalIntensity", strength);
            block.SetFloat("_FinalIntensity", .8f);
            block.SetFloat("_RotationSpeed", 0f);
            discoProjection.SetPropertyBlock(block);
        }
        for (int i = 0; i < stageKeys.Length; i++)
        {
            Light key = stageKeys[i];
            key.enabled = !dark;
            key.color = Color.Lerp(ConductorOptics.Tint(desk.outConductor,i==0?primary:accent,i,stageKeys.Length,(float)(mixBeat%4096d)),Color.white,.83f);
            key.intensity = desk.outMix[5]*.01f*Mathf.Sqrt(strength) * (i == 0 ? 2.0f : 1.35f);
            key.spotAngle = Mathf.Lerp(35f, 64f, spread);
            // An audience look keeps gentle front light on the singer.
            Vector3 aim = new Vector3(focus == 1 ? -3.3f : focus == 2 ? 3.3f : 0f, 1.45f, 3.35f);
            key.transform.LookAt(transform.TransformPoint(aim));
        }
        settleUntil = Time.time + 1.15f;
        nextUpdate = 0f;
        if (!dark) Animate(ready ? .20f : 1f);
        ready = true;
    }

    private int ensembleLightRevision=-1;
    private void DrawNative(bool washOnly)
    {
        for (int i=0; i<moverTargets.Length; i++)
        {
            bool wash = i == 4 || i == 7;
            if (washOnly && !wash) continue;
            float targetGain=rawStrength*FixtureWeight(i)*desk.outMix[wash ? 1 : 0]*.01f;
            float gain=dark ? 0f : Mathf.Lerp(gainFrom[i],targetGain,nativeMix);
            Color targetColor=ShowGel(i,8,shownGel[i<4?0:1]);
            targetColor=ArmoniaMix.Gel(desk.outMix[6],desk.outMix[16],wash ? 1 : (i < 4 ? 0 : 2),targetColor);
            targetColor=ConductorOptics.Tint(desk.outConductor,targetColor,i,8,(float)(mixBeat%4096d));
            Color tint=Color.Lerp(tintFrom[i],targetColor,nativeMix);
            gainShown[i]=gain; tintShown[i]=tint;
            if(!wash || desk.outConductor[31] < 3) gain*=ConductorOptics.Chase(desk.outConductor,(float)(mixBeat%4096d),((i%4)-1.5f)/1.5f);
            if (wash && desk.outConductor[31] < 3) gain *= ArmoniaMix.Exchange(mixBeat,desk.outMix[15],false,i==7);
            gain*=ConductorOptics.Gate(desk.outConductor,wash?1:0,gateClock);
            if(wash)gain*=ConductorOptics.WashGroup(desk.outConductor,(float)(mixBeat%4096d),i==7?1f:-1f,i==7?1:0);
            tint=FixtureChannelOutput.Tint(tint,fixtureShown[4*i+2]);
            gain=FixtureChannelOutput.Level(gain,dark?0f:rawStrength*desk.outMix[0]*.01f*ConductorOptics.Gate(desk.outConductor,0,gateClock),fixtureShown[4*i+3]);
            int ordinal=EnsembleOptics.Ordinal(0,i);
            tint=EnsembleOptics.Gel(tint,desk.ensembleTint[ordinal],desk.ensembleTrim[ordinal]);
            gain=EnsembleOptics.Gain(gain,dark?0f:rawStrength*desk.outMix[wash?1:0]*.01f*ConductorOptics.Gate(desk.outConductor,wash?1:0,gateClock),desk.ensembleAttr[ordinal],desk.ensembleTrim[ordinal]);
            bool lit=gain>.0001f;
            bool floorOptics=goboPools!=null && goboPools.Length==moverTargets.Length && goboPools[i]!=null;
            if (goboPools!=null && goboPools.Length==moverTargets.Length && goboPools[i]!=null) {
                var pool=goboPools[i];
                pool.enabled=lit;
                if (pool.enabled) {
                    pool.GetPropertyBlock(block);
                    block.SetVector("_Gobo",ArmoniaMix.Projection(desk.outMix));
                    block.SetFloat("_Level",gain*(wash ? .19f : .62f));
                    block.SetFloat("_SoftEdge",wash ? 1f : 0f);
                    block.SetColor("_Ink",tint);
                    pool.SetPropertyBlock(block);
                }
            }
            for(int slot=0;slot<5;slot++)
            {
                MeshRenderer pass=moverRenderers[i*5+slot];
                if(slot>=3) pass.enabled=lit && !(slot==4 && floorOptics);
                pass.GetPropertyBlock(block);
                block.SetFloat("_EnableAudioLink",0f);
                block.SetColor("_Emission",tint);
                block.SetFloat("_ConeWidth",Mathf.Lerp(.45f,4.75f,spread)*ConductorOptics.Width(desk.outConductor,wash?1:0));
                block.SetFloat("_NoisePower",ConductorOptics.Noise(desk.outConductor,wash?1:0));
                if(slot==3) {
                    block.SetColor("_Ink",tint);
                    block.SetFloat("_Level",gain*volumetricTrim*(.78f+.11f*desk.outFog));
                    block.SetFloat("_SoftEdge",wash ? 1f : 0f);
                    block.SetVector("_Gobo",ArmoniaMix.Projection(desk.outMix));
                    block.SetFloat("_Bloom",desk.outBloom*.01f);
                    ConductorOptics.Surface(block,desk.outConductor,wash?1:0,(float)(mixBeat%4096d));
                }
                block.SetFloat("_GlobalIntensity",slot==3 ? Mathf.Sqrt(gain)*volumetricTrim : gain);
                block.SetFloat("_FinalIntensity",slot==4 ? (focus==5 || look==2 ? .34f : .57f) : 1f);
                pass.SetPropertyBlock(block);
            }
        }
    }

    private float FixtureWeight(int i)
    {
        bool outside = i == 0 || i == 3 || i == 4 || i == 7;
        if (look == 0) return i == 1 || i == 2 ? .82f : i == 4 || i == 7 ? .55f : 0f;
        if (look == 1) return i < 4 ? .75f : outside ? .45f : .23f;
        if (look == 2) return outside ? .35f : i < 4 ? .90f : 0f;
        if (look == 3) return i < 4 ? .92f : outside ? .58f : .26f;
        if (look == 4) return i < 4 ? 1f : .72f;
        return outside ? .93f : .75f;
    }


    private Color[] sourceGel=new Color[4], targetGel=new Color[4], shownGel=new Color[4];
    private bool gelReady, fadingGel;
    private int gelPalette=-1, gelPair=-1;
    private float gelStart, gelDuration, nextGelSample;

    private void SelectGels(int paletteIndex,int bpm)
    {
        int paired=lasers>=3 || (lasers>0 && dance>0) ? 1 : 0;
        if(gelReady && paletteIndex==gelPalette && paired==gelPair && (!dark || !fadingGel))return;
        float now=Time.time;
        if(fadingGel)SampleGels(now);
        for(int k=0;k<4;k++)sourceGel[k]=shownGel[k];
        gelPalette=paletteIndex;
        gelPair=paired;
        targetGel[0]=mainColors[paletteIndex];targetGel[1]=accentColors[paletteIndex];
        targetGel[2]=paired!=0?PairedLaserGel(paletteIndex,0):targetGel[0];
        targetGel[3]=paired!=0?PairedLaserGel(paletteIndex,1):targetGel[1];
        gelDuration=gelReady && !dark ? 30f/Mathf.Clamp(bpm,40,240) : 0f;
        gelStart=now;
        gelReady=true;
        fadingGel=true;
        SampleGels(now);
    }

    private void SampleGels(float now)
    {
        float t=gelDuration>.001f?Mathf.Clamp01((now-gelStart)/gelDuration):1f;
        float ease=t*t*(3f-2f*t);
        for(int k=0;k<4;k++)
        {
            if(t>=1f)shownGel[k]=targetGel[k];
            else if(t<=0f)shownGel[k]=sourceGel[k];
            else shownGel[k]=Color.Lerp(sourceGel[k].linear,targetGel[k].linear,ease).gamma;
        }
        for(int i=0;i<2;i++)
        {
            gels[i]=shownGel[i+2];
            float hue,saturation,value;
            Color.RGBToHSV(gels[i],out hue,out saturation,out value);
            gelHues[i]=hue;
        }
        fadingGel=t<1f;
        nextGelSample=now+.033f;
    }

    private Color PairedLaserGel(int palette,int scanner)
    {
        // One head contrasts the movers while the opposite head keeps a
        // high-value tint of the selected gel, so the crossing fans read.
        bool left = scanner == 0;
        switch (palette)
        {
            case 0: return left ? new Color(.07f,1.78f,1.36f) : new Color(1.82f,1.39f,.74f);
            case 1: return left ? new Color(1.79f,.12f,.49f) : new Color(.23f,.66f,1.83f);
            case 2: return left ? new Color(.20f,.68f,1.70f) : new Color(.71f,1.45f,1.95f);
            case 3: return left ? new Color(.54f,.25f,1.81f) : new Color(1.74f,.29f,1.07f);
            case 4: return left ? new Color(.06f,1.44f,1.22f) : new Color(.25f,.58f,1.75f);
            default: return left ? new Color(.30f,1.54f,1.95f) : new Color(1.90f,1.27f,.75f);
        }
    }

    private Color ShowGel(int index, int count, Color original)
    {
        return PrismColors.Gel(desk.outPalette,desk.outColorScheme,index,count,original);
    }

    private Color MirrorColor()
    {
        Color cue=ShowGel(1,3,Color.Lerp(shownGel[1],Color.white,.55f));
        return ConductorOptics.Tint(desk.outConductor,cue,1,3,(float)(mixBeat%4096d));
    }

    private void RefreshGelPasses(float now)
    {
        SampleGels(now);
        DrawNative(false);
        for(int i=0;i<stageKeys.Length;i++)
        {
            stageKeys[i].color=Color.Lerp(ConductorOptics.Tint(desk.outConductor,shownGel[i==0?0:1],i,stageKeys.Length,(float)(mixBeat%4096d)),Color.white,.83f);
            stageKeys[i].intensity=desk.outMix[5]*.01f*Mathf.Sqrt(strength)*(i==0?2f:1.35f);
            stageKeys[i].spotAngle=Mathf.Lerp(35f,64f,spread);
        }
        if(discoProjection.enabled)
        {
            discoProjection.GetPropertyBlock(block);
            block.SetColor("_Emission",MirrorColor());
            discoProjection.SetPropertyBlock(block);
        }
    }

    private void Update()
    {
        if (!ready || dark) return;
        desk._SampleEnsembleOptics();
        bool changedRows=UpdateFixtureRows() || ensembleLightRevision!=desk.ensembleOpticRevision;
        ensembleLightRevision=desk.ensembleOpticRevision;
        if(changedRows)DrawNative(false);
        float now = Time.time;
        if ((mixing && Time.unscaledTime>=nextMixSample) || (fadingGel && now>=nextGelSample))
        {
            SampleLightMix();
            RefreshGelPasses(now);
        }
        if (!changedRows && now < nextUpdate && !MotionProgram.PendingSnap(desk.outProgram, programPrevious, desk.outPatch, programPreviousPatch)) return;
        bool stationary = (dance == 0 || danceDepth == 0f) && lasers == 0 && (tempo == 0f || (pattern == 0 && noise == 0));
        if (!changedRows && desk.outProgram[0]==0 && programPrevious[0]==0 && programChangedAt==-9999f && desk.outConductor[17]==0 && desk.outConductor[1]==0 && !ConductorOptics.PaletteMoves(desk.outConductor) && desk.outConductor[31]==0 && desk.outMix[15] == 0 && morphology != PrismAperture.HoldShape && focus != 5 && stationary && mirror == 0 && now > settleUntil) return;
        float dt = Mathf.Clamp(now - lastUpdate, .001f, .2f);
        lastUpdate = now;
        nextUpdate = dance > 0 && danceDepth > 0f ? now : now + (lasers > 0 ? .0155f : .026f);
        Animate(1f - Mathf.Exp(-dt * 8f));
    }

    private void Animate(float blend)
    {
        double clock = Networking.GetServerTimeInSeconds();
        int bpm=Mathf.Clamp(desk.outBpm,40,240);
        double scoreBeat=desk.beatBase+(clock-desk.beatStamp)*bpm/60d;
        double lightBeat=AdvanceOrbit(scoreBeat,clock,bpm);
        double beat=desk.PoseBeat(lightBeat);
        orbitPhase=ClockPhase(beat/(2<<turn));
        mixBeat=scoreBeat;
        gateClock=clock;
        bool conductorLive=desk.outConductor[17]==3 || desk.outConductor[1]!=0 || ConductorOptics.PaletteMoves(desk.outConductor) || desk.outConductor[31]!=0;
        if ((conductorLive || desk.outMix[15] != 0) && Time.unscaledTime >= nextWashSample)
        {
            nextWashSample=Time.unscaledTime+.025f;
            DrawNative(!conductorLive);
        }
        for(int k=0;k<stageKeys.Length;k++){
            Light key=stageKeys[k];
            key.intensity=desk.outMix[5]*.01f*Mathf.Sqrt(strength)*(k==0?2f:1.35f)*ConductorOptics.Gate(desk.outConductor,5,clock);
            key.spotAngle=Mathf.Clamp(Mathf.Lerp(35f,64f,spread)*ConductorOptics.Width(desk.outConductor,5),4f,145f);
            key.color=Color.Lerp(ConductorOptics.Tint(desk.outConductor,shownGel[k==0?0:1],k,stageKeys.Length,(float)(mixBeat%4096d)),Color.white,.83f);
        }
        bool hold=morphology==PrismAperture.HoldShape;
        float aperture=hold ? Mathf.Lerp(openingMin,openingMax,PrismAperture.Envelope(lightBeat,division)) : 0f;
        int[] mix=desk.outMix;
        if (mix[7]!=0)
            aperture=Mathf.Lerp(openingMin,openingMax,ArmoniaMix.Aperture(lightBeat,mix[7],mix[8],mix[9],mix[10],mix[11],mix[12]));
        float phase=ClockPhase(tempo>0f ? beat/(tempo<.34f?16d:tempo<.67f?8d:4d) : 0d);
        BeginMoverFrame(beat);
        Vector3 chest = new Vector3(0f, 1.85f, 3.1f);
        if (focus == 5 && !hold)
        {
            if (trackedId >= 0 && !Utilities.IsValid(performer) && Time.time >= nextPlayerLookup)
            {
                performer = VRCPlayerApi.GetPlayerById(trackedId);
                nextPlayerLookup = Time.time + .5f;
            }
            if (Utilities.IsValid(performer))
            {
                Vector3 feet = performer.GetPosition();
                Vector3 head = performer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
                // A new remote avatar can briefly lack head tracking data.
                if (head == Vector3.zero || Vector3.Distance(feet, head) > 9f)
                    head = feet + Vector3.up * 1.55f;
                chest = transform.InverseTransformPoint(Vector3.Lerp(feet, head, .82f));
            }
            Vector3 keyTarget = transform.TransformPoint(chest);
            for (int k = 0; k < stageKeys.Length; k++)
                stageKeys[k].transform.LookAt(keyTarget);
        }
        // In HOLD the late joiner's first frame and the operator's settled
        // frame share the same absolute positions.
        MotionProgram.TickPatched(desk.outProgram, programPrevious, desk.outPatch, programPreviousPatch, 0, programLanes, programSource, programOutput, beat, Time.unscaledTime, ref programReady, ref programChangedAt);
        for (int i = 0; i < moverTargets.Length; i++)
        {
            bool heldTracking=(desk.outConductor[0]&128)!=0 && desk.outConductor[17]==0 && focus==5 && displayed[i]!=Vector3.zero;
            Vector3 mark=heldTracking ? displayed[i] : MoverMark(i,chest,phase,beat);
            mark=MotionProgram.Aim(programOutput[i],nativeOrigins[i],mark,deckLow,deckHigh,(i%4-1.5f)/1.5f);
            int ordinal=EnsembleOptics.Ordinal(0,i);
            bool swing=ordinal<34 && desk.outConductor[17]!=7 && (programOutput[i].z>0f?MotionProgram.HasTravel(desk.outProgram):(desk.outConductor[17]>0 || dance>0 && danceDepth>0));
            if(swing && Mathf.Abs(desk.ensembleTrim[ordinal].z)>.0001f){
                Vector3 home=new Vector3(Mathf.Lerp(deckLow.x,deckHigh.x,.5f+.18f*(i%4-1.5f)/1.5f),deckHigh.y+.018f,Mathf.Lerp(deckLow.z,deckHigh.z,.44f));
                if(programOutput[i].z>0f)home=MotionProgram.Aim(new Vector4(desk.outProgram[7]-90,desk.outProgram[8]-90,1,0),nativeOrigins[i],home,deckLow,deckHigh,(i%4-1.5f)/1.5f);
                mark=EnsembleOptics.Swing(mark,home,desk.ensembleTrim[ordinal].z,true);
            }
            Vector4 individual=FixtureChannelOutput.Axes(fixtureShown,i);
            mark=FixtureChannelOutput.Aim(individual,nativeOrigins[i],mark,deckLow,deckHigh,(i%4-1.5f)/1.5f);
            Transform aimTarget=moverTargets[i];
            aimTarget.position=transform.TransformPoint(mark);
            {
                Quaternion targetFrame=transform.rotation;
                if(desk.outConductor[17]==2 && programOutput[i].z<=0f)
                {
                    Vector3 axle=Quaternion.AngleAxis(desk.outConductor[18]-90,Vector3.up)*Vector3.right;
                    Vector3 up=Vector3.Cross(axle,mark-nativeOrigins[i]).normalized;
                    if(up.sqrMagnitude>.5f)targetFrame=transform.rotation*Quaternion.LookRotation(Vector3.Cross(axle,up),up);
                }
                if (programOutput[i].z>0f)
                {
                    Vector3 axis=mark-nativeOrigins[i];
                    Vector3 prior=Quaternion.Inverse(transform.rotation)*(targetFrame*Vector3.up);
                    Vector3 up=MotionProgram.HeadUp(programOutput[i],nativeOrigins[i],axis,deckLow,deckHigh,(i%4-1.5f)/1.5f,prior);
                    targetFrame=transform.rotation*Quaternion.LookRotation(axis,up);
                }
                aimTarget.rotation=targetFrame;
            }
            // Intersect the beam with the receiving plane, even when its focus is an
            // elevated singer or a point above the floor. The barrel's aperture is
            // offset downstage of the mounting pivot by the yoke and lens depth.
            Vector3 origin=nativeOrigins[i];
            Vector3 direction=(mark-origin).normalized;
            bool roof=direction.y>.012f;
            float plane=roof ? roofLow.y-.025f : deckHigh.y+.019f;
            Vector3 low=roof ? roofLow : deckLow,high=roof ? roofHigh : deckHigh;
            float hitDistance=Mathf.Abs(direction.y)>.012f ? (plane-origin.y)/direction.y : -1f;
            Vector3 hit=origin+direction*hitDistance;
            bool landed=hitDistance>.20f && hit.x>low.x && hit.x<high.x && hit.z>low.z && hit.z<high.z;
            bool houseReceiver=false;
            if(!landed && direction.y<-.012f) {
                float house=(.024f-origin.y)/direction.y;
                Vector3 apron=origin+direction*house;
                if(house>.20f && apron.z<deckLow.z && apron.z>roofLow.z && Mathf.Abs(apron.x)<Mathf.Max(Mathf.Abs(roofLow.x),Mathf.Abs(roofHigh.x))) {
                    hitDistance=house;hit=apron;landed=true;houseReceiver=true;
                    low=roofLow;high=roofHigh;high.z=deckLow.z;
                }
            }
            float extent=landed ? hitDistance : Mathf.Clamp(Vector3.Distance(mark,origin),2f,45f);
            bool soft=i==4 || i==7;
            float angle=soft?Mathf.Lerp(32f,52f,spread):Mathf.Lerp(18f,34f,spread);
            float slope=Mathf.Tan(angle*.5f*Mathf.Deg2Rad)*ConductorOptics.Width(desk.outConductor,soft?1:0);
            if(soft)slope*=Mathf.Max(.065f,1f+desk.ensembleTrim[ordinal].z);
            Vector3 start=origin+direction*.17f;
            float field=.092f+Mathf.Max(.05f,extent-.17f)*slope;
            var shaft=moverRenderers[5*i+3];
            if(shaft.enabled){
                Vector3 worldStart=transform.TransformPoint(start),worldEnd=transform.TransformPoint(origin+direction*extent);
                float scale=transform.lossyScale.x;
                shaft.GetPropertyBlock(block);
                block.SetVector("_FocusOrigin",new Vector4(worldStart.x,worldStart.y,worldStart.z,.092f*scale));
                block.SetVector("_FocusEnd",new Vector4(worldEnd.x,worldEnd.y,worldEnd.z,field*scale));
                shaft.SetPropertyBlock(block);
            }
            if (goboPools!=null && goboPools.Length==moverTargets.Length && goboPools[i]!=null) {
                var pool=goboPools[i];
                pool.enabled=landed && shaft.enabled;
                if(pool.enabled){
                    pool.transform.localPosition=hit;
                    float yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                    pool.transform.localRotation=Quaternion.Euler(0,yaw,0)*Quaternion.Euler(roof ? -90f : 90f,0,0);
                    pool.transform.localScale=new Vector3(2f*field,2f*field/Mathf.Max(.25f,Mathf.Abs(direction.y)),1);
                    // Clip spill at the real deck edge independently of the iris diameter.
                    pool.GetPropertyBlock(block);
                    block.SetVector("_FloorLimits",new Vector4(low.x,low.z,high.x,high.z));
                    block.SetVector("_FloorAim",new Vector4(hit.x,hit.z,direction.x,direction.z));
                    block.SetVector("_HouseSource",houseReceiver ? new Vector4(origin.x,Mathf.Abs(origin.y-hit.y),origin.z,1) : Vector4.zero);
                    block.SetVector("_Footprint",new Vector4(field,field/Mathf.Max(.25f,Mathf.Abs(direction.y)),1,roof?-1:1));
                    pool.SetPropertyBlock(block);
                }
            }
        }
        previouslyHeld=(desk.outConductor[0]&128)!=0;
        {
            // The receiver updates the anchor from decoded video beats while
            // clients extrapolate locally between packets and during media lag.
            double duration = division == 0 ? .5d : division == 1 ? 1d : division == 2 ? 2d : 4d;
            double cyclesFromVideo = lightBeat / duration;
            float progress = ClockPhase(cyclesFromVideo) / 6.2831853f;
            float cycleIndex = (float)((cyclesFromVideo - progress) % 1024d);
            for (int i = 0; i < laserPivots.Length; i++)
            {
                if(!EnableEmitter(i))continue;
                AimLaser(i,LaserMark(i,chest.x,mix[7]==0 && !hold && focus==5 && Utilities.IsValid(performer)));
                AnimateLaserShape(i,progress,cycleIndex,laserThrow[i],aperture);
            }
        }
        if (mirror > 0)
        {
            double turns = lightBeat / (mirror==1 ? 64d : 16d);
            discoProjection.GetPropertyBlock(block);
            block.SetFloat("_MirrorPhase",(float)(turns%1d));
            block.SetColor("_Emission",MirrorColor());
            discoProjection.SetPropertyBlock(block);
            discoPivot.localRotation = Quaternion.Euler(0f, (float)(turns % 1d) * 360f, 0f);
        }
    }

    private float ClockPhase(double turns)
    {
        double fraction = turns % 1d;
        if (fraction < 0d) fraction += 1d;
        return (float)fraction * 6.2831853f;
    }

    private void AnimateLaserShape(int i, float progress, float cycleIndex, float throwLength, float aperture)
    {
        float open = aperture;
        if (desk.outMix[7]==0 && morphology != PrismAperture.HoldShape)
        {
            float wave=PrismAperture.ShapeWave(morphology,progress,i,noise);
            open=Mathf.Lerp(openingMin,openingMax,wave);
        }
        Vector4 individualAperture=desk.ensembleAttr[114+i];
        open=open*(1f-individualAperture.w)+individualAperture.z;
        float x = laserContact[i].transform.localPosition.x;
        float limit = Mathf.Min(floorClearance, Mathf.Min(x - deckLow.x, deckHigh.x - x) - .15f);
        if (focus == 3) limit = wingClearance;
        if (focus == 4) limit = archClearance;
        float halfWidth = PrismAperture.HalfSpan(open,ConductorOptics.Width(desk.outConductor,2)*Mathf.Max(0f,1+desk.ensembleTrim[114+i].z),limit);
        halfWidth=Mathf.Lerp(fanWidthFrom[i],halfWidth,Mathf.Max(nativeMix,individualAperture.w));
        fanWidthShown[i]=halfWidth;
        int ribs = desk.outConductor[16]>0 ? desk.outConductor[16] : 1 << lasers;
        int scheme = desk.outColorScheme;
        int paletteIndex = desk.outPalette;
        Color gel = PrismColors.Gel(paletteIndex, scheme, 0, 3, gels[i]);
        Color centerGel = PrismColors.Gel(paletteIndex, scheme, 1, 3, gels[i]);
        Color companion = PrismColors.Gel(paletteIndex, scheme, 2, 3, gels[1-i]);
        float rootHue, saturation, value;
        Color.RGBToHSV(PrismColors.Base(paletteIndex), out rootHue, out saturation, out value);
        if (saturation < .01f) rootHue = 210f/360f;
        if (scheme == 3) centerGel = Color.HSVToRGB(Mathf.Repeat(rootHue + .5f*(ribs-1)/ribs,1f), .88f, 1f);
        int mood=desk.outMix[6], saturationMix=desk.outMix[16];
        gel=ArmoniaMix.Gel(mood,saturationMix,0,gel);
        centerGel=ArmoniaMix.Gel(mood,saturationMix,1,centerGel);
        companion=ArmoniaMix.Gel(mood,saturationMix,2,companion);
        if (mood != 0) scheme=2;
        if(desk.outConductor[20]>0){
            scheme=desk.outConductor[20]==1?1:2;
            gel=ConductorOptics.Tint(desk.outConductor,gel,i*3,6,(float)(mixBeat%4096d));
            centerGel=ConductorOptics.Tint(desk.outConductor,centerGel,i*3+1,6,(float)(mixBeat%4096d));
            companion=ConductorOptics.Tint(desk.outConductor,companion,i*3+2,6,(float)(mixBeat%4096d));
        }
        int k=i*3;
        gel=Color.Lerp(fanFrom[k],gel,nativeMix);
        centerGel=Color.Lerp(fanFrom[k+1],centerGel,nativeMix);
        companion=Color.Lerp(fanFrom[k+2],companion,nativeMix);
        fanShown[k]=gel; fanShown[k+1]=centerGel; fanShown[k+2]=companion;
        float ink = scheme == 1 ? 0f : scheme == 2 ? 1f : colourNoise;
        float spectrum = scheme == 3 || (scheme == 0 && morphology == 6) ? 1f : 0f;
        float softness = morphology == 5 || morphology == 11 ? 1f : morphology == 9 ? 0f : .58f;
        var sheet = fanSheets[i];
        Vector3 span = Quaternion.Inverse(laserPivots[i].localRotation) * Vector3.right * halfWidth;
        sheet.GetPropertyBlock(block);
        Vector4 rainbow=ConductorOptics.Rainbow(desk.outConductor,(float)(mixBeat%4096d));
        block.SetVector("_DeskRainbow",rainbow);
        block.SetVector("_HalfSpan", new Vector4(span.x, span.y, span.z, 0f));
        block.SetFloat("_Aperture", halfWidth / throwLength);
        block.SetFloat("_Reach", throwLength);
        block.SetFloat("_Ribs", ribs);
        block.SetFloat("_Fill", membraneFill);
        block.SetFloat("_Level",EmitterLevel(i));
        block.SetVector("_EmitterRGB",desk.ensembleTint[114+i]);block.SetVector("_EmitterTrim",desk.ensembleTrim[114+i]);
        block.SetFloat("_Soft", softness);
        block.SetFloat("_ColorMix", ink);
        block.SetFloat("_Spectrum", spectrum);
        block.SetColor("_Emission", gel);
        block.SetColor("_TintB", companion);
        block.SetColor("_CenterGel", centerGel);
        block.SetFloat("_Scheme", scheme);
        block.SetFloat("_RootHue", rootHue);
        float surfaceGrain=ConductorOptics.Noise(desk.outConductor,2);
        block.SetFloat("_GrainKind",surfaceGrain>0f && desk.outMix[13]==0?1:desk.outMix[13]);
        block.SetFloat("_GrainDepth",1f-(1f-surfaceGrain)*(1f-desk.outMix[14]*.01f));
        block.SetFloat("_GrainBeat",(float)(mixBeat%256d));
        sheet.SetPropertyBlock(block);
        LightLaserPorts(i, gel, centerGel, companion, scheme, rootHue, ribs, halfWidth, ink, spectrum, rainbow);
    }

}

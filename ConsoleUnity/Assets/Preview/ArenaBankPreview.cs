using UnityEngine;
public class ArenaBankPreview : MonoBehaviour
{
    private byte[] frame;
    private int[] program = new int[16];
    private int[] fixturePatch = new int[7];
    readonly int[] conductor=new int[32];
    private double anchor,stamp;
    private int serial=-1;
    public void Init(Transform stage,int layer) {
        ArenaBankGeometry.Build(stage,layer,out pivots,out beams,out hardware,out footprints,out origins);
    }
    public void Apply(byte[] packet) {
        if (packet==null || packet.Length<28) return;
        ArmoniaPreviewPatch.ReadProgram(packet,program);
        ArmoniaPreviewPatch.ReadPatch(packet,fixturePatch);
        bool individualChanged=LiveStagePreview.ReadChangedFixtureRows(packet,fixtureRows);
        frame=packet;ArmoniaPreviewPatch.ReadConductor(packet,conductor);
        if(serial!=packet[5] || anchor != packet[7]*256+packet[8]+packet[9]/256d) {
            serial=packet[5]; anchor=packet[7]*256+packet[8]+packet[9]/256d; stamp=Time.realtimeSinceStartupAsDouble;
        }
        if (individualChanged || (packet[27]&1)!=0 || MotionProgram.PendingSnap(program, programPrevious, fixturePatch, programPreviousPatch)) LateUpdate();
    }
    internal void FitVenue(int venue)
    {
        float deck=PrismVenueMounts.DeckHeight[venue];
        Vector3 lip=Vector3.up*deck;
        var root=pivots[0].parent;
        var markers=root.Find("Aim surfaces");
        for(int i=0;i<pivots.Length;i++)
        {
            origins[i]=lip+PrismVenueMounts.Auxiliary(venue,i);
            pivots[i].localPosition=origins[i];
        }
        foreach(Transform t in root)
        {
            float sign=t.localPosition.x<0?-1:1;
            if(t.name=="Scenic wing reflector")
            {
                Vector3 center=lip+new Vector3(sign*LiveStagePreview.WingX[venue],LiveStagePreview.WingY[venue],LiveStagePreview.WingZ[venue]);
                Vector3 size=new Vector3(LiveStagePreview.WingWidth[venue],LiveStagePreview.WingY[venue]*1.72f,.18f);
                LiveStagePreview.PlaceBox(t,center,size);
                string side=sign<0?"Left wing":"Right wing";
                markers.Find(side+" min").localPosition=center-size*.5f;
                markers.Find(side+" max").localPosition=center+size*.5f;
            }
            else if(t.name=="Downstage carrier" || t.name=="Upstage carrier" || t.name=="Boom spine" || t.name=="Floor pipe")
            {
                // The venue-specific batch already contains these rails and towers.
                t.gameObject.SetActive(false);
            }
        }
        calibrated=primed=false;
    }
    private void LateUpdate(){
        if(frame==null) return;
        double now=Time.realtimeSinceStartupAsDouble;
        int packed=frame[4]>=4 && frame.Length>28 ? frame[28] : 64;
        Draw(frame[10],frame[11],(packed>>3)&7,packed>>6,frame[16],frame[13],frame[14],frame[15],frame[20],frame.Length>29 ? frame[29] : 1,(frame[27]&1)!=0,anchor+(now-stamp)*frame[6]/60d,now,frame[6]);
    }

    public Transform[] pivots;
    public MeshRenderer[] beams, hardware, footprints;
    public Vector3[] origins;
    [System.NonSerialized] public Vector3[] targets = new Vector3[24];
    [System.NonSerialized] public float[] gains = new float[24];
    [System.NonSerialized] public int activeCount, resolvedPattern;
    private int[] fixtureLast=new int[96];
    private float[] fixtureStarted=new float[192];
    private Vector4[] fixtureFrom=new Vector4[96],fixtureShown=new Vector4[96];
    private bool fixtureReady;
    private byte[] fixtureRows=new byte[238];
    private int[] programPrevious = new int[16];
    private int[] programPreviousPatch = new int[7];
    private float[] programLanes = new float[24];
    private Vector4[] programSource = new Vector4[24], programOutput = new Vector4[24];
    private bool programReady;
    private float programChangedAt;
    private MaterialPropertyBlock ink;
    private Color[] primary = {new Color(1,.34f,.045f),new Color(1,.026f,.16f),new Color(.075f,.3f,1),new Color(.43f,.08f,1),new Color(.023f,.86f,.68f),new Color(.76f,.91f,1)};
    private Color[] accent = {new Color(.92f,.74f,.46f),new Color(.065f,.4f,1),new Color(.07f,.91f,1),new Color(.99f,.13f,.53f),new Color(.075f,.28f,1),new Color(.38f,.7f,1)};
    // These local bounds come from the saved, physical deck, ceiling and wing
    // reflectors. Portable installations can move the eight calibration marks.
    public Vector3 deckMin=new Vector3(-8f,0,.5f), deckMax=new Vector3(8f,.8f,8.8f);
    public Vector3 ceilingMin=new Vector3(-12.5f,8.675f,-13.9f), ceilingMax=new Vector3(12.5f,8.925f,9.1f);
    public Vector3 leftWingMin=new Vector3(-7.555f,.98f,7.70f),leftWingMax=new Vector3(-5.565f,6.62f,7.88f);
    public Vector3 rightWingMin=new Vector3(5.565f,.98f,7.70f),rightWingMax=new Vector3(7.555f,6.62f,7.88f);
    [System.NonSerialized] public float phraseOpening;
    private bool calibrated,primed,wasHeld;
    private double lastStamp,lastBeat;
    private int previousMode=-1;
    private int lastPattern,lastFocus,lastPeriod,lastCue,lastOrbit,lastDensity;
    private float[] startGains=new float[24];
    private Color[] startColors=new Color[24],shownColors=new Color[24];
    private float transfer,landingRadius;
    private Vector3[] previousEnds=new Vector3[24];
    internal EnsemblePreviewFrame ensemble;
    private int enTick=-1;
    private float nextTick;

    private void ReadStage()
    {
        Transform guides=pivots[0].parent.Find("Aim surfaces");
        if(guides!=null)
        {
            deckMin=guides.Find("Deck min").localPosition;deckMax=guides.Find("Deck max").localPosition;
            ceilingMin=guides.Find("Ceiling min").localPosition;ceilingMax=guides.Find("Ceiling max").localPosition;
            leftWingMin=guides.Find("Left wing min").localPosition;leftWingMax=guides.Find("Left wing max").localPosition;
            rightWingMin=guides.Find("Right wing min").localPosition;rightWingMax=guides.Find("Right wing max").localPosition;
        }
        calibrated=true;
    }

    private float Gate(float p,float riseStart,float crest,float fallStart,float rest)
    {
        float open=Mathf.SmoothStep(0,1,Mathf.InverseLerp(riseStart,crest,p));
        float close=Mathf.SmoothStep(0,1,Mathf.InverseLerp(fallStart,rest,p));
        return open*(1f-close);
    }

    private Vector3 WingMark(bool left,float u,float v)
    {
        Vector3 low=left?leftWingMin:rightWingMin,high=left?leftWingMax:rightWingMax;
        // Keep the entire optical footprint on metal, including at full width.
        float xMargin=Mathf.Max(.22f,landingRadius+.015f),yMargin=Mathf.Max(.25f,landingRadius+.015f);
        return new Vector3(Mathf.Lerp(low.x+xMargin,high.x-xMargin,u),Mathf.Lerp(low.y+yMargin,high.y-yMargin,v),low.z-.013f);
    }

    private Vector3 FloorMark(int i,float normalizedX,float normalizedZ,int focus)
    {
        if(focus==1 || focus==2)normalizedX=normalizedX*.65f+(focus==1?-.33f:.33f);
        if(focus==3)normalizedX*=1.13f;
        if(focus==4)normalizedZ=normalizedZ*.72f;
        if(focus==5){normalizedX*=.72f;normalizedZ=.14f+normalizedZ*.68f;}
        float edge=Mathf.Max(.45f,landingRadius+.015f);
        float x=Mathf.Lerp(deckMin.x+edge,deckMax.x-edge,Mathf.Clamp01(.5f+normalizedX*.5f));
        float z=Mathf.Lerp(deckMin.z+.47f,deckMax.z-.64f,Mathf.Clamp01(normalizedZ));
        // The ankle-height booms cast across the deck and maintain their
        // full throw even at a wing-focus or narrow end of the fan.
        if(i/6==2)x=origins[i].x<0 ? Mathf.Max(x,origins[i].x+2.05f) : Mathf.Min(x,origins[i].x-2.05f);
        return new Vector3(x,deckMax.y+.013f,z);
    }

    private Vector3 CanopyMark(float x,float z,int focus)
    {
        if(focus==1 || focus==2)x=.65f*x+(focus==1?-.30f:.30f);
        if(focus==3)x*=1.13f;
        float cx=(deckMin.x+deckMax.x)*.5f;
        float half=Mathf.Min((deckMax.x-deckMin.x)*.47f,(ceilingMax.x-ceilingMin.x)*.42f);
        float front=Mathf.Min(deckMin.z-.60f,ceilingMax.z-.5f);
        float rear=Mathf.Lerp(front,ceilingMin.z+.55f,.69f);
        return new Vector3(Mathf.Clamp(cx+x*half,ceilingMin.x+.45f,ceilingMax.x-.45f),ceilingMin.y-.016f,Mathf.Lerp(front,rear,z));
    }
    private int cachedPalette = -1, cachedScheme = -1, cachedMood=-1, cachedSaturation=-1;
    private Color[] bankColors = new Color[24];
    private void Draw(int cue,int focus,int pattern,int density,int palette,int level,int width,int speed,int fog,int turn,bool blackout,double raw,double now,int bpm)
    {
        bool changedRows=FixtureChannelOutput.Tick(fixtureRows,fixturePatch,1,Time.unscaledTime,fixtureLast,fixtureStarted,fixtureFrom,fixtureShown,ref fixtureReady);
        ensemble.Tick();changedRows|=enTick!=ensemble.revision;enTick=ensemble.revision;
        if (pivots == null || pivots.Length != 24 || (!changedRows && !blackout && Time.unscaledTime < nextTick && !MotionProgram.PendingSnap(program, programPrevious, fixturePatch, programPreviousPatch))) return;
        nextTick = Time.unscaledTime + .024f;
        if (ink == null) ink = new MaterialPropertyBlock();
        int layout = pattern;
        if (layout == 0) layout = cue == 5 ? 5 : cue == 4 ? 2 : cue == 3 ? 3 : cue == 1 ? 4 : 1;
        int limit = density == 1 ? 0 : density == 2 ? 12 : density == 3 ? 24 : cue >= 4 ? 24 : cue == 3 ? 12 : cue == 2 ? 0 : 6;
        if (!calibrated) ReadStage();
        bool hold=(frame[4]==5 ? frame[24]&15 : -1)==PrismAperture.HoldShape;
        int orbit=(frame[28]&7);
        bool movingHold=hold && orbit>0 && frame[30]>0;
        int period=2<<Mathf.Clamp(turn,0,3);
        raw=raw%65536d;if(raw<0d)raw+=65536d;
        double elapsed=primed?now-lastStamp:0d;
        float dt=Mathf.Clamp((float)elapsed,0f,.22f);
        double observed=raw-lastBeat;
        if(observed < -32768d)observed+=65536d;
        if(observed > 32768d)observed-=65536d;
        // The score is authoritative. Only a short cut between two looks
        // refers to the outgoing pose. A seek/restart discards that history.
        bool discontinuity=primed && (elapsed>.72d || observed<-.18d || System.Math.Abs(observed-elapsed*bpm/60d)>1.15d);
        bool reset=!primed || discontinuity;
        int mood=ArmoniaPreviewPatch.At(frame,6), saturation=ArmoniaPreviewPatch.At(frame,16);
        bool held=frame.Length>=104 && (conductor[0]&128)!=0;
        bool released=wasHeld && !held;
        wasHeld=held;
        bool take = released || conductor[17]!=previousMode || mood!=cachedMood || saturation!=cachedSaturation || layout!=lastPattern || focus!=lastFocus || period!=lastPeriod || cue!=lastCue ||
            orbit!=lastOrbit || density!=lastDensity || palette!=cachedPalette || (frame[4]>=5?(frame[25]>>5)&3:0)!=cachedScheme;
        previousMode=conductor[17];
        if(reset)transfer=1f;
        else if(take)
        {
            for(int i=0;i<24;i++)
            {
                previousEnds[i]=targets[i];startGains[i]=gains[i];startColors[i]=shownColors[i];
            }
            transfer=0f;
        }
        else transfer=Mathf.Min(1f,transfer+dt*bpm/60f);
        float ease=transfer*transfer*(3f-2f*transfer);
        double pose=ArmoniaPreviewPatch.Pose(frame,raw);
        MotionProgram.TickPatched(program, programPrevious, fixturePatch, programPreviousPatch, 1, programLanes, programSource, programOutput, pose, Time.unscaledTime, ref programReady, ref programChangedAt);
        float beatInPhrase=(float)(pose%16d);
        float body=Gate(beatInPhrase,.75f,5.75f,9.25f,14.75f);
        float finalLift=Gate(beatInPhrase,10f,13f,14.5f,16f);
        float drive=Mathf.Clamp01(speed*.01f);
        if(speed==0 || (hold && !movingHold)){body=.48f;finalLift=0f;}
        phraseOpening=body;
        float cycle=speed==0 || (hold && !movingHold)?.18f:(float)((pose%period)/period);
        float zoom=Mathf.Clamp01(width*.01f);
        float spotSlope=Mathf.Tan(Mathf.Lerp(18f,34f,zoom)*.5f*Mathf.Deg2Rad);
        float washSlope=Mathf.Tan(Mathf.Lerp(32f,52f,zoom)*.5f*Mathf.Deg2Rad);
        // Aim points are independent of zoom. Crop the projected footprint to its receiving panel.
        landingRadius=.50f;
        activeCount=0;resolvedPattern=layout;lastOrbit=orbit;lastDensity=density;
        lastPattern=layout;lastFocus=focus;lastPeriod=period;lastCue=cue;lastStamp=now;lastBeat=raw;
        int scheme = (frame[4]>=5?(frame[25]>>5)&3:0);
        float bloom = (frame[4]>=5?Mathf.Clamp01((frame[12]>>3)*.05f):.45f);
        if (cachedPalette != palette || cachedScheme != scheme || mood!=cachedMood || saturation!=cachedSaturation)
        {
            Color a=primary[Mathf.Clamp(palette,0,5)], b=accent[Mathf.Clamp(palette,0,5)];
            for (int lamp=0; lamp<24; lamp++)
            {
                int bankIndex=lamp/6;
                Color fallback=PrismColors.Gel(palette,scheme,lamp,24,bankIndex%2==0 ? a : b);
                bankColors[lamp]=ArmoniaMix.Gel(mood,saturation,bankIndex%2==1?1:bankIndex==0?0:2,fallback);
            }
            cachedPalette=palette; cachedScheme=scheme;cachedMood=mood;cachedSaturation=saturation;
        }
        for(int i=0;i<24;i++) {
            int bank=i/6,slot=i%6,pair=slot<3?2-slot:slot-3;
            float side=slot<3?-1f:1f;
            float span=(pair+.5f)/3f;
            int rank=((bank+pair*2)%4)*6+pair*2+(slot<3?0:1);
            float lane=Mathf.Repeat(cycle-bank*.0625f-pair*.043f,1f);
            float ph=6.2831853f*lane;
            float travel=Gate(lane,0f,.36f,.56f,.91f);
            float wave=Mathf.Sin(ph),quad=Mathf.Cos(ph);
            float amp=.35f+.65f*drive;
            Vector3 end,normal;
            if(PrismShowMotion.IsSection(cue,orbit) && (layout==1 || layout==3))
            {
                float signedLane = slot * .4f - 1f;
                Vector2 score = PrismShowMotion.SectionFloor(cue,signedLane,bank/3f,turn,frame[30]*.01f,drive,pose);
                end=FloorMark(i,score.x,score.y,focus);normal=Vector3.up;
            }
            else if(movingHold && (layout==1 || layout==3))
            {
                Vector2 score=PrismShowMotion.Floor(orbit,turn,frame[30]*.01f,drive,pose,i,true);
                end=FloorMark(i,score.x,score.y,focus);normal=Vector3.up;
            }
            else if(layout==1)
            {
                // The fan settles at both limits before travelling to the
                // next picture. The front rail answers the upstage rail.
                float fan=.32f+.28f*body+.35f*amp*travel;
                float x=side*(.075f+span*fan+(bank==1?.085f:0f));
                if(bank==2)x=-side*(.19f+span*(.30f+.31f*fan));
                float z=.13f+bank*.148f+.12f*body+.105f*amp*quad;
                end=FloorMark(i,x,z,focus);normal=Vector3.up;
            }
            else if(layout==2)
            {
                // Pairwise gate across actual wing panels. The delayed fold
                // alternates high and low crosses while each stratum stays legible.
                bool left=focus==1 || (focus!=2 && side>0);
                float u=.5f+side*(.10f+.18f*body)+.17f*wave*amp;
                float v=.10f+bank*.177f+.102f*span+(.075f+.14f*body)*(2f*travel-1f)*amp+.05f*finalLift;
                end=WingMark(left,u,v);normal=Vector3.back;
            }
            else if(layout==3)
            {
                float sweep=6.2831853f*(cycle-slot*.078f-bank*.112f);
                float x=side*(.17f+span*.48f)+Mathf.Sin(sweep)*(.10f+.21f*amp)*(.78f+.22f*body);
                if(bank==2)x=-side*.29f-.61f*x;
                float z=.19f+bank*.134f+Mathf.Cos(sweep)*(.112f+.094f*amp)+.078f*body;
                end=FloorMark(i,x,z,focus);normal=Vector3.up;
            }
            else if(layout==4)
            {
                // Ceiling rows are aimed along the audience corridor. They
                // expand on the phrase crest and return to nearly parallel lines.
                float x=side*(.15f+span*(.46f+.19f*body))+.10f*amp*wave;
                float z=.13f+bank*.18f+.115f*amp*quad+.074f*body;
                end=CanopyMark(x,z,focus);normal=Vector3.down;
            }
            else
            {
                // Opposite rotation on each wing; offset groups make the
                // perimeter read as moving crowns instead of vertical bouncing.
                float ring=6.2831853f*cycle*side+pair*.82f+bank*.91f;
                float u=.50f+Mathf.Sin(ring)*(.22f+.24f*body)*amp;
                float v=.46f+.055f*(bank-1.5f)+Mathf.Cos(ring)*(.19f+.18f*body)*amp+.04f*finalLift;
                bool left=focus==1 || (focus!=2 && side<0);
                end=WingMark(left,u,v);normal=Vector3.back;
            }
            end=ConductorOptics.Aim(conductor,origins[i],end,deckMin,deckMax,(slot-2.5f)/2.5f,bank,(float)pose);
            bool customAim=conductor[17]!=0 || conductor[18]!=90 || conductor[19]!=90;
            if(customAim)normal=Vector3.up;
            if(transfer<1 && !reset && !held)
            {
                if(Mathf.Abs(previousEnds[i].y-end.y)<.06f && normal.y>.5f)
                    end=Vector3.Lerp(previousEnds[i],end,ease);
                else end=origins[i]+Vector3.Slerp(previousEnds[i]-origins[i],end-origins[i],ease);
            }
            int ordinal=EnsembleOptics.Ordinal(1,i);
            bool swing=ordinal<34 && conductor[17]!=7 && Mathf.Abs(ensemble.trim[ordinal].z)>.0001f &&
                (programOutput[i].z>0?MotionProgram.HasTravel(program):(conductor[17]>0 || drive>0));
            Vector4 individual=FixtureChannelOutput.Axes(fixtureShown,i);
            bool individualAim=individual.z>0f || individual.w>0f;
            bool programmed=programOutput[i].z>0f || individualAim || swing;
            bool programLanded=false;
            if (programmed)
            {
                end=MotionProgram.Aim(programOutput[i],origins[i],end,deckMin,deckMax,slot*.4f-1f);
                if(swing){
                    Vector3 home=new Vector3(Mathf.Lerp(deckMin.x,deckMax.x,.5f+.18f*(slot*.4f-1f)),deckMax.y+.018f,Mathf.Lerp(deckMin.z,deckMax.z,.44f));
                    if(programOutput[i].z>0f)home=MotionProgram.Aim(new Vector4(program[7]-90,program[8]-90,1,0),origins[i],home,deckMin,deckMax,slot*.4f-1f);
                    end=EnsembleOptics.Swing(end,home,ensemble.trim[ordinal].z,true);
                }
                end=FixtureChannelOutput.Aim(individual,origins[i],end,deckMin,deckMax,slot*.4f-1f);
                end=MotionProgram.Land(origins[i],end,deckMin,deckMax,ceilingMin,ceilingMax,
                    leftWingMin,leftWingMax,rightWingMin,rightWingMax,out normal);
                programLanded=normal.sqrMagnitude>.5f;
                if (!programLanded) normal=Vector3.up;
            }
            targets[i]=end;
            // The dimmer is a fixed trim per truss. Beat and travel control aim only.
            float weight = bank == 0 ? .93f : bank == 1 ? .86f : bank == 2 ? .80f : .90f;
            float target=(!blackout && rank<limit)?level*.01f*weight:0f;
            gains[i]=blackout || reset ? target : transfer<1f ? Mathf.Lerp(startGains[i],target,ease) : target;
            bool isWash=bank==1 || bank==3;
            float gain=ConductorOptics.Gate(conductor,isWash?1:0,now)*gains[i]*ArmoniaPreviewPatch.At(frame,isWash?1:0)*.01f;
            float fixtureLane=Mathf.Clamp((origins[i].x-(deckMin.x+deckMax.x)*.5f)/Mathf.Max(.1f,(deckMax.x-deckMin.x)*.45f),-1,1);
            if(!isWash || conductor[31] < 3) gain*=ConductorOptics.Chase(conductor,(float)raw,fixtureLane);
            if(isWash) {
                if(conductor[31] < 3) gain*=ArmoniaMix.Exchange(raw,ArmoniaPreviewPatch.At(frame,15),false,side>0f);
                gain*=ConductorOptics.WashGroup(conductor,(float)(raw%4096d),conductor[31] < 3 ? side : fixtureLane,slot);
            }
            gain=FixtureChannelOutput.Level(gain,blackout?0f:level*.01f*ArmoniaPreviewPatch.At(frame,0)*.01f*ConductorOptics.Gate(conductor,0,now),fixtureShown[4*i+3]);
            gain=EnsembleOptics.Gain(gain,blackout?0f:level*.01f*ArmoniaPreviewPatch.At(frame,isWash?1:0)*.01f*ConductorOptics.Gate(conductor,isWash?1:0,now),ensemble.attr[ordinal],ensemble.trim[ordinal]);
            bool visible=gain>.008f;
            if(visible) activeCount++;
            var beam=beams[i]; var hit=footprints[i]; var head=hardware[i];
            if(beam.enabled!=visible) beam.enabled=visible;
            hit.enabled=visible && (programmed ? programLanded : (!customAim || Mathf.Abs(end.y-deckMax.y)<.065f) && (hold || transfer>.98f));
            Color destination=ConductorOptics.Tint(conductor,bankColors[i],i,24,(float)raw);
            Color gel=transfer<1f ? Color.Lerp(startColors[i],destination,ease) : destination;
            shownColors[i]=gel;
            gel=FixtureChannelOutput.Tint(gel,fixtureShown[4*i+2]);
            gel=EnsembleOptics.Gel(gel,ensemble.tint[ordinal],ensemble.trim[ordinal]);
            if(visible || !primed || individualAim) {
                Vector3 ray=end-origins[i]; float length=ray.magnitude;
                Vector3 headUp=Vector3.up;
                if(!programmed && conductor[17]==2 && transfer>.999f)
                {
                    Vector3 axle=Quaternion.AngleAxis(conductor[18]-90,Vector3.up)*Vector3.right;
                    headUp=Vector3.Cross(axle,ray);
                }
                if(programmed)headUp=MotionProgram.HeadUp(programOutput[i],origins[i],ray,deckMin,deckMax,slot*.4f-1f,headUp);
                pivots[i].localRotation=Quaternion.LookRotation(ray,headUp);
                bool soft=bank==1 || bank==3;
                float radius=.10f+length*ConductorOptics.Width(conductor,isWash?1:0)*(soft?washSlope:spotSlope);
                if(isWash)radius=.1f+(radius-.1f)*Mathf.Max(.065f,1f+ensemble.trim[ordinal].z);
                float projectionRadius=radius;
                if (normal.z<-.5f) {
                    Vector3 low=end.x<0f?leftWingMin:rightWingMin;
                    Vector3 high=end.x<0f?leftWingMax:rightWingMax;
                    float room=Mathf.Min(Mathf.Min(end.x-low.x,high.x-end.x),Mathf.Min(end.y-low.y,high.y-end.y));
                    projectionRadius=Mathf.Clamp(room-.012f,0f,projectionRadius);
                } else {
                    Vector3 low=normal.y>0f?deckMin:ceilingMin;
                    Vector3 high=normal.y>0f?deckMax:ceilingMax;
                    float room=Mathf.Min(Mathf.Min(end.x-low.x,high.x-end.x),Mathf.Min(end.z-low.z,high.z-end.z));
                    projectionRadius=Mathf.Clamp(room-.012f,0f,projectionRadius);
                }
                beam.transform.localScale=new Vector3(radius,radius,length);
                hit.transform.localPosition=end;
                hit.transform.localRotation=Quaternion.LookRotation(normal,Mathf.Abs(normal.y)>.5f ? Vector3.forward : Vector3.up);
                hit.transform.localScale=new Vector3(projectionRadius*2f,projectionRadius*2f,1f);
                ink.SetVector("_Gobo",new Vector4(ArmoniaPreviewPatch.At(frame,17),.01f*ArmoniaPreviewPatch.At(frame,18),
                    .01f*ArmoniaPreviewPatch.At(frame,19),.01f*ArmoniaPreviewPatch.At(frame,20)));
                ink.SetFloat("_SoftEdge",soft ? 1f : 0f);
                ink.SetFloat("_Bloom",bloom);
                ink.SetColor("_Ink",gel); ink.SetFloat("_Level",gain*(.66f+.17f*fog));
                ConductorOptics.Surface(ink,conductor,isWash?1:0,(float)raw);
                beam.SetPropertyBlock(ink);
                ink.SetFloat("_Level",gain*(soft?.36f:.69f));
                hit.SetPropertyBlock(ink);
            }
            ink.SetColor("_Ink",gel); ink.SetFloat("_Level",gain);
            head.SetPropertyBlock(ink);
        }
        primed=true;
    }
}

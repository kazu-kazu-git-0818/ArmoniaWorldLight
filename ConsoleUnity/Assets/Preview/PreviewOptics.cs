using UnityEngine;

// Same optical profiles and fixed-fan deformation used in the VRChat scene.
public partial class LiveStagePreview
{

    // PL1 supplies a 16-bit beat counter and an 8-bit within-beat phase.
    // Free-run on every rendered frame. A bounded phase correction can vary
    // velocity by 24%, but can never reverse a turn at a delayed packet.
    private int dance, turn;
    private float danceDepth, orbitPhase;
    private bool orbitReady;

    public Transform deckMin, deckMax, ceilingMin, ceilingMax;
    public Vector3[] nativeOrigins = new Vector3[8];
    private Vector3 deckLow, deckHigh, roofLow, roofHigh;
    private bool measured,poseReady;
    private int poseKey=-1;
    private double transitionBeat;
    private Vector3[] displayed=new Vector3[8],previousMarks=new Vector3[8];
    private double steadyBeat,orbitStamp;
    private bool resetPose,wasHeld;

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
        orbitPhase=ClockPhase(steadyBeat/(2<<turn));
        return steadyBeat;
    }
    private void BeginMoverFrame(double beat) {
        if(!measured) {
            deckLow=deckMin!=null?deckMin.localPosition:new Vector3(-8,0,.5f);
            deckHigh=deckMax!=null?deckMax.localPosition:new Vector3(8,.8f,8.8f);
            roofLow=ceilingMin!=null?ceilingMin.localPosition:new Vector3(-12.5f,8.675f,-13.9f);
            roofHigh=ceilingMax!=null?ceilingMax.localPosition:new Vector3(12.5f,8.925f,9.1f);
            measured=true;
        }
        bool held=poseFrame!=null && poseFrame.Length>=104 && (conductor[0]&128)!=0;
        bool released=wasHeld && !held;
        wasHeld=held;
        int key=(((look*6+focus)*5+dance)*5+pattern)*4+turn;
        key=key*8+conductor[17];
        if(held || !poseReady || resetPose)transitionBeat=beat-2d;
        else if(key!=poseKey || released) {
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
        mark=ConductorOptics.Aim(conductor,nativeOrigins[i],mark,deckLow,deckHigh,lane,rear?0:1,(float)(beat%4096d));
        float t = Mathf.Clamp01((float)(beat-transitionBeat));
        if(t<1f && !resetPose) {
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
        if (focus == 3) return new Vector3(-side*WingX[venue],PrismVenueMounts.DeckHeight[venue]+WingY[venue],WingZ[venue]-.105f);
        if (focus == 4) return new Vector3(-side*PrismVenueMounts.Width[venue]*.108f,roofLow.y-.04f,-PrismVenueMounts.Depth[venue]*.4f);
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
        Vector3 receiver=mark,origin=pivot.localPosition;
        mark=ConductorOptics.LaserAim(conductor,origin,mark);
        Vector3 ray=mark-origin;
        bool wall=focus==3,landed=true;
        if(conductor[18]!=90 || conductor[19]!=90)
        {
            Vector3 dir=ray.normalized;
            float cosine=wall?dir.z:dir.y;
            float distance=Mathf.Abs(cosine)<.001f?-1f:(wall?receiver.z-origin.z:receiver.y-origin.y)/cosine;
            landed=distance>.05f && distance<ray.magnitude*3f;
            if(landed)
            {
                mark=origin+dir*distance;ray=mark-origin;
                if(wall)landed=Mathf.Abs(mark.x-receiver.x)<WingWidth[venue]*.48f && Mathf.Abs(mark.y-receiver.y)<WingY[venue]*.8f;
                else if(focus==4)landed=mark.x>roofLow.x && mark.x<roofHigh.x && mark.z>roofLow.z && mark.z<roofHigh.z;
                else landed=mark.x>deckLow.x && mark.x<deckHigh.x && mark.z>deckLow.z && mark.z<deckHigh.z;
            }
        }
        laserContact[i].enabled=landed && !dark && mix[2]>0;
        pivot.localRotation = Quaternion.LookRotation(ray, Vector3.up);
        laserThrow[i] = ray.magnitude;
        Transform contact = laserContact[i].transform;
        contact.localPosition = mark;
        contact.localRotation = wall ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f);
    }

    private float EmitterLevel(int i)
    {
        if(dark)return 0f;
        float full=strength * mix[2] * .01f * ConductorOptics.Gate(conductor,2,Time.realtimeSinceStartupAsDouble);
        return EnsembleOptics.Gain(lasers>0 || conductor[16]>0?full:0f,full,ensemble.attr[114+i],ensemble.trim[114+i]);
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
        float halfWidth, float ink, float spectrum,Vector4 deskRainbow)
    {
        laserLaunch[i].GetPropertyBlock(block);
        block.SetFloat("_Impact", 0f);
        block.SetFloat("_Level",EmitterLevel(i));
        block.SetVector("_EmitterRGB",ensemble.tint[114+i]);block.SetVector("_EmitterTrim",ensemble.trim[114+i]);
        block.SetColor("_Emission",scheme>=2 ? centerGel : gel);
        block.SetVector("_DeskRainbow",deskRainbow);
        laserLaunch[i].SetPropertyBlock(block);
        var receiver = laserContact[i];
        float patchWidth = 2f * halfWidth + .14f;
        receiver.transform.localScale = new Vector3(patchWidth, .13f, 1f);
        receiver.GetPropertyBlock(block);
        block.SetFloat("_Impact", 1f);
        block.SetFloat("_Level",EmitterLevel(i));
        block.SetVector("_EmitterRGB",ensemble.tint[114+i]);block.SetVector("_EmitterTrim",ensemble.trim[114+i]);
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
        block.SetVector("_DeskRainbow",deskRainbow);
        receiver.SetPropertyBlock(block);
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

    private float ClockPhase(double turns)
    {
        double fraction = turns % 1d;
        if (fraction < 0d) fraction += 1d;
        return (float)fraction * 6.2831853f;
    }

    private void AnimateLaserShape(int i, float progress, float cycleIndex, float throwLength, float aperture)
    {
        float open = aperture;
        if (mix[7]==0 && morphology != PrismAperture.HoldShape)
        {
            float wave=PrismAperture.ShapeWave(morphology,progress,i,noise);
            open=Mathf.Lerp(openingMin,openingMax,wave);
        }
        Vector4 individualAperture=ensemble.attr[114+i];
        open=open*(1f-individualAperture.w)+individualAperture.z;
        float x = laserContact[i].transform.localPosition.x;
        float limit = Mathf.Min(3.30f, Mathf.Min(x - deckLow.x, deckHigh.x - x) - .15f);
        if (focus == 3) limit = .86f;
        if (focus == 4) limit = 2.23f;
        float halfWidth=PrismAperture.HalfSpan(open,ConductorOptics.Width(conductor,2)*Mathf.Max(0f,1+ensemble.trim[114+i].z),limit);
        int ribs = conductor[16]>0?conductor[16]:1 << lasers;
        int scheme = state[4] >= 5 ? (state[25] >> 5) & 3 : 0;
        int paletteIndex = palette;
        Color gel = PrismColors.Gel(paletteIndex, scheme, 0, 3, gels[i]);
        Color centerGel = PrismColors.Gel(paletteIndex, scheme, 1, 3, gels[i]);
        Color companion = PrismColors.Gel(paletteIndex, scheme, 2, 3, gels[1-i]);
        float rootHue, saturation, value;
        Color.RGBToHSV(PrismColors.Base(paletteIndex), out rootHue, out saturation, out value);
        if (saturation < .01f) rootHue = 210f/360f;
        if (scheme == 3) centerGel = Color.HSVToRGB(Mathf.Repeat(rootHue + .5f*(ribs-1)/ribs,1f), .88f, 1f);
        gel=ArmoniaMix.Gel(mix[6],mix[16],0,gel);
        centerGel=ArmoniaMix.Gel(mix[6],mix[16],1,centerGel);
        companion=ArmoniaMix.Gel(mix[6],mix[16],2,companion);
        if(mix[6]!=0)scheme=2;
        if(conductor[20]>0)
        {
            gel=ConductorOptics.Tint(conductor,gel,0,3,(float)mixBeat);
            centerGel=ConductorOptics.Tint(conductor,centerGel,1,3,(float)mixBeat);
            companion=ConductorOptics.Tint(conductor,companion,2,3,(float)mixBeat);
            scheme=conductor[20]==1?1:2;
        }
        float ink = scheme == 1 ? 0f : scheme == 2 ? 1f : colourNoise;
        float spectrum = scheme == 3 || (scheme == 0 && morphology == 6) ? 1f : 0f;
        float softness = morphology == 5 || morphology == 11 ? 1f : morphology == 9 ? 0f : .58f;
        var deskRainbow=Vector4.zero;
        if(conductor[20]>0 && conductor[21]==3) {
            Color.RGBToHSV(ConductorOptics.Swatch(conductor,0),out float hue,out float sat,out float level);
            deskRainbow=new Vector4(1,Mathf.Repeat(hue+(float)(mixBeat%16d)/16f,1f),Mathf.Max(.66f,sat),level);
        }
        var sheet = fanSheets[i];
        Vector3 span = Quaternion.Inverse(laserPivots[i].localRotation) * Vector3.right * halfWidth;
        sheet.GetPropertyBlock(block);
        block.SetVector("_HalfSpan", new Vector4(span.x, span.y, span.z, 0f));
        block.SetFloat("_Aperture", halfWidth / throwLength);
        block.SetFloat("_Reach", throwLength);
        block.SetVector("_DeskRainbow",deskRainbow);
        block.SetFloat("_Ribs", ribs);
        block.SetFloat("_Fill", membraneFill);
        block.SetFloat("_Level",EmitterLevel(i));
        block.SetVector("_EmitterRGB",ensemble.tint[114+i]);block.SetVector("_EmitterTrim",ensemble.trim[114+i]);
        block.SetFloat("_Soft", softness);
        block.SetFloat("_ColorMix", ink);
        block.SetFloat("_Spectrum", spectrum);
        block.SetColor("_Emission", gel);
        block.SetColor("_TintB", companion);
        block.SetColor("_CenterGel", centerGel);
        block.SetFloat("_Scheme", scheme);
        block.SetFloat("_RootHue", rootHue);
        block.SetFloat("_GrainKind",mix[13]!=0?mix[13]:(ConductorOptics.Noise(conductor,2)>0?1:0));
        block.SetFloat("_GrainDepth",1f-(1f-mix[14]*.01f)*(1f-ConductorOptics.Noise(conductor,2)));
        block.SetFloat("_GrainBeat",(float)(mixBeat%256d));
        ConductorOptics.Surface(block,conductor,2,(float)mixBeat);
        ConductorOptics.ShaderPalette(block,conductor,(float)mixBeat);
        sheet.SetPropertyBlock(block);
        LightLaserPorts(i, gel, centerGel, companion, scheme, rootHue, ribs, halfWidth, ink, spectrum,deskRainbow);
    }

}

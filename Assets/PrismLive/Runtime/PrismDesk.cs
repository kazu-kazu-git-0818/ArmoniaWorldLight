using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class PrismDesk : UdonSharpBehaviour
{
    [System.NonSerialized] public Vector4[] ensembleTint=new Vector4[116],ensembleAttr=new Vector4[116],ensembleTrim=new Vector4[116];
    [System.NonSerialized] public int ensembleOpticRevision;
    private Vector4[] ensembleFrom=new Vector4[348],ensembleTo=new Vector4[348];
    private float[] ensembleBegan=new float[348],ensembleSeconds=new float[348];
    private int[] ensembleActive=new int[348];
    private int ensembleRunning,ensembleRead=-1,ensembleSampleFrame=-1;
    public void _SampleEnsembleOptics()
    {
        bool changed=ensembleRead!=ensembleRevision;
        if(!changed && (ensembleRunning==0 || ensembleSampleFrame==Time.frameCount))return;
        float now=Time.unscaledTime;
        if(ensembleRunning>0)ensembleRunning=EnsembleOptics.Advance(now,ensembleTint,ensembleAttr,ensembleTrim,ensembleFrom,ensembleTo,ensembleBegan,ensembleSeconds,ensembleActive,ensembleRunning);
        if(changed){
            ensembleRunning=EnsembleOptics.Prepare(outEnsembleRows,outPatch[6]*.1f,now,ensembleRead>=0,ensembleTint,ensembleAttr,ensembleTrim,ensembleFrom,ensembleTo,ensembleBegan,ensembleSeconds,ensembleActive);
            ensembleRead=ensembleRevision;
        }
        ensembleSampleFrame=Time.frameCount;ensembleOpticRevision++;
    }



    [UdonSynced] public byte[] ensembleRows=new byte[EnsembleChannels.Length];
    [System.NonSerialized] public byte[] outEnsembleRows=new byte[EnsembleChannels.Length];
    [System.NonSerialized] public byte[] requestEnsembleRows=new byte[EnsembleChannels.Length];
    [System.NonSerialized] public byte[] videoEnsembleRows=new byte[EnsembleChannels.Length];
    [System.NonSerialized] public int ensembleRevision;
    private byte[] receivedEnsemble=new byte[EnsembleChannels.Length],noEnsemble=new byte[EnsembleChannels.Length];
    [SerializeField,UdonSynced] private byte[] ensembleSlots=new byte[8*EnsembleChannels.Length];
    private bool SameEnsemble(byte[] left,byte[] right,int start)
    {
        for(int i=0;i<EnsembleChannels.Length;i++)if(left[i]!=right[start+i])return false;
        return true;
    }
    [UdonSynced] public byte[] fixtureRows=new byte[238];
    [System.NonSerialized] public byte[] outFixtureRows=new byte[238];
    [System.NonSerialized] public byte[] requestFixtureRows=new byte[238];
    [System.NonSerialized] public byte[] videoFixtureRows=new byte[238];
    [System.NonSerialized] public int requestFixtureFade=-1;
    [System.NonSerialized] public int fixtureRevision;
    private byte[] receivedFixtureRows=new byte[238];
    [SerializeField,UdonSynced] private byte[] fixtureSlots=new byte[1904];
    private byte[] noFixtureRows=new byte[238];

    private bool ValidFixtureRows(byte[] row)
    {
        if(row==null || row.Length!=238)return false;
        for(int i=0;i<238;i+=7)
            if(row[i]>15 || row[i+1]>180 || row[i+2]>180 || row[i+6]>100)return false;
        return true;
    }
    private bool SameRows(byte[] a,byte[] b,int offset)
    {
        for(int i=0;i<238;i++)if(a[i]!=b[i+offset])return false;
        return true;
    }
    public void _ApplyFixtureRows(){ApplyEditedRows(false);}
    public void _ApplyEnsembleRows(){ApplyEditedRows(true);}
    private void ApplyEditedRows(bool includeEnsemble)
    {
        int fade=requestFixtureFade;requestFixtureFade=-1;
        if((includeEnsemble && !EnsembleChannels.Valid(requestEnsembleRows)) || fade < -1 || fade>100 || !ValidFixtureRows(requestFixtureRows) || !ManualAvailable() || !LocalEdit())return;
        System.Array.Copy(requestFixtureRows,fixtureRows,238);
        if(includeEnsemble)System.Array.Copy(requestEnsembleRows,ensembleRows,EnsembleChannels.Length);
        if(fade>=0)patch[6]=fade;
        Commit();
    }

    [UdonSynced] public int[] patch={255,255,255,255,3,0,3};
    [System.NonSerialized] public int[] outPatch={255,255,255,255,3,0,3};
    [System.NonSerialized] public int[] requestPatch={255,255,255,255,3,0,3};
    [System.NonSerialized] public int[] videoPatch={255,255,255,255,3,0,3};
    private int[] receivedPatch={255,255,255,255,3,0,3};
    [SerializeField,UdonSynced] private int patchSlotMask;
    [SerializeField,UdonSynced] private int[] patchSlots=new int[56];

    [UdonSynced] public int[] program = {0,0,0,1,1,1,1,90,90,35,16,4,4,0,64,128};
    [System.NonSerialized] public int[] outProgram = {0,0,0,1,1,1,1,90,90,35,16,4,4,0,64,128};
    [System.NonSerialized] public int[] videoProgram = {0,0,0,1,1,1,1,90,90,35,16,4,4,0,64,128};
    private int[] receivedProgram = {0,0,0,1,1,1,1,90,90,35,16,4,4,0,64,128};
    [System.NonSerialized] public int[] requestProgram = {0,0,0,1,1,1,1,90,90,35,16,4,4,0,64,128};
    [System.NonSerialized] public int requestProgramChannel, requestProgramValue, requestProgramSlot;
    [SerializeField, UdonSynced] private int programSlotMask;
    [SerializeField, UdonSynced] private int[] programSlots = new int[128];

    public void _SetProgram()
    {
        int i=requestProgramChannel;
        if(i<0 || i>=ProgrammerChannels.Count || !LocalEdit())return;
        program[i]=ProgrammerChannels.Clamp(i,requestProgramValue);
        Commit();
    }

    public void _ApplyFixtureCue(){ApplyCue(true,true);}
    public void _ApplyProgram(){ApplyCue(false,false);}
    public void _ApplyMotionCue(){ApplyCue(true,false);}
    private void ApplyCue(bool usePatch,bool useRows)
    {
        if(useRows && (!ManualAvailable() || !ValidFixtureRows(requestFixtureRows)))return;
        if(usePatch && !ProgrammerChannels.ValidPatch(requestPatch))return;
        if(requestProgram==null || requestProgram.Length!=ProgrammerChannels.Count)return;
        for(int i=0;i<ProgrammerChannels.Count;i++)
            if(requestProgram[i]!=ProgrammerChannels.Clamp(i,requestProgram[i]))return;
        if(!LocalEdit())return;
        if(useRows)System.Array.Copy(requestFixtureRows,fixtureRows,238);
        for(int i=0;i<ProgrammerChannels.Count;i++)program[i]=requestProgram[i];
        for(int i=0;i<ProgrammerChannels.PatchCount;i++)patch[i]=usePatch?requestPatch[i]:ProgrammerChannels.PatchDefault(i);
        Commit();
    }

    public bool HasProgramSlot(int slot)
    {
        return slot>=0 && slot<8 && (programSlotMask & (1<<slot))!=0;
    }
    public bool MotionSlotIsOnAir(int slot)
    {
        if(!HasProgramSlot(slot))return false;
        for(int i=0;i<16;i++)if(outProgram[i]!=programSlots[slot*16+i])return false;
        bool savedPatch=(patchSlotMask&(1<<slot))!=0;
        for(int i=0;i<7;i++)if(outPatch[i]!=(savedPatch?patchSlots[slot*7+i]:ProgrammerChannels.PatchDefault(i)))return false;
        if(!SameEnsemble(outEnsembleRows,ensembleSlots!=null && ensembleSlots.Length==8*EnsembleChannels.Length?ensembleSlots:noEnsemble,ensembleSlots!=null && ensembleSlots.Length==8*EnsembleChannels.Length?slot*EnsembleChannels.Length:0))return false;
        if(fixtureSlots!=null && fixtureSlots.Length==1904)return SameRows(outFixtureRows,fixtureSlots,slot*238);
        return SameRows(outFixtureRows,noFixtureRows,0);
    }
    public void _StoreProgramSlot(){StoreMotion(false,false,false);}
    public void _StoreMotionDraft(){StoreMotion(true,false,false);}
    public void _StoreFixtureDraft(){StoreMotion(true,true,false);}
    public void _StoreEnsembleDraft(){StoreMotion(true,true,true);}
    private void StoreMotion(bool blind,bool fixtureDraft,bool ensembleDraft)
    {
        int slot=requestProgramSlot;
        if(slot<0 || slot>=8)return;
        int[] positions=blind?requestProgram:outProgram;
        int[] addresses=blind?requestPatch:outPatch;
        byte[] rows=fixtureDraft?requestFixtureRows:outFixtureRows;
        byte[] ensemble=ensembleDraft?requestEnsembleRows:outEnsembleRows;
        if(!EnsembleChannels.Valid(ensemble))return;
        if(!ValidFixtureRows(rows) || (blind && !ManualAvailable()))return;
        if(positions==null || positions.Length!=ProgrammerChannels.Count || !ProgrammerChannels.ValidPatch(addresses))return;
        for(int i=0;i<ProgrammerChannels.Count;i++)
            if(positions[i]!=ProgrammerChannels.Clamp(i,positions[i]))return;
        if(!TakeControl())return;
        // Recording the draft never commits it to the on-air fields.
        for(int i=0;i<ProgrammerChannels.Count;i++)programSlots[slot*ProgrammerChannels.Count+i]=positions[i];
        for(int i=0;i<ProgrammerChannels.PatchCount;i++)patchSlots[slot*ProgrammerChannels.PatchCount+i]=addresses[i];
        if(fixtureSlots==null || fixtureSlots.Length!=1904)fixtureSlots=new byte[1904];
        System.Array.Copy(rows,0,fixtureSlots,slot*238,238);
        if(ensembleSlots==null || ensembleSlots.Length!=8*EnsembleChannels.Length)ensembleSlots=new byte[8*EnsembleChannels.Length];
        System.Array.Copy(ensemble,0,ensembleSlots,slot*EnsembleChannels.Length,EnsembleChannels.Length);
        patchSlotMask |= 1<<slot;
        programSlotMask |= 1<<slot;
        Commit();
    }
    public void _RecallProgramSlot()
    {
        int slot=requestProgramSlot;
        if(!HasProgramSlot(slot) || !LocalEdit())return;
        for(int i=0;i<ProgrammerChannels.Count;i++)program[i]=programSlots[slot*ProgrammerChannels.Count+i];
        if(fixtureSlots==null || fixtureSlots.Length!=1904)fixtureSlots=new byte[1904];
        System.Array.Copy(fixtureSlots,slot*238,fixtureRows,0,238);
        if(ensembleSlots==null || ensembleSlots.Length!=8*EnsembleChannels.Length)ensembleSlots=new byte[8*EnsembleChannels.Length];
        System.Array.Copy(ensembleSlots,slot*EnsembleChannels.Length,ensembleRows,0,EnsembleChannels.Length);
        bool stored=(patchSlotMask & (1<<slot))!=0;
        for(int i=0;i<ProgrammerChannels.PatchCount;i++)patch[i]=stored?patchSlots[slot*ProgrammerChannels.PatchCount+i]:ProgrammerChannels.PatchDefault(i);
        Commit();
    }

    private void SelectProgram(bool stream)
    {
        if(program==null || program.Length!=ProgrammerChannels.Count)program=ProgrammerChannels.Defaults();
        if(patch==null || patch.Length!=ProgrammerChannels.PatchCount)patch=ProgrammerChannels.PatchDefaults();
        if(fixtureRows==null || fixtureRows.Length!=238)fixtureRows=new byte[238];
        if(ensembleRows==null || ensembleRows.Length!=EnsembleChannels.Length)ensembleRows=new byte[EnsembleChannels.Length];
        byte[] en=stream?receivedEnsemble:ensembleRows;
        if(!SameEnsemble(outEnsembleRows,en,0)){System.Array.Copy(en,outEnsembleRows,EnsembleChannels.Length);ensembleRevision++;}
        byte[] rows=stream?receivedFixtureRows:fixtureRows;
        if(!SameRows(outFixtureRows,rows,0))
        {
            System.Array.Copy(rows,outFixtureRows,238);
            fixtureRevision++;
        }
        int[] address=stream?receivedPatch:patch;
        for(int i=0;i<ProgrammerChannels.PatchCount;i++)outPatch[i]=address[i];
        int[] src=stream?receivedProgram:program;
        for(int i=0;i<ProgrammerChannels.Count;i++)outProgram[i]=ProgrammerChannels.Clamp(i,src[i]);
    }

    [UdonSynced] public int[] conductor = {127,0, 0,0,0,0,0,0,0, 50,50,50,50,50,50,50, 0,0,90,90,0,0, 80,220,210,228,80,147,255,180,75, 0};
    [System.NonSerialized] public int[] outConductor = {127,0, 0,0,0,0,0,0,0, 50,50,50,50,50,50,50, 0,0,90,90,0,0, 80,220,210,228,80,147,255,180,75, 0};
    [System.NonSerialized] public int[] videoConductor = {127,0, 0,0,0,0,0,0,0, 50,50,50,50,50,50,50, 0,0,90,90,0,0, 80,220,210,228,80,147,255,180,75, 0};
    private int[] receivedConductor = {127,0, 0,0,0,0,0,0,0, 50,50,50,50,50,50,50, 0,0,90,90,0,0, 80,220,210,228,80,147,255,180,75, 0};
    [System.NonSerialized] public int requestConductorChannel, requestConductorValue, requestColorSlot;
    [System.NonSerialized] public Color requestColor;
    [System.NonSerialized] public int draftBpm = 128;
    private int observedBpm = -1;

    // In HOLD this is an absolute beat; in RUN it is the additive pose offset.
    // Sync it with the bit so late joiners inherit the operator's exact head pose.
    [SerializeField, UdonSynced] private double manualPoseClock;
    [System.NonSerialized] public double videoPoseClock;

    public double PoseBeat(double score)
    {
        double value=IsStreamDriving() ? videoPoseClock : manualPoseClock;
        return (outConductor[0]&128)!=0 ? value : score+value;
    }

    public void _MotionHold()
    {
        requestConductorChannel=0;
        requestConductorValue=outConductor[0]^128;
        _SetConductor();
    }

    public void _SetConductor()
    {
        int channel = requestConductorChannel;
        if (channel < 0 || channel >= ConductorChannels.Count || !ManualAvailable() || !TakeControl()) return;
        int next=ConductorChannels.Limit(channel, requestConductorValue);
        if(channel==0 && ((next^conductor[0])&128)!=0)
        {
            double now=manualBeatBase+(Networking.GetServerTimeInSeconds()-manualBeatStamp)*bpm/60d;
            manualPoseClock=(next&128)!=0 ? now+manualPoseClock : manualPoseClock-now;
        }
        if(channel==17)program[0]=0;
        conductor[channel] = next;
        Commit();
    }

    [System.NonSerialized] public int requestPalette;
    public void _RecallPalette()
    {
        if(requestPalette<0 || requestPalette>=ShowPalettes.Count || !ManualAvailable() || !TakeControl())return;
        ShowPalettes.Apply(conductor,requestPalette);
        Commit();
    }

    public void _SetConductorColor()
    {
        if (requestColorSlot < 0 || requestColorSlot > 2 || !ManualAvailable() || !TakeControl()) return;
        int channel = 22 + requestColorSlot * 3;
        conductor[channel] = Mathf.RoundToInt(Mathf.Clamp01(requestColor.r) * 255f);
        conductor[channel + 1] = Mathf.RoundToInt(Mathf.Clamp01(requestColor.g) * 255f);
        conductor[channel + 2] = Mathf.RoundToInt(Mathf.Clamp01(requestColor.b) * 255f);
        Commit();
    }

    private void SelectConductor(bool stream)
    {
        if (conductor == null || conductor.Length != ConductorChannels.Count)
            conductor = ConductorChannels.Defaults();
        int[] source = stream ? receivedConductor : conductor;
        for (int i = 0; i < ConductorChannels.Count; i++) outConductor[i] = ConductorChannels.Limit(i, source[i]);
        // A remote tempo commit updates idle drafts. Retain an operator's pending number.
        if (observedBpm < 0 || draftBpm == observedBpm) draftBpm = bpm;
        observedBpm = bpm;
    }

    [UdonSynced] public int[] mixSettings = {100,100,100,100,100,100,0,1,60,12,0,12,0,0,0,0,100,0,70,35,55,100};
    [System.NonSerialized] public int[] outMix = {100,100,100,100,100,100,0,1,60,12,0,12,0,0,0,0,100,0,70,35,55,100};
    [System.NonSerialized] public int[] videoMix = {100,100,100,100,100,100,0,0,60,8,8,12,4,0,0,0,100,0,70,35,55,100};
    private int[] receivedMix = {100,100,100,100,100,100,0,0,60,8,8,12,4,0,0,0,100,0,70,35,55,100};
    private string[] mixNames = {"ムービング", "ウォッシュ", "レーザー", "LEDバー", "ブラインダー", "出演者スポット", "配色", "レーザー開閉", "固定開度", "開く時間", "開いて待つ", "閉じる時間", "閉じて待つ", "膜ノイズ", "ノイズ量", "ウォッシュとブラインダー", "彩度", "床のゴボ", "ゴボの濃さ", "芯の太さ", "芯の強さ", "アバターの受光"};
    private string[] mixModes = {"キューの形", "開く・待つ・閉じる", "開度を固定"};
    private string[] textures = {"なし","霧","縞","波紋","乱流"};
    private string[] exchanges = {"常灯","4拍交代","2拍交代","1拍交代","左右交代"};
    [System.NonSerialized] public int requestMixChannel, requestMixValue;
    public Text mixStatus;
    public Text[] mixLevels;
    public GameObject mixSurface;
    public Image mixTab;
    public Light[] avatarSources, avatarCopies;
    public Light avatarFill;
    public Text avatarMixText;

    public void _AvatarLightLess() { requestMixChannel=21;requestMixValue=outMix[21]-10;_SetMix(); }
    public void _AvatarLightMore() { requestMixChannel=21;requestMixValue=outMix[21]+10;_SetMix(); }

    // Separate lamps share the physical keys' mounts but affect only the avatar rendering layers.
    private void LateUpdate()
    {
        float trim=outBlackout ? 0f : outMix[21]*.01f;
        if (avatarSources!=null && avatarCopies!=null) {
            int count=Mathf.Min(avatarSources.Length,avatarCopies.Length);
            for(int i=0;i<count;i++) {
                Light source=avatarSources[i],copy=avatarCopies[i];
                if (!source || !copy) continue;
                bool on=trim>0f && source.isActiveAndEnabled && source.intensity>0f;
                if (copy.enabled!=on) copy.enabled=on;
                if (!on) continue;
                copy.color=source.color;
                copy.spotAngle=source.spotAngle;
                copy.range=source.range;
                copy.intensity=source.intensity*trim;
            }
        }
        if (avatarFill) {
            float fill=trim*outLevel*.01f*.62f*ConductorChannels.Gate(outConductor,6,Networking.GetServerTimeInSeconds());
            avatarFill.enabled=fill>.0001f;
            avatarFill.intensity=fill;
        }
    }

    private bool mixOpen;
    public void _MixTab() { mixOpen = true; influenceOpen = false; DisplayTab(); }
    private void MixFamily(int family, int delta)
    {
        requestMixChannel=family; requestMixValue=outMix[family]+delta; _SetMix();
    }
    public void _MixLevel0Less() { MixFamily(0, -10); }
    public void _MixLevel0More() { MixFamily(0, 10); }
    public void _MixLevel1Less() { MixFamily(1, -10); }
    public void _MixLevel1More() { MixFamily(1, 10); }
    public void _MixLevel2Less() { MixFamily(2, -10); }
    public void _MixLevel2More() { MixFamily(2, 10); }
    public void _MixLevel3Less() { MixFamily(3, -10); }
    public void _MixLevel3More() { MixFamily(3, 10); }
    public void _MixLevel4Less() { MixFamily(4, -10); }
    public void _MixLevel4More() { MixFamily(4, 10); }
    public void _MixLevel5Less() { MixFamily(5, -10); }
    public void _MixLevel5More() { MixFamily(5, 10); }

    private int mixChannel;

    private void DisplayMix()
    {
        if (mixLevels != null && mixLevels.Length == 6)
            for (int i=0;i<6;i++) if (mixLevels[i] != null) mixLevels[i].text = outMix[i] + "%";
        if (avatarMixText) avatarMixText.text=outMix[21]+"%";
        if (!mixStatus) return;
        int value = outMix[mixChannel];
        string units = value + "%";
        if (mixChannel == 6) units = ArmoniaMix.MoodName(value);
        if (mixChannel == 7) units = mixModes[value];
        if (mixChannel >= 9 && mixChannel <= 12) units = (value * .25f).ToString("0.##") + " 拍";
        if (mixChannel == 13) units = textures[value];
        if (mixChannel == 15) units = exchanges[value];
        if (mixChannel == 17) units = ArmoniaMix.GoboName(value);
        mixStatus.text = (IsStreamDriving() ? "配信卓　" : "会場卓　") + mixNames[mixChannel] + "　" + units +
            "\nビーム " + outMix[0] + "　ウォッシュ " + outMix[1] + "　レーザー " + outMix[2] +
            "\nバー " + outMix[3] + "　ブラインダー " + outMix[4] + "　スポット " + outMix[5];
    }

    public void _MixPrev() { mixChannel = (mixChannel + ArmoniaMix.Channels - 1) % ArmoniaMix.Channels; DisplayMix(); }
    public void _MixNext() { mixChannel = (mixChannel + 1) % ArmoniaMix.Channels; DisplayMix(); }
    public void _MixDown() { NudgeMix(-1, false); }
    public void _MixUp() { NudgeMix(1, false); }
    public void _MixFineDown() { NudgeMix(-1, true); }
    public void _MixFineUp() { NudgeMix(1, true); }
    private void NudgeMix(int step, bool fine)
    {
        int amount = fine || mixChannel == 6 || mixChannel == 7 || mixChannel == 13 || mixChannel == 15 || mixChannel == 17 ? 1 :
                     mixChannel >= 9 && mixChannel <= 12 ? 4 : 10;
        requestMixChannel = mixChannel;
        requestMixValue = ArmoniaMix.Limit(mixChannel, outMix[mixChannel] + amount * step);
        _SetMix();
    }

    public void _SetMasterLevel()
    {
        if (ManualAvailable()) Edit(LevelControl, Mathf.Clamp(requestMixValue, 0, 100));
    }

    public void _SetMix()
    {
        int channel = requestMixChannel;
        if (channel < 0 || channel >= ArmoniaMix.Channels || !ManualAvailable() || !TakeControl()) return;
        mixSettings[channel] = ArmoniaMix.Limit(channel, requestMixValue);
        Commit();
    }

    private void SelectMix(bool stream)
    {
        if (mixSettings == null || mixSettings.Length != ArmoniaMix.Channels)
            {
            int[] old = mixSettings;
            mixSettings = new int[]{100,100,100,100,100,100,0,1,60,12,0,12,0,0,0,0,100,0,70,35,55,100};
            if (old != null)
                for(int i=0;i<Mathf.Min(old.Length,ArmoniaMix.Channels);i++)
                    mixSettings[i]=ArmoniaMix.Limit(i,old[i]);
        }
        int[] source = stream ? receivedMix : mixSettings;
        for(int i=0;i<ArmoniaMix.Channels;i++) outMix[i] = ArmoniaMix.Limit(i, source[i]);
        DisplayMix();
    }

    [UdonSynced] public bool tourRunning;
    [UdonSynced] private double tourBeatOffset;
    [SerializeField, UdonSynced] private int customDivision=2, customColorNoise=0;
    public Text tourStatus;
    private int[] sectionBeats = {0,8,16,24,40,48};
    // Rows follow show order. Columns are PL channel 10..26, then 28..30.
    private int[] tourLooks = {
        0,0,0,60,46,20,0,1,0,0,1,12,47,28,0,2,10,1,3,45,
        1,3,0,55,63,30,4,2,0,1,1,20,62,35,3,1,24,3,2,58,
        3,3,0,72,65,65,3,3,0,1,2,22,82,49,0,2,40,1,2,75,
        4,3,0,86,84,90,1,4,0,2,2,22,88,64,8,3,52,2,1,90,
        2,0,0,42,42,10,2,1,1,0,1,12,50,65,0,3,14,0,3,0,
        5,4,0,100,94,72,0,4,2,1,2,27,96,73,11,3,48,4,1,95
    };
    private int lastTourSection=-1, lastTourCounter=-1;
    private bool tourFading;
    private float nextTourTick;
    private double TourBeat() {return tourBeatOffset+manualBeatBase+(Networking.GetServerTimeInSeconds()-manualBeatStamp)*bpm/60d;}
    private int SectionAt(double beat) {
        for(int i=5;i>0;i--) if(beat>=sectionBeats[i])return i;
        return 0;
    }
    private int Faded(int index,float progress) {
        return progress>=1f ? tourLooks[index] : Mathf.RoundToInt(Mathf.Lerp(tourLooks[index-20],tourLooks[index],progress));
    }
    private void ReadScore(double beat) {
        int section=SectionAt(beat);
        int at=section*20;
        float f=section==0 ? 1f : Mathf.SmoothStep(0,1,(float)(beat-sectionBeats[section]));
        outCue=tourLooks[at];outTarget=tourLooks[at+1];outMotion=tourLooks[at+2];
        outLevel=Faded(at+3,f);outWidth=Faded(at+4,f);outSpeed=tourLooks[at+5];
        outPalette=tourLooks[at+6];outLaser=tourLooks[at+7];outBall=tourLooks[at+8];
        outNoise=tourLooks[at+9];outFog=tourLooks[at+10];outMin=Faded(at+11,f);
        outMax=Faded(at+12,f);outFill=Faded(at+13,f);outShape=tourLooks[at+14];
        outDivision=tourLooks[at+15];outColorNoise=Faded(at+16,f);
        outDance=tourLooks[at+17];outTurn=tourLooks[at+18];outDepth=Faded(at+19,f);
        lastTourSection=section;tourFading=f<1f;
    }
    private void Update() {
        if ((scenicFading || (outConductor[1] & 64) != 0 || ConductorOptics.PaletteMoves(outConductor)) && Time.unscaledTime >= nextScenicTick) DrawScenic();
        if(outFlash>0 && !FlashActive()) RefreshPanel();
        if(!tourRunning || externalMode || Time.unscaledTime<nextTourTick)return;
        nextTourTick=Time.unscaledTime+.025f;
        double beat=TourBeat();
        if(beat>=64d && Networking.IsOwner(gameObject)){
            CaptureManual();Commit();return;
        }
        if(lastTourSection!=SectionAt(beat) || tourFading) RefreshPanel();
        else if((int)beat!=lastTourCounter) RefreshTourStatus();
    }
    private void RefreshTourStatus() {
        if(tourStatus==null)return;
        if(!tourRunning || externalMode) {
            tourStatus.text=IsStreamDriving() ? "配信卓で操作中" : "会場卓　手動";lastTourCounter=-1;return;
        }
        lastTourCounter=Mathf.Clamp((int)TourBeat(),0,63);
        tourStatus.text="本番　"+(lastTourCounter/4+1)+" / 16 小節　"+(lastTourCounter%4+1)+"拍";
    }
    public void _TourStart() {
        if(!TakeControl())return;
        if(IsStreamDriving()){bpm=outBpm;manualSpotFlags=outSpotFlags;}
        program[0]=0;
        externalMode=false;blackout=false;manualFx=0;manualArenaPattern=0;manualArenaDensity=0;
        manualBarMode=0;manualFlashArmed=false;
        performerId=-1;
        manualBeatBase=0d;manualBeatStamp=Networking.GetServerTimeInSeconds();
        tourBeatOffset=0d;tourRunning=true;lastTourSection=-1;nextTourTick=0;Commit();
        Debug.Log("[PrismTour] local score start cue "+outCue+" beat 0 BPM "+bpm);
    }
    // Snapshot the current output and its clock so the first manual frame agrees
    // with the last automatic frame, including an interrupted one-beat fade.
    private void CaptureManual() {
        SelectOutput();
        if(IsStreamDriving())manualPoseClock=videoPoseClock;
        manualBeatBase=beatBase;manualBeatStamp=beatStamp;bpm=outBpm;
        cue=outCue;target=outTarget;motion=outMotion;level=outLevel;width=outWidth;speed=outSpeed;
        palette=outPalette;laser=outLaser;ball=outBall;noise=outNoise;fog=outFog;
        customLow=outMin;customHigh=rawMax;customFill=rawFill;customShape=outShape;
        customDivision=outDivision;customColorNoise=outColorNoise;
        dance=outDance;turn=outTurn;depth=rawDepth;
        manualArenaPattern=outArenaPattern;manualArenaDensity=outArenaDensity;
        manualColorScheme=outColorScheme;manualBarMode=outBarMode;manualBloom=rawBloom;
        if(IsStreamDriving()) {
            manualFlashArmed=false;
            // Received channels already include the external operator's response mix.
            motionInfluence=100;apertureInfluence=100;membraneInfluence=100;haloInfluence=100;
        }
        for (int i=0;i<ArmoniaMix.Channels;i++) mixSettings[i]=outMix[i];
        System.Array.Copy(outFixtureRows,fixtureRows,238);
        System.Array.Copy(outEnsembleRows,ensembleRows,EnsembleChannels.Length);
        for (int i=0;i<ProgrammerChannels.PatchCount;i++) patch[i]=outPatch[i];
        for (int i=0;i<ProgrammerChannels.Count;i++) program[i]=outProgram[i];
        for (int i=0;i<ConductorChannels.Count;i++) conductor[i]=outConductor[i];
        manualSpotFlags=outSpotFlags;manualFx=outFx;blackout=outBlackout;
        tourRunning=false;externalMode=false;
    }
    public void _TourTakeover() {
        if(!TakeControl())return;
        if(tourRunning || (IsStreamDriving()))CaptureManual();
        externalMode=false;Commit();
        Debug.Log("[PrismTour] manual takeover cue "+outCue+" beat "+TourBeat());
    }

    [UdonSynced] public int manualSpotFlags = 132;
    [UdonSynced] public int manualFx;
    [System.NonSerialized] public int outSpotFlags, outFx;
    [UdonSynced] public int manualArenaPattern=1,manualArenaDensity=3;
    [System.NonSerialized] public int outArenaPattern,outArenaDensity;
    [UdonSynced] public int manualBarMode,manualColorScheme=1;
    [UdonSynced] public int manualBloom=50;
    [UdonSynced] private bool manualFlashArmed;
    [UdonSynced] private double manualFlashStart;
    [System.NonSerialized] public int outBarMode,outFlash,outBloom,outColorScheme;
    public Image[] barKeys,bloomKeys,schemeKeys;
    public GameObject castSurface,ribbonSurface;
    public Image castTab,ribbonTab,flashKey;
    public Image[] stageLookKeys;
    // Each row is baked from a distributable Studio .prismlook.json during generation.
    // These values are immutable during a live session, including on late joiners.
    [HideInInspector] public int[] stageLooks;
    public const int StageLookColumns = 20;
    private int StoredStageColumns() {
        if (stageLooks == null) return 0;
        if (stageLooks.Length == 45) return 15;
        return stageLooks.Length == 3 * StageLookColumns ? StageLookColumns : 0;
    }
    [UdonSynced] public int motionInfluence=100, apertureInfluence=100, membraneInfluence=100, haloInfluence=100;
    [System.NonSerialized] public int rawDepth,rawMax,rawFill,rawBloom;
    [HideInInspector] public int[] stageInfluences;
    public GameObject influenceSurface;
    public Image influenceTab;
    public Text[] influenceValues;
    public Text influenceStep;
    private bool influenceOpen, fineInfluence;
    private bool ribbonOpen;

    private int Trimmed(int value,int percent) {return (value*Mathf.Clamp(percent,0,100)+50)/100;}
    private void RememberOptics() {
        rawDepth=outDepth;rawMax=outMax;rawFill=outFill;rawBloom=outBloom;
    }
    private void MixOptics() {
        RememberOptics();
        outDepth=Trimmed(rawDepth,motionInfluence);
        outMax=outMin+Trimmed(rawMax-outMin,apertureInfluence);
        outFill=Trimmed(rawFill,membraneInfluence);
        outBloom=((Trimmed(rawBloom,haloInfluence)+2)/5)*5;
    }
    public void _InfluenceTab() {mixOpen=false;influenceOpen=true;DisplayTab();}
    public void _InfluenceStep() {fineInfluence=!fineInfluence;DisplayTab();}
    [System.NonSerialized] public int requestInfluenceChannel, requestInfluencePercent;
    public void _SetInfluence() {
        int channel=requestInfluenceChannel, percent=requestInfluencePercent;
        if(channel<0 || channel>3 || percent<0 || percent>100)return;
        SetInfluenceValue(channel,percent);
    }
    private void SetInfluenceValue(int channel,int percent) {
        if(!ManualAvailable() || !TakeControl())return;
        if(channel==0)motionInfluence=percent;
        if(channel==1)apertureInfluence=percent;
        if(channel==2)membraneInfluence=percent;
        if(channel==3)haloInfluence=percent;
        Commit();
    }
    private void InfluenceEdit(int channel,int direction) {
        int current=channel==0?motionInfluence:channel==1?apertureInfluence:channel==2?membraneInfluence:haloInfluence;
        int delta=(fineInfluence?1:10)*direction;
        SetInfluenceValue(channel,Mathf.Clamp(current+delta,0,100));
    }
    public void _MotionTrimLess(){InfluenceEdit(0,-1);}
    public void _MotionTrimMore(){InfluenceEdit(0,1);}
    public void _ApertureTrimLess(){InfluenceEdit(1,-1);}
    public void _ApertureTrimMore(){InfluenceEdit(1,1);}
    public void _MembraneTrimLess(){InfluenceEdit(2,-1);}
    public void _MembraneTrimMore(){InfluenceEdit(2,1);}
    public void _HaloTrimLess(){InfluenceEdit(3,-1);}
    public void _HaloTrimMore(){InfluenceEdit(3,1);}
    public void _InfluenceReset(){
        if(!ManualAvailable() || !TakeControl())return;
        motionInfluence=100;apertureInfluence=100;membraneInfluence=100;haloInfluence=100;Commit();
    }
    private void DisplayInfluence(){
        if(influenceTab!=null)influenceTab.color=influenceOpen?activeColor:idleColor;
        if(influenceSurface!=null)influenceSurface.SetActive(influenceOpen);
        if(!influenceOpen || influenceValues==null || influenceValues.Length!=4)return;
        bool stream=IsStreamDriving();
        influenceValues[0].text=stream?"配信卓":motionInfluence+"%";
        influenceValues[1].text=stream?"配信卓":apertureInfluence+"%";
        influenceValues[2].text=stream?"配信卓":membraneInfluence+"%";
        influenceValues[3].text=stream?"配信卓":haloInfluence+"%";
        if(influenceStep!=null)influenceStep.text=fineInfluence?"刻み　1%":"刻み　10%";
    }
    private bool FlashActive() {
        if(IsStreamDriving()) return lastPacket[4]==5 && (lastPacket[25]&16)!=0 &&
            Networking.GetServerTimeInSeconds()-videoBeatStamp<.24d;
        double age=Networking.GetServerTimeInSeconds()-manualFlashStart;
        return manualFlashArmed && age>=0d && age<.22d;
    }
    public void _RibbonTab() {mixOpen=false; influenceOpen=false;ribbonOpen=true;DisplayTab(); }
    public void _CastTab() {mixOpen=false; influenceOpen=false;ribbonOpen=false;DisplayTab(); }
    private void DisplayTab() {
        if (mixSurface != null) mixSurface.SetActive(mixOpen);
        if (mixTab != null) mixTab.color = mixOpen ? activeColor : idleColor;
        if(castSurface!=null)castSurface.SetActive(!mixOpen && !influenceOpen && !ribbonOpen);
        if(ribbonSurface!=null)ribbonSurface.SetActive(!mixOpen && !influenceOpen && ribbonOpen);
        if(castTab!=null)castTab.color=mixOpen || ribbonOpen || influenceOpen?idleColor:activeColor;
        if(ribbonTab!=null)ribbonTab.color=!mixOpen && ribbonOpen && !influenceOpen?activeColor:idleColor;
        DisplayInfluence();
    }
    // Live overlays continue over the running score and synchronize independently.
    private void SetBar(int v) {if(!ManualAvailable() || !TakeControl())return;manualBarMode=v;Commit();}
    private void SetScheme(int v) {if(!ManualAvailable() || !TakeControl())return;manualColorScheme=v;Commit();}
    private void SetBloom(int v) {if(!ManualAvailable() || !TakeControl())return;manualBloom=v;Commit();}
    public void _Bar0() {SetBar(0);}
    public void _Bar1() {SetBar(1);}
    public void _Bar2() {SetBar(2);}
    public void _Bar3() {SetBar(3);}
    public void _Color0() {SetScheme(0);}
    public void _Color1() {SetScheme(1);}
    public void _Color2() {SetScheme(2);}
    public void _Color3() {SetScheme(3);}
    public void _Bloom0() {SetBloom(0);}
    public void _Bloom1() {SetBloom(25);}
    public void _Bloom2() {SetBloom(50);}
    public void _Bloom3() {SetBloom(75);}
    public void _Bloom4() {SetBloom(100);}
    public void _FlashOnce() {
        if(!ManualAvailable() || !TakeControl() || outBlackout)return;
        manualFlashStart=Networking.GetServerTimeInSeconds();manualFlashArmed=true;Commit();
    }
    public Image[] arenaPatternKeys,arenaDensityKeys;
    private void SetArenaPattern(int value) { if(!LocalEdit())return;manualArenaPattern=value;Commit(); }
    private void SetArenaDensity(int value) { if(!LocalEdit())return;manualArenaDensity=value;Commit(); }
    public void _ArenaPattern0() { SetArenaPattern(0); }
    public void _ArenaPattern1() { SetArenaPattern(1); }
    public void _ArenaPattern2() { SetArenaPattern(2); }
    public void _ArenaPattern3() { SetArenaPattern(3); }
    public void _ArenaPattern4() { SetArenaPattern(4); }
    public void _ArenaPattern5() { SetArenaPattern(5); }
    public void _ArenaDensity0() { SetArenaDensity(0); }
    public void _ArenaDensity1() { SetArenaDensity(1); }
    public void _ArenaDensity2() { SetArenaDensity(2); }
    public void _ArenaDensity3() { SetArenaDensity(3); }
    public Image[] castKeys, memberKeys, fxKeys;
    public Image followKey, spotKey;
    public Text castStatus, opticsStatus, orbitStatus, easeStatus;
    [UdonSynced] public int customShape=PrismAperture.HoldShape, customFill=65, customLow=14, customHigh=78;
    private string[] shapeNames={"扇の開閉","素早く開く","素早く閉じる","左右交互","ワイド保持","ソフトカーテン","スペクトル","三角開閉","時間差","ピンビーム","段階開閉","ソフトホールド","開く・保持・閉じる"};
    private string[] orbitNames={"固定","オービット","二重らせん","∞クロス","渦の波"};
    private string[] flatMoverNames={"固定","楕円スイープ","左右の対向アーク","８の字","横流れの扇"};
    [UdonSynced] public int cue = 4;
    [UdonSynced] public int target = 0;
    [UdonSynced] public int performerId = -1;
    [UdonSynced] public int motion = 0;
    [UdonSynced] public int level = 75;
    [UdonSynced] public int width = 65;
    [UdonSynced] public int speed = 0;
    [UdonSynced] public int palette = 4;
    [UdonSynced] public int laser = 1;
    [UdonSynced] public int ball = 0;
    [UdonSynced] public int noise = 0;
    [UdonSynced] public int fog = 1;
    [UdonSynced] public bool blackout = false;
    [UdonSynced] public bool externalMode;
    [UdonSynced] public int bpm = 128;
    [SerializeField, UdonSynced] private double manualBeatBase;
    [UdonSynced] private double manualBeatStamp;

    public Text statusText, levelText, widthText, speedText;
    public Text linkStatus, bpmText;
    public Image[] inputKeys;
    public Image[] cueKeys, targetKeys, motionKeys, paletteKeys, laserKeys, ballKeys;
    public Image[] noiseKeys, fogKeys;
    public Image blackoutKey;
    public GameObject scenicEmission;
    public PrismRig rig;
    public MeshRenderer scenicLamps;
    public MeshRenderer fogLayer;

    // The receiver supplies one locally decoded PL1 frame. The operator's
    // synchronized manual look remains available if this client loses video.
    [System.NonSerialized] public int[] videoPacket;
    [System.NonSerialized] public bool videoLive;
    [System.NonSerialized] public bool videoHold;

    // A lost decoder keeps its last valid look and musical clock until the operator
    // takes over or another valid frame arrives. No ownership transfer is needed
    // just because one client temporarily lost its video texture.
    public bool IsStreamDriving()
    {
        return externalMode && (videoLive || videoHold);
    }
    [System.NonSerialized] public int outCue, outTarget, outMotion, outLevel = 60, outWidth = 30, outSpeed = 20;
    [System.NonSerialized] public int outPalette, outLaser, outBall, outNoise, outFog = 1;
    [System.NonSerialized] public int outBpm = 128, outMin = 30, outMax = 30, outFill = 12, outShape, outDivision = 1, outColorNoise;
    [System.NonSerialized] public int outDance, outTurn, outDepth;
    [SerializeField, UdonSynced] private int dance, turn=2, depth;
    [System.NonSerialized] public bool outBlackout;
    [System.NonSerialized] public double beatBase, beatStamp;
    private int[] lastPacket = new int[32];
    private double videoBeatBase, videoBeatStamp;
    private double previousTap = -10d;
    private double tapInterval;

    // Each column is a whole look. All values are committed in one network update.
    private string[] cueNames = { "オープニング", "Aメロ", "バラード", "ビルド", "サビ", "フィナーレ" };
    private int[] cueTargets  = { 0, 3, 0, 3, 3, 4 };
    private int[] cueMotions  = { 0, 0, 0, 0, 0, 0 };
    private int[] cueLevels   = { 60, 50, 40, 70, 90, 100 };
    private int[] cueWidths   = { 46, 63, 42, 65, 84, 94 };
    private int[] laserCentres = { 30, 40, 20, 20, 50, 60 };
    private int[] cueSpeeds   = { 20, 30, 10, 60, 90, 70 };
    private int[] cuePalettes = { 0, 4, 2, 3, 1, 0 };
    private int[] cueLasers   = { 1, 2, 0, 2, 4, 4 };
    private int[] cueBalls    = { 0, 0, 1, 0, 0, 2 };
    private int[] cueNoises   = { 0, 0, 0, 1, 2, 1 };
    private int[] cueDances = { 1, 3, 0, 1, 2, 4 };
    private int[] cueTurns = { 3, 2, 3, 2, 1, 1 };
    private int[] cueDepths = { 45, 58, 0, 75, 90, 95 };
    private int[] cueFog      = { 1, 1, 1, 2, 2, 2 };

    private const int TargetControl = 0;
    private const int MotionControl = 1;
    private const int LevelControl = 2;
    private const int WidthControl = 3;
    private const int SpeedControl = 4;
    private const int PaletteControl = 5;
    private const int LaserControl = 6;
    private const int BallControl = 7;
    private const int NoiseControl = 8;
    private const int FogControl = 9;

    private Color activeColor = new Color(0.05f, 0.38f, 0.35f);
    private Color idleColor = new Color(0.105f, 0.14f, 0.18f);
    private Color blackoutColor = new Color(0.57f, 0.15f, 0.15f);
    private bool scanQueued;
    private VRCPlayerApi[] playerBuffer;
    private MaterialPropertyBlock scenicProperties;
    private MaterialPropertyBlock fogProperties;

    private void Start()
    {
        // Only the first owner establishes the scene's musical clock. A late
        // joiner receives that clock together with the selected profile.
        if (manualBeatStamp==0d && Networking.IsOwner(gameObject))
        {
            manualBeatStamp=Networking.GetServerTimeInSeconds();
            RequestSerialization();
        }
        RefreshPanel();
    }

    public override void OnDeserialization()
    {
        RefreshPanel();
    }

    public override void OnOwnershipTransferred(VRCPlayerApi player)
    {
        QueueTrackingScan();
    }

    public override void OnPlayerJoined(VRCPlayerApi player)
    {
        if (outTarget == 5 && Utilities.IsValid(player) && player.playerId == performerId) RefreshStatus();
    }

    private bool TakeControl()
    {
        if (!Utilities.IsValid(Networking.LocalPlayer)) return false;
        if (!Networking.IsOwner(gameObject))
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
        return Networking.IsOwner(gameObject);
    }

    private void Commit()
    {
        RefreshPanel();
        RequestSerialization();
    }

    private void Recall(int index)
    {
        if (!LocalEdit()) return;

        program[0]=0;
        customDivision=-1;customColorNoise=-1;
        customShape = -1; customFill = -1; customLow = -1; customHigh = -1;
        cue = index;
        target = cueTargets[index];
        performerId = -1;
        motion = cueMotions[index];
        dance = cueDances[index]; turn = cueTurns[index]; depth = cueDepths[index];
        level = cueLevels[index];
        width = cueWidths[index];
        speed = cueSpeeds[index];
        palette = cuePalettes[index];
        laser = cueLasers[index];
        ball = cueBalls[index];
        noise = cueNoises[index];
        fog = cueFog[index];
        blackout = false;
        Commit();
    }

    private void Edit(int control, int value)
    {
        if (!LocalEdit()) return;
        switch (control)
        {
            case TargetControl:
                target = value;
                performerId = value == 5 ? FindPerformer() : -1;
                break;
            case MotionControl: program[0]=0; motion = value; dance = 0; break;
            case LevelControl: level = Mathf.Clamp(value, 0, 100); break;
            case WidthControl: width = Mathf.Clamp(value, 0, 100); break;
            case SpeedControl: speed = Mathf.Clamp(value, 0, 100); break;
            case PaletteControl: palette = value; break;
            case LaserControl: if(customShape!=PrismAperture.HoldShape)customDivision=-1;laser = value; break;
            case BallControl: ball = value; break;
            case NoiseControl: customColorNoise=-1;noise = value; break;
            case FogControl: fog = value; break;
        }
        Commit();
    }

    private void SetBlackout(bool value)
    {
        if (blackout == value || !TakeControl()) return;
        if(tourRunning)CaptureManual();
        blackout = value;
        Commit();
    }

    private bool ManualAvailable()
    {
        if (!IsStreamDriving()) return true;
        if (linkStatus != null) linkStatus.text = "映像受信中　手動操作は「卓」へ";
        return false;
    }

    public void _InputLocal() { SelectInput(false); }
    public void _InputVideo() { SelectInput(true); }
    private void SelectInput(bool useVideo)
    {
        if (!TakeControl()) return;
        if (tourRunning || (!useVideo && IsStreamDriving()))
        {
            bool hadDraft = draftBpm != bpm;
            CaptureManual();
            if (!hadDraft) draftBpm = bpm;
        }
        externalMode = useVideo;
        Commit();
    }

    public void _Floor32() { SetFloorPeriod(2); }
    public void _Floor64() { SetFloorPeriod(3); }
    private void SetFloorPeriod(int period)
    {
        if (outCue != 1 || !LocalEdit()) return;
        program[0]=0;
        conductor[17] = 0;
        dance = 2;
        turn = period;
        Commit();
    }

    public void _BpmDown() { ChangeBpm(-1); }
    public void _BpmUp() { ChangeBpm(1); }
    private void ChangeBpm(int change)
    {
        if (!ManualAvailable()) return;
        draftBpm = Mathf.Clamp(draftBpm + change, 40, 240);
        RefreshLink();
    }

    public void _SetBpm()
    {
        if (!ManualAvailable() || !TakeControl()) return;
        double now = Networking.GetServerTimeInSeconds();
        if (tourRunning) tourBeatOffset += manualBeatBase + (now - manualBeatStamp) * bpm / 60d;
        bpm = Mathf.Clamp(draftBpm, 40, 240);
        draftBpm = bpm;
        manualBeatBase = 0d;
        if((conductor[0]&128)==0)manualPoseClock=0d;
        manualBeatStamp = now;
        Commit();
    }

    public void _Tap()
    {
        if (!ManualAvailable()) return;
        double now = Networking.GetServerTimeInSeconds();
        double dt = now - previousTap;
        previousTap = now;
        if (dt >= .245d && dt <= 1.53d)
        {
            tapInterval = tapInterval <= 0 ? dt : .5d * tapInterval + .5d * dt;
            draftBpm = Mathf.Clamp(Mathf.RoundToInt((float)(60d / tapInterval)), 40, 240);
        }
        else tapInterval = 0;
        RefreshLink();
    }

    // The bridge checks marker, calibration and CRC before calling this
    // event. Beat-only frames refresh the clock without rewriting the rig.
    public void _ApplyVideo()
    {
        if (videoPacket == null || videoPacket.Length != 32) return;
        bool extensionChanged=!SameRows(videoFixtureRows,receivedFixtureRows,0);
        if(extensionChanged)System.Array.Copy(videoFixtureRows,receivedFixtureRows,238);
        if(!SameEnsemble(videoEnsembleRows,receivedEnsemble,0)){
            extensionChanged=true;System.Array.Copy(videoEnsembleRows,receivedEnsemble,EnsembleChannels.Length);
        }
        for (int i=0;i<ArmoniaMix.Channels;i++)
        {
            if (receivedMix[i] != videoMix[i]) extensionChanged = true;
            receivedMix[i] = videoMix[i];
        }
        for (int i=0;i<ConductorChannels.Count;i++)
        {
            if (receivedConductor[i] != videoConductor[i]) extensionChanged = true;
            receivedConductor[i] = videoConductor[i];
        }
        for(int i=0;i<ProgrammerChannels.Count;i++)
        {
            if(receivedProgram[i]!=videoProgram[i])extensionChanged=true;
            receivedProgram[i]=videoProgram[i];
        }
        for(int i=0;i<ProgrammerChannels.PatchCount;i++)
        {
            if(receivedPatch[i]!=videoPatch[i])extensionChanged=true;
            receivedPatch[i]=videoPatch[i];
        }
        if (videoLive && lastPacket[4] == videoPacket[4] && lastPacket[5] == videoPacket[5] && !extensionChanged) return;
        bool newSignal = !videoLive;
        bool changed = extensionChanged || newSignal || lastPacket[4] != videoPacket[4] || lastPacket[6] != videoPacket[6];
        for (int i = 10; i <= 30; i++)
            if (lastPacket[i] != videoPacket[i]) changed = true;
        for (int i = 0; i < 32; i++) lastPacket[i] = videoPacket[i];
        videoHold = false;
        videoLive = true;
        videoBeatBase = lastPacket[7] * 256d + lastPacket[8] + lastPacket[9] / 256d;
        videoBeatStamp = Networking.GetServerTimeInSeconds();
        if (externalMode)
        {
            beatBase = videoBeatBase;
            beatStamp = videoBeatStamp;
            if (changed) RefreshPanel();
        }
        else if (newSignal) RefreshLink();
    }

    public void _VideoLost()
    {
        if (!videoLive) return;
        videoHold = externalMode;
        videoLive = false;
        if (externalMode) RefreshPanel();
        else RefreshLink();
    }

    private void SelectOutput()
    {
        if (!externalMode) videoHold = false;
        SelectProgram(IsStreamDriving());
        SelectConductor(IsStreamDriving());
        SelectMix(IsStreamDriving());
        if (IsStreamDriving())
        {
            outCue = Mathf.Clamp(lastPacket[10], 0, 5);
            outTarget = Mathf.Clamp(lastPacket[11], 0, 5);
            bool ribbon=lastPacket[4]==5;
            outMotion = Mathf.Clamp(lastPacket[12]&7, 0, 4);
            outBarMode=ribbon?(lastPacket[25]>>2)&3:0;
            outColorScheme=ribbon?(lastPacket[25]>>5)&3:0;
            outBloom=ribbon?5*(lastPacket[12]>>3):50;
            outFlash=FlashActive()?100:0;
            outLevel = Mathf.Clamp(lastPacket[13], 0, 100);
            outWidth = Mathf.Clamp(lastPacket[14], 0, 100);
            outSpeed = Mathf.Clamp(lastPacket[15], 0, 100);
            outPalette = Mathf.Clamp(lastPacket[16], 0, 5);
            outLaser = Mathf.Clamp(lastPacket[17], 0, 4);
            outBall = Mathf.Clamp(lastPacket[18], 0, 2);
            outNoise = Mathf.Clamp(lastPacket[19], 0, 2);
            outFog = Mathf.Clamp(lastPacket[20], 0, 2);
            outMin = Mathf.Clamp(lastPacket[21], 0, 100);
            outMax = Mathf.Clamp(lastPacket[22], outMin, 100);
            outFill = Mathf.Clamp(lastPacket[23], 0, 100);
            outFx = lastPacket[4] >= 3 ? lastPacket[24] >> 4 : 0;
            outSpotFlags = lastPacket[4] >= 2 ? lastPacket[27] & 254 : 0;
            outShape = Mathf.Clamp(lastPacket[24] & 15, 0, ribbon ? PrismAperture.HoldShape : 11);
            outDivision = lastPacket[25]&3;
            outColorNoise = Mathf.Clamp(lastPacket[26], 0, 100);
            outBlackout = blackout || (lastPacket[27] & 1) != 0;
            outDance = Mathf.Clamp(lastPacket[28]&7, 0, 4);
            outArenaPattern = lastPacket[4]>=4 ? Mathf.Clamp((lastPacket[28]>>3)&7,0,5) : 0;
            outArenaDensity = lastPacket[4]>=4 ? lastPacket[28]>>6 : 1;
            outTurn = Mathf.Clamp(lastPacket[29], 0, 3);
            outDepth = Mathf.Clamp(lastPacket[30], 0, 100);
            outBpm = Mathf.Clamp(lastPacket[6], 40, 240);
            beatBase = videoBeatBase;
            beatStamp = videoBeatStamp;
            RememberOptics();
            return;
        }
        outArenaPattern=manualArenaPattern;outArenaDensity=manualArenaDensity;
        outBarMode=manualBarMode;outColorScheme=manualColorScheme;outBloom=manualBloom;
        outFlash=FlashActive()?100:0;
        outSpotFlags = manualSpotFlags; outFx = manualFx;
        outCue = cue; outTarget = target; outMotion = motion; outLevel = level;
        outWidth = width; outSpeed = speed; outPalette = palette; outLaser = laser;
        outBall = ball; outNoise = noise; outFog = fog; outBlackout = blackout;
        outDance = dance; outTurn = turn; outDepth = depth;
        outBpm = bpm;
        beatBase = manualBeatBase;
        beatStamp = manualBeatStamp;
        int excursion = laser == 0 ? 0 : 12 + laser * 8;
        int laserCentre = laserCentres[Mathf.Clamp(cue, 0, laserCentres.Length - 1)];
        outMin = Mathf.Clamp(laserCentre - excursion, 0, 100);
        outMax = Mathf.Clamp(laserCentre + excursion, outMin, 100);
        outFill = laser == 1 ? 58 : laser == 4 ? 70 : laser == 3 ? 48 : 32;
        outShape = laser == 4 ? 8 : laser == 3 ? 5 : laser == 2 ? 2 : 0;
        if (customShape >= 0) outShape = customShape;
        if (customFill >= 0) outFill = customFill;
        if (customLow >= 0) outMin = customLow;
        if (customHigh >= 0) outMax = customHigh;
        outMax = Mathf.Max(outMax,outMin);
        outDivision = customDivision>=0 ? customDivision : laser == 4 ? 0 : 1;
        outColorNoise = customColorNoise>=0 ? customColorNoise : noise * 32;
        if(tourRunning)ReadScore(TourBeat());
        MixOptics();
    }

    // The current operator chooses a single shared performer. Each client
    // independently aims at the corresponding locally interpolated player.
    private int FindPerformer()
    {
        if (rig == null) return -1;
        VRCPlayerApi previous = null;
        if (performerId >= 0) previous = VRCPlayerApi.GetPlayerById(performerId);
        if (Utilities.IsValid(previous) && OnStage(rig.transform.InverseTransformPoint(previous.GetPosition())))
            return performerId;

        int count = VRCPlayerApi.GetPlayerCount();
        if (playerBuffer == null || playerBuffer.Length < count) playerBuffer = new VRCPlayerApi[count];
        VRCPlayerApi.GetPlayers(playerBuffer);
        Vector3 center = new Vector3(0f, 1.5f, 3.5f);
        float bestDistance = float.MaxValue;
        int bestId = -1;
        for (int i = 0; i < count; i++)
        {
            VRCPlayerApi player = playerBuffer[i];
            if (!Utilities.IsValid(player)) continue;
            Vector3 local = rig.transform.InverseTransformPoint(player.GetPosition());
            if (!OnStage(local)) continue;
            float distance = (local - center).sqrMagnitude;
            if (distance < bestDistance || (distance == bestDistance && player.playerId < bestId))
            {
                bestDistance = distance;
                bestId = player.playerId;
            }
        }
        return bestId;
    }

    private bool OnStage(Vector3 local)
    {
        return Mathf.Abs(local.x) < 7.7f && local.z >= .5f && local.z <= 8.3f &&
               local.y >= -.25f && local.y <= 3.2f;
    }

    private void QueueTrackingScan()
    {
        if (outTarget != 5 || scanQueued || !Networking.IsOwner(gameObject)) return;
        scanQueued = true;
        SendCustomEventDelayedSeconds(nameof(_ScanPerformer), 1f);
    }

    public void _ScanPerformer()
    {
        scanQueued = false;
        if (outTarget != 5 || !Networking.IsOwner(gameObject)) return;
        int next = FindPerformer();
        if (next != performerId)
        {
            performerId = next;
            Commit();
        }
        QueueTrackingScan();
    }

    private void SetSelection(Image[] keys, int index)
    {
        if (keys == null) return;
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i] != null) keys[i].color = i == index ? activeColor : idleColor;
        }
    }

    private void RefreshPanel()
    {
        SelectOutput();
        if (rig != null) rig._Render();
        SelectScenic();
        if (opticsStatus != null) opticsStatus.text = shapeNames[outShape]+"　　開き "+outMin+"〜"+outMax+"%　　膜 "+outFill+"%";
        if(orbitStatus!=null) {
            bool flat=outShape==PrismAperture.HoldShape;
            bool section=PrismShowMotion.IsSection(outCue,outDance);
            string orbitName=section ? (outCue==1 ? "床をなぞる" : "両翼の旋回") : (flat ? flatMoverNames[outDance] : orbitNames[outDance]);
            orbitStatus.text=flat && outDance==0 ? "照準固定　開閉 "+(2<<outDivision)+"拍" :
                orbitName+"　"+(section ? PrismShowMotion.SectionBeats(outCue,outTurn) : (2<<outTurn))+"拍で一周";
        }
        if(easeStatus!=null)easeStatus.text = outShape==PrismAperture.HoldShape ? "レーザー固定　"+(2<<outDivision)+"拍／周期" : "呼び出して固定開閉";
        int formation = (outSpotFlags >> 1) & 3;
        int count = formation == 3 ? 5 : formation + 1;
        int solo = (outSpotFlags >> 3) & 7;
        bool spot = (outSpotFlags & 128) != 0;
        SetSelection(castKeys, spot ? formation : -1);
        SetSelection(memberKeys, spot ? solo : -1);
        if (followKey != null) followKey.color = (outSpotFlags & 64) != 0 ? activeColor : idleColor;
        if (spotKey != null) spotKey.color = spot ? activeColor : idleColor;
        if (castStatus != null) castStatus.text = !spot ? "スポット消灯" : count+"人　"+(solo == 0 ? "全員" : solo+"番")+"　"+((outSpotFlags & 64) == 0 ? "立ち位置" : "演者追尾");
        if (fxKeys != null) for (int i=0;i<fxKeys.Length;i++)
            if (fxKeys[i] != null) fxKeys[i].color = (outFx & (1 << i)) != 0 ? activeColor : idleColor;
        DisplayTab();
        SetSelection(barKeys,outBarMode);
        SetSelection(bloomKeys,outBloom%25==0?outBloom/25:-1);
        SetSelection(schemeKeys,outColorScheme);
        if(flashKey!=null)flashKey.color=outFlash>0?activeColor:idleColor;
        SetSelection(arenaPatternKeys,outArenaPattern);
        SetSelection(arenaDensityKeys,outArenaDensity);
        SetSelection(cueKeys, outCue);
        if (stageLookKeys != null)
            for (int i = 0; i < stageLookKeys.Length; i++)
                stageLookKeys[i].color = MatchesStageLook(i) ? activeColor : idleColor;
        SetSelection(targetKeys, outTarget);
        SetSelection(motionKeys, outMotion);
        SetSelection(paletteKeys, outPalette);
        SetSelection(laserKeys, outLaser);
        SetSelection(ballKeys, outBall);
        SetSelection(noiseKeys, outNoise);
        SetSelection(fogKeys, outFog);
        if (blackoutKey != null) blackoutKey.color = outBlackout ? blackoutColor : idleColor;
        RefreshLink();
        RefreshTourStatus();
        RefreshStatus();
        QueueTrackingScan();
        if (levelText != null) levelText.text = outLevel.ToString() + "%";
        if (widthText != null) widthText.text = outWidth.ToString() + "%";
        if (speedText != null) speedText.text = outSpeed.ToString() + "%";
    }

    private int scenicKey = -1;
    private bool scenicFading;
    private float scenicStart, scenicSeconds, nextScenicTick;
    private float scenicFrom, scenicGoal, scenicShown, fogFrom, fogGoal, fogShown;
    private Color scenicColorFrom, scenicColorGoal, scenicColorShown;

    private void SelectScenic()
    {
        int key=((outCue*6+outPalette)*9+outMix[6])*101+outMix[16];
        if(scenicKey<0 || outBlackout) scenicFading=false;
        else if(key!=scenicKey) {
            scenicFrom=scenicShown; fogFrom=fogShown; scenicColorFrom=scenicColorShown;
            scenicStart=Time.unscaledTime; scenicSeconds=60f/Mathf.Clamp(outBpm,40,240); scenicFading=true;
        }
        scenicKey=key;
        float gain=outCue>=4 ? .85f : outCue==3 ? .52f : .25f;
        scenicGoal=outBlackout ? 0f : outLevel*.01f*gain;
        fogGoal=outBlackout || (outConductor[0] & 64)==0 || outFog==0 ? 0f : (outFog==2 ? 1f : .42f)*outLevel*.01f;
        scenicColorGoal=Color.white;
        if(rig!=null && rig.mainColors!=null && outPalette>=0 && outPalette<rig.mainColors.Length)
            scenicColorGoal=rig.mainColors[outPalette];
        scenicColorGoal=ArmoniaMix.Gel(outMix[6],outMix[16],0,scenicColorGoal);
        if(scenicEmission!=null) scenicEmission.SetActive(!outBlackout && (outConductor[0] & 64) != 0);
        DrawScenic();
    }

    private void DrawScenic()
    {
        float t=scenicFading ? Mathf.Clamp01((Time.unscaledTime-scenicStart)/scenicSeconds) : 1f;
        scenicFading=t<1f;
        float w=t*t*(3f-2f*t);
        scenicColorShown=Color.Lerp(scenicColorFrom,scenicColorGoal,w);
        scenicShown=Mathf.Lerp(scenicFrom,scenicGoal,w);
        fogShown=Mathf.Lerp(fogFrom,fogGoal,w);
        double now=Networking.GetServerTimeInSeconds();
        float beat=(float)((beatBase+(now-beatStamp)*Mathf.Clamp(outBpm,40,240)/60d)%4096d);
        if(scenicLamps!=null) {
            if(scenicProperties==null) scenicProperties=new MaterialPropertyBlock();
            scenicLamps.GetPropertyBlock(scenicProperties);
            scenicProperties.SetFloat("_Drive",scenicShown*ConductorChannels.Gate(outConductor,6,now));
            scenicProperties.SetColor("_Tint",Color.Lerp(ConductorOptics.Tint(outConductor,scenicColorShown,2,3,beat),Color.white,.09f));
            scenicLamps.SetPropertyBlock(scenicProperties);
        }
        if(fogLayer!=null) {
            fogLayer.enabled=fogShown>.0001f;
            if(fogProperties==null) fogProperties=new MaterialPropertyBlock();
            fogProperties.SetFloat("_Density",fogShown);
            fogProperties.SetColor("_Tint",ConductorOptics.Tint(outConductor,scenicColorShown,0,3,beat));
            fogLayer.SetPropertyBlock(fogProperties);
        }
        nextScenicTick=Time.unscaledTime+.030f;
    }

    private void RefreshLink()
    {
        SetSelection(inputKeys, externalMode ? 1 : 0);
        if (bpmText != null) bpmText.text = outBpm + " BPM" +
            ((!IsStreamDriving()) && draftBpm != outBpm ? "　→ " + draftBpm + " SET" : "");
        if (linkStatus != null)
            linkStatus.text = externalMode ? (videoLive ? "映像受信中" : videoHold ? "受信途絶　現在の光で会場操作へ" : "信号待ち　卓で運転中") :
                (videoLive ? "卓で運転中　映像受信あり" : "卓で運転中");
    }

    private void RefreshStatus()
    {
        if (statusText == null) return;
        if (outTarget == 5)
        {
            VRCPlayerApi performer = null;
            if (performerId >= 0) performer = VRCPlayerApi.GetPlayerById(performerId);
            string label = Utilities.IsValid(performer) ? "追尾中　" + performer.displayName : "追尾待機　舞台へ";
            statusText.text = (outBlackout ? "暗転　" : "") + label;
            return;
        }
        statusText.text = (outBlackout ? "暗転中　" : "点灯中　") + cueNames[Mathf.Clamp(outCue, 0, cueNames.Length - 1)];
    }

    // These local entries are wired to uGUI persistent listeners by the panel builder.
    private bool LocalEdit() {
        if(!ManualAvailable() || !TakeControl())return false;
        if(tourRunning)CaptureManual();
        return true;
    }
    private void ShapeEdit(int dir) { if (!LocalEdit()) return; customShape = (outShape+dir+shapeNames.Length)%shapeNames.Length; Commit(); }
    private void FilmEdit(int dir) { if (!LocalEdit()) return; customFill = Mathf.Clamp(rawFill+dir,0,100); Commit(); }
    private void LowEdit(int dir) { if (!LocalEdit()) return; customLow = Mathf.Clamp(outMin+dir,0,rawMax); Commit(); }
    private void HighEdit(int dir) { if (!LocalEdit()) return; customHigh = Mathf.Clamp(rawMax+dir,outMin,100); Commit(); }
    public void _EaseHold() {
        if(!LocalEdit())return;
        cue=4;target=0;performerId=-1;motion=0;dance=0;turn=2;depth=0;
        level=75;width=65;speed=0;palette=4;laser=1;noise=0;ball=0;fog=1;
        customShape=PrismAperture.HoldShape;customLow=14;customHigh=78;customFill=65;customDivision=2;customColorNoise=0;
        manualArenaPattern=1;manualArenaDensity=3;manualBloom=50;manualColorScheme=1;
        manualBarMode=0;manualFx=0;manualFlashArmed=false;
        Commit();
    }

    private bool MatchesStageLook(int index)
    {
        int columns = StoredStageColumns();
        int r = index * columns;
        bool moving = columns == StageLookColumns;
        return columns != 0 && outProgram[0]==0 && outShape == PrismAperture.HoldShape && outMotion == 0 &&
            outSpeed == (moving ? stageLooks[r+15] : 0) && outDance == (moving ? stageLooks[r+16] : 0) &&
            MatchesStageInfluence(index) && outTurn == (moving ? stageLooks[r+17] : 2) && rawDepth == (moving ? stageLooks[r+18] : 0) &&
            outBarMode == (moving ? stageLooks[r+19] : 0) && outNoise == 0 && outColorNoise == 0 && outBall == 0 && outFx == 0 &&
            outCue == stageLooks[r] && outTarget == stageLooks[r+1] &&
            outLevel == stageLooks[r+2] && outWidth == stageLooks[r+3] &&
            outPalette == stageLooks[r+4] && outLaser == stageLooks[r+5] &&
            outFog == stageLooks[r+6] && outMin == stageLooks[r+7] &&
            rawMax == stageLooks[r+8] && rawFill == stageLooks[r+9] &&
            outDivision == stageLooks[r+10] && outArenaDensity == stageLooks[r+11] &&
            outArenaPattern == stageLooks[r+12] && rawBloom == stageLooks[r+13] &&
            outColorScheme == stageLooks[r+14];
    }

    private bool HasStageInfluence(int index) {
        return stageInfluences!=null && stageInfluences.Length==12 && stageInfluences[index*4]>=0;
    }
    private bool MatchesStageInfluence(int index) {
        int first=index*4;
        return !HasStageInfluence(index) || (motionInfluence==stageInfluences[first] && apertureInfluence==stageInfluences[first+1] &&
            membraneInfluence==stageInfluences[first+2] && haloInfluence==stageInfluences[first+3]);
    }
    private void ApplyStageLook(int index)
    {
        int columns = StoredStageColumns();
        if(columns == 0) return;
        program[0]=0;
        int r = index * columns;
        if(HasStageInfluence(index)){
            int first=index*4;
            motionInfluence=stageInfluences[first];apertureInfluence=stageInfluences[first+1];
            membraneInfluence=stageInfluences[first+2];haloInfluence=stageInfluences[first+3];
        }
        cue = stageLooks[r]; target = stageLooks[r+1]; level = stageLooks[r+2];
        width = stageLooks[r+3]; palette = stageLooks[r+4]; laser = stageLooks[r+5];
        fog = stageLooks[r+6]; customLow = stageLooks[r+7]; customHigh = stageLooks[r+8];
        customFill = stageLooks[r+9]; customDivision = stageLooks[r+10];
        manualArenaDensity = stageLooks[r+11]; manualArenaPattern = stageLooks[r+12];
        manualBloom = stageLooks[r+13]; manualColorScheme = stageLooks[r+14];
        customShape = PrismAperture.HoldShape; customColorNoise = 0;
        motion = 0; noise = 0; ball = 0;
        bool moving = columns == StageLookColumns;
        speed = moving ? stageLooks[r+15] : 0; dance = moving ? stageLooks[r+16] : 0;
        turn = moving ? stageLooks[r+17] : 2; depth = moving ? stageLooks[r+18] : 0;
        manualBarMode = moving ? stageLooks[r+19] : 0; manualFx = 0; manualFlashArmed = false;
    }

    private void RecallStageLook(int index)
    {
        if (StoredStageColumns() == 0 || !LocalEdit()) return;
        // Tempo, phase, blackout, and the live performer assignment belong to the operator.
        ApplyStageLook(index);
        Commit();
    }
    [System.NonSerialized] public int requestFocusLook;
    public void _RecallFocusLook()
    {
        int id = requestFocusLook;
        if (id < 0 || id >= FocusLooks.Count || !LocalEdit()) return;
        program[0]=0;
        int hold = conductor[0] & 128;
        cue = FocusLooks.Main(id, 1);
        target = FocusLooks.Main(id, 2);
        motion = FocusLooks.Main(id, 3);
        level = FocusLooks.Main(id, 4);
        width = FocusLooks.Main(id, 5);
        speed = FocusLooks.Main(id, 6);
        palette = FocusLooks.Main(id, 7);
        laser = FocusLooks.Main(id, 8);
        ball = FocusLooks.Main(id, 9);
        noise = FocusLooks.Main(id, 10);
        fog = FocusLooks.Main(id, 11);
        customLow = FocusLooks.Main(id, 12);
        customHigh = FocusLooks.Main(id, 13);
        customFill = FocusLooks.Main(id, 14);
        customShape = FocusLooks.Main(id, 15);
        customDivision = FocusLooks.Main(id, 16);
        customColorNoise = FocusLooks.Main(id, 17);
        dance = FocusLooks.Main(id, 18);
        turn = FocusLooks.Main(id, 19);
        depth = FocusLooks.Main(id, 20);
        manualArenaDensity = FocusLooks.Main(id, 21);
        manualArenaPattern = FocusLooks.Main(id, 22);
        manualFx = FocusLooks.Main(id, 23);
        manualBarMode = FocusLooks.Main(id, 24);
        manualBloom = FocusLooks.Main(id, 25);
        manualColorScheme = FocusLooks.Main(id, 26);
        for (int i=0; i<21; i++) mixSettings[i]=FocusLooks.Mix(id,i);
        for (int i=0; i<32; i++) conductor[i]=FocusLooks.Control(id,i);
        conductor[0] |= hold;
        motionInfluence=FocusLooks.Influence(id,0);
        apertureInfluence=FocusLooks.Influence(id,1);
        membraneInfluence=FocusLooks.Influence(id,2);
        haloInfluence=FocusLooks.Influence(id,3);
        manualFlashArmed=false;
        Commit();
    }
    public void _LookIntro() { RecallStageLook(0); }
    public void _LookVerse() { RecallStageLook(1); }
    public void _LookChorus() { RecallStageLook(2); }

#if UNITY_EDITOR && !COMPILER_UDONSHARP
    public void InitializeStageLooks(int[] rows, int slot = 1)
    {
        stageLooks = rows;
        ApplyStageLook(slot);
    }
#endif
    public void _EasePeriod() {
        if(outShape!=PrismAperture.HoldShape || !LocalEdit())return;
        customDivision=(outDivision+1)%4;
        Commit();
    }
    public void _TwinVeil() {
        if(!LocalEdit())return;
        laser=1;customLow=14;customHigh=78;customFill=65;customShape=0;customDivision=2;noise=0;
        Commit();
    }
    public void _ShapeBack() { ShapeEdit(-1); }
    public void _ShapeNext() { ShapeEdit(1); }
    public void _FilmLess() { FilmEdit(-10); }
    public void _FilmMore() { FilmEdit(10); }
    public void _LowLess() { LowEdit(-10); }
    public void _LowMore() { LowEdit(10); }
    public void _HighLess() { HighEdit(-10); }
    public void _HighMore() { HighEdit(10); }
    public void _OrbitNext() { if (!LocalEdit()) return; dance=(dance+1)%5; if(dance>0 && depth==0) depth=80; Commit(); }
    public void _PeriodNext() { if (!LocalEdit()) return; turn=(turn+1)%4; Commit(); }
    private void Cast(int group)
    {
        if (!ManualAvailable() || !TakeControl()) return;
        manualSpotFlags = 128 | (manualSpotFlags & 64) | (group << 1);
        Commit();
    }
    private void Member(int member)
    {
        int group = (manualSpotFlags >> 1) & 3;
        if (member > (group == 3 ? 5 : group+1) || !ManualAvailable() || !TakeControl()) return;
        manualSpotFlags = 128 | (manualSpotFlags & 70) | (member << 3);
        Commit();
    }
    private void SwitchSpot(int mask)
    {
        if (!ManualAvailable() || !TakeControl()) return;
        manualSpotFlags ^= mask;
        Commit();
    }
    private void SwitchFx(int index)
    {
        if (!ManualAvailable() || !TakeControl()) return;
        manualFx ^= 1 << index;
        Commit();
    }
    public void _Cast1() { Cast(0); }
    public void _Cast2() { Cast(1); }
    public void _Cast3() { Cast(2); }
    public void _Cast5() { Cast(3); }
    public void _Everyone() { Member(0); }
    public void _Member1() { Member(1); }
    public void _Member2() { Member(2); }
    public void _Member3() { Member(3); }
    public void _Member4() { Member(4); }
    public void _Member5() { Member(5); }
    public void _SpotToggle() { SwitchSpot(128); }
    public void _SpotTrack() { SwitchSpot(64); }
    public void _Fx0() { SwitchFx(0); }
    public void _Fx1() { SwitchFx(1); }
    public void _Fx2() { SwitchFx(2); }
    public void _Fx3() { SwitchFx(3); }
    public void _Cue0() { Recall(0); }
    public void _Cue1() { Recall(1); }
    public void _Cue2() { Recall(2); }
    public void _Cue3() { Recall(3); }
    public void _Cue4() { Recall(4); }
    public void _Cue5() { Recall(5); }

    public void _Target0() { Edit(TargetControl, 0); }
    public void _Target1() { Edit(TargetControl, 1); }
    public void _Target2() { Edit(TargetControl, 2); }
    public void _Target3() { Edit(TargetControl, 3); }
    public void _Target4() { Edit(TargetControl, 4); }
    public void _Target5() { Edit(TargetControl, 5); }

    public void _Motion0() { Edit(MotionControl, 0); }
    public void _Motion1() { Edit(MotionControl, 1); }
    public void _Motion2() { Edit(MotionControl, 2); }
    public void _Motion3() { Edit(MotionControl, 3); }
    public void _Motion4() { Edit(MotionControl, 4); }

    public void _Palette0() { Edit(PaletteControl, 0); }
    public void _Palette1() { Edit(PaletteControl, 1); }
    public void _Palette2() { Edit(PaletteControl, 2); }
    public void _Palette3() { Edit(PaletteControl, 3); }
    public void _Palette4() { Edit(PaletteControl, 4); }
    public void _Palette5() { Edit(PaletteControl, 5); }

    public void _Laser0() { Edit(LaserControl, 0); }
    public void _Laser1() { Edit(LaserControl, 1); }
    public void _Laser2() { Edit(LaserControl, 2); }
    public void _Laser3() { Edit(LaserControl, 3); }
    public void _Laser4() { Edit(LaserControl, 4); }

    public void _Ball0() { Edit(BallControl, 0); }
    public void _Ball1() { Edit(BallControl, 1); }
    public void _Ball2() { Edit(BallControl, 2); }
    public void _Noise0() { Edit(NoiseControl, 0); }
    public void _Noise1() { Edit(NoiseControl, 1); }
    public void _Noise2() { Edit(NoiseControl, 2); }
    public void _Fog0() { Edit(FogControl, 0); }
    public void _Fog1() { Edit(FogControl, 1); }
    public void _Fog2() { Edit(FogControl, 2); }

    public void _LevelDown() { Edit(LevelControl, outLevel - 10); }
    public void _LevelUp() { Edit(LevelControl, outLevel + 10); }
    public void _WidthDown() { Edit(WidthControl, outWidth - 10); }
    public void _WidthUp() { Edit(WidthControl, outWidth + 10); }
    public void _SpeedDown() { Edit(SpeedControl, outSpeed - 10); }
    public void _SpeedUp() { Edit(SpeedControl, outSpeed + 10); }
    public void _Blackout() { SetBlackout(true); }
    public void _Restore() { SetBlackout(false); }
}

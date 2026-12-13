using UdonSharp;
using HoshinoLabs.IwaSync3.Udon;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDK3.Rendering;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class PrismVideoInput : UdonSharpBehaviour
{
    public PrismDesk desk;
    public VideoCore iwa;
    public Renderer cleanScreen;
    public Material sampler;
    public VRCUrlInputField urlField;
    public VRCUrl defaultUrl;
    public Text transportStatus;
    public RawImage preview;
    // An alternate texture producer can be wired directly. GPU sampling and all
    // input checks remain identical to the normal player path.
    public Texture testSource;
    public int lastSequence = -1;
    public int acceptedFrames;
    public bool hasSignal, flipped;

    // iwaSync3 synchronizes the URL, playback mode, time and owner. Only
    // the decoder generation and locally displayed texture live here.
    private int generation, sampleGeneration, observedStatus=-1;
    private string observedUrl="";
    private Texture sampledTest;
    private int loggedPerformerFlags = -1;
    private int loggedEffects = -1;
    private int loggedArena = -1;
    private int loggedCue = -1;
    private int signalVersion;
    private RenderTexture strip;
    private Color32[] bytes = new Color32[916];
    private byte[] fixtureValues=new byte[238], noFixtures=new byte[238];
    private bool hasFixtureRows,hasEnsemble;
    private int visibleFixtureBand,displayedFixtureBand;
    private byte[] ensembleValues=new byte[EnsembleChannels.Length],noEnsemble=new byte[EnsembleChannels.Length];
    private int[] crc16Nibble={0,4129,8258,12387,16516,20645,24774,28903,33032,37161,41290,45419,49548,53677,57806,61935};
    private int[] packet = new int[32];
    private int[] companion = new int[32];
    private int[] extensionMix = new int[22];
    private int[] legacyMix = {100,100,100,100,100,100,0,0,60,8,8,12,4,0,0,0,100,0,70,35,55,100};
    private int[] conductorPacket = new int[40];
    private int[] conductorValues = new int[32];
    private int[] legacyConductor = {127,0, 0,0,0,0,0,0,0, 50,50,50,50,50,50,50, 0,0,90,90,0,0, 80,220,210,228,80,147,255,180,75, 0};
    private bool hasConductor, hasCompanion, lastCompanion, hasProgram, lastProgram;
    private bool hasPatch,lastPatch;
    private int[] patchPacket=new int[16];
    private int[] patchValues=new int[7];
    private int[] legacyPatch={255,255,255,255,3,0,3};
    private int[] programPacket=new int[24];
    private int[] programValues=new int[16];
    private int[] legacyProgram={0,0,0,1,1,1,1,90,90,35,16,4,4,0,64,128};
    private int[] crcNibble = { 0,7,14,9,28,27,18,21,56,63,54,49,36,35,42,45 };
    private MaterialPropertyBlock outputBlock;
    private Texture displayedSource;
    private bool displayedFlip, displayedPatch, displayedAvPro;
    private float nextSample, lastValid;
    private bool pending;

    private void Start()
    {
        strip = new RenderTexture(916, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        strip.filterMode = FilterMode.Point;
        strip.Create();
        outputBlock = new MaterialPropertyBlock();
        if (urlField != null) urlField.SetUrl(defaultUrl);
        if(transportStatus!=null)transportStatus.text="iwaSync3　停止中";
    }

    public void _Stream() { Select(1); }
    public void _File() { Select(2); }
    public void _Stop() { Select(0); }

    private void Select(int mode)
    {
        if(!Utilities.IsValid(Networking.LocalPlayer) || iwa==null)return;
        VRCUrl next=urlField.GetUrl();
        if(mode!=0 && (!Utilities.IsValid(next) || !iwa.IsValidURL(next.Get())))
        {
            transportStatus.text="有効な映像URLを入力してください";
            return;
        }
        iwa.TakeOwnership();
        if(!iwa.isOwner)return;
        ResetSource();
        if(mode==0)iwa.Stop();
        else
        {
            desk._InputVideo();
            // HoshinoLabs.IwaSync3 VideoCore MODE_STREAM and MODE_VIDEO.
            iwa.loop=mode==2;
            iwa.PlayURL(mode==1?0x20u:0x10u,next);
        }
        iwa.RequestSerialization();
        observedStatus=-1;
    }

    private void ResetSource()
    {
        generation++;
        lastSequence=-1;
        displayedSource=null;
        flipped=false;
        if(preview!=null){preview.enabled=false;preview.texture=null;}
        LoseSignal();
    }

    private void ObservePlayer()
    {
        if(iwa==null || testSource!=null)return;
        int status=iwa.isPlaying?2:iwa.isError?3:iwa.isPrepared?1:0;
        VRCUrl active=iwa.url;
        string path=Utilities.IsValid(active)?active.Get():"";
        if(status==observedStatus && path==observedUrl)return;
        bool changedUrl=path!=observedUrl;
        if(changedUrl || status!=2)ResetSource();
        if(changedUrl && !string.IsNullOrEmpty(path) && urlField!=null)urlField.SetUrl(active);
        observedStatus=status;observedUrl=path;
        if(status==3)transportStatus.text="iwaSync3　映像エラー　"+iwa.error.ToString();
        else if(status==1)transportStatus.text="iwaSync3　接続中";
        else if(status==0)transportStatus.text="iwaSync3　停止中";
        else if(!hasSignal)transportStatus.text="iwaSync3　映像再生中・照明は会場卓";
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (Input.GetKeyDown(KeyCode.L) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
        {
            var player = Networking.LocalPlayer;
            if (Utilities.IsValid(player) && !player.IsUserInVR() &&
                Vector3.Distance(player.GetPosition() + Vector3.up, urlField.transform.position) <= 4f)
                _Stream();
        }
        ObservePlayer();
        if (hasSignal && now - lastValid > 1.5f) LoseSignal();
        bool ordinaryVideo=testSource==null && iwa!=null && iwa.isPlaying && displayedSource!=null;
        bool visible=(hasSignal || ordinaryVideo) && !desk.outBlackout;
        if (cleanScreen != null && cleanScreen.enabled != visible) cleanScreen.enabled = visible;
        if (now < nextSample || pending || strip == null || (testSource==null && (iwa==null || !iwa.isPlaying)))return;
        nextSample = now + .05f;
        Texture source = testSource;
        if(source==null)source=iwa.texture;
        if (!Utilities.IsValid(source) || source == null || source.width < 128 || source.height < 72) return;
        bool avpro=testSource==null && iwa!=null && iwa.isModeStream;
        // VideoCore's stream output is its persistent RenderTexture. Wait until
        // its first decoded frame has allocated that buffer on the GPU.
        if(avpro && !((RenderTexture)source).IsCreated())return;
        bool pictureFlip=hasSignal && flipped;
#if UNITY_STANDALONE_WIN || UNITY_IOS
        // Use the vendor VideoScreen orientation for ordinary AVPro footage;
        // a decoded carrier measures its own orientation instead.
        if(!hasSignal)pictureFlip=avpro;
#endif
        if (preview != null && (!preview.enabled || preview.texture != source))
        {
            preview.texture = source;
            preview.enabled = true;
        }
        // AVPro may destroy its texture between this frame and GPU completion.
        // Bind the currently validated texture here. The callback only consumes bytes.
        if (displayedSource != source || displayedFlip != pictureFlip || displayedPatch!=hasSignal || displayedAvPro!=avpro || displayedFixtureBand!=visibleFixtureBand)
        {
            cleanScreen.GetPropertyBlock(outputBlock);
            outputBlock.SetTexture("_MainTex", source);
            outputBlock.SetFloat("_Flip",pictureFlip?1f:0f);
            outputBlock.SetFloat("_HasPatch",hasSignal?1f:0f);
            outputBlock.SetFloat("_FixtureBand",visibleFixtureBand);
            displayedFixtureBand=visibleFixtureBand;
            outputBlock.SetFloat("_IwaStream",avpro?1f:0f);
            cleanScreen.SetPropertyBlock(outputBlock);
            displayedSource = source;
            displayedFlip=pictureFlip;displayedPatch=hasSignal;displayedAvPro=avpro;
            if(preview!=null)preview.uvRect=new Rect(0f,pictureFlip?1f:0f,1f,pictureFlip?-1f:1f);
        }
        sampleGeneration=generation;
        sampledTest=testSource;
        pending = true;
        VRCGraphics.Blit(source, strip, sampler);
        VRCAsyncGPUReadback.Request(strip, 0, TextureFormat.RGBA32, (IUdonEventReceiver)this);
    }

    public override void OnAsyncGpuReadbackComplete(VRCAsyncGPUReadbackRequest result)
    {
        pending = false;
        if(sampleGeneration!=generation || sampledTest!=testSource ||
            (testSource==null && (iwa==null || !iwa.isPlaying)) || !result.TryGetData(bytes))return;
        bool reverse = false;
        if (!Decode(false))
        {
            if (!Decode(true)) return;
            reverse = true;
        }
        int sequence = packet[5];
        int step = (sequence - lastSequence) & 255;
        if (hasSignal && (step == 0 || step > 127)) return;
        if (!hasSignal && lastSequence == sequence) return;
        lastSequence = sequence;
        lastValid = Time.unscaledTime;
        acceptedFrames++;
        bool newlyLocked = !hasSignal;
        hasSignal = true;
        flipped = reverse;
        if (preview != null) preview.uvRect = new Rect(0f, flipped ? 1f : 0f, 1f, flipped ? -1f : 1f);
        int band=hasEnsemble?3:hasFixtureRows?1:0;
        bool fixtureModeChanged=visibleFixtureBand!=band;visibleFixtureBand=band;
        bool protocolChanged = fixtureModeChanged || signalVersion != packet[4] || lastCompanion != hasCompanion || lastProgram != hasProgram || lastPatch != hasPatch;
        if (newlyLocked || protocolChanged)
        {
            signalVersion = packet[4];
            lastCompanion = hasCompanion;
            lastProgram = hasProgram;lastPatch=hasPatch;
            transportStatus.text = hasEnsemble?"ArmoniaWorldLight　灯種混在 EN1 受信中":hasFixtureRows ? "ArmoniaWorldLight　個別灯体 FR1 受信中" : hasPatch ? "ArmoniaWorldLight　PG1 + CP1 受信中" : hasProgram ? "ArmoniaWorldLight　PG1 受信中" : hasCompanion ? "ArmoniaWorldLight　信号受信中" : "PL" + signalVersion + " 信号受信中";
            Debug.Log("[Prism PL" + signalVersion + "] Signal acquired. BPM " + packet[6] + ", cue " + packet[10] +
                ", laser " + packet[17] + ", aperture " + packet[21] + ".." + packet[22] +
                "%, choreography " + (packet[28] & 7) + ", turn " + packet[29] + ", depth " + packet[30] + "%.");
        }
        int performerFlags = signalVersion >= 2 ? packet[27] & 254 : -1;
        if (signalVersion >= 4 && (newlyLocked || protocolChanged || loggedCue != packet[10]))
            Debug.Log("[Prism Tour] Video cue " + packet[10] + " at beat " + (packet[7]*256+packet[8]) +
                "+" + packet[9] + "/256, sequence " + packet[5] + ", target " + packet[11] + ", BPM " + packet[6] + ".");
        loggedCue = packet[10];
        if (signalVersion >= 2 && (newlyLocked || protocolChanged || performerFlags != loggedPerformerFlags))
            Debug.Log("[Prism PL" + signalVersion + "] Performer slots " + ((performerFlags & 128) == 0 ? 0 : PerformerCount(performerFlags)) +
                ", solo " + ((performerFlags >> 3) & 7) + ", follow " + ((performerFlags >> 6) & 1) + ".");
        loggedPerformerFlags = performerFlags;
        int effects = signalVersion >= 3 ? packet[24] >> 4 : 0;
        if (signalVersion >= 3 && (newlyLocked || protocolChanged || effects != loggedEffects))
            Debug.Log("[Prism PL" + signalVersion + "] Stage effects mask " + effects + ", sheet " + (packet[24] & 15) + ".");
        loggedEffects = effects;
        int arena = signalVersion >= 4 ? packet[28] >> 3 : -1;
        if (signalVersion >= 4 && (newlyLocked || protocolChanged || arena != loggedArena))
            Debug.Log("[Prism PL"+signalVersion+"] Arena pattern " + (arena & 7) + ", density " + (arena >> 3) + ".");
        loggedArena = arena;
        // Apply both banks on the same validated frame. A local/legacy takeover must release every remote fader.
        if(hasCompanion)
        {
            int count=companion[2]==1?17:22;
            for(int i=0;i<count;i++)extensionMix[i]=companion[4+i];
            for(int i=count;i<22;i++)extensionMix[i]=legacyMix[i];
            desk.videoMix=extensionMix;
        }
        else desk.videoMix=legacyMix;
        desk.videoPoseClock=hasConductor && conductorPacket[2]==2 ?
            (conductorPacket[36]*256+conductorPacket[37])/256d : 0d;
        if (hasConductor)
        {
            for (int i = 0; i < ConductorChannels.Count; i++) conductorValues[i] = conductorPacket[4+i];
            desk.videoConductor = conductorValues;
        }
        else desk.videoConductor = legacyConductor;
        if(hasProgram)
        {
            for(int i=0;i<ProgrammerChannels.Count;i++)programValues[i]=programPacket[4+i];
            desk.videoProgram=programValues;
        }
        else desk.videoProgram=legacyProgram;
        if(hasPatch)
        {
            for(int i=0;i<ProgrammerChannels.PatchCount;i++)patchValues[i]=patchPacket[4+i];
            desk.videoPatch=patchValues;
        }
        else desk.videoPatch=legacyPatch;
        desk.videoFixtureRows=hasFixtureRows?fixtureValues:noFixtures;
        desk.videoEnsembleRows=hasEnsemble?ensembleValues:noEnsemble;
        desk.videoPacket = packet;
        desk._ApplyVideo();
        cleanScreen.enabled = !desk.outBlackout;
    }

    private bool Decode(bool reverse)
    {
        if ((reverse ? bytes[0].a : bytes[0].b) < 200) return false;
        for (int i = 0; i < 32; i++) packet[i] = reverse ? bytes[i].g : bytes[i].r;
        if (packet[0] != 0 || packet[1] != 255 || packet[2] != 80 || packet[3] != 76 ||
            packet[4] < 1 || packet[4] > 5) return false;
        if (Checksum(packet) != packet[31] || packet[6] < 40 || packet[6] > 240) return false;
        hasCompanion=false;
        hasConductor=false;
        hasProgram=false;hasPatch=false;hasFixtureRows=false;hasEnsemble=false;
        if (packet[4]==5)
        {
            for(int i=0;i<32;i++) companion[i]=reverse?bytes[32+i].g:bytes[32+i].r;
            bool leading=companion[0]==65 && companion[1]==87;
            bool trailing=companion[28]==190 && companion[29]==168;
            if(leading || trailing)
            {
                if(!leading || !trailing || (companion[2]!=1 && companion[2]!=2) || companion[3]!=packet[5] ||
                    companion[30]!=packet[31] || Checksum(companion)!=companion[31])return false;
                for(int i=4;i<10;i++)if(companion[i]>100)return false;
                if(companion[10]>8 || companion[11]>2 || companion[12]>100 ||
                    companion[13]<1 || companion[13]>64 || companion[14]>64 || companion[15]<1 || companion[15]>64 || companion[16]>64 ||
                    companion[17]>4 || companion[18]>100 || companion[19]>4 || companion[20]>100)return false;
                if(companion[2]==2 && (companion[21]>4 || companion[22]>100 || companion[23]>100 ||
                    companion[24]>100 || companion[25]>100))return false;
                if (companion[2]==2 && (companion[26]==67 || companion[27]==3))
                {
                    if (companion[26]!=67 || companion[27]!=3) return false;
                    for(int i=0;i<40;i++) conductorPacket[i]=reverse?bytes[64+i].g:bytes[64+i].r;
                    if (conductorPacket[0]!=67 || conductorPacket[1]!=68 || (conductorPacket[2]!=1 && conductorPacket[2]!=2) ||
                        conductorPacket[3]!=packet[5] || (conductorPacket[2]==1 && (conductorPacket[36]!=188 || conductorPacket[37]!=187)) ||
                        conductorPacket[38]!=companion[31] || conductorPacket[39]!=Checksum(conductorPacket)) return false;
                    for (int i=0;i<ConductorChannels.Count;i++)
                        if (ConductorChannels.Limit(i,conductorPacket[i+4])!=conductorPacket[i+4]) return false;
                    hasConductor=true;
                    if(bytes.Length>=128)
                    {
                        for(int i=0;i<24;i++)programPacket[i]=reverse?bytes[104+i].g:bytes[104+i].r;
                        bool start=programPacket[0]==80 && programPacket[1]==71;
                        bool end=programPacket[20]==175 && programPacket[21]==184;
                        if(start || end)
                        {
                            if(!start || !end || programPacket[2]!=1 || programPacket[3]!=packet[5] ||
                                programPacket[22]!=conductorPacket[39] || programPacket[23]!=Checksum(programPacket))return false;
                            for(int i=0;i<ProgrammerChannels.Count;i++)
                                if(programPacket[4+i]!=ProgrammerChannels.Clamp(i,programPacket[4+i]))return false;
                            hasProgram=true;
                            if(bytes.Length>=144)
                            {
                                for(int i=0;i<16;i++)patchPacket[i]=reverse?bytes[128+i].g:bytes[128+i].r;
                                bool head=patchPacket[0]==67 && patchPacket[1]==80;
                                bool footer=patchPacket[12]==188 && patchPacket[13]==175;
                                if(head || footer)
                                {
                                    if(!head || !footer || patchPacket[2]!=1 || patchPacket[3]!=packet[5] ||
                                        patchPacket[11]!=7 || patchPacket[14]!=programPacket[23] ||
                                        patchPacket[15]!=Checksum(patchPacket) || patchPacket[8]>3 ||
                                        patchPacket[9]>1 || patchPacket[10]>100)return false;
                                    hasPatch=true;
                                }
                            }
                        }
                    }
                }
                hasCompanion=true;
            }
        }
        if(bytes.Length>=402)
        {
            int m=WireByte(400,reverse),n=WireByte(401,reverse);
            bool bottom=WireByte(146,reverse)==70 && WireByte(147,reverse)==82 && WireByte(391,reverse)==185 && WireByte(392,reverse)==173;
            if(m==70 || n==82 || bottom)
            {
                if(!hasPatch || m!=70 || n!=82 || !bottom || WireByte(144,reverse)!=0 || WireByte(145,reverse)!=255 ||
                   WireByte(148,reverse)!=1 || WireByte(149,reverse)!=packet[5] || WireByte(150,reverse)!=patchPacket[15] ||
                   WireByte(151,reverse)!=34 || WireByte(152,reverse)!=7 || WireByte(399,reverse)!=165)return false;
                int crc=65535;
                for(int i=144;i<397;i++)
                {
                    int b=WireByte(i,reverse);
                    crc^=b<<8;
                    crc=((crc<<4)&65535)^crc16Nibble[crc>>12];
                    crc=((crc<<4)&65535)^crc16Nibble[crc>>12];
                    if(i>=153 && i<391)fixtureValues[i-153]=(byte)b;
                }
                if(crc!=(WireByte(397,reverse)*256+WireByte(398,reverse)))return false;
                for(int i=0;i<238;i+=7)
                    if(fixtureValues[i]>15 || fixtureValues[i+1]>180 || fixtureValues[i+2]>180 || fixtureValues[i+6]>100)return false;
                hasFixtureRows=true;
            }
        }
        if(bytes.Length>=916)
        {
            int m=WireByte(914,reverse),n=WireByte(915,reverse);
            bool reciprocal=WireByte(404,reverse)==69 && WireByte(405,reverse)==78 && WireByte(910,reverse)==186 && WireByte(911,reverse)==177;
            if(m==69 || n==78 || reciprocal){
                if(!hasFixtureRows || !reciprocal || m!=69 || n!=78 || WireByte(402,reverse)!=0 || WireByte(403,reverse)!=255 ||
                    WireByte(406,reverse)!=1 || WireByte(407,reverse)!=packet[5] || WireByte(408,reverse)!=WireByte(397,reverse) ||
                    WireByte(409,reverse)!=WireByte(398,reverse) || WireByte(410,reverse)!=1 || WireByte(411,reverse)!=187 ||
                    WireByte(658,reverse)!=0 || WireByte(659,reverse)!=255 || WireByte(912,reverse)!=165 || WireByte(913,reverse)!=90)return false;
                int crc=65535;
                for(int i=402;i<908;i++){
                    int b=WireByte(i,reverse);
                    crc=((crc<<4)^crc16Nibble[((crc>>12)^(b>>4))&15])&65535;
                    crc=((crc<<4)^crc16Nibble[((crc>>12)^b)&15])&65535;
                    if(i>=412 && i<658)ensembleValues[i-412]=(byte)b;
                    else if(i>=660 && i<414+EnsembleChannels.Length)ensembleValues[i-414]=(byte)b;
                }
                if(crc!=WireByte(908,reverse)*256+WireByte(909,reverse) || !EnsembleChannels.Valid(ensembleValues))return false;
                hasEnsemble=true;
            }
        }
        int flags = packet[27];
        if (packet[4] == 1 && flags > 1) return false;
        bool validCast = (flags & 128) != 0 && ((flags >> 3) & 7) <= PerformerCount(flags);
        if (packet[4] == 2 && !validCast) return false;
        if (packet[4] >= 3 && !validCast && flags > 1) return false;
        if (packet[4] == 3 && (packet[24] >> 4) == 0) return false;
        if (packet[4] >= 4 && ((packet[28] >> 3) & 7) > 5) return false;
        bool ribbon=packet[4]==5;
        if(ribbon && ((packet[12]>>3)>20 || (packet[25]&128)!=0))return false;
        int dance = packet[4] >= 4 ? packet[28] & 7 : packet[28];
        int shape = packet[4] >= 3 ? packet[24] & 15 : packet[24];
        return packet[10] <= 5 && packet[11] <= 5 && (ribbon?(packet[12]&7):packet[12]) <= 4 && packet[13] <= 100 &&
            packet[14] <= 100 && packet[15] <= 100 && packet[16] <= 5 && packet[17] <= 4 &&
            packet[18] <= 2 && packet[19] <= 2 && packet[20] <= 2 && packet[21] <= packet[22] &&
            packet[22] <= 100 && packet[23] <= 100 && shape <= (ribbon ? PrismAperture.HoldShape : 11) && (ribbon || packet[25] <= 3) &&
            packet[26] <= 100 && dance <= 4 && packet[29] <= 3 && packet[30] <= 100;
    }

    private int WireByte(int index,bool reverse){return reverse?bytes[index].g:bytes[index].r;}

    private int Checksum(int[] bank)
    {
        int crc=0;
        for(int col=0;col<bank.Length-1;col++)
        {
            crc^=bank[col];
            crc=((crc<<4)&255)^crcNibble[crc>>4];
            crc=((crc<<4)&255)^crcNibble[crc>>4];
        }
        return crc;
    }

    private int PerformerCount(int flags)
    {
        int formation = (flags >> 1) & 3;
        return formation == 3 ? 5 : formation + 1;
    }

    private void LoseSignal()
    {
        if (hasSignal)
        {
            desk._VideoLost();
            transportStatus.text = "PL" + signalVersion + " 信号待ち";
            Debug.Log("[Prism PL" + signalVersion + "] Signal lost. Restoring console control.");
        }
        hasSignal = false;visibleFixtureBand=0;
        if (cleanScreen != null) cleanScreen.enabled = false;
    }
}

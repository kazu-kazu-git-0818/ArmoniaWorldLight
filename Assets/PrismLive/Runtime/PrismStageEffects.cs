using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class PrismStageEffects : UdonSharpBehaviour
{
    public PrismDesk desk;
    public MeshRenderer[] banks;
    public MeshRenderer pixelBars;
    public MeshRenderer blinders;
    public MeshRenderer stageWashes;
    private int washEnRevision=-1,barEnRevision=-1;
    private MaterialPropertyBlock washInk;
    private Vector3 washBalance;
    private MaterialPropertyBlock blinderInk;
    private double gateClock;
    private int lastMood=-1, lastSaturation=-1, lastBarTrim=-1;
    private MaterialPropertyBlock properties;
    private MaterialPropertyBlock barProperties;
    private int lastMask = -1;
    private int lastBarMode = -1, lastScheme = -1, lastPalette = -1, lastLevel = -1, lastBloom = -1, lastFlash = -1;
    private Animator setAnimator;
    private MeshRenderer[] setSurfaces;
    private MaterialPropertyBlock setInk;
    private bool setChecked, setPrimed;
    private float setEnergy, setLevel;
    private Color setGel, setAccent;

    // A complete venue supplies a beat-sampled Animator. Rig-only installations also work.
    private void RenderConcertSet(float beat)
    {
        if (!setChecked && desk.scenicEmission != null)
        {
            setChecked = true;
            setAnimator = desk.scenicEmission.GetComponent<Animator>();
            Transform set = desk.scenicEmission.transform.Find("Concert set");
            if (set) setSurfaces = set.GetComponentsInChildren<MeshRenderer>(true);
            setInk = new MaterialPropertyBlock();
        }
        if (!setAnimator || setSurfaces == null || desk.outBlackout || !setAnimator.gameObject.activeInHierarchy) return;
        float energy = desk.outDance == 0 ? 0f : desk.outCue == 0 ? 1f : desk.outCue >= 4 ? 3f : 2f;
        float level = Mathf.Clamp01(desk.outLevel * .01f);
        Color baseGel = PrismColors.Base(desk.outPalette);
        Color gel = PrismColors.Gel(desk.outPalette,desk.outColorScheme,0,6,baseGel);
        Color accent = PrismColors.Gel(desk.outPalette,desk.outColorScheme,2,6,Color.Lerp(baseGel,Color.white,.28f));
        gel=ArmoniaMix.Gel(desk.outMix[6],desk.outMix[16],0,gel);
        accent=ArmoniaMix.Gel(desk.outMix[6],desk.outMix[16],2,accent);
        float mix = setPrimed ? 1f-Mathf.Exp(-Time.deltaTime*desk.outBpm/60f*3.5f) : 1f;
        gel=ConductorOptics.Tint(desk.outConductor,gel,0,3,beat);
        accent=ConductorOptics.Tint(desk.outConductor,accent,2,3,beat);
        setLevel = level <= 0f ? 0f : Mathf.Lerp(setLevel,level,mix);
        setEnergy = Mathf.Lerp(setEnergy,energy,mix);
        setGel = Color.Lerp(setGel,gel,mix);
        setAccent = Color.Lerp(setAccent,accent,mix);
        setPrimed = true;
        setAnimator.SetFloat("Energy",setEnergy);
        setAnimator.SetFloat("Phrase",Mathf.Repeat(beat,16f)/16f);
        setInk.SetColor("_Gel",setGel);
        setInk.SetColor("_Accent",setAccent);
        setInk.SetFloat("_Level",setLevel);
        for(int i=0;i<setSurfaces.Length;i++)setSurfaces[i].SetPropertyBlock(setInk);
    }

    private void Update()
    {
        desk._SampleEnsembleOptics();
        gateClock=Networking.GetServerTimeInSeconds();
        double beat = desk.beatBase + (gateClock - desk.beatStamp) * desk.outBpm / 60d;
        float position = (float)(beat % 3072d);
        RenderConcertSet(position);
        RenderBars(position);
        RenderBlinders(beat);
        RenderWashes(position);
        int mask = desk.outBlackout || desk.outLevel == 0 ? 0 : desk.outFx;
        if(mask==0 && lastMask==0) return;
        if(properties==null) properties=new MaterialPropertyBlock();
        properties.SetFloat("_Beat",position);
        properties.SetFloat("_Level",desk.outLevel*.01f);
        for(int i=0;i<4;i++){
            bool enabledNow=(mask & (1<<i))!=0;
            if(mask!=lastMask) banks[i].enabled=enabledNow;
            if(enabledNow) banks[i].SetPropertyBlock(properties);
        }
        lastMask=mask;
    }

    private void RenderWashes(float beat)
    {
        if (!stageWashes) return;
        Vector3 target=ArmoniaWashLook.BankWeights(desk.outCue);
        if (washInk==null)
        {
            washInk=new MaterialPropertyBlock();
            washBalance=target;
        }
        float fade=1f-Mathf.Exp(-Time.deltaTime*3f);
        washBalance=Vector3.Lerp(washBalance,target,fade);
        int[] mix=desk.outMix;
        float masterWash=desk.outBlackout ? 0f : desk.outLevel*mix[1]*.0001f*ConductorOptics.Gate(desk.outConductor,1,gateClock);
        ArmoniaWashLook.Write(washInk,washBalance,masterWash,desk.outPalette,desk.outColorScheme,
            mix[6],mix[16],desk.outConductor[31] < 3 ? mix[15] : 0,beat,desk.outDance==0 ? 0f : desk.outDepth*.01f);
        ConductorOptics.Surface(washInk,desk.outConductor,1,beat);
        ConductorOptics.ShaderPalette(washInk,desk.outConductor,beat);
        if(washEnRevision!=desk.ensembleOpticRevision){EnsembleOptics.Upload(washInk,desk.ensembleTint,desk.ensembleAttr,desk.ensembleTrim);washEnRevision=desk.ensembleOpticRevision;}
        stageWashes.SetPropertyBlock(washInk);
    }

    private void RenderBlinders(double beat)
    {
        if (blinders == null) return;
        if (blinderInk == null) blinderInk = new MaterialPropertyBlock();
        int[] mix = desk.outMix;
        float master = desk.outBlackout ? 0 : desk.outLevel*mix[4]*.0001f*ConductorOptics.Gate(desk.outConductor,4,gateClock);
        float left = master*ArmoniaMix.BlinderGain(beat,mix[15],desk.outCue,false);
        float right = master*ArmoniaMix.BlinderGain(beat,mix[15],desk.outCue,true);
        Color gel = ArmoniaMix.Gel(mix[6],mix[16],2,new Color(1f,.68f,.36f));
        blinderInk.SetVector("_Output",new Vector4(left,right,0f,0f));
        blinderInk.SetColor("_Gel",gel);
        ConductorOptics.Surface(blinderInk,desk.outConductor,4,(float)(beat%4096d));
        ConductorOptics.ShaderPalette(blinderInk,desk.outConductor,(float)(beat%4096d));
        blinders.SetPropertyBlock(blinderInk);
    }

    private void RenderBars(float position)
    {
        if (!pixelBars) return;
        int[] mix=desk.outMix;
        bool visible = mix[3]>0 && !desk.outBlackout && (desk.outLevel > 0 || desk.outFlash > 0);
        if (pixelBars.enabled != visible) pixelBars.enabled = visible;
        if (!visible) return;
        int mode = desk.outBarMode;
        
        if (barProperties == null) barProperties = new MaterialPropertyBlock();
        RibbonBarLook.Write(barProperties, desk.outPalette, desk.outColorScheme, mode, desk.outLevel,
            desk.outBloom, desk.outFlash, position);
        float trim=mix[3]*.01f*ConductorOptics.Gate(desk.outConductor,3,gateClock);
        ConductorOptics.Surface(barProperties,desk.outConductor,3,position);
        ConductorOptics.ShaderPalette(barProperties,desk.outConductor,position);
        barProperties.SetFloat("_Level",desk.outLevel*.01f*trim);
        barProperties.SetFloat("_Flash",desk.outFlash*.01f*trim);
        barProperties.SetFloat("_Mood",mix[6]);
        barProperties.SetColor("_MoodA",ArmoniaMix.Gel(mix[6],mix[16],0,Color.white));
        barProperties.SetColor("_MoodB",ArmoniaMix.Gel(mix[6],mix[16],1,Color.white));
        barProperties.SetColor("_MoodC",ArmoniaMix.Gel(mix[6],mix[16],2,Color.white));
        lastBarTrim=mix[3]; lastMood=mix[6]; lastSaturation=mix[16];
        if(barEnRevision!=desk.ensembleOpticRevision){EnsembleOptics.Upload(barProperties,desk.ensembleTint,desk.ensembleAttr,desk.ensembleTrim);barEnRevision=desk.ensembleOpticRevision;}
        pixelBars.SetPropertyBlock(barProperties);
        lastScheme = desk.outColorScheme;
        lastPalette = desk.outPalette;
        lastBarMode = mode;
        lastLevel = desk.outLevel;
        lastBloom = desk.outBloom;
        lastFlash = desk.outFlash;
    }
}

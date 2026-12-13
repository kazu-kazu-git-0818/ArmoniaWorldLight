using UnityEngine;

public sealed class PrismEffectPreview : MonoBehaviour
{
    readonly MeshRenderer[] banks=new MeshRenderer[4];
    readonly Mesh[] meshes=new Mesh[4];
    Material material, barMaterial;
    Mesh barChassis, barLenses;
    MeshRenderer pixelBars,barCases;
    Mesh blinderMesh;
    MeshRenderer blinders;
    Material blinderMaterial;
    MaterialPropertyBlock blinderInk;
    Mesh washMesh;
    MeshRenderer washes;
    Material washMaterial;
    MaterialPropertyBlock washInk;
    Vector3 washWeights;
    float washStamp;
    bool washPrimed;
    MaterialPropertyBlock properties, barProperties;
    public void Init(Transform stage,int layer)
    {
        material=new Material(Resources.Load<Shader>("EncoreStageFX"));
        properties=new MaterialPropertyBlock();
        blinderInk=new MaterialPropertyBlock();
        washInk=new MaterialPropertyBlock();
        for(int i=0;i<4;i++){
            meshes[i]=PrismEffectMesh.Make(i);
            banks[i]=PrismEffectMesh.Place(stage,layer,meshes[i],material,"Stage FX "+i);
        }
        barProperties = new MaterialPropertyBlock();
        barChassis = RibbonBarGeometry.Build(false);
        barLenses = RibbonBarGeometry.Build(true);
        barMaterial = new Material(Resources.Load<Shader>("RibbonBar"));
        var caseMaterial = Resources.Load<Material>("PLView/World/Graphite");
        barCases=RibbonBarGeometry.Place(stage, layer, barChassis, caseMaterial);
        pixelBars = RibbonBarGeometry.Place(stage, layer, barLenses, barMaterial);
        blinderMesh=ArmoniaBlinderGeometry.Build();
        blinderMaterial=new Material(Resources.Load<Shader>("ArmoniaBlinders"));
        blinders=RibbonBarGeometry.Place(stage,layer,blinderMesh,blinderMaterial);
        blinders.name="Audience blinders";
        washMesh=ArmoniaWashGeometry.Build();
        washMaterial=new Material(Resources.Load<Shader>("ArmoniaWash"));
        washes=RibbonBarGeometry.Place(stage,layer,washMesh,washMaterial);
        washes.name="Stage washes";
    }

    internal void FitVenue(Vector3 scale,Vector3 offset)
    {
        foreach(var bank in banks) {bank.transform.localScale=scale;bank.transform.localPosition=offset;}
        barCases.transform.localScale=pixelBars.transform.localScale=scale;
        barCases.transform.localPosition=pixelBars.transform.localPosition=offset;
        blinders.transform.localScale=scale;
        blinders.transform.localPosition=offset;
        washes.transform.localScale=scale;
        washes.transform.localPosition=offset;
    }

    readonly int[] conductor=new int[32];
    internal EnsemblePreviewFrame ensemble;
    int washEnRevision=-1,barEnRevision=-1;
    public void Apply(byte[] data)
    {
        ArmoniaPreviewPatch.ReadConductor(data,conductor);
        double tick=Time.realtimeSinceStartupAsDouble;
        int mask=data[4]>=3 ? data[24]>>4 : 0;
        if ((data[27]&1)!=0 || data[13]==0 || ConductorOptics.Gate(conductor,6,tick)==0) mask=0;
        float position = (data[7]*256+data[8])%3072+data[9]/256f;
        float master=(data[27]&1)==0 ? data[13]*.01f : 0f;
        float level=ConductorOptics.Gate(conductor,4,tick)*master*ArmoniaPreviewPatch.At(data,4)*.01f;
        int exchange=ArmoniaPreviewPatch.At(data,15);
        blinderInk.SetVector("_Output",new Vector4(level*ArmoniaMix.BlinderGain(position,exchange,data[10],false),
            level*ArmoniaMix.BlinderGain(position,exchange,data[10],true),0,0));
        blinderInk.SetColor("_Gel",ArmoniaMix.Gel(ArmoniaPreviewPatch.At(data,6),ArmoniaPreviewPatch.At(data,16),2,new Color(1,.68f,.36f)));
        ConductorOptics.Surface(blinderInk,conductor,4,position);
        ConductorOptics.ShaderPalette(blinderInk,conductor,position);
        blinders.SetPropertyBlock(blinderInk);
        properties.SetFloat("_Beat",position);
        properties.SetFloat("_Level",data[13]/100f);
        for(int i=0;i<4;i++) {
            banks[i].enabled=(mask&(1<<i))!=0;
            if(banks[i].enabled) banks[i].SetPropertyBlock(properties);
        }
        bool extended = data[4] >= 5;
        int mode = extended ? (data[25] >> 2) & 3 : 0;
        int scheme = extended ? (data[25] >> 5) & 3 : 0;
        int flash = extended && (data[25] & 16) != 0 ? 100 : 0;
        int bloom = extended ? (data[12] >> 3) * 5 : 50;
        int bar=ArmoniaPreviewPatch.At(data,3), mood=ArmoniaPreviewPatch.At(data,6), saturation=ArmoniaPreviewPatch.At(data,16);
        float now=Time.unscaledTime;
        var nextWash=ArmoniaWashLook.BankWeights(data[10]);
        washWeights=washPrimed ? Vector3.Lerp(washWeights,nextWash,1f-Mathf.Exp(-3f*(now-washStamp))) : nextWash;
        washPrimed=true;
        washStamp=now;
        float motion=data.Length>30 && (data[28]&7)!=0 ? data[30]*.01f : 0f;
        ArmoniaWashLook.Write(washInk,washWeights,ConductorOptics.Gate(conductor,1,tick)*master*ArmoniaPreviewPatch.At(data,1)*.01f,
            data[16],scheme,mood,saturation,conductor[31] < 3 ? exchange : 0,position,motion);
        ConductorOptics.Surface(washInk,conductor,1,position);
        ConductorOptics.ShaderPalette(washInk,conductor,position);
        if(ensemble!=null && washEnRevision!=ensemble.revision){EnsembleOptics.Upload(washInk,ensemble.tint,ensemble.attr,ensemble.trim);washEnRevision=ensemble.revision;}
        washes.SetPropertyBlock(washInk);
        pixelBars.enabled = (data[27] & 1) == 0 && ConductorOptics.Gate(conductor,3,tick)>0 && bar>0 && (data[13] > 0 || flash > 0);
        if (!pixelBars.enabled) return;
        RibbonBarLook.Write(barProperties, data[16], scheme, mode, data[13], bloom, flash, position);
        barProperties.SetFloat("_Level",data[13]*.01f*bar*.01f);barProperties.SetFloat("_Flash",flash*.01f*bar*.01f);
        barProperties.SetFloat("_Mood",mood);
        barProperties.SetColor("_MoodA",ArmoniaMix.Gel(mood,saturation,0,Color.white));
        barProperties.SetColor("_MoodB",ArmoniaMix.Gel(mood,saturation,1,Color.white));
        barProperties.SetColor("_MoodC",ArmoniaMix.Gel(mood,saturation,2,Color.white));
        ConductorOptics.Surface(barProperties,conductor,3,position);
        ConductorOptics.ShaderPalette(barProperties,conductor,position);
        if(ensemble!=null && barEnRevision!=ensemble.revision){EnsembleOptics.Upload(barProperties,ensemble.tint,ensemble.attr,ensemble.trim);barEnRevision=ensemble.revision;}
        pixelBars.SetPropertyBlock(barProperties);
    }

    void OnDestroy()
    {
        foreach(var mesh in meshes) if(mesh) Destroy(mesh);
        if(material) Destroy(material);
        if(barMaterial) Destroy(barMaterial);
        if(barChassis) Destroy(barChassis);
        if(barLenses) Destroy(barLenses);
        if(blinderMesh)Destroy(blinderMesh);
        if(blinderMaterial)Destroy(blinderMaterial);
        if(washMesh)Destroy(washMesh);
        if(washMaterial)Destroy(washMaterial);
    }
}

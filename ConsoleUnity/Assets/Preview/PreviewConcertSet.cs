using UnityEngine;

public partial class LiveStagePreview
{
    readonly Animator[] sceneMotors = new Animator[3];
    readonly MeshRenderer[][] scenePanels = new MeshRenderer[3][];
    static readonly string[] ScenicResources = { "ShowflowSets/Expo", "ShowflowSets/Wide", "ShowflowSets/Club" };
    Animator currentMotors;
    MeshRenderer[] currentPanels;
    MaterialPropertyBlock scenicInk;
    bool primedSet;
    float scenicEnergy, scenicLevel;
    Color scenicGel, scenicAccent;

    // The resources are extracted from the baked world prefab, including its pivots and clips.
    void InstallConcertPreview(int index, Vector3 lip)
    {
        if(currentMotors)currentMotors.gameObject.SetActive(false);
        if(!sceneMotors[index])
        {
            var source=Resources.Load<GameObject>(ScenicResources[index]);
            if(!source){Debug.LogError("Missing concert set "+ScenicResources[index]);return;}
            var instance=Instantiate(source, stage, false);
            instance.name="Concert preview "+index;
            instance.transform.localPosition=lip;
            foreach(var node in instance.GetComponentsInChildren<Transform>(true))node.gameObject.layer=Layer;
            sceneMotors[index]=instance.GetComponent<Animator>();
            scenePanels[index]=instance.GetComponentsInChildren<MeshRenderer>(true);
        }
        currentMotors=sceneMotors[index];currentPanels=scenePanels[index];
        currentMotors.gameObject.SetActive(!dark);primedSet=false;
    }

    void UpdateConcertPreview()
    {
        if(!currentMotors)return;
        if(currentMotors.gameObject.activeSelf==dark)currentMotors.gameObject.SetActive(!dark);
        if(dark) return;
        double beat=beatBase+(Time.realtimeSinceStartupAsDouble-beatStamp)*bpm/60d;
        float energy=dance==0?0f:look==0?1f:look>=4?3f:2f;
        float mix=primedSet?1f-Mathf.Exp(-Time.deltaTime*bpm/60f*3.5f):1f;
        Color gel=PrismColors.Base(palette);
        int scheme=state[4]>=5?(state[25] >> 5)&3:0;
        scenicEnergy=Mathf.Lerp(scenicEnergy,energy,mix);scenicLevel=Mathf.Lerp(scenicLevel,strength,mix);
        Color baseGel=ArmoniaMix.Gel(this.mix[6],this.mix[16],0,PrismColors.Gel(palette,scheme,0,6,gel));
        Color accent=ArmoniaMix.Gel(this.mix[6],this.mix[16],2,PrismColors.Gel(palette,scheme,2,6,Color.Lerp(gel,Color.white,.28f)));
        scenicGel=Color.Lerp(scenicGel,ConductorOptics.Tint(conductor,baseGel,0,3,(float)beat),mix);
        scenicAccent=Color.Lerp(scenicAccent,ConductorOptics.Tint(conductor,accent,2,3,(float)beat),mix);
        currentMotors.SetFloat("Energy",scenicEnergy);
        currentMotors.SetFloat("Phrase",Mathf.Repeat((float)(beat%3072d),16)/16);
        scenicInk.SetFloat("_Level",scenicLevel);scenicInk.SetColor("_Gel",scenicGel);scenicInk.SetColor("_Accent",scenicAccent);
        foreach(var panel in currentPanels)panel.SetPropertyBlock(scenicInk);
        primedSet=true;
    }
}

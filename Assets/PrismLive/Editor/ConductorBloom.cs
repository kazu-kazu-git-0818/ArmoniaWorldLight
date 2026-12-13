using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UdonSharpEditor;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using VRC.SDK3.Components;

public static class ConductorBloom
{
    public const string ProfilePath="Assets/PrismLive/Art/Concert Bloom.asset";
    const string ResourcesPath="Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset";
    public static PostProcessProfile Profile()
    {
        var profile=AssetDatabase.LoadAssetAtPath<PostProcessProfile>(ProfilePath);
        if(!profile)
        {
            profile=ScriptableObject.CreateInstance<PostProcessProfile>();
            AssetDatabase.CreateAsset(profile,ProfilePath);
        }
        if(!profile.TryGetSettings<Bloom>(out var bloom))
        {
            bloom=profile.AddSettings<Bloom>();
            bloom.name="Concert highlights";
            AssetDatabase.AddObjectToAsset(bloom,profile);
        }
        bloom.enabled.Override(true);
        bloom.threshold.Override(1.07f);
        bloom.softKnee.Override(.35f);
        bloom.intensity.Override(2.25f);
        bloom.diffusion.Override(4f);
        bloom.clamp.Override(3.6f);
        bloom.fastMode.Override(true);
        EditorUtility.SetDirty(bloom);
        EditorUtility.SetDirty(profile);
        return profile;
    }
    static RuntimeAnimatorController FadeControl()
    {
        const string clipPath="Assets/PrismLive/Art/Bloom level.anim";
        const string path="Assets/PrismLive/Art/Concert bloom.controller";
        var existing=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if(existing)return existing;
        var clip=new AnimationClip{name="Bloom level",frameRate=30};
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("",typeof(PostProcessVolume),"weight"),AnimationCurve.Linear(0,0,1,1));
        AssetDatabase.CreateAsset(clip,clipPath);
        var controller=AnimatorController.CreateAnimatorControllerAtPath(path);
        var state=controller.layers[0].stateMachine.AddState("Bloom");state.motion=clip;
        return controller;
    }
    public static bool EnsureVolume(GameObject root,PostProcessProfile profile)
    {
        var panel=root.GetComponentInChildren<ConductorPanel>(true);
        var volume=root.GetComponentsInChildren<PostProcessVolume>(true).FirstOrDefault(v=>v.sharedProfile==profile);
        if(!volume)
        {
            var host=new GameObject("Concert bloom");
            host.transform.SetParent(root.GetComponentInChildren<PrismDesk>(true).transform,false);
            volume=host.AddComponent<PostProcessVolume>();volume.isGlobal=true;volume.priority=1;volume.weight=1;volume.sharedProfile=profile;
        }
        if(panel.bloomFader && panel.bloomFader.runtimeAnimatorController)return false;
        var anim=volume.GetComponent<Animator>();if(!anim)anim=volume.gameObject.AddComponent<Animator>();
        anim.runtimeAnimatorController=FadeControl();anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        panel.bloomFader=anim;
        UdonSharpEditorUtility.CopyProxyToUdon(panel);
        var udon=UdonSharpEditorUtility.GetBackingUdonBehaviour(panel);
        EditorUtility.SetDirty(panel);EditorUtility.SetDirty(udon);
        if(PrefabUtility.IsPartOfPrefabInstance(panel)){PrefabUtility.RecordPrefabInstancePropertyModifications(panel);PrefabUtility.RecordPrefabInstancePropertyModifications(udon);}
        return true;
    }
    public static PostProcessLayer OnCamera(Camera cam)
    {
        if(!cam)throw new InvalidDataException("Missing audience camera");
        var layer=cam.GetComponent<PostProcessLayer>();
        if(!layer)layer=cam.gameObject.AddComponent<PostProcessLayer>();
        var resources=AssetDatabase.LoadAssetAtPath<PostProcessResources>(ResourcesPath);
        if(!resources)throw new InvalidDataException(ResourcesPath);
        layer.Init(resources);
        layer.volumeLayer=1;layer.volumeTrigger=cam.transform;
        layer.antialiasingMode=PostProcessLayer.Antialiasing.None;
        layer.finalBlitToCameraTarget=false;
        cam.allowHDR=true;
        if(!Application.isPlaying)
        {
            EditorUtility.SetDirty(layer);EditorUtility.SetDirty(cam);
            if(PrefabUtility.IsPartOfPrefabInstance(layer))PrefabUtility.RecordPrefabInstancePropertyModifications(layer);
            if(PrefabUtility.IsPartOfPrefabInstance(cam))PrefabUtility.RecordPrefabInstancePropertyModifications(cam);
        }
        return layer;
    }
    public static void ConnectAudienceCameras(GameObject[] roots)
    {
        var cameras=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true));
        var descriptor=roots.SelectMany(r=>r.GetComponentsInChildren<VRCSceneDescriptor>(true)).Single();
        OnCamera(descriptor.ReferenceCamera.GetComponent<Camera>());
        OnCamera(cameras.Single(c=>c.name=="Rear programme camera"));
        if(roots.SelectMany(r=>r.GetComponentsInChildren<PostProcessVolume>(true)).Count(v=>v.sharedProfile && AssetDatabase.GetAssetPath(v.sharedProfile)==ProfilePath)!=1)
            throw new InvalidDataException("Expected one concert bloom volume per venue");
    }
}

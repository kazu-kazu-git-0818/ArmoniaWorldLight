using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

// Preserve all serialized VRSL/Udon renderer and constraint references; update
// the geometry and finish on those renderers, including earlier saved venue kits.
public static class PrismAtelierFixtures
{
    const string Folder="Assets/PrismLive/Art";
    static readonly Dictionary<string,Object> assets=new Dictionary<string,Object>();
    static T Store<T>(T source,string extension) where T:Object
    {
        string path=Folder+"/"+source.name+extension;
        if(assets.TryGetValue(path,out var cached)&&cached)return (T)cached;
        var saved=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!saved)
        {
            saved=Object.Instantiate(source);saved.name=source.name;AssetDatabase.CreateAsset(saved,path);
        }
        else { EditorUtility.CopySerialized(source,saved);EditorUtility.SetDirty(saved); }
        assets[path]=saved;return saved;
    }
    static bool Set(MeshFilter filter,Mesh mesh,Material material)
    {
        var renderer=filter.GetComponent<MeshRenderer>();
        bool changed=false;
        if(filter.sharedMesh!=mesh)
        {
            filter.sharedMesh=mesh;EditorUtility.SetDirty(filter);PrefabUtility.RecordPrefabInstancePropertyModifications(filter);changed=true;
        }
        if(material && renderer.sharedMaterial!=material)
        {
            renderer.sharedMaterial=material;EditorUtility.SetDirty(renderer);PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);changed=true;
        }
        return changed;
    }
    public static void DressNative(Transform fixture,bool wash)
    {
        foreach(var f in fixture.GetComponentsInChildren<MeshFilter>(true))
            if(PrismFixtureModels.PartOf(f.name,out var part))
                Set(f,Store(PrismFixtureModels.Native(wash,part),".asset"),Store(PrismFixtureModels.NativeMaterial(),".mat"));
    }
    static int Fit(GameObject root)
    {
        int changed=0;
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(PrismFixtureModels.PartOf(filter.name,out var part))
            {
                bool wash=filter.name.IndexOf("Wash",StringComparison.OrdinalIgnoreCase)>=0;
                if(Set(filter,Store(PrismFixtureModels.Native(wash,part),".asset"),Store(PrismFixtureModels.NativeMaterial(),".mat"))) changed++;
            }
            else if(filter.name=="Barrel and iris")
            {
                var optic=filter.transform.parent;
                if(!optic.name.StartsWith("Optic ")||!int.TryParse(optic.name.Substring(6),out int index)||index<1||index>24)
                    throw new InvalidDataException("Unexpected optical bank "+optic.name);
                if(Set(filter,Store(PrismFixtureModels.Bank((index-1)/6),".asset"),null))changed++;
            }
        }
        return changed;
    }
    static void FitPrefab(string path)
    {
        GameObject root=PrefabUtility.LoadPrefabContents(path);
        AssetDatabase.StartAssetEditing();
        try
        {
            try
            {
                if(Fit(root)==0)return;
                PrefabUtility.SaveAsPrefabAsset(root,path,out bool success);
                if(!success)throw new IOException(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        finally { AssetDatabase.StopAssetEditing(); }
    }
    const string SingleFolder="Assets/PrismLive/Prefabs/Fixtures";
    static string UnitTitle(bool wash)=>wash?"Seven Lens Wash":"Zoom Profile";
    static void FixturePreset(bool wash)
    {
        const string location=SingleFolder;
        if(!AssetDatabase.IsValidFolder(location))AssetDatabase.CreateFolder("Assets/PrismLive/Prefabs","Fixtures");
        string family=wash?"Washlight":"Spotlight";
        string path="Packages/com.acchosen.vr-stage-lighting/Runtime/Prefabs/AudioLink/VRSL-AudioLink-Mover-"+family+".prefab";
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(!source)throw new InvalidDataException(path);
        string title=UnitTitle(wash);
        var scene=EditorSceneManager.NewPreviewScene();
        AssetDatabase.StartAssetEditing();
        try
        {
            try
            {
                var unit=(GameObject)PrefabUtility.InstantiatePrefab(source,scene);
                unit.name=title; unit.transform.localPosition=Vector3.zero;
                DressNative(unit.transform,wash);
                PrefabUtility.SaveAsPrefabAsset(unit,location+"/"+title+".prefab",out bool saved);
                if(!saved)throw new IOException(title);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        finally { AssetDatabase.StopAssetEditing(); }
    }
    public static void VerifyDropIns()
    {
        var lines=new List<string>();
        foreach(bool wash in new[]{false,true})
        {
            string path=SingleFolder+"/"+UnitTitle(wash)+".prefab";
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!asset||PrefabUtility.GetPrefabAssetType(asset)!=PrefabAssetType.Variant)throw new InvalidDataException("Expected VRSL prefab variant: "+path);
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);
                var control=instance.GetComponent<VRSL.VRStageLighting_AudioLink_Static>();
                var head=instance.GetComponentInChildren<UnityEngine.Animations.AimConstraint>(true);
                var yoke=instance.GetComponentInChildren<UnityEngine.Animations.RotationConstraint>(true);
                var target=instance.transform.Find("PanTiltTarget");
                if(!control||control.objRenderers==null||control.objRenderers.Length!=5||!head||!yoke||!target||
                    !head.constraintActive||!yoke.constraintActive||head.sourceCount!=1||head.GetSource(0).sourceTransform!=target||
                    Vector3.Dot(head.aimVector,Vector3.forward)<.999f||yoke.sourceCount!=1||yoke.GetSource(0).sourceTransform!=head.transform)
                    throw new InvalidDataException("Incomplete pan/tilt or 5-pass wiring: "+path);
                int skins=0,beams=0;
                foreach(var pass in control.objRenderers)
                {
                    var filter=pass?pass.GetComponent<MeshFilter>():null;
                    if(!filter||!filter.sharedMesh||!pass.sharedMaterial)throw new InvalidDataException("Broken pass: "+path);
                    if(!PrismFixtureModels.PartOf(pass.name,out var joint)){beams++;continue;}
                    var expected=PrismFixtureModels.Native(wash,joint);
                    if(filter.sharedMesh.name!=expected.name||filter.sharedMesh.vertexCount!=expected.vertexCount||
                        !filter.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord3)||
                        pass.sharedMaterial.shader.name!="PrismLive/Arena lamp"||pass.sharedMaterial.GetFloat("_Native")<.5f)
                        throw new InvalidDataException("Incorrect production shell or finish: "+path+" "+joint);
                    skins++;
                }
                if(skins!=3||beams!=2)throw new InvalidDataException("Expected three mechanical and two optical passes: "+path);
                lines.Add(UnitTitle(wash)+" | instantiated saved VRSL variant | 3 mechanical parts / 2 optical passes | target / tilt / pan linked");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        Directory.CreateDirectory("QA/Atelier");
        File.WriteAllLines("QA/Atelier/FixtureDropIns.txt",lines);
    }
    [MenuItem("ArmoniaWorldLight/灯体/筐体を全会場に適用")]
    public static void Install()
    {
        assets.Clear();
        for(int i=0;i<4;i++)Store(PrismFixtureModels.Bank(i),".asset");
        foreach(bool wash in new[]{false,true})
            foreach(PrismFixtureShell.Joint part in Enum.GetValues(typeof(PrismFixtureShell.Joint)))
                Store(PrismFixtureModels.Native(wash,part),".asset");
        Store(PrismFixtureModels.NativeMaterial(),".mat");
        AssetDatabase.SaveAssets();
        FixturePreset(false); FixturePreset(true);
        VerifyDropIns();
        string folder="Assets/PrismLive/VenueKits/";
        FitPrefab("Assets/PrismLive/Prefabs/PrismLive Desk and Rig.prefab");
        for(int i=0;i<3;i++)FitPrefab(folder+PrismVenueRigLayouts.Codes[i]+"Rig.prefab");
        for(int i=0;i<3;i++)FitPrefab(folder+"Stages/"+PrismVenueRigLayouts.StageNames[i]+".prefab");
        foreach(string path in Directory.GetFiles(folder+"WideStages","*.prefab"))FitPrefab(path.Replace('\\','/'));
        PrismRearLights.RefreshContactOptics();
        var previous=EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach(string path in Directory.GetFiles("Assets/PrismLive/Scenes","*.unity"))
            {
                var scene=EditorSceneManager.OpenScene(path.Replace('\\','/'),OpenSceneMode.Single);
                int changed=0;
                foreach(var root in scene.GetRootGameObjects())changed+=Fit(root);
                if(changed>0&&!EditorSceneManager.SaveScene(scene))throw new IOException(path);
            }
        }
        finally { if(previous.Length>0 && !string.IsNullOrEmpty(previous[0].path))EditorSceneManager.RestoreSceneManagerSetup(previous); }
        AssetDatabase.SaveAssets();
        Debug.Log("Atelier housings installed. Existing pan, tilt, volume and projector components retained.");
    }
}
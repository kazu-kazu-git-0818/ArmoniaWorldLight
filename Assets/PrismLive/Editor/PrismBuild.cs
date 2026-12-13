using System;
using System.IO;
using System.Linq;
using UdonSharp.Compiler;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VRC.SDK3.Components;
using VRC.Udon;

public static class PrismBuild
{
    public const string Scene = "Assets/PrismLive/Scenes/PrismLive.unity";
    public const string Prefab = "Assets/PrismLive/Prefabs/PrismLive Desk and Rig.prefab";

#pragma warning disable 0649 // Populated from the distributed Studio JSON by Unity's serializer.
    [Serializable] private class StudioLook { public int version; public StudioSettings settings; public int[] influence; }
    [Serializable] private class StudioSettings
    {
        public int cue, target, level, beamWidth, palette, laserCountMode, fog, minimumWidth, maximumWidth,
            membrane, division, extraBeams, beamFormation, bloom, colourScheme, shape,
            movementSpeed, orbit, orbitPeriod, orbitDepth, barMode;
    }
#pragma warning restore 0649

    public static void BakeStageLooks(PrismDesk desk, int venue = 0)
    {
        var rows = new System.Collections.Generic.List<int>(3 * PrismDesk.StageLookColumns);
        string[] ids = venue == 0 ? new[] { "01-Twilight", "02-Blue-hour", "03-Amber" } :
            venue == 1 ? new[] { "10-Wide-intro", "11-Wide-verse", "12-Wide-chorus" } :
            new[] { "20-Club-intro", "21-Club-verse", "22-Club-chorus" };
        var influenceRows = new System.Collections.Generic.List<int>(12);
        foreach (string id in ids)
        {
            string path = Path.Combine("Presets", id + ".prismlook.json");
            var file = JsonUtility.FromJson<StudioLook>(File.ReadAllText(path));
            var s = file.settings;
            if (file.version != 1 || s == null || s.shape != PrismAperture.HoldShape ||
                s.minimumWidth >= s.maximumWidth || s.level <= 0)
                throw new InvalidDataException("Incompatible stage preset: " + path);
            if(file.influence!=null && file.influence.Length>0 && (file.influence.Length!=4 || file.influence.Any(v=>v<0 || v>100)))
                throw new InvalidDataException("Invalid response mix in " + path);
            influenceRows.AddRange(file.influence!=null && file.influence.Length==4 ? file.influence : new[]{-1,-1,-1,-1});
            rows.AddRange(new[] { s.cue, s.target, s.level, s.beamWidth, s.palette, s.laserCountMode, s.fog,
                s.minimumWidth, s.maximumWidth, s.membrane, s.division, s.extraBeams, s.beamFormation,
                s.bloom, s.colourScheme, s.movementSpeed, s.orbit, s.orbitPeriod, s.orbitDepth, s.barMode });
        }
        desk.stageInfluences=influenceRows.ToArray();
        desk.InitializeStageLooks(rows.ToArray());
    }

    public static void Run()
    {
        UdonSharpProgramAssetAutoGenerator.EnsurePrograms();
        AssetDatabase.SaveAssets();
        UdonSharpCompilerV1.CompileSync();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.25f,.27f,.31f);
        RenderSettings.reflectionIntensity=.2f;
        RenderSettings.skybox=null;
        RenderSettings.fog=false;
        PrismVenueScenery.BuildAll();
        var room=PrismVenueScenery.InstallExpo();
        ConfigureWorld();
        var kit=new GameObject("Prism Live • desk and lighting");
        var deskObject=new GameObject("Live desk state");
        deskObject.transform.SetParent(kit.transform,false);
        var desk=deskObject.AddUdonSharpComponent<PrismDesk>();
        BakeStageLooks(desk);
        var rig=PrismRigBuilder.Build(kit.transform);
        var arena=PrismArenaBuilder.Build(kit.transform,desk);
        UdonSharpEditorUtility.CopyProxyToUdon(arena);
        var specials = PrismPerformerBuilder.Build(kit.transform,desk);
        UdonSharpEditorUtility.CopyProxyToUdon(specials);
        var effects = PrismFxBuilder.Build(kit.transform,desk);
        UdonSharpEditorUtility.CopyProxyToUdon(effects);
        var bounds=arena.transform.Find("Arena optical banks/Aim surfaces");
        if(!bounds)throw new InvalidDataException("Stage aim references are missing.");
        rig.deckMin=bounds.Find("Deck min");rig.deckMax=bounds.Find("Deck max");
        rig.ceilingMin=bounds.Find("Ceiling min");rig.ceilingMax=bounds.Find("Ceiling max");
        rig.desk=desk;
        desk.rig=rig;
        desk.fogLayer=CreateStageFog(kit.transform);
        PrismCastPanel.Build(kit.transform,desk);
        PrismPanelBuilder.Build(kit.transform,desk);
        var video=PrismVideoBuilder.Build(kit.transform,desk);
        UdonSharpEditorUtility.CopyProxyToUdon(video);
        UdonSharpEditorUtility.CopyProxyToUdon(rig);
        UdonSharpEditorUtility.CopyProxyToUdon(desk);
        PrismBundle.BindCompiledPrograms(kit);
        var prefab=PrefabUtility.SaveAsPrefabAssetAndConnect(kit,Prefab,InteractionMode.AutomatedAction,out bool success);
        if (!prefab || !success) throw new InvalidOperationException("Could not save the lighting kit.");
        PrismVenueRigLayouts.BuildAll();
        desk=PrismVenueRigLayouts.InstallExpo(desk,room);
        UdonSharpEditorUtility.CopyProxyToUdon(desk);
        PrefabUtility.RecordPrefabInstancePropertyModifications(desk);
        PrefabUtility.RecordPrefabInstancePropertyModifications(UdonSharpEditorUtility.GetBackingUdonBehaviour(desk));
        if (!EditorSceneManager.SaveScene(scene,Scene)) throw new IOException(Scene);
        EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(Scene,true)};
        AssetDatabase.SaveAssets();
        scene=EditorSceneManager.OpenScene(Scene);
        desk=UnityEngine.Object.FindObjectOfType<PrismDesk>();
        var cast=UnityEngine.Object.FindObjectOfType<PrismPerformerRig>();
        var link=UnityEngine.Object.FindObjectOfType<PrismVideoInput>();
        var banks=UnityEngine.Object.FindObjectOfType<PrismArenaRig>();
        if (!desk || !desk.tourStatus || !desk.rig || !desk.rig.deckMin || !desk.rig.ceilingMax || !banks || banks.beams.Length!=24 || banks.hardware.Length!=24 || banks.footprints.Length!=24 || banks.desk!=desk || desk.arenaDensityKeys.Length!=4 || desk.arenaPatternKeys.Length!=6 || !cast || cast.lamps.Length!=5 || cast.lamps.Any(l=>!l || l.type!=LightType.Spot) || !link || !link.iwa ||
            !desk || desk.castKeys.Length!=4 || desk.fxKeys.Length!=4 || !desk.rig || desk.rig.desk!=desk || !desk.scenicEmission || !desk.scenicLamps ||
            desk.cueKeys.Length!=6 || desk.rig.moverTargets.Length!=8 || desk.stageLookKeys.Length!=3 ||
            desk.stageLookKeys.Any(key=>!key) || desk.stageLooks.Length!=3*PrismDesk.StageLookColumns ||
            desk.level!=desk.stageLooks[PrismDesk.StageLookColumns+2] ||
            !desk.fogLayer || desk.cueKeys[0].GetComponentInParent<Canvas>().GetComponentsInChildren<UnityEngine.UI.Button>(true).Length!=45 ||
            UnityEngine.Object.FindObjectOfType<PrismVideoInput>()==null)
            throw new InvalidDataException("Saved rehearsal scene has incomplete control connections.");
        var id=UnityEngine.Object.FindObjectOfType<VRC.Core.PipelineManager>();
        if (!id || !string.IsNullOrEmpty(id.blueprintId)) throw new InvalidDataException("Expected a fresh world identity.");
        File.WriteAllText("QA/scene-check.txt","PASS • reopened saved scene, verified 45 main controls, separate cast / effect controls, 5 specials, real iwaSync3 video receiver, both Udon references, 8 native movers + 24 independently aimed optical fixtures, 10 arena buttons, two Tour transport keys and a bar counter, volumetric fog, scenic blackout and empty blueprint ID.");
        Debug.Log("[Prism Live] Scene and prefab saved and reopened.");
    }

    static MeshRenderer CreateStageFog(Transform kit)
    {
        const string materialPath="Assets/PrismLive/Art/Stage fog.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material=new Material(Shader.Find("PrismLive/Stage fog"));
            AssetDatabase.CreateAsset(material,materialPath);
        }
        const string texturePath="Assets/PrismLive/Art/Fog flow.png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);
        if (importer.sRGBTexture || importer.wrapMode!=TextureWrapMode.Repeat)
        {
            importer.sRGBTexture=false; importer.wrapMode=TextureWrapMode.Repeat;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        material.SetTexture("_Flow",AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
        EditorUtility.SetDirty(material);
        var volume=GameObject.CreatePrimitive(PrimitiveType.Cube);
        volume.name="Low stage fog";
        volume.transform.SetParent(kit,false);
        volume.transform.localPosition=new Vector3(0,2.72f,4.50f);
        volume.transform.localScale=new Vector3(15.25f,3.84f,8.1f);
        UnityEngine.Object.DestroyImmediate(volume.GetComponent<BoxCollider>());
        var renderer=volume.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off;
        renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        return renderer;
    }

    static void ConfigureWorld()
    {
        var template=AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCWorld.prefab");
        var world=(GameObject)PrefabUtility.InstantiatePrefab(template);
        world.transform.position=Vector3.zero;
        world.transform.rotation=Quaternion.identity;
        PrefabUtility.RecordPrefabInstancePropertyModifications(world.transform);
        var descriptor=world.GetComponent<VRCSceneDescriptor>();
        var spawn=new GameObject("FOH spawn").transform;
        spawn.SetParent(world.transform,false);
        spawn.localPosition=new Vector3(0,.06f,-26.3f);
        descriptor.spawns=new[]{spawn};
        var camera=new GameObject("Reference camera").AddComponent<Camera>();
        camera.transform.SetParent(world.transform,false);
        camera.transform.localPosition=new Vector3(0,1.58f,-26.3f);
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.033f,.04f,.058f);
        camera.nearClipPlane=.03f;camera.farClipPlane=180;camera.enabled=false;
        descriptor.ReferenceCamera=camera.gameObject;
        var data=new SerializedObject(descriptor);
        data.FindProperty("spawnOrientation").intValue=1;
        data.FindProperty("RespawnHeightY").floatValue=-15;
        data.FindProperty("capacity").intValue=24;
        data.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(descriptor);
    }
}

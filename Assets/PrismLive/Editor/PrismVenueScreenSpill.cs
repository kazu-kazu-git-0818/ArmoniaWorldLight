using System;
using UnityEditor;
using UnityEngine;
using UdonSharpEditor;
using VRCLightVolumes;

public static class PrismVenueScreenSpill
{
    const string Folder = "Assets/PrismLive/VenueKits/Screen lighting";

    public static void Build(int venue, Transform stageLip)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/PrismLive/VenueKits", "Screen lighting");
        var input = stageLip.GetComponentInChildren<PrismVideoInput>(true);
        if (!input || !input.cleanScreen) throw new InvalidOperationException("Missing live program screen");
        var screen = input.cleanScreen.transform;
        Vector3 dimensions = screen.lossyScale;
        string code = PrismVenueRigLayouts.Codes[venue];
        var picture = MaterialAsset(code + " program screen", input.cleanScreen.sharedMaterial.shader);
        picture.CopyPropertiesFromMaterial(input.cleanScreen.sharedMaterial);
        picture.SetFloat("_ScreenAspect", Mathf.Abs(dimensions.x / dimensions.y));
        EditorUtility.SetDirty(picture);
        input.cleanScreen.sharedMaterial = picture;
        PrefabUtility.RecordPrefabInstancePropertyModifications(input.cleanScreen);

        var root = new GameObject("Video light | " + code);
        root.transform.SetPositionAndRotation(screen.position, screen.rotation);
        var manager = root.AddUdonSharpComponent<LightVolumeManager>();
        // Two stationary rectangular sources. The program updates only their colour.
        manager.Clustering = false;
        manager.AutoUpdateVolumes = false;
        manager.AutoUpdateTextures = false;
        manager.LightsBrightnessCutoff = .035f;
        manager.LightProbesBlending = true;
        var driver = root.AddUdonSharpComponent<PrismVenueScreenLight>();
        driver.input = input;
        driver.average = MaterialAsset("Video two-zone sampler", Shader.Find("PrismLive/Venue Screen Average"));
        driver.strength = venue == 2 ? 1.35f : 1.85f;
        driver.left = Emitter(root.transform, manager, dimensions, -1);
        driver.right = Emitter(root.transform, manager, dimensions, 1);
        manager.PointLightVolumeInstances = new[] {driver.left, driver.right};
        UdonSharpEditorUtility.CopyProxyToUdon(manager);
        UdonSharpEditorUtility.CopyProxyToUdon(driver);

        var scenery = stageLip.Find(code + "Scenery");
        if (!scenery) throw new InvalidOperationException("Cannot find scenery " + code);
        // Apply to receivers on these scene instances so the stage kit keeps its original materials.
        foreach (string name in new[] {"Audience floor", "Stage deck", "House wall -1", "House wall 1", "Upstage wall", "House rear"})
        {
            var part = scenery.Find(name);
            if (!part) throw new InvalidOperationException("Missing screen light receiver " + name);
            var renderer = part.GetComponent<MeshRenderer>();
            var original = renderer.sharedMaterial;
            var receiver = MaterialAsset(original.name + (name == "Audience floor" ? " floor receiver" : " video receiver"), Shader.Find("Light Volume Samples/Light Volume PBR"));
            receiver.CopyPropertiesFromMaterial(original);
            receiver.SetFloat("_PointLightVolumesShading", 1f);
            receiver.SetFloat("_Glossiness", name == "Audience floor" ? .44f : original.GetFloat("_Glossiness"));
            receiver.EnableKeyword("_SPECULARS_ON");
            EditorUtility.SetDirty(receiver);
            renderer.sharedMaterial = receiver;
            if (PrefabUtility.IsPartOfPrefabInstance(renderer)) PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            if (!part.gameObject.activeSelf)
            {
                var reveal = stageLip.Find("Venue circulation/Door reveal");
                if (!reveal) throw new InvalidOperationException("Opened wall has no doorway panels");
                foreach (var panel in reveal.GetComponentsInChildren<MeshRenderer>())
                    if (panel.sharedMaterial == original) panel.sharedMaterial = receiver;
            }
        }
    }

    static PointLightVolumeInstance Emitter(Transform screen, LightVolumeManager manager, Vector3 size, int side)
    {
        var go = new GameObject(side < 0 ? "Screen wash - left" : "Screen wash - right");
        var pos = go.transform;
        pos.SetParent(screen, false);
        pos.localPosition = new Vector3(side * size.x * .25f, 0, -.045f);
        pos.localRotation = Quaternion.Euler(0, 180, 0);
        pos.localScale = new Vector3(size.x * .5f, size.y, 1);
        var light = go.AddUdonSharpComponent<PointLightVolumeInstance>();
        light.SetAreaLight();
        light.LightVolumeManager = manager;
        light.ShadingStrength = .85f;
        light.Intensity = 0;
        light.Color = Color.white;
        UdonSharpEditorUtility.CopyProxyToUdon(light);
        return light;
    }

    static Material MaterialAsset(string name, Shader shader)
    {
        if (!shader) throw new InvalidOperationException("Screen lighting shader missing for " + name);
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }
}

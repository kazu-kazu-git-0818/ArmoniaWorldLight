using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UdonSharpEditor;

public static class PrismRearLights
{
    const string Dir = "Assets/PrismLive/VenueKits/Truss lights";
    [MenuItem("ArmoniaWorldLight/Venues/Rebuild moving optics meshes")]
    public static void RefreshContactOptics()
    {
        for (int venue=0;venue<PrismVenueRigLayouts.Codes.Length;venue++)
        {
            Mesh[] meshes=PrismRearGeometry.Build(venue);
            foreach (var mesh in meshes)
            {
                string path=Dir+"/"+PrismVenueRigLayouts.Codes[venue]+" "+mesh.name+".asset";
                var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!saved) throw new InvalidOperationException("Missing fixture mesh: "+path);
                EditorUtility.CopySerialized(mesh,saved);
                EditorUtility.SetDirty(saved);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
        AssetDatabase.SaveAssets();
    }
    public static void Build(int venue, Transform stage)
    {
        if (!AssetDatabase.IsValidFolder(Dir))
            AssetDatabase.CreateFolder("Assets/PrismLive/VenueKits","Truss lights");
        string code = PrismVenueRigLayouts.Codes[venue];
        var root = new GameObject("Wide trusses | 32 overhead fixtures");
        root.transform.SetParent(stage,false);
        Mesh[] meshes=PrismRearGeometry.Build(venue);
        var driver=root.AddUdonSharpComponent<PrismRearRig>();
        driver.desk=stage.GetComponentInChildren<PrismDesk>(true);
        driver.plot=PrismRearGeometry.Plot(venue);
        var wash=PrismRearGeometry.HouseWash(venue);
        for (int i=0;i<3;i++)
        {
            var mesh=i==2 ? wash : meshes[i];
            string path=Dir+"/"+code+" "+mesh.name+".asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!saved) { AssetDatabase.CreateAsset(mesh,path); saved=mesh; }
            else { EditorUtility.CopySerialized(mesh,saved); UnityEngine.Object.DestroyImmediate(mesh); EditorUtility.SetDirty(saved); }
            string materialPath=Dir+(i==0?"/Moving housings.mat":i==1?"/Volumetric light.mat":"/Audience wash.mat");
            var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                var shader=Shader.Find(i==0?"PrismLive/Rear truss heads":i==1?"PrismLive/Rear truss optics":"PrismLive/House side wash");
                if (!shader) throw new InvalidOperationException(materialPath);
                material=new Material(shader); AssetDatabase.CreateAsset(material,materialPath);
            }
            var renderer=PrismRearGeometry.Part(root.transform,saved,material,root.layer);
            if (i==0) driver.heads=renderer; else if(i==1) driver.optics=renderer; else driver.houseWash=renderer;
        }
        string[] labels={"キュー連動","16灯","36灯","64灯"};
        for(int i=0;i<labels.Length;i++)
        {
            Text label=driver.desk.arenaDensityKeys[i].GetComponentInChildren<Text>(true);
            if (!label) throw new InvalidOperationException("Missing lamp count label");
            label.text=labels[i]; PrefabUtility.RecordPrefabInstancePropertyModifications(label);
        }
        UdonSharpEditorUtility.CopyProxyToUdon(driver);
    }
}

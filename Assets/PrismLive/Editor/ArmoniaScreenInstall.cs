using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UdonSharpEditor;

public static class ArmoniaScreenInstall
{
    const string Folder="Assets/PrismLive/VenueKits/Screen lighting";
    internal const string ShaderName="ArmoniaWorldLight/Stage video receiver";

    public static void Apply(Scene scene)
    {
        var driver=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<PrismVenueScreenLight>(true)).Single();
        var shader=Shader.Find(ShaderName);
        if(!shader)throw new InvalidOperationException("Missing screen spill shader");
        var receivers=new List<Renderer>();
        foreach(var mesh in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)))
        {
            var materials=mesh.sharedMaterials;
            bool hasScreen=false,changed=false;
            for(int i=0;i<materials.Length;i++)
            {
                var old=materials[i];
                if(!old || !AssetDatabase.GetAssetPath(old).StartsWith(Folder+"/",StringComparison.Ordinal) ||
                    !old.name.EndsWith(" receiver",StringComparison.Ordinal))continue;
                if(old.shader.name==ShaderName){hasScreen=true;continue;}
                if(old.shader.name!="Light Volume Samples/Light Volume PBR")continue;
                string path=Folder+"/Armonia "+old.name+".mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material)
                {
                    material=new Material(shader);material.CopyPropertiesFromMaterial(old);
                    AssetDatabase.CreateAsset(material,path);
                }
                materials[i]=material;hasScreen=changed=true;
            }
            if(changed)
            {
                mesh.sharedMaterials=materials;
                EditorUtility.SetDirty(mesh);
                if(PrefabUtility.IsPartOfPrefabInstance(mesh))PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
            }
            if(hasScreen)receivers.Add(mesh);
        }
        if(receivers.Count<6)throw new InvalidOperationException(scene.name+" has only "+receivers.Count+" screen spill receivers");
        driver.stageReceivers=receivers.ToArray();
        UdonSharpEditorUtility.CopyProxyToUdon(driver);
        EditorUtility.SetDirty(driver);
        if(PrefabUtility.IsPartOfPrefabInstance(driver))PrefabUtility.RecordPrefabInstancePropertyModifications(driver);
    }
}

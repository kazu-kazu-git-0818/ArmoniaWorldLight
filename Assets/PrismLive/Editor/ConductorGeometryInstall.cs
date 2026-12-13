using System;
using UnityEditor;
using UnityEngine;

public static class ConductorGeometryInstall
{
    const string Art="Assets/PrismLive/Art/";

    [MenuItem("ArmoniaWorldLight/Conductor/Refresh fixture geometry")]
    public static void Apply()
    {
        for(int i=0;i<4;i++)Save(PrismFixtureModels.Bank(i).name,PrismFixtureModels.Bank(i));
        foreach(bool wash in new[]{false,true})
            foreach(PrismFixtureShell.Joint part in Enum.GetValues(typeof(PrismFixtureShell.Joint)))
            {
                var mesh=PrismFixtureModels.Native(wash,part);
                Save(mesh.name,mesh);
            }
        Save("Stage wash banks",ArmoniaWashGeometry.Build());
        Save("Audience blinder pods",ArmoniaBlinderGeometry.Build());
        PrismRearLights.RefreshContactOptics();
        AssetDatabase.SaveAssets();
    }

    static void Save(string name,Mesh generated)
    {
        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(Art+name+".asset");
        if(!saved)throw new InvalidOperationException("Missing fixture asset "+name);
        EditorUtility.CopySerialized(generated,saved);
        EditorUtility.SetDirty(saved);
    }
}

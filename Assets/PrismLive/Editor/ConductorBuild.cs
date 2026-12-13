using System;
using System.IO;
using System.Linq;
using UdonSharp.Compiler;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConductorBuild
{
    public static void SecondPass(){Install();RefreshOptics();}
    public static void RefreshOptics()
    {
        UdonSharpCompilerV1.CompileSync();
        ConductorGeometryInstall.Apply();
        ConductorWireAudit.Run();
        AssetDatabase.SaveAssets();
    }
    public static void Install()
    {
        Directory.CreateDirectory("QA/Conductor");
        UdonSharpProgramAssetAutoGenerator.EnsurePrograms();
        AssetDatabase.SaveAssets();
        UdonSharpCompilerV1.CompileSync();
        var profile=ConductorBloom.Profile();
        var dir=PrismVenueRigLayouts.Folder;
        var paths=new[]{PrismBuild.Prefab}
            .Concat(PrismVenueRigLayouts.Codes.Select(code=>dir+"/"+code+"Rig.prefab"))
            .Concat(PrismVenueRigLayouts.StageNames.Select(name=>dir+"/Stages/"+name+".prefab"))
            .Concat(Enumerable.Range(0,3).Select(PrismVenueWorlds.VariantPath))
            .Concat(new[]{dir+"/WideHall Chorus Edge.prefab"});
        foreach(var path in paths)
        {
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool installed=root.GetComponentInChildren<ConductorPanel>(true);
                ConductorSurface.Install(root);
                bool polished=ConductorSurface.Polish(root);
                bool bloomChanged=ConductorBloom.EnsureVolume(root,profile);
                if(!installed || bloomChanged || polished)
                {
                    bool ok;
                    AssetDatabase.StartAssetEditing();
                    try {PrefabUtility.SaveAsPrefabAsset(root,path,out ok);}finally{AssetDatabase.StopAssetEditing();}
                    if(!ok)throw new IOException(path);
                }
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();
        foreach(var i in Enumerable.Range(0,3))
        {
            var scene=EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(i));
            var roots=scene.GetRootGameObjects();
            var panel=roots.SelectMany(r=>r.GetComponentsInChildren<ConductorPanel>(true)).Single();
            if(!panel.oldCast || !panel.oldVideo || panel.faders.Length!=6)throw new InvalidDataException("Console references: "+scene.path);
            ConductorBloom.ConnectAudienceCameras(roots);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(scene.path);
        }
        AssetDatabase.SaveAssets();
        File.WriteAllText("QA/Conductor/Installed.txt","3 venue scenes saved. One main desk and one audience Bloom volume in each.\n"+DateTime.UtcNow.ToString("o"));
    }
}

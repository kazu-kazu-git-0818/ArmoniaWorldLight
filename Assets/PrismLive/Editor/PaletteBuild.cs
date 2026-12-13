using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UdonSharp.Compiler;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class PaletteBuild
{
    [MenuItem("ArmoniaWorldLight/配色/配色パネルを組み込む")]
    public static void Install()
    {
        UdonSharpProgramAssetAutoGenerator.EnsurePrograms();
        AssetDatabase.SaveAssets();
        UdonSharpCompilerV1.CompileSync();

        string folder=PrismVenueRigLayouts.Folder;
        var paths=new[]{PrismBuild.Prefab}
            .Concat(PrismVenueRigLayouts.Codes.Select(c=>folder+"/"+c+"Rig.prefab"))
            .Concat(PrismVenueRigLayouts.StageNames.Select(c=>folder+"/Stages/"+c+".prefab"))
            .Concat(Enumerable.Range(0,PrismVenueWorlds.Ids.Length).Select(PrismVenueWorlds.VariantPath))
            .Concat(new[]{folder+"/WideHall Chorus Edge.prefab"});
        var notes=new List<string>();
        foreach(var path in paths)
        {
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                if(Upgrade(root))
                {
                    PrismBundle.BindCompiledPrograms(root);
                    AssetDatabase.StartAssetEditing();
                    try
                    {
                        PrefabUtility.SaveAsPrefabAsset(root,path,out bool saved);
                        if(!saved)throw new IOException(path);
                    }
                    finally{AssetDatabase.StopAssetEditing();}
                }
                Verify(root.GetComponentInChildren<ConductorPanel>(true),path);
                notes.Add(path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();
        for(int i=0;i<PrismVenueWorlds.Ids.Length;i++)
        {
            var scene=EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(i));
            var panel=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ConductorPanel>(true)).Single();
            if(Upgrade(panel.gameObject))
            {
                PrismBundle.BindCompiledPrograms(panel.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException(scene.path);
            }
            Verify(panel,scene.path);
            notes.Add(scene.path);
        }
        Directory.CreateDirectory("QA/CueLab");
        File.WriteAllLines("QA/CueLab/Installation.txt",notes);
        Directory.CreateDirectory("QA/Programmer");
        File.WriteAllLines("QA/Programmer/Installation.txt",notes);
        Directory.CreateDirectory("QA/Wash");
        File.WriteAllLines("QA/Wash/Install.txt",notes);
    }

    static bool Upgrade(GameObject root)
    {
        bool change = ConductorSurface.InstallPalettes(root);
        change = ConductorSurface.InstallWashDesk(root) || change;
        change=ProgrammerSurface.Install(root) || change;
        return FixtureDeskSurface.Install(root) || change;
    }
    static void Verify(ConductorPanel panel,string path)
    {
        if(!panel || panel.washKeys.Length!=6 || panel.floorPeriodKeys.Length!=2 || !panel.venueInputKey ||
            panel.liveWriteControls.Length<40)throw new InvalidDataException("Incomplete wash controls in "+path+" wash="+panel.washKeys.Length+" floor="+panel.floorPeriodKeys.Length+" source="+(bool)panel.venueInputKey+" edit="+panel.liveWriteControls.Length);
        ProgrammerSurface.Verify(panel,path);
        FixtureDeskSurface.Verify(panel,path);
        if(!panel || !panel.palettePanel || !panel.paletteStatus || !panel.palettePageStatus ||
           panel.palettePatternKeys==null || panel.palettePatternKeys.Length!=ShowPalettes.Count)
            throw new InvalidDataException("Incomplete palette controls in "+path);
        for(int i=0;i<ShowPalettes.Count;i++)
        {
            var card=panel.palettePatternKeys[i];
            if(!card || card.name!="_Palette"+i ||
               card.GetComponentsInChildren<Image>(true).Length!=PaletteCardInk.SampleCount(i)+1 ||
               card.GetComponent<Button>().onClick.GetPersistentEventCount()!=1)
                throw new InvalidDataException("Incomplete palette card "+i+" in "+path);
            if(ShowPalettes.Mode(i)==3){
                var cardLabels=card.GetComponentsInChildren<Text>(true);
                if(!cardLabels.Any(t=>t.text==PaletteCardInk.Caption(i)))throw new InvalidDataException("Missing rainbow caption in "+path);
                foreach(int strip in new[]{0,6,12,18,24}){
                    var actual=(Color32)card.transform.Find("色 "+(strip+1)).GetComponent<Image>().color;
                    var wanted=(Color32)PaletteCardInk.Sample(i,strip);
                    if(!actual.Equals(wanted))throw new InvalidDataException("Rainbow swatch "+strip+" in "+path);
                }
            }
        }
    }
}

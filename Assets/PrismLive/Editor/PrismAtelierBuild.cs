using System;
using System.IO;
using UdonSharp.Compiler;
using UnityEditor;

public static class PrismAtelierBuild
{
    public static void RefreshConsole()
    {
        UdonSharpCompilerV1.CompileSync();
        PrismInfluencePanel.Install();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("ArmoniaWorldLight/会場を制作/照明と卓を3会場に反映")]
    public static void Install()
    {
        RefreshConsole();
        PrismAtelierFixtures.Install();
        AssetDatabase.SaveAssets();
    }

    public static void BuildWorlds()
    {
        if (!UnityEngine.Application.isBatchMode) throw new InvalidOperationException("Use Unity batch mode for the SDK build.");
        Install();
        Directory.CreateDirectory("Library/VenueBuild");
        Directory.CreateDirectory("Library/AtelierQA");
        File.WriteAllText("Library/AtelierQA/fixtures-ready.txt", DateTime.UtcNow.ToString("O"));
        PrismVenueWorlds.BuildSavedWorlds();
    }
}
using System.IO;
using UnityEditor;
using UnityEngine;
using UdonSharp;

internal sealed class UdonSharpProgramAssetAutoGenerator : AssetPostprocessor
{
    const string Folder = "Assets/PrismLive/Runtime";

    internal static void EnsurePrograms()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            var type = script.GetClass();
            if (type == null || type.IsAbstract || !typeof(UdonSharpBehaviour).IsAssignableFrom(type)) continue;
            string output = Path.ChangeExtension(path,".asset");
            var existing=AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(output);
            if (existing)
            {
                if (existing.ScriptVersion == UdonSharpProgramVersion.Unknown)
                    existing.ScriptVersion=UdonSharpProgramVersion.CurrentVersion;
                continue;
            }
            var program=ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
            program.sourceCsScript=script;
            program.ScriptVersion=UdonSharpProgramVersion.CurrentVersion;
            AssetDatabase.CreateAsset(program,output);
            AssetDatabase.ImportAsset(output, ImportAssetOptions.ForceSynchronousImport);
        }
    }

    static void OnPostprocessAllAssets(string[] added, string[] deleted, string[] moved, string[] from, bool reloaded)
    {
        if (reloaded) EditorApplication.delayCall += EnsurePrograms;
    }
}

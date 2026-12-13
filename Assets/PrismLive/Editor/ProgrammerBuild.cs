using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ProgrammerBuild
{
    // Self-contained build entry point for the independent project.
    public static void Prepare()
    {
        foreach(string guid in AssetDatabase.FindAssets("t:MonoScript",new[]{"Assets/PrismLive/Runtime"}))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);
            var script=AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            if(script && script.GetClass()==null && AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetType(Path.GetFileNameWithoutExtension(path))!=null))
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
        }
        PaletteBuild.Install();
        ProgrammerMotionCheck.Run();
        ProgrammerWireAudit.Run();
    }
}

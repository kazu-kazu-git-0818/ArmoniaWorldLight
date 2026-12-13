using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class StudioBuild
{
    public static void Run()
    {
        const string scene="Assets/Prism Studio.unity";
        var studio=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Studio background").AddComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.033f,.045f,.065f);
        camera.cullingMask=0;camera.depth=-20;
        var desk=new GameObject("ArmoniaWorldLight | Operator");
        desk.AddComponent<StudioLink>();
        desk.AddComponent<LiveDeskUI>();
        EditorSceneManager.SaveScene(studio,scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(scene,true)};
        PlayerSettings.colorSpace=ColorSpace.Linear;
        PlayerSettings.productName="ArmoniaWorldLight";PlayerSettings.companyName="Armonia";
        PlayerSettings.bundleVersion="1.0";PlayerSettings.runInBackground=true;
        PlayerSettings.defaultScreenWidth=1440;PlayerSettings.defaultScreenHeight=850;
        PlayerSettings.resizableWindow=true;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone,ScriptingImplementation.Mono2x);
        AssetDatabase.SaveAssets();
        var root=Directory.GetParent(Application.dataPath).Parent.FullName;
        Directory.CreateDirectory(Path.Combine(root,"QA"));
        string path=Path.Combine(root,"Build","Studio","ArmoniaWorldLight.exe");
        var args=Environment.GetCommandLineArgs();int dest=Array.IndexOf(args,"-studio-output");
        if(dest>=0 && dest+1<args.Length)path=Path.GetFullPath(args[dest+1]);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{scene},locationPathName=path,
            target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        var warnings=new System.Collections.Generic.List<string>();
        foreach(var step in result.steps)foreach(var m in step.messages)
            if(m.type==LogType.Warning || m.type==LogType.Error || m.type==LogType.Exception)warnings.Add(m.content);
        File.WriteAllLines(Path.Combine(root,"QA","studio-warnings.txt"),warnings.ToArray());
        File.WriteAllText(Path.Combine(root,"QA","studio-build.txt"),"Unity "+Application.unityVersion+" StandaloneWindows64 / "+result.summary.result+
            "\nErrors "+result.summary.totalErrors+" / Warnings "+result.summary.totalWarnings+" / Output "+result.summary.totalSize+" bytes");
        // Unity can mark a player successful while substituting its error shader.
        if(result.summary.result!=BuildResult.Succeeded || warnings.Exists(s=>s.StartsWith("Shader error in ",StringComparison.Ordinal)))
            throw new Exception("Studio Windows build or fixture shader compilation failed. See QA/studio-warnings.txt");
        string notices=Path.Combine(Path.GetDirectoryName(path),"ThirdParty");
        Directory.CreateDirectory(notices);
        foreach(var license in Directory.GetFiles(Path.Combine(root,"ThirdParty"),"*.txt"))
            File.Copy(license,Path.Combine(notices,Path.GetFileName(license)),true);
        string source=Path.Combine(root,"Presets","ExecutorLayouts");
        string target=Path.Combine(Path.GetDirectoryName(path),"Presets","ExecutorLayouts");
        Directory.CreateDirectory(target);
        foreach(string file in Directory.GetFiles(source,"*.awlexec.json"))
            File.Copy(file,Path.Combine(target,Path.GetFileName(file)),true);
        string sheetFolder=Path.Combine("Presets","個灯仕込み");
        string sheetTarget=Path.Combine(Path.GetDirectoryName(path),sheetFolder);
        Directory.CreateDirectory(sheetTarget);
        foreach(string file in Directory.GetFiles(Path.Combine(root,sheetFolder),"*.prismlook.json"))
            File.Copy(file,Path.Combine(sheetTarget,Path.GetFileName(file)),true);
    }
}

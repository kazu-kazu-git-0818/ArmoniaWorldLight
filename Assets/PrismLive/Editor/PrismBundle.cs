using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Editor;
using VRC.SDKBase.Editor;
using VRC.Udon;

public static class PrismBundle
{
    // -batchmode -buildTarget Win64 -executeMethod PrismBundle.Run (omit -quit).
    // Open exactly the scene included in the PrismLive package, never the last edited scene.
    private const string ReportPath = "Library/LastBuild.buildreport";

    // Populate the field which the SDK otherwise repairs by re-saving the kit
    // in its scene preprocessor. Nested vendor prefabs only receive instance overrides.
    public static void BindCompiledPrograms(GameObject kit)
    {
        foreach (var behaviour in kit.GetComponentsInChildren<UdonBehaviour>(true))
        {
            var source = behaviour.programSource;
            if (!source) continue;
            var compiled = source.SerializedProgramAsset;
            if (!compiled) throw new InvalidOperationException("Missing compiled Udon program for " + behaviour.name);
            var serialized = new SerializedObject(behaviour);
            var field = serialized.FindProperty("serializedProgramAsset");
            if (field.objectReferenceValue == compiled) continue;
            field.objectReferenceValue = compiled;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.IsPartOfPrefabInstance(behaviour))
                PrefabUtility.RecordPrefabInstancePropertyModifications(behaviour);
        }
    }

    public static async void Run()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Run PrismBundle from a separate batch-mode Unity process.");
        var project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        var evidence = Path.Combine(project, "QA", "SDK-build.txt");
        var output = Path.Combine(project, "Build", "PrismLive-Windows.vrcw");
        Directory.CreateDirectory(Path.GetDirectoryName(evidence));
        int exitCode = 1;
        try
        {
            await BuildLocal(PrismBuild.Scene, output, evidence);
            exitCode = 0;
        }
        catch (Exception e)
        {
            string detail = e is ValidationException invalid ? string.Join("\n", invalid.Errors) : "";
            File.WriteAllText(evidence, "FAIL Windows VRChat SDK build\n" + e + "\n" + detail);
            Debug.LogError("[PrismBundle] " + e + "\n" + detail);
        }
        finally
        {
            EditorApplication.Exit(exitCode);
        }
    }

    public static async Task BuildLocal(string scenePath, string output, string evidence)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            throw new InvalidOperationException("Set the active build target to Win64.");
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        if (!scene.IsValid() || !scene.isLoaded || scene.path != scenePath)
            throw new IOException("Failed to open " + scenePath);

        if (VRCSdkControlPanel.window == null)
        {
            var host = ScriptableObject.CreateInstance<VRCSdkControlPanel>();
            host.hideFlags = HideFlags.HideAndDontSave;
            VRCSdkControlPanel.window = host;
        }
        await WaitForEditor();
        if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkWorldBuilderApi>(out var builder))
            throw new InvalidOperationException("The SDK world builder is unavailable.");
        if (!builder.IsValidBuilder(out var issue)) throw new InvalidOperationException(issue);

        var started = DateTime.UtcNow;
        Debug.Log("[PrismBundle] Exporting local PC world " + scenePath);
        string path = await builder.Build();
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            throw new IOException("The SDK did not return a bundle from the requested build.");
        var source = new FileInfo(path);
        if (source.Length == 0 || source.LastWriteTimeUtc < started.AddSeconds(-2))
            throw new IOException("The SDK returned an empty or stale bundle.");
        var report = ReadBuildReport(started);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var pending = output + ".part";
        File.Copy(source.FullName, pending, true);
        string digest;
        using (var stream = File.OpenRead(pending))
        using (var hash = SHA256.Create())
            digest = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        if (File.Exists(output)) File.Replace(pending, output, null);
        else File.Move(pending, output);
        string text = string.Join("\n", new[] {
            "PASS Windows VRChat SDK local world export",
            "Unity " + Application.unityVersion,
            "Scene " + scenePath,
            "Started UTC " + started.ToString("O"),
            "Platform " + report.summary.platform,
            "Unity build errors " + report.summary.totalErrors,
            "Unity build warnings " + report.summary.totalWarnings,
            "Output " + output,
            "Size bytes " + source.Length,
            "SHA256 " + digest,
            ""
        });
        var warnings = report.steps.SelectMany(step => step.messages)
            .Where(message => message.type == LogType.Warning).Select(message => message.content).Distinct().ToArray();
        if (warnings.Length > 0) text += "BuildReport warning messages\n" + string.Join("\n", warnings) + "\n";
        File.WriteAllText(evidence, text);
        Debug.Log("[PrismBundle] " + text);
    }

    private static async Task WaitForEditor()
    {
        var deadline = DateTime.UtcNow.AddMinutes(2);
        int stable = 0;
        while (stable < 3 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100);
            stable = EditorApplication.isCompiling || EditorApplication.isUpdating ? 0 : stable + 1;
        }
        if (stable < 3) throw new TimeoutException("Unity did not finish importing the world.");
    }

    private static BuildReport ReadBuildReport(DateTime started)
    {
        if (!File.Exists(ReportPath) || File.GetLastWriteTimeUtc(ReportPath) < started.AddSeconds(-2))
            throw new IOException("Missing current Unity build report.");
        var report = UnityEditorInternal.InternalEditorUtility.LoadSerializedFileAndForget(ReportPath)
            .OfType<BuildReport>().FirstOrDefault();
        if (!report) throw new InvalidOperationException("Unity did not serialize an asset bundle BuildReport.");
        if (report.summary.platform != BuildTarget.StandaloneWindows64 ||
            report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
            throw new InvalidOperationException("Unity reported " + report.summary.result + " for " +
                report.summary.platform + " with " + report.summary.totalErrors + " build errors.");
        return report;
    }
}

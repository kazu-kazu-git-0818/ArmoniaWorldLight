using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// The 2022.3 D3D11 editor renders the instanced Arena shafts pass as the error
// shader in ClientSim. Use the same shader's working non-instanced variant in
// Play Mode. All per-fixture material property blocks still apply to both passes.
[InitializeOnLoad]
internal static class PrismArenaEditorOptics
{
    const string ShaderPath = "Assets/PrismLive/Art/ArenaShaft.shader";
    static readonly Dictionary<Material, Material> previews = new Dictionary<Material, Material>();
    static readonly Dictionary<MeshRenderer, Material> originals = new Dictionary<MeshRenderer, Material>();
    static bool queued;

    static PrismArenaEditorOptics()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorApplication.hierarchyChanged += Queue;
        AssemblyReloadEvents.beforeAssemblyReload += Restore;
        Queue();
    }

    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode) Queue();
        if (state == PlayModeStateChange.ExitingPlayMode) Restore();
    }

    static void Queue()
    {
        if (!EditorApplication.isPlaying || queued) return;
        queued = true;
        EditorApplication.delayCall += Apply;
    }

    static void Apply()
    {
        queued = false;
        if (!EditorApplication.isPlaying) return;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (!shader) return;
        foreach (var renderer in Object.FindObjectsOfType<MeshRenderer>(true))
        {
            var material = renderer.sharedMaterial;
            if (!material || material.shader != shader || !material.enableInstancing) continue;
            if (!previews.TryGetValue(material, out var preview))
            {
                preview = new Material(material) {
                    name = material.name + " (rehearsal)",
                    hideFlags = HideFlags.HideAndDontSave,
                    enableInstancing = false
                };
                previews.Add(material, preview);
            }
            originals[renderer] = material;
            renderer.sharedMaterial = preview;
        }
    }

    static void Restore()
    {
        EditorApplication.delayCall -= Apply;
        queued = false;
        foreach (var pair in originals)
            if (pair.Key && previews.TryGetValue(pair.Value, out var preview) && pair.Key.sharedMaterial == preview)
                pair.Key.sharedMaterial = pair.Value;
        originals.Clear();
        foreach (var preview in previews.Values)
            if (preview) Object.DestroyImmediate(preview);
        previews.Clear();
    }
}

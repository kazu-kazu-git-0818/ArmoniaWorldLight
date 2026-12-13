using System;
using System.IO;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class PrismWashDeskUpgrade
{
    [MenuItem("ArmoniaWorldLight/ムービング幅の初期設定を反映")]
    public static void Apply()
    {
        Upgrade(PrismBuild.Prefab, 0);
        for (int venue = 0; venue < PrismVenueRigLayouts.Codes.Length; venue++)
        {
            string folder = PrismVenueRigLayouts.Folder;
            Upgrade(folder + "/" + PrismVenueRigLayouts.Codes[venue] + "Rig.prefab", venue);
            // The assembled stage overrides the backing Udon variables to connect the scenic lamps.
            // Copy properties here too, so the stage keeps its own valid references and current look.
            Upgrade(folder + "/Stages/" + PrismVenueRigLayouts.StageNames[venue] + ".prefab", venue);
        }
        AssetDatabase.SaveAssets();
    }

    static void Upgrade(string path, int venue)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var desk = root.GetComponentsInChildren<PrismDesk>(true).Single();
            var label = desk.widthText.transform.parent.Find("_Width title").GetComponent<Text>();
            label.text = "ムービング幅";
            PrismBuild.BakeStageLooks(desk, venue);
            UdonSharpEditorUtility.CopyProxyToUdon(desk);
            var udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
            EditorUtility.SetDirty(label);
            EditorUtility.SetDirty(desk);
            EditorUtility.SetDirty(udon);
            if (PrefabUtility.IsPartOfPrefabInstance(desk))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(label);
                PrefabUtility.RecordPrefabInstancePropertyModifications(desk);
                PrefabUtility.RecordPrefabInstancePropertyModifications(udon);
            }
            if (!PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok) || !ok)
                throw new IOException("Cannot save the lighting desk in " + path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}

using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ArmoniaDepthInventory
{
    public static void Capture()
    {
        string folder = "QA/Horizon/Geometry";
        Directory.CreateDirectory(folder);
        for (int venue = 0; venue < PrismVenueWorlds.Ids.Length; venue++)
        {
            var scene = EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(venue));
            var output = new List<string> {"object\tmesh\tmeshName\tshader\tqueue\tmatrix"};
            foreach (var root in scene.GetRootGameObjects())
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(false))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!renderer || !renderer.enabled || !filter.sharedMesh) continue;
                var mesh = filter.sharedMesh;
                var material = renderer.sharedMaterial;
                if (!material) continue;
                var path = filter.name;
                for (var parent = filter.transform.parent; parent; parent = parent.parent)
                    path = parent.name + "/" + path;
                var matrix = filter.transform.localToWorldMatrix;
                var components = new List<string>();
                for (int r=0; r<3; r++)
                    for (int c=0; c<4; c++) components.Add(matrix[r,c].ToString("R",CultureInfo.InvariantCulture));
                output.Add(string.Join("\t",path, AssetDatabase.GetAssetPath(mesh),mesh.name,material.shader.name,material.renderQueue.ToString(),string.Join(" ",components)));
            }
            File.WriteAllLines(folder+"/"+PrismVenueWorlds.Ids[venue]+".tsv", output);
        }
        Debug.Log("ArmoniaDepthInventory wrote 3 renderer inventories");
    }
}

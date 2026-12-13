using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class PrismVenueBackline
{
    internal const float GlassLeft = -2.20f, GlassRight = 3.40f, GlassZ = -7.90f;
    internal const string GlassFolder = "Assets/PrismLive/VenueArrival/ClubGallery";
    internal const string GlassGroup = "Club gallery glass viewing bay";

    public static void InstallSceneGlass(Transform stage)
    {
        if (stage.Find(GlassGroup)) return;
        var gallery = stage.Find("ClubScenery/Club balcony");
        if (!gallery) throw new InvalidDataException("Missing club balcony");
        if (!AssetDatabase.IsValidFolder(GlassFolder))
            AssetDatabase.CreateFolder("Assets/PrismLive/VenueArrival", "ClubGallery");
        ClipGalleryFront(gallery, GlassLeft, GlassRight, GlassFolder + "/", " clear viewing bay");

        var root = new GameObject(GlassGroup).transform;
        root.SetParent(stage, false);
        var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/PrismLive/VenueArrival/Finishes/Satin metal.mat");
        if (!steel) throw new InvalidDataException("Missing satin metal for the glass fittings");
        var glassPath = GlassFolder + "/Balustrade glass.mat";
        var glass = AssetDatabase.LoadAssetAtPath<Material>(glassPath);
        if (!glass)
        {
            glass = new Material(Shader.Find("Sprites/Default")) { name = "Clear laminated balustrade",
                color = new Color(.68f,.87f,.91f,.022f), renderQueue = 3000 };
            AssetDatabase.CreateAsset(glass, glassPath);
        }
        void Part(string name, PrimitiveType form, float x, float y, float z, Vector3 scale, Material material)
        {
            var g = GameObject.CreatePrimitive(form);
            g.name = name;
            g.transform.SetParent(root, false);
            g.transform.localPosition = new Vector3(x,y,z);
            g.transform.localScale = scale;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            var renderer = g.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        Part("Clear gallery guard", PrimitiveType.Quad, (GlassLeft + GlassRight)*.5f, 2.84f, GlassZ,
            new Vector3(GlassRight - GlassLeft,1.13f,1), glass);
        foreach (float x in new[]{GlassLeft,GlassRight})
        {
            Part("Stainless end post", PrimitiveType.Cube, x,2.84f,GlassZ, new Vector3(.036f,1.15f,.055f),steel);
            foreach (float y in new[]{2.39f,3.15f})
                Part("Glass edge fixing", PrimitiveType.Cube, x,y,GlassZ-.015f,
                    new Vector3(.094f,.044f,.054f),steel);
        }
        var mapping = gallery.GetComponentsInChildren<MeshFilter>()
            .Where(f=> AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(GlassFolder+"/", StringComparison.Ordinal))
            .Select(f=> f.name + " => " + AssetDatabase.GetAssetPath(f.sharedMesh));
        Directory.CreateDirectory(PrismVenueWorlds.Evidence);
        File.WriteAllLines(Path.Combine(PrismVenueWorlds.Evidence,"ClubGallery-meshes.txt"),mapping);
    }
}

public static class PrismClubSightline
{
    public static void PatchSavedClubAndBuild()
    {
        try
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args,"-venueId");
            if (flag < 0 || flag+1 >= args.Length || args[flag+1] != "ClubLivehouse")
                throw new InvalidDataException("Select the existing ClubLivehouse scene with -venueId");
            var scene = EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(2));
            var stage = scene.GetRootGameObjects().Single(g =>
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == PrismVenueWorlds.VariantPath(2));
            PrismVenueBackline.InstallSceneGlass(stage.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Saving Club scene failed");
            AssetDatabase.SaveAssets();
            PrismVenueWorlds.BuildSavedWorlds();
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void Check(Transform stage, Transform rear, List<string> issues, StringBuilder detail)
    {
        var bay = stage.Find(PrismVenueBackline.GlassGroup);
        if (!bay || !bay.Find("Clear gallery guard"))
        {
            issues.Add("Missing transparent Club viewing bay"); return;
        }
        var material = bay.Find("Clear gallery guard").GetComponent<Renderer>().sharedMaterial;
        if (material.renderQueue < 3000 || material.color.a > .04f) issues.Add("Opaque center glazing");
        var gallery = stage.Find("ClubScenery/Club balcony");
        const float left=PrismVenueBackline.GlassLeft, right=PrismVenueBackline.GlassRight, z=PrismVenueBackline.GlassZ;
        int meshes = 0, centerTriangles = 0;
        foreach (var filter in gallery.GetComponentsInChildren<MeshFilter>())
        {
            var mesh=filter.sharedMesh;
            if (!mesh) continue;
            if (AssetDatabase.GetAssetPath(mesh).StartsWith(PrismVenueBackline.GlassFolder+"/",StringComparison.Ordinal))
                meshes++;
            var vertices=mesh.vertices; var triangles=mesh.triangles;
            bool OnFront(Vector3 v) => v.z > -8.04f && v.z < -7.78f && v.y > 2.095f;
            for (int i=0;i<triangles.Length;i+=3)
            {
                var a=vertices[triangles[i]];var b=vertices[triangles[i+1]];var c=vertices[triangles[i+2]];
                if (OnFront(a) && OnFront(b) && OnFront(c) && Mathf.Min(a.x,Mathf.Min(b.x,c.x))<right-.004f &&
                    Mathf.Max(a.x,Mathf.Max(b.x,c.x))>left+.004f) centerTriangles++;
            }
        }
        if (meshes != 3 || centerTriangles!=0) issues.Add("Club viewing opening: "+meshes+" clipped mesh overrides, "+centerTriangles+" opaque triangles");
        Physics.SyncTransforms();
        foreach (float x in new[]{-1.95f,.6f,3.15f})
        {
            var origin=stage.TransformPoint(new Vector3(x,2.85f,-8.65f));
            if (!Physics.Raycast(origin,stage.forward,out var hit,1.25f,~0,QueryTriggerInteraction.Ignore) ||
                hit.collider.name!="Landing guard") issues.Add("Missing player guard across Club at x="+x);
        }
        foreach (float height in new[]{.90f,1.65f})
        {
            var eye=stage.InverseTransformPoint(rear.position); eye.y=2.26f+height;
            float margin=100;int rays=0;
            foreach (float targetX in new[]{-6.5f,0,6.5f})
                foreach (float targetY in new[]{.05f,1.45f,4.25f})
                    foreach(float targetZ in new[]{.4f,5f})
                    {
                        var target=new Vector3(targetX,targetY,targetZ);
                        var crossing=Vector3.Lerp(eye,target,(z-eye.z)/(target.z-eye.z));
                        margin=Mathf.Min(margin,Mathf.Min(crossing.x-left,right-crossing.x));
                        rays++;
                    }
            if (margin < .15f) issues.Add("Club low or standing eye falls outside glazed span");
            detail.AppendLine("Club gallery eye " + height.ToString("F2")+"m above floor: "+rays+
                " stage rays pass inside the clear span; minimum side clearance "+margin.ToString("F2")+"m.");
        }
        detail.AppendLine("Club gallery central 5.60m: "+meshes+" visible mesh overrides, "+centerTriangles+
            " central opaque rail triangles. Three capsule-guard collider probes across the opening.");
    }
}
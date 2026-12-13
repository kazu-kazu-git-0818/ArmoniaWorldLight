using System;
using System.IO;
using System.Linq;
using UdonSharp.Compiler;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FocusBuild
{
    [MenuItem("ArmoniaWorldLight/Focus/Install optics and show library")]
    public static void Install()
    {
        Directory.CreateDirectory("QA/Focus");
        UdonSharpProgramAssetAutoGenerator.EnsurePrograms();
        AssetDatabase.SaveAssets();
        UdonSharpCompilerV1.CompileSync();
        FocusOpticsInstall.Apply();
        foreach(var code in PrismVenueRigLayouts.Codes)
        foreach(var material in new[]{"Gunmetal","Galvanised steel","Scenic dimmer cells"})
        {
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/PrismLive/VenueArrival/Backline/"+code+" "+material+".asset");
            mesh.RecalculateBounds();
            var section=mesh.GetSubMesh(0); section.bounds=mesh.bounds;
            mesh.SetSubMesh(0,section,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            EditorUtility.SetDirty(mesh);
        }
        string folder=PrismVenueRigLayouts.Folder;
        var paths=new[]{PrismBuild.Prefab}
            .Concat(PrismVenueRigLayouts.Codes.Select(c=>folder+"/"+c+"Rig.prefab"))
            .Concat(PrismVenueRigLayouts.StageNames.Select(n=>folder+"/Stages/"+n+".prefab"))
            .Concat(Enumerable.Range(0,3).Select(PrismVenueWorlds.VariantPath))
            .Concat(new[]{folder+"/WideHall Chorus Edge.prefab"});
        foreach(var path in paths)
        {
            var root=PrefabUtility.LoadPrefabContents(path);
            try {
                bool changed=ConductorSurface.InstallFocus(root) | FocusMotionMounts.Bind(root);
                changed|=ConductorSurface.InstallOpticalDetails(root);
                changed|=ConductorSurface.FinishOpticalDetails(root);
                var desk=root.GetComponentInChildren<PrismDesk>(true);
                int[] mix=desk.mixSettings;
                if(mix[9]==8 && mix[10]==8 && mix[11]==12 && mix[12]==4)
                {
                    mix[9]=12;mix[10]=0;mix[12]=0;
                    UdonSharpEditorUtility.CopyProxyToUdon(desk);
                    var udon=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
                    EditorUtility.SetDirty(desk);EditorUtility.SetDirty(udon);
                    if(PrefabUtility.IsPartOfPrefabInstance(desk)){
                        PrefabUtility.RecordPrefabInstancePropertyModifications(desk);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(udon);
                    }
                    changed=true;
                }
                if(changed){
                    PrismBundle.BindCompiledPrograms(root);
                    bool ok;AssetDatabase.StartAssetEditing();
                    try{PrefabUtility.SaveAsPrefabAsset(root,path,out ok);}finally{AssetDatabase.StopAssetEditing();}
                    if(!ok)throw new IOException(path);
                }
            } finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();
        foreach(int i in Enumerable.Range(0,3)){
            var scene=EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(i));
            var panel=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ConductorPanel>(true)).Single();
            var rear=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).Single(c=>c.name=="Rear programme camera");
            var stage=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="Extended wings and show bridge");
            float height=new[]{9.6f,7.2f,5f}[i];
            float depth=PrismVenueMounts.Depth[i];
            Vector3 aim=stage.TransformPoint(new Vector3(0,height*.48f,depth*.4f));
            rear.transform.rotation=Quaternion.LookRotation(aim-rear.transform.position,Vector3.up);
            float tangent=0f;
            foreach(int side in new[]{-1,1})foreach(float y in new[]{-.35f,height})foreach(float z in new[]{0f,depth}){
                var point=rear.transform.InverseTransformPoint(stage.TransformPoint(new Vector3(side*PrismVenueBackline.Width[i]*.5f,y,z)));
                tangent=Mathf.Max(tangent,Mathf.Abs(point.x)/(point.z*16f/9f),Mathf.Abs(point.y)/point.z);
            }
            rear.fieldOfView=2f*Mathf.Rad2Deg*Mathf.Atan(tangent/.91f);
            if(PrefabUtility.IsPartOfPrefabInstance(rear)){
                PrefabUtility.RecordPrefabInstancePropertyModifications(rear);
                PrefabUtility.RecordPrefabInstancePropertyModifications(rear.transform);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(scene.path);
            if(!panel.holdKey || !panel.opticsPanel || !panel.libraryPanel || panel.libraryPanel.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length!=31)
                throw new InvalidDataException("Missing focus surface: "+scene.path);
        }
        File.WriteAllText("QA/Focus/Install.txt","Preset library, hold and optical references verified in three scenes. "+DateTime.UtcNow.ToString("o"));
    }
}


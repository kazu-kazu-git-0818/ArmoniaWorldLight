using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static class PrismPanelDepth
{
    public const string Backing="Panel depth backing";
    static readonly string[] Boards={"Cast and effects console","Video Link Console"};
    const string Finish="Assets/PrismLive/Materials/ConsoleGraphite.mat";

    public static void Fit(RectTransform face)
    {
        if(face.Find(Backing))return;
        var mat=AssetDatabase.LoadAssetAtPath<Material>(Finish);
        if(!mat)throw new InvalidOperationException("Console graphite is missing.");
        var plate=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(plate.GetComponent<Collider>());
        plate.name=Backing;
        plate.transform.SetParent(face,false);
        // Opaque geometry occupies only the space behind the operator's UI plane.
        // The original VRCUiShape trigger stays the nearest interaction collider.
        Rect r=face.rect;
        plate.transform.localPosition=new Vector3(r.center.x,r.center.y,13f);
        plate.transform.localScale=new Vector3(r.width+12f,r.height+12f,20f);
        var renderer=plate.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;
        renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }

    public static void UpdateSavedRigs()
    {
        var paths=new[] {PrismBuild.Prefab}.Concat(PrismVenueRigLayouts.Codes.Select(c=>PrismVenueRigLayouts.Folder+"/"+c+"Rig.prefab")).ToArray();
        foreach(string path in paths)
        {
            var root=PrefabUtility.LoadPrefabContents(path);
            try{
                foreach(string name in Boards)
                {
                    var board=root.GetComponentsInChildren<Canvas>(true).Single(c=>c.name==name);
                    Fit((RectTransform)board.transform);
                }
                if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new InvalidOperationException(path);
            }finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();
        foreach(string name in PrismVenueRigLayouts.StageNames)
            Inspect(AssetDatabase.LoadAssetAtPath<GameObject>(PrismVenueRigLayouts.Folder+"/Stages/"+name+".prefab"));
        var scene=EditorSceneManager.OpenScene(PrismBuild.Scene);
        Inspect(scene.GetRootGameObjects().Single(r=>r.name=="Expo Endstage"));
        Debug.Log("[PrismPanelDepth] Four edited rig prefabs, three nested stages and final scene passed.");
    }
    static void Inspect(GameObject root)
    {
        foreach(string name in Boards)
        {
            var face=root.GetComponentsInChildren<Canvas>(true).Single(c=>c.name==name);
            var plate=face.transform.Find(Backing);
            if(!plate||plate.GetComponent<Collider>()||!plate.GetComponent<Renderer>()||plate.GetComponent<Renderer>().sharedMaterial.renderQueue>=2450)
                throw new InvalidOperationException("Missing opaque depth backing: "+root.name+" / "+name);
        }
    }
}

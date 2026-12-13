using UnityEditor;
using UnityEngine;
using UdonSharpEditor;

public static class ArmoniaBlinderInstall
{
    static void InstallProjectors(PrismRig rig)
    {
        const string materialPath="Assets/PrismLive/Art/Armonia floor projection.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material) {
            var shader=Shader.Find("PrismLive/Armonia Projection");
            if (!shader || !shader.isSupported) throw new System.InvalidOperationException("Projection shader");
            material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);
        }
        int count=rig.moverTargets.Length;
        rig.goboPools=new MeshRenderer[count];
        for (int i=0;i<count;i++) {
            // Camera-depth projectors can also paint avatar pixels. The venue uses real stage surfaces instead.
            var depthProjector=rig.moverRenderers[5*i+4];
            depthProjector.enabled=false;
            var depthFilter=depthProjector.GetComponent<MeshFilter>();
            if(depthFilter) depthFilter.sharedMesh=null;
            string name="Floor projection "+(i+1).ToString("00");
            var existing=rig.transform.Find(name);
            var go=existing ? existing.gameObject : GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name=name;go.transform.SetParent(rig.transform,false);go.layer=rig.gameObject.layer;
            var collider=go.GetComponent<Collider>(); if (collider) Object.DestroyImmediate(collider);
            var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.enabled=false;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            rig.goboPools[i]=renderer;
        }
        const string mirrorPath="Assets/PrismLive/Art/Armonia floor mirrors.mat";
        var mirror=AssetDatabase.LoadAssetAtPath<Material>(mirrorPath);
        if(!mirror) {
            mirror=new Material(Shader.Find("PrismLive/Armonia Mirror Floor"));AssetDatabase.CreateAsset(mirror,mirrorPath);
        }
        var old=rig.discoProjection;
        var mirrorMount=rig.transform.Find("Stage mirror reflections");
        var floor=mirrorMount ? mirrorMount.gameObject : GameObject.CreatePrimitive(PrimitiveType.Quad);
        floor.name="Stage mirror reflections";floor.transform.SetParent(rig.transform,false);
        floor.layer=rig.gameObject.layer;
        var floorCol=floor.GetComponent<Collider>();if(floorCol)Object.DestroyImmediate(floorCol);
        var floorRenderer=floor.GetComponent<MeshRenderer>();
        floorRenderer.sharedMaterial=mirror;floorRenderer.enabled=false;
        floorRenderer.receiveShadows=false;floorRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        if(old && old!=floorRenderer) {
            old.enabled=false;var filter=old.GetComponent<MeshFilter>();if(filter)filter.sharedMesh=null;
        }
        rig.discoProjection=floorRenderer;
        UdonSharpEditorUtility.CopyProxyToUdon(rig);
        EditorUtility.SetDirty(rig);
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
        PrefabUtility.RecordPrefabInstancePropertyModifications(UdonSharpEditorUtility.GetBackingUdonBehaviour(rig));
    }

    public static void Apply(PrismStageEffects fx)
    {
        if (!fx) throw new System.ArgumentNullException(nameof(fx));
        if (fx.desk && fx.desk.rig) InstallProjectors(fx.desk.rig);
        ApplyOptics(fx);
    }

    // Rebuild only the two optical banks. The generated geometry lives in the scaled stage-effects frame.
    public static void ApplyOptics(PrismStageEffects fx)
    {
        fx.blinders=InstallBank(fx,"Audience blinder pods","Audience blinder pods","Audience blinder reflectors",
            "ArmoniaWorldLight/Audience blinders",ArmoniaBlinderGeometry.Build());
        fx.stageWashes=InstallBank(fx,"Deck and wing washes","Stage wash banks","Stage wash optics",
            "ArmoniaWorldLight/Stage washes",ArmoniaWashGeometry.Build());
        UdonSharpEditorUtility.CopyProxyToUdon(fx);
        var backing=UdonSharpEditorUtility.GetBackingUdonBehaviour(fx);
        EditorUtility.SetDirty(fx);EditorUtility.SetDirty(backing);
        if(PrefabUtility.IsPartOfPrefabInstance(fx))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(fx);
            PrefabUtility.RecordPrefabInstancePropertyModifications(backing);
        }
    }

    static MeshRenderer InstallBank(PrismStageEffects fx,string nodeName,string meshName,string materialName,string shaderName,Mesh generated)
    {
        const string art="Assets/PrismLive/Art/";
        string meshPath=art+meshName+".asset", materialPath=art+materialName+".mat";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if(!mesh) {mesh=generated;AssetDatabase.CreateAsset(mesh,meshPath);}
        else {EditorUtility.CopySerialized(generated,mesh);Object.DestroyImmediate(generated);EditorUtility.SetDirty(mesh);}
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        var shader=Shader.Find(shaderName);
        if(!shader) throw new System.InvalidOperationException("Missing shader "+shaderName);
        if(!material) {material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);}
        else if(material.shader!=shader) {material.shader=shader;EditorUtility.SetDirty(material);}
        var mount=fx.transform.Find(nodeName);
        if(!mount)
        {
            mount=new GameObject(nodeName,typeof(MeshFilter),typeof(MeshRenderer)).transform;
            mount.SetParent(fx.transform,false);
            mount.gameObject.layer=fx.gameObject.layer;
        }
        var filter=mount.GetComponent<MeshFilter>();
        var renderer=mount.GetComponent<MeshRenderer>();
        filter.sharedMesh=mesh;
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        if(PrefabUtility.IsPartOfPrefabInstance(renderer))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        }
        return renderer;
    }
}

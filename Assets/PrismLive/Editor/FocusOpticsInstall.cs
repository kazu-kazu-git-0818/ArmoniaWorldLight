using UnityEditor;
using UnityEngine;

// Upgrade the shared optics in place so every saved venue and portable rig keeps its GUIDs.
public static class FocusOpticsInstall
{
    const string Art="Assets/PrismLive/Art/";
    public static void Apply()
    {
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(Art+"ArenaShaft.shader");
        if(!shader || !shader.isSupported)throw new System.InvalidOperationException("Focus aerial shader unavailable");
        foreach(string id in new[]{"Arena shaft mesh","Special shaft","Spot volume bounds","Wash volume bounds"})
        {
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Art+id+".asset");
            if(!mesh)throw new System.InvalidOperationException(id);
            var shape=ArenaBankGeometry.Rays();shape.name=id;
            if(id.EndsWith("volume bounds"))shape.bounds=new Bounds(Vector3.zero,Vector3.one*160f);
            EditorUtility.CopySerialized(shape,mesh);
            Object.DestroyImmediate(shape);EditorUtility.SetDirty(mesh);
        }
        foreach(string id in new[]{"Standard","Wash"})
        {
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"VRSL-AudioLink-"+id+"Mover-VolumetricMat Prism.mat");
            if(!mat)throw new System.InvalidOperationException(id);
            mat.shader=shader;mat.renderQueue=3012;mat.enableInstancing=false;
            mat.SetFloat("_Mode",0);mat.SetFloat("_Level",0);
            EditorUtility.SetDirty(mat);
        }
        var special=AssetDatabase.LoadAssetAtPath<Material>(Art+"Special shaft optical.mat");
        special.shader=shader;special.SetFloat("_Mode",0);special.SetFloat("_Level",0);
        special.renderQueue=3012;special.enableInstancing=false;EditorUtility.SetDirty(special);
        ConductorBloom.Profile();
        AssetDatabase.SaveAssets();
    }
}

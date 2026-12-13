using UnityEngine;
using UnityEditor;
using UdonSharpEditor;

public static class PrismFxBuilder
{
    const string Art="Assets/PrismLive/Art/";
    public static PrismStageEffects Build(Transform root,PrismDesk desk)
    {
        var node=new GameObject("Stage effects").transform;
        node.SetParent(root,false);
        var fx=node.gameObject.AddUdonSharpComponent<PrismStageEffects>();fx.desk=desk;
        fx.banks=new MeshRenderer[4];
        var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"Encore stage effects.mat");
        if(!mat){
            mat=new Material(Shader.Find("PrismLive/Stage effects"));
            AssetDatabase.CreateAsset(mat,Art+"Encore stage effects.mat");
        }
        string[] names={"Confetti canopy","Four mist jets","Star cloth","Footlight chase"};
        for(int i=0;i<4;i++){
            string path=Art+names[i]+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=PrismEffectMesh.Make(i);AssetDatabase.CreateAsset(mesh,path);}
            fx.banks[i]=PrismEffectMesh.Place(node,0,mesh,mat,names[i]);
        }
        var body = SaveMesh(RibbonBarGeometry.Build(false));
        var lenses = SaveMesh(RibbonBarGeometry.Build(true));
        var graphite = AssetDatabase.LoadAssetAtPath<Material>(Art + "Graphite.mat");
        var led = AssetDatabase.LoadAssetAtPath<Material>(Art + "Ribbon pixel bar.mat");
        if (!led)
        {
            led = new Material(Shader.Find("PrismLive/Ribbon pixel bar"));
            AssetDatabase.CreateAsset(led, Art + "Ribbon pixel bar.mat");
        }
        RibbonBarGeometry.Place(node, 0, body, graphite);
        fx.pixelBars = RibbonBarGeometry.Place(node, 0, lenses, led);
        return fx;
    }

    static Mesh SaveMesh(Mesh generated)
    {
        string path = Art + generated.name + ".asset";
        var previous = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (previous)
        {
            EditorUtility.CopySerialized(generated, previous);
            Object.DestroyImmediate(generated);
            EditorUtility.SetDirty(previous);
            return previous;
        }
        AssetDatabase.CreateAsset(generated, path);
        return generated;
    }
}

using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class PrismPerformerBuilder
{
    const string Art="Assets/PrismLive/Art/";
    static readonly float[] Positions={-3.65f,.88f,-1.15f,3.1f,5.35f};

    public static PrismPerformerRig Build(Transform parent,PrismDesk desk)
    {
        Transform root=Child(parent,"ENSEMBLE • front specials",Vector3.zero);
        var rig=root.gameObject.AddUdonSharpComponent<PrismPerformerRig>();
        rig.desk=desk;rig.lamps=new Light[5];rig.shafts=new Transform[5];rig.pools=new Transform[5];
        var shaft=MeshAsset("Special shaft",false);
        var disc=MeshAsset("Special floor pool",true);
        var air=Optic("Special shaft optical",false);
        var pool=Optic("Special floor optical",true);
        var metal=AssetDatabase.LoadAssetAtPath<Material>(Art+"Fixture hardware.mat");
        if(!metal)metal=AssetDatabase.LoadAssetAtPath<Material>(Art+"Graphite.mat");
        Hardware(root,"FOH batten",new Vector3(.25f,6.03f,-1.66f),new Vector3(12.1f,.090f,.10f),metal);
        for(int side=-1;side<=1;side+=2)
            Hardware(root,"Batten tie",new Vector3(side*5.50f,6.09f,-.49f),new Vector3(.075f,.13f,2.42f),metal);
        for(int i=0;i<5;i++)
        {
            float x=Positions[i];
            Transform emitter=Child(root,"Special "+(i+1),new Vector3(x,5.72f,-1.66f));
            var lamp=emitter.gameObject.AddComponent<Light>();
            lamp.type=LightType.Spot;lamp.spotAngle=26f;lamp.innerSpotAngle=17.7f;lamp.range=16.5f;
            lamp.color=i%2==0?new Color(1,.87f,.74f):new Color(1,.92f,.81f);
            lamp.renderMode=LightRenderMode.ForcePixel;lamp.shadows=LightShadows.None;lamp.enabled=false;
            emitter.localRotation=Quaternion.LookRotation(new Vector3(0,2.04f,3.2f)-emitter.localPosition);
            Hardware(root,"Hook "+(i+1),new Vector3(x,5.88f,-1.66f),new Vector3(.064f,.28f,.08f),metal);
            Hardware(emitter,"Lantern",Vector3.back*.12f,new Vector3(.24f,.24f,.35f),metal);
            rig.lamps[i]=lamp;
            rig.shafts[i]=Optics(root,"Air "+(i+1),shaft,air);
            rig.pools[i]=Optics(root,"Pool "+(i+1),disc,pool);
        }
        EditorUtility.SetDirty(rig);
        return rig;
    }

    static Mesh MeshAsset(string name,bool floor)
    {
        string path=Art+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(mesh)return mesh;
        mesh=floor?PrismSpecialMesh.Pool():PrismSpecialMesh.Shaft();
        AssetDatabase.CreateAsset(mesh,path);
        return mesh;
    }

    static Material Optic(string name,bool floor)
    {
        string path=Art+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat)return mat;
        mat=new Material(AssetDatabase.LoadAssetAtPath<Shader>(Art+"PerformerSpecial.shader")){name=name};
        mat.SetFloat("_Pool",floor?1:0);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    static Transform Optics(Transform root,string label,Mesh mesh,Material material)
    {
        var obj=Child(root,label,Vector3.zero);
        obj.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=obj.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.allowOcclusionWhenDynamic=false;r.enabled=false;
        return obj;
    }

    static Transform Child(Transform parent,string label,Vector3 pos)
    {
        var obj=new GameObject(label).transform;obj.SetParent(parent,false);obj.localPosition=pos;
        return obj;
    }

    static void Hardware(Transform parent,string label,Vector3 pos,Vector3 size,Material mat)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name=label;obj.transform.SetParent(parent,false);obj.transform.localPosition=pos;
        obj.transform.localScale=size;Object.DestroyImmediate(obj.GetComponent<Collider>());
        var pass=obj.GetComponent<MeshRenderer>();pass.sharedMaterial=mat;pass.shadowCastingMode=ShadowCastingMode.Off;
    }
}

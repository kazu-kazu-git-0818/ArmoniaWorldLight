using UnityEngine;

// Photograph the installed world projection material. The card stays frozen until the operator exposes it again.
public sealed class ArmoniaProjectionPhoto : MonoBehaviour
{
    const int Layer=26;
    Camera lens;
    GameObject rig;
    Material optical;
    RenderTexture frame;
    static readonly int Gobo=Shader.PropertyToID("_Gobo"),Ink=Shader.PropertyToID("_Ink");

    internal RenderTexture Expose(int pattern,int depth,int radius,int core,Color tint)
    {
        if(!rig)
        {
            rig=new GameObject("Gobo inspection stand");
            rig.transform.position=new Vector3(-750,1100,-750);
            lens=rig.AddComponent<Camera>();
            lens.enabled=false;lens.orthographic=true;lens.orthographicSize=.60f;
            lens.clearFlags=CameraClearFlags.SolidColor;lens.backgroundColor=new Color(.037f,.043f,.047f);
            lens.nearClipPlane=.1f;lens.farClipPlane=4;lens.cullingMask=1<<Layer;lens.allowHDR=false;
            frame=new RenderTexture(816,360,16,RenderTextureFormat.ARGB32) {name="確認した床の投影",filterMode=FilterMode.Bilinear};
            frame.Create();lens.targetTexture=frame;
            var card=GameObject.CreatePrimitive(PrimitiveType.Quad);
            card.name="World projection sample";card.layer=Layer;
            card.transform.SetParent(rig.transform,false);card.transform.localPosition=Vector3.forward;
            var collider=card.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            optical=new Material(Resources.Load<Shader>("ArmoniaProjection"));
            optical.SetFloat("_Zone",1);optical.SetFloat("_Level",1);
            card.GetComponent<MeshRenderer>().sharedMaterial=optical;
        }
        optical.SetColor(Ink,tint);
        optical.SetVector(Gobo,new Vector4(pattern,depth*.01f,radius*.01f,core*.01f));
        lens.Render();
        return frame;
    }

    void OnDestroy()
    {
        if(lens)lens.targetTexture=null;
        if(frame){frame.Release();Destroy(frame);}
        if(optical)Destroy(optical);
        if(rig)Destroy(rig);
    }
}

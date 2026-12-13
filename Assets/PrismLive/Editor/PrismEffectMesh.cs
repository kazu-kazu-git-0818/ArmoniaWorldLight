using UnityEngine;
using UnityEngine.Rendering;

// A batch per effect. UV1 identifies a set piece; the shader animates it on the show's beat clock.
public static class PrismEffectMesh
{
    public static Mesh Make(int family)
    {
        int count = new[] {260,180,124,32}[family];
        var points = new Vector3[count * 4];
        var uv = new Vector2[count * 4];
        var seeds = new Vector2[count * 4];
        var indices = new int[count * 6];
        for (int i=0; i<count; i++)
        {
            int v=i*4, t=i*6;
            for (int j=0;j<4;j++)
            {
                uv[v+j]=new Vector2(j==1||j==2?1:0,j>=2?1:0);
                seeds[v+j]=new Vector2(i,family);
            }
            indices[t]=v; indices[t+1]=v+1; indices[t+2]=v+2;
            indices[t+3]=v; indices[t+4]=v+2; indices[t+5]=v+3;
        }
        var m=new Mesh{name="Stage FX "+family};
        m.vertices=points; m.uv=uv; m.uv2=seeds; m.triangles=indices;
        m.bounds=new Bounds(new Vector3(0,4,4),new Vector3(24,13,15));
        return m;
    }

    public static MeshRenderer Place(Transform root, int layer, Mesh mesh, Material material, string label)
    {
        var go=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
        go.layer=layer;
        go.transform.SetParent(root,false);
        go.GetComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=go.GetComponent<MeshRenderer>(); renderer.sharedMaterial=material;
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        renderer.enabled=false;
        return renderer;
    }
}

using UnityEngine;

internal static class PrismSpecialMesh
{
    // Per-eye facing is constructed in the shader. Bounds include the full
    // radius swept by that facing vector, including a viewer at stage right.
    public static Mesh Shaft()
    {
        var mesh=new Mesh {name="Special shaft, unit throw and unit end radius"};
        mesh.vertices=new[]{Vector3.zero,Vector3.zero,new Vector3(-1,0,1),new Vector3(1,0,1)};
        mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
        mesh.triangles=new[]{0,2,1,1,2,3};
        mesh.bounds=new Bounds(Vector3.forward*.5f,new Vector3(2.1f,2.1f,1.1f));
        return mesh;
    }

    public static Mesh Pool()
    {
        const int sides=48;
        var vertices=new Vector3[sides+1];
        var uv=new Vector2[sides+1];
        var tris=new int[sides*3];
        uv[0]=new Vector2(.5f,.5f);
        for(int i=0;i<sides;i++)
        {
            float a=2*Mathf.PI*i/sides;
            var v=new Vector3(.5f*Mathf.Cos(a),0,.5f*Mathf.Sin(a));
            vertices[i+1]=v;uv[i+1]=new Vector2(.5f+v.x,.5f+v.z);
            tris[i*3]=0;tris[i*3+1]=(i+1)%sides+1;tris[i*3+2]=i+1;
        }
        var m=new Mesh {name="Special pool, unit diameter",vertices=vertices,uv=uv,triangles=tris};
        m.RecalculateBounds();return m;
    }
}
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Authored in deck-lip coordinates. The same emitter geometry is drawn by the desktop visualizer.
public static class PrismRearGeometry
{
    public const int HeadCount = 32;
    public static Vector4 Plot(int v)
    {
        return v == 0 ? new Vector4(15,11,.8f,1.24f) :
               v == 1 ? new Vector4(16,7,.8f,1.03f) : new Vector4(6.5f,6.2f,.6f,.64f);
    }

    sealed class Batch
    {
        readonly List<Vector3> points = new List<Vector3>(), offsets = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Vector3> lensSpace=new List<Vector3>();
        readonly List<Vector4> patches = new List<Vector4>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> indices = new List<int>();
        public Vector3 source, landing;
        public Vector4 patch;

        public void Vertex(Vector3 offset, Vector3 normal, Vector2 texcoord)
        {
            points.Add(source); offsets.Add(offset); normals.Add(normal); patches.Add(patch); uv.Add(texcoord);
            indices.Add(points.Count-1);
        }

        public void Housing(PrismFixtureShell.Parts model,float scale)
        {
            int start=points.Count;
            for(int i=0;i<model.points.Count;i++)
            {
                points.Add(source); offsets.Add(model.points[i]*scale); normals.Add(model.normals[i]);
                lensSpace.Add(model.optics[i]); patch.w=model.joints[i].x; patches.Add(patch); uv.Add(model.surface[i]);
            }
            foreach(int index in model.triangles) indices.Add(start+index);
        }

        public void Card(int type)
        {
            patch.w=type;
            float bottom=type==0 ? 0 : -1;
            Vector2 a=new Vector2(-1,bottom), b=new Vector2(1,bottom), c=new Vector2(1,1), d=new Vector2(-1,1);
            foreach(var uv in new[]{a,b,c,a,c,d}) Vertex(landing,Vector3.up,uv);
        }

        public void Frustum()
        {
            // Keep directions in lens space. The shader cuts each far vertex against
            // the receiving floor after pan, tilt and zoom have been evaluated.
            patch.w=0;
            const int sides=16;
            for (int i=0;i<sides;i++)
            {
                float a=2*Mathf.PI*i/sides, b=2*Mathf.PI*(i+1)/sides;
                Vector3 lo=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                Vector3 hi=new Vector3(Mathf.Cos(b),Mathf.Sin(b),0);
                Vector3 farLo=lo+Vector3.forward, farHi=hi+Vector3.forward;
                Vector3 normal=(lo+hi).normalized;
                Vertex(lo,normal,Vector2.zero); Vertex(farLo,normal,Vector2.zero); Vertex(farHi,normal,Vector2.zero);
                Vertex(lo,normal,Vector2.zero); Vertex(farHi,normal,Vector2.zero); Vertex(hi,normal,Vector2.zero);
                Vertex(Vector3.zero,Vector3.back,Vector2.zero); Vertex(lo,Vector3.back,Vector2.zero); Vertex(hi,Vector3.back,Vector2.zero);
                Vertex(Vector3.forward,Vector3.forward,Vector2.zero); Vertex(farHi,Vector3.forward,Vector2.zero); Vertex(farLo,Vector3.forward,Vector2.zero);
            }
        }

        public Mesh Bake(string name, Bounds bounds)
        {
            var mesh=new Mesh {name=name};
            if(points.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetUVs(0,uv); mesh.SetUVs(1,patches); mesh.SetUVs(2,offsets);
            if(lensSpace.Count==points.Count)mesh.SetUVs(3,lensSpace);
            mesh.SetTriangles(indices,0); mesh.bounds=bounds; return mesh;
        }
    }

    // A square steel tube in fixed rig coordinates, independent of the optical pan and tilt.
    static void Tube(PrismFixtureShell.Parts steel,Vector3 a,Vector3 b,float radius)
    {
        Vector3 axis=(b-a).normalized;
        Vector3 right=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized*radius;
        Vector3 up=Vector3.Cross(axis,right);
        var corners=new[]{right+up,-right+up,-right-up,right-up};
        steel.joint=PrismFixtureShell.Joint.Base;
        for(int j=0;j<4;j++)
        {
            Vector3 u=corners[j],v=corners[(j+1)%4];
            steel.Quad(a+u,a+v,b+v,b+u,.46f);
        }
        steel.Quad(a+corners[3],a+corners[2],a+corners[1],a+corners[0],.46f);
        steel.Quad(b+corners[0],b+corners[1],b+corners[2],b+corners[3],.46f);
    }
    public static Mesh[] Build(int venue)
    {
        var air=new Batch();
        var heads=new Batch();
        var profile=PrismFixtureShell.Create(false,false);
        var wash=PrismFixtureShell.Create(true,false);
        Vector4 p=Plot(venue);
        float span=new[]{14.5f,15.35f,6.1f}[venue];
        float frontY=new[]{7.9f,5.92f,4.15f}[venue], rearY=new[]{8.45f,6.25f,4.38f}[venue];
        float frontZ=new[]{.8f,.7f,.64f}[venue], rearZ=new[]{7.80f,3.60f,2.35f}[venue];
        float rearSpan=span-new[]{.30f,2.05f,1.55f}[venue];
        rearY+=new[]{.25f,-.5f,-.95f}[venue];
        var steel=new PrismFixtureShell.Parts();
        float tip=rearSpan-.32f*p.w+.14f;
        Tube(steel,new Vector3(-tip,rearY,rearZ),new Vector3(tip,rearY,rearZ),.034f*p.w);
        for(int i=-1;i<=1;i++)
        {
            float x=i*(tip-.2f);
            Tube(steel,new Vector3(x,rearY,rearZ),new Vector3(x,new[]{8.45f,6.25f,4.38f}[venue],new[]{8.8f,5.85f,5.1f}[venue]),.032f*p.w);
        }
        for(int i=0;i<HeadCount;i++)
        {
            int row=i/16;
            float lane=(i%16-7.5f)/7.5f;
            Vector3 point=new Vector3(lane*((row==0?span:rearSpan)-.32f*p.w),(row==0?frontY:rearY)-.42f*p.w,row==0?frontZ:rearZ);
            // Split the club bar around the sightline past the house-right gallery column.
            if(venue==2 && row==1)point.x=Mathf.Sign(lane)*Mathf.Lerp(1.35f,rearSpan-.32f*p.w,(Mathf.Abs(lane)*15f-1f)/14f);
            Vector4 patch=new Vector4(lane,row,i,0);
            air.source=heads.source=point;
            air.patch=heads.patch=patch;
            air.Frustum(); air.Card(1); air.Card(2);
            int pair=Mathf.FloorToInt(Mathf.Abs(i%16-7.5f));
            bool soft=(pair+1+2*row)%4<2;
            heads.Housing(soft?wash:profile,p.w*.8f);
            Tube(steel,point+Vector3.up*(.405f*.8f*p.w),new Vector3(point.x,row==0?frontY:rearY,point.z),.019f*p.w);
        }
        heads.source=Vector3.zero;
        heads.patch=Vector4.zero;
        heads.Housing(steel,1f);
        // GPU movement can reach the audience floor in front of the stage bounds.
        var bounds=new Bounds(new Vector3(0,4,-p.y*.35f),new Vector3(p.x*3.1f,18,p.y*5f+6));
        return new[]{heads.Bake("Truss fixtures",bounds),air.Bake("Truss optics",bounds)};
    }

    public static Mesh HouseWash(int venue)
    {
        var batch=new Batch();
        var plot=Plot(venue);
        float[] depths=venue==0?new[]{-57f,-47f,-37f,-27f,-19f,-8f}:
            venue==1?new[]{-17.2f,-14.2f,-11.2f,-8.2f,-5.2f,-2.2f}:new[]{-10.5f,-8.6f,-6.7f,-4.8f,-2.9f,-1f};
        float sourceX=new[]{16.7f,12.7f,5.75f}[venue],wallX=new[]{29.967f,19.167f,7.617f}[venue];
        float height=new[]{9.0f,4.7f,2.7f}[venue],offset=new[]{4.9f,2.2f,1.1f}[venue];
        for (int k=0;k<depths.Length;k++)
        for (int j=0;j<2;j++)
        {
            int side=j==0?-1:1;
            batch.source=new Vector3(side*sourceX,-plot.z+.07f,depths[k]);
            batch.landing=new Vector3(side*wallX,height*(.84f+.15f*(k%2)),depths[k]+offset);
            batch.patch=new Vector4(side,j,k*2+j,0);
            for(int kind=0;kind<3;kind++) batch.Card(kind);
        }
        float back=depths[0]-3,front=depths[5]+offset+3;
        return batch.Bake("Audience side wash",new Bounds(new Vector3(0,height*.5f,(back+front)*.5f),
            new Vector3(wallX*2+4,height+5,front-back)));
    }

    public static MeshRenderer Part(Transform root, Mesh mesh, Material material, int layer)
    {
        var go=new GameObject(mesh.name); go.layer=layer;
        go.transform.SetParent(root,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off; renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        return renderer;
    }
}

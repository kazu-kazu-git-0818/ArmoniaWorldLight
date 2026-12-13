using System.Collections.Generic;
using UnityEngine;

// Local rig coordinates start at the audience-facing deck lip (0,.8,.5), with +Z upstage.
public static class ArmoniaWashGeometry
{
    public const int DeckCount = 10, CrossCount = 6, GrazeCount = 8;
    public static Mesh Build()
    {
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var optic = new List<Vector4>();
        var rays = new List<Vector4>();
        var indices = new List<int>();
        for (int n = 0; n < DeckCount + CrossCount + GrazeCount; n++)
        {
            int bank = n < DeckCount ? 0 : n < DeckCount + CrossCount ? 1 : 2;
            int slot = bank == 0 ? n : bank == 1 ? n-DeckCount : n-DeckCount-CrossCount;
            int count = bank == 1 ? CrossCount : bank == 2 ? GrazeCount : DeckCount;
            float lane = slot/(count-1f);
            float side = slot < count/2 ? -1f : 1f;
            Vector3 origin, target;
            float radius, poolDepth;
            if (bank == 0)
            {
                // Soft ten-area top light. Wide, overlapping ovals carry a quiet verse.
                origin = new Vector3(Mathf.Lerp(-6.37f,6.37f,lane),5.83f,6.82f);
                target = new Vector3(Mathf.Lerp(-5.75f,5.75f,lane),.829f,3.44f+(slot%2)*.85f);
                radius=1.65f; poolDepth=2.1f;
            }
            else if (bank == 1)
            {
                // Paired side ladders throw through the playing area from two different trims.
                origin = new Vector3(side*7.06f,2.52f+(slot%3)*.91f,2.39f+(slot%3)*1.57f);
                target = new Vector3(-side*(2.1f+.64f*(slot%3)),.83f,2.10f+(slot%3)*1.60f);
                radius=1.68f; poolDepth=1.54f;
            }
            else
            {
                // Floor-mounted cyc uplights stay at the scenic wings, clear of the centre screen.
                float spread = (slot%4)*.62f;
                origin = new Vector3(side*(4.64f+spread),1.12f,6.40f);
                target = new Vector3(side*(4.94f+spread),5.20f+(slot%4)*.23f,7.86f);
                radius=.97f; poolDepth=1.32f;
            }
            Vector3 axis = target-origin;
            Quaternion orientation=Quaternion.LookRotation(axis,Vector3.up);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int part,float localRadius)
            {
                int start=vertices.Count;
                vertices.AddRange(new[]{a,b,c,d});
                uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
                for(int p=0;p<4;p++)
                {
                    optic.Add(new Vector4(bank,side,part,lane));
                    rays.Add(new Vector4(axis.x,axis.y,axis.z,localRadius));
                }
                indices.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
            }
            void Hardware(Vector3 midpoint,Vector3 size)
            {
                Vector3 a=midpoint-size*.5f,b=a+Vector3.right*size.x,d=a+Vector3.up*size.y;
                Vector3 c=b+Vector3.up*size.y,back=Vector3.forward*size.z;
                Quad(a,d,c,b,2,0); Quad(b,c,c+back,b+back,2,0); Quad(a+back,d+back,d,a,2,0);
                Quad(a+back,b+back,c+back,d+back,2,0); Quad(d,d+back,c+back,c,2,0); Quad(a,b,b+back,a+back,2,0);
            }
            Vector3 pivot=origin-orientation*Vector3.forward*.16f;
            if(bank==0)
            {
                // Shared batten hung from the upstage truss. Each hanging yoke meets the batten.
                if(slot==0)
                {
                    Hardware(new Vector3(0,6.19f,6.98f),new Vector3(13.20f,.073f,.073f));
                    for(int pick=0;pick<3;pick++)
                        Hardware(new Vector3((pick-1)*6.38f,6.42f,6.98f),new Vector3(.045f,.47f,.045f));
                }
                Hardware(new Vector3(pivot.x,(pivot.y+6.19f)*.5f,6.98f),new Vector3(.052f,6.19f-pivot.y,.074f));
                Hardware(new Vector3(pivot.x,pivot.y,(6.98f+pivot.z)*.5f),new Vector3(.070f,.068f,Mathf.Abs(6.98f-pivot.z)+.06f));
            }
            else
            {
                // Short feet for the uplights, narrow side standards for the two crosslight levels.
                float height=pivot.y-.808f;
                Hardware(new Vector3(pivot.x,.808f+height*.5f,pivot.z),new Vector3(.061f,height,.061f));
                Hardware(new Vector3(pivot.x,.833f,pivot.z),new Vector3(.37f,.045f,.30f));
            }
            // Beam cards expand towards each eye in the vertex shader. Only optical overlays use blending.
            Quad(origin,origin,target,target,0,radius);
            if (bank < 2)
            {
                Vector3 across=Vector3.right*(bank==1 ? radius*1.65f : radius);
                Vector3 depth=Vector3.forward*poolDepth;
                Quad(target-across-depth,target+across-depth,target+across+depth,target-across+depth,1,radius);
            }
            const int sides=10;
            Vector3 Ring(int j,float r,float z)
            {
                float angle=j*Mathf.PI*2f/sides;
                return origin+orientation*new Vector3(Mathf.Cos(angle)*r*.80f,Mathf.Sin(angle)*r*.80f,z*.80f);
            }
            for(int j=0;j<sides;j++)
            {
                Quad(Ring(j,.113f,-.26f),Ring(j+1,.113f,-.26f),Ring(j+1,.161f,-.08f),Ring(j,.161f,-.08f),2,0);
                Quad(Ring(j,.161f,-.08f),Ring(j+1,.161f,-.08f),Ring(j+1,.151f,-.008f),Ring(j,.151f,-.008f),2,0);
                // Triangle fan, expressed as a quad with one degenerate triangle for a shared vertex layout.
                Vector3 cap=origin-orientation*Vector3.forward*(.26f*.80f);
                Quad(cap,cap,Ring(j+1,.113f,-.26f),Ring(j,.113f,-.26f),2,0);
            }
            Vector3 horizontal=orientation*Vector3.right*(.149f*.80f), vertical=orientation*Vector3.up*(.149f*.80f);
            Quad(origin-horizontal-vertical,origin+horizontal-vertical,origin+horizontal+vertical,origin-horizontal+vertical,3,0);
        }
        var mesh=new Mesh {name="Deck, cross-stage and cyc washes"};
        mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,optic);mesh.SetUVs(2,rays);
        mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
        // Include camera-facing width and the largest slow lateral offset.
        mesh.bounds=new Bounds(new Vector3(0,3.65f,4.55f),new Vector3(20.4f,9.2f,11.9f));
        return mesh;
    }
}

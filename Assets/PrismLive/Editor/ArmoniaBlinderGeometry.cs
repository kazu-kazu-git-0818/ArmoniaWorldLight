using System.Collections.Generic;
using UnityEngine;

// The same batched row is fitted to the stage-effects anchor in every hall and programme monitor.
public static class ArmoniaBlinderGeometry
{
    public const int Count = 16;
    public static Mesh Build()
    {
        var vertices = new List<Vector3>();
        var coordinates = new List<Vector2>();
        var parts = new List<Vector2>();
        var offsets = new List<Vector2>();
        var indices = new List<int>();
        Vector3 centre = Vector3.zero;
        Quaternion rotation = Quaternion.identity;
        float group = 0f;
        float podScale=1f;

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float part, bool keepLensRound = true)
        {
            int start = vertices.Count;
            foreach (var point in new[]{a,b,c,d})
            {
                vertices.Add(centre + rotation * (point*podScale));
                offsets.Add(new Vector2(keepLensRound ? point.x*podScale : 0f, 0f));
                parts.Add(new Vector2(group, part));
            }
            coordinates.AddRange(new[]{Vector2.zero, Vector2.right, Vector2.one, Vector2.up});
            indices.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
        }

        void Box(Vector3 midpoint, Vector3 size, bool keepLensRound = true)
        {
            Vector3 a = midpoint - size * .5f, b = a + Vector3.right * size.x;
            Vector3 d = a + Vector3.up * size.y, c = b + Vector3.up * size.y, back = Vector3.forward * size.z;
            Quad(a,d,c,b,0,keepLensRound); Quad(b,c,c+back,b+back,0,keepLensRound);
            Quad(a+back,d+back,d,a,0,keepLensRound); Quad(a+back,b+back,c+back,d+back,0,keepLensRound);
            Quad(d,d+back,c+back,c,0,keepLensRound); Quad(a,b,b+back,a+back,0,keepLensRound);
        }

        // Hang a separate downstage carrier ahead of both the front movers and the performer followspots.
        // Five triangular outriggers connect the carrier to the front truss. In every fitted hall the
        // reflector plane is closer to the rear audience than the lowest performer-light barrel.
        const float rowZ=-2.81f;
        Box(new Vector3(0,6.26f,rowZ),new Vector3(14.24f,.066f,.070f),false);
        void Brace(Vector3 a,Vector3 b,float gauge)
        {
            Vector3 span=b-a;
            rotation=Quaternion.FromToRotation(Vector3.forward,span.normalized);
            centre=(b+a)*.5f;
            Box(Vector3.zero,new Vector3(gauge,gauge,span.magnitude),false);
            centre=Vector3.zero;
            rotation=Quaternion.identity;
        }
        for (int tie=0;tie<5;tie++)
        {
            float x=(tie-2)*3.45f;
            var nose=new Vector3(x,6.28f,rowZ);
            Brace(nose,new Vector3(x,6.32f,1f),.052f);
            Brace(nose+Vector3.forward*.13f,new Vector3(x,6.65f,1f),.045f);
            Brace(new Vector3(x,6.30f,1f),new Vector3(x,6.68f,1f),.055f);
        }
        for (int i = 0; i < Count; i++)
        {
            podScale=.80f;
            float lane = Mathf.Lerp(-6.88f,6.88f,i/(Count-1f));
            centre = new Vector3(lane,5.99f+.252f*(1f-podScale),rowZ);
            rotation = Quaternion.Euler(-8f,0f,0f);
            group = i < Count/2 ? 0f : 1f;
            // Capsule housing, annular bezel and rear cover. The lens replaces the front cap.
            const int sides = 12;
            Vector3 Ring(int j, float radius, float z)
            {
                float angle = (j+.5f)*2f*Mathf.PI/sides;
                return new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius,z);
            }
            for (int j = 0; j < sides; j++)
            {
                Quad(Ring(j,.127f,.15f),Ring(j+1,.127f,.15f),Ring(j+1,.182f,.06f),Ring(j,.182f,.06f),0);
                Quad(Ring(j,.182f,.06f),Ring(j+1,.182f,.06f),Ring(j+1,.170f,-.11f),Ring(j,.170f,-.11f),0);
            }
            Box(new Vector3(0,0,.16f),new Vector3(.17f,.15f,.035f));
            for (int side=-1; side<=1; side+=2)
                Box(new Vector3(side*.195f,.115f,.025f),new Vector3(.032f,.250f,.055f));
            Box(new Vector3(0,.252f,.025f),new Vector3(.412f,.025f,.055f));
            void Face(float radius,float z,float part)
            {
                Quad(new Vector3(-radius,-radius,z),new Vector3(radius,-radius,z),
                     new Vector3(radius,radius,z),new Vector3(-radius,radius,z),part);
            }
            Face(.17f,-.111f,1f);
            Face(.285f,-.123f,2f);
        }
        var mesh = new Mesh {name="Compact single-lens blinder row"};
        mesh.SetVertices(vertices); mesh.SetUVs(0,coordinates); mesh.SetUVs(1,parts); mesh.SetUVs(2,offsets);
        mesh.SetTriangles(indices,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static partial class PrismVenueBackline
{
    static Transform At(Transform parent,string name,Vector3 pos,float heading=0)
    {
        var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=pos;t.localRotation=Quaternion.Euler(0,heading,0);return t;
    }

    // The existing club stair ended at the gallery, but its full-span handrail and kickboard
    // crossed the landing. Open the strip of rail above the stair only. The deck slab is preserved.
    const float RailLeft=-7.04f,RailRight=-5.68f;
    struct Pt
    {
        public Vector3 p,n; public Vector2 uv;
        public static Pt Mix(Pt a,Pt b,float t) {return new Pt{p=Vector3.Lerp(a.p,b.p,t),n=Vector3.Lerp(a.n,b.n,t).normalized,uv=Vector2.Lerp(a.uv,b.uv,t)};}
    }
    static void OpenBalconyLanding(Transform stage)
    {
        var gallery=stage.Find("ClubScenery/Club balcony");
        if(!gallery)throw new InvalidOperationException("Missing club balcony.");
        var rail=gallery.GetComponents<BoxCollider>().Single(c=>Mathf.Abs(c.center.z+7.90f)<.01f&&Mathf.Abs(c.size.y-.9f)<.01f);
        Vector3 old=rail.center, size=rail.size;
        rail.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(rail);
        void GuardPiece(float a,float b)
        {
            var g=At(gallery,"Landing guard",Vector3.zero).gameObject;g.layer=11;
            var c=g.AddComponent<BoxCollider>();c.center=new Vector3((a+b)*.5f,old.y,old.z);c.size=new Vector3(b-a,size.y,size.z);
        }
        GuardPiece(-size.x*.5f,RailLeft);
        GuardPiece(RailRight,size.x*.5f);
        ClipGalleryFront(gallery, RailLeft, RailRight, Folder + "/Club gallery ", " open landing");
    }

    static void ClipGalleryFront(Transform gallery, float left, float right, string filePrefix, string suffix)
    {
        foreach(var filter in gallery.GetComponentsInChildren<MeshFilter>())
        {
            var source=filter.sharedMesh;
            if(!source)continue;
            var pv=source.vertices;var nv=source.normals;var uv=source.uv;
            var verts=new List<Vector3>();var norms=new List<Vector3>();var uvs=new List<Vector2>();var tris=new List<int>();
            var orig=source.triangles;bool cut=false;
            void Polygon(List<Pt> poly)
            {
                if(poly.Count<3)return;
                int start=verts.Count;
                foreach(var e in poly){verts.Add(e.p);norms.Add(e.n);uvs.Add(e.uv);}
                for(int c=1;c<poly.Count-1;c++){tris.Add(start);tris.Add(start+c);tris.Add(start+c+1);}
            }
            List<Pt> Half(Pt[] tri,float plane,bool lesser)
            {
                var result=new List<Pt>(4);Pt last=tri[2];bool lastIn=lesser?last.p.x<=plane:last.p.x>=plane;
                foreach(var current in tri)
                {
                    bool inside=lesser?current.p.x<=plane:current.p.x>=plane;
                    if(lastIn!=inside)result.Add(Pt.Mix(last,current,(plane-last.p.x)/(current.p.x-last.p.x)));
                    if(inside)result.Add(current);
                    last=current;lastIn=inside;
                }
                return result;
            }
            for(int i=0;i<orig.Length;i+=3)
            {
                var tri=new Pt[3];for(int j=0;j<3;j++){int id=orig[i+j];tri[j]=new Pt{p=pv[id],n=nv[id],uv=uv.Length==pv.Length?uv[id]:Vector2.zero};}
                bool onRail=tri.All(q=>q.p.z>-8.04f&&q.p.z<-7.78f&&q.p.y>2.095f) &&
                    tri.Min(q=>q.p.x)<right&&tri.Max(q=>q.p.x)>left;
                if(onRail){Polygon(Half(tri,left,true));Polygon(Half(tri,right,false));cut=true;}
                else Polygon(new List<Pt>(tri));
            }
            if(!cut)continue;
            var mesh=new Mesh{name=source.name+suffix,indexFormat=verts.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(verts);mesh.SetNormals(norms);mesh.SetUVs(0,uvs);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();
            string path=filePrefix+filter.name+".asset";
            var oldAsset=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(oldAsset){EditorUtility.CopySerialized(mesh,oldAsset);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(oldAsset);}
            else {AssetDatabase.CreateAsset(mesh,path);oldAsset=mesh;}
            filter.sharedMesh=oldAsset;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        }
    }

    // Rear viewing is circulation belonging to the world scene. Keep it out of the reusable stage.
    public static void BuildRearAccess(int venue,Transform stageLip,Transform[] stops)
    {
        float rise=PrismVenueMounts.DeckHeight[venue];
        var rear=At(stageLip,"Rear viewing area",new Vector3(0,-rise,0));
        Vector3 pos=venue==0?new Vector3(9,.05f,-72):venue==1?new Vector3(7.4f,.05f,-18.8f):new Vector3(.60f,2.91f,-8.8f);
        float look=Mathf.Atan2(-pos.x,2.0f-pos.z)*Mathf.Rad2Deg;
        At(rear,"Rear audience view",pos,look);
        float boardX=venue==0?2.16f:venue==1?1.65f:1.6f;
        At(rear,"Rear return mount",pos+new Vector3(boardX,1.40f,.24f),60);
        var path=At(rear,"Rear audience walk",Vector3.zero);
        var guest=stageLip.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Guest walk");
        var route=new List<Vector3>();
        for(int i=0;i<3;i++)route.Add(rear.InverseTransformPoint(guest.GetChild(i).position));
        if(venue==0)
        {
            route.Add(new Vector3(-24,.05f,-35));route.Add(new Vector3(-24,.05f,-70));
            route.Add(new Vector3(7.5f,.05f,-72));
        }
        else if(venue==1) route.Add(new Vector3(6.8f,.05f,-18.8f));
        else
        {
            // Reach the stair from the front of the room, keeping clear of the three mix panels.
            route.Add(new Vector3(4.42f,.055f,-4.2f));route.Add(new Vector3(3.9f,.055f,-2.08f));
            route.Add(new Vector3(-6.36f,.055f,-2.08f));
            for(int i=0;i<17;i++)route.Add(new Vector3(-6.36f,2.86f*(i+1)/17+.055f,-3.03f-i*.302f));
            route.Add(new Vector3(-6.36f,2.915f,-9.50f));
        }
        route.Add(pos);
        for(int i=0;i<route.Count;i++)At(path,"W"+(i+1).ToString("00"),route[i]);
        string folder="Assets/PrismLive/VenueArrival/Finishes/";
        Material frame=AssetDatabase.LoadAssetAtPath<Material>(folder+"Satin metal.mat");
        Material accent=AssetDatabase.LoadAssetAtPath<Material>(folder+PrismVenueRigLayouts.Codes[venue]+" route.mat");
        var stripe=At(rear,"Rear floor edge markings",Vector3.zero);
        void Shape(string name, Vector3 at,Vector3 dimensions, Material surface)
        {
            var b=GameObject.CreatePrimitive(PrimitiveType.Cube);b.name=name;b.transform.SetParent(stripe,false);
            b.transform.localPosition=at;b.transform.localScale=dimensions;Object.DestroyImmediate(b.GetComponent<Collider>());
            var mr=b.GetComponent<MeshRenderer>();mr.sharedMaterial=surface;mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
        }
        for(int s=-1;s<=1;s+=2)
        {
            float width=venue==0?3.50f:1.12f;
            var p=pos+new Vector3(s*width,-.042f,-.32f);
            Shape("Sill",p,new Vector3(.10f,.012f,1.38f),frame);
            Shape("Back row guide",p+Vector3.up*.011f,new Vector3(.038f,.012f,1.28f),accent);
        }
        // The terminal mast sits on the far side of the return button, outside the viewing cone.
        var pillar=pos+new Vector3(boardX+.12f,.80f,.45f);
        Shape("Directory post",pillar,new Vector3(.06f,1.60f,.075f),frame);
        // Additional floor studs on the long exhibition return aisle make it traceable in blackout.
        if(venue==0)
        {
            for(float z=-34;z>-72;z-=3.0f)
                Shape("Rear aisle light",new Vector3(-24.64f,.019f,z),new Vector3(.063f,.022f,.60f),accent);
            for(float x=-23;x<8;x+=3.0f)
                Shape("Rear crossover light",new Vector3(x,.019f,-72.62f),new Vector3(.60f,.022f,.063f),accent);
        }
    }
}

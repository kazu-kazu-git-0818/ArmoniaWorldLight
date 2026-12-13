using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

public static class ArenaBankGeometry
{
    const string Dir="Assets/PrismLive/Art/";
    static T Asset<T>(T value,string name,bool write) where T:Object {
        value.name=name;
#if UNITY_EDITOR
        if(write) {
            string path=Dir+name+(value is Mesh ? ".asset" : ".mat");
            T old=AssetDatabase.LoadAssetAtPath<T>(path);
            if(old) {EditorUtility.CopySerialized(value,old); Object.DestroyImmediate(value);EditorUtility.SetDirty(old);return old;}
            AssetDatabase.CreateAsset(value,path);
        }
#endif
        return value;
    }
    static Material Ink(string shader,string name,float pass,bool write) {
        var m=new Material(Shader.Find(shader));m.enableInstancing=true;
        if(m.HasProperty("_Mode"))m.SetFloat("_Mode",pass);
        return Asset(m,name,write);
    }
    static Transform Node(Transform parent,int layer,string name,Vector3 position) {
        var g=new GameObject(name);g.layer=layer;g.transform.SetParent(parent,false);g.transform.localPosition=position;return g.transform;
    }
    static MeshRenderer Optic(Transform t,Mesh mesh,Material mat) {
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
        r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;return r;
    }
    public static Mesh Rays() {
        const int sides=24;
        var v=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
        for(int j=0;j<sides;j++) {
            float a=2f*Mathf.PI*j/sides;
            var radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0f);
            v.Add(radial);v.Add(radial+Vector3.forward);
            uv.Add(new Vector2(0,0));uv.Add(new Vector2(0,1));
            int k=2*j,n=2*((j+1)%sides);
            tri.AddRange(new[]{k,n,k+1,n,n+1,k+1});
        }
        int near=v.Count,far=near+1;
        v.Add(Vector3.zero);v.Add(Vector3.forward);uv.Add(Vector2.zero);uv.Add(Vector2.up);
        for(int j=0;j<sides;j++) {
            int k=2*j,n=2*((j+1)%sides);
            tri.AddRange(new[]{near,n,k,far,k+1,n+1});
        }
        // Four tagged vertices share the existing shaft pass. The shader constructs
        // their camera-facing halo in metres around the lens in each eye.
        int halo = v.Count;
        foreach (var corner in new[] {Vector2.zero, Vector2.right, Vector2.one, Vector2.up})
        {
            v.Add(Vector3.zero);
            uv.Add(new Vector2(2f + corner.x, corner.y));
        }
        tri.AddRange(new[]{halo,halo+1,halo+2,halo,halo+2,halo+3});
        var m=new Mesh();m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(tri,0);m.RecalculateBounds();return m;
    }
    static Mesh Disc() {
        var m=new Mesh();m.vertices=new[]{new Vector3(-.5f,-.5f),new Vector3(.5f,-.5f),new Vector3(.5f,.5f),new Vector3(-.5f,.5f)};
        m.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};m.triangles=new[]{0,1,2,0,2,3};m.RecalculateBounds();return m;
    }
    static void Metal(Transform parent,int layer,string name,Vector3 pos,Vector3 size,Material mat) {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.layer=layer;
        go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localScale=size;
        var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
        var col=go.GetComponent<Collider>(); if(Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col);
    }
    static void MarkBox(Transform guides,Transform surface,string label)
    {
        Vector3 min=Vector3.one*float.PositiveInfinity,max=Vector3.one*float.NegativeInfinity;
        for(int n=0;n<8;n++)
        {
            var point=new Vector3((n&1)==0?-.5f:.5f,(n&2)==0?-.5f:.5f,(n&4)==0?-.5f:.5f);
            point=guides.InverseTransformPoint(surface.TransformPoint(point));
            min=Vector3.Min(min,point);max=Vector3.Max(max,point);
        }
        Node(guides,guides.gameObject.layer,label+" min",min);
        Node(guides,guides.gameObject.layer,label+" max",max);
    }
    static void MarkSurfaces(Transform arena,Transform stage,int layer,Material metal,bool world)
    {
        var marks=Node(arena,layer,"Aim surfaces",Vector3.zero);
        Transform deck=world ? GameObject.Find("Stage deck").transform : stage.Find("Main deck");
        MarkBox(marks,deck,"Deck");
        if(world) MarkBox(marks,GameObject.Find("Ceiling").transform,"Ceiling");
        else
        {
            // Only its underside renders so the operator's plan view remains open.
            var cover=GameObject.CreatePrimitive(PrimitiveType.Quad);
            cover.name="House ceiling underside";cover.layer=layer;
            cover.transform.SetParent(arena,false);cover.transform.localPosition=new Vector3(0,8.675f,-2.4f);
            cover.transform.localRotation=Quaternion.FromToRotation(Vector3.back,Vector3.down);
            cover.transform.localScale=new Vector3(25f,23f,1f);
            var col=cover.GetComponent<Collider>();col.enabled=false;Object.Destroy(col);
            var ren=cover.GetComponent<MeshRenderer>();ren.sharedMaterial=stage.Find("Main deck").GetComponent<Renderer>().sharedMaterial;
            ren.shadowCastingMode=ShadowCastingMode.Off;
            Node(marks,layer,"Ceiling min",new Vector3(-12.5f,8.675f,-13.9f));
            Node(marks,layer,"Ceiling max",new Vector3(12.5f,8.925f,9.1f));
        }
        int number=0;
        foreach(Transform t in arena)
        {
            if(t.name!="Scenic wing reflector")continue;
            MarkBox(marks,t,t.localPosition.x<0?"Left wing":"Right wing");
            number++;
        }
        if(number!=2)throw new System.InvalidOperationException("Expected the two scenic wing reflectors.");
    }
    public static void Build(Transform parent,int layer,out Transform[] pivots,out MeshRenderer[] beams,out MeshRenderer[] hardware,out MeshRenderer[] footprints,out Vector3[] origins,bool write=false) {
        var root=Node(parent,layer,"Arena optical banks",Vector3.zero);
        var ray=Asset(Rays(),"Arena shaft mesh",write);var headMeshes=new Mesh[4];
        for(int bank=0;bank<4;bank++) headMeshes[bank]=Asset(Object.Instantiate(PrismFixtureModels.Bank(bank)),"Fixture bank "+(bank+1),write);
        var hitMesh=Asset(Disc(),"Arena focus mesh",write);
        var haze=Ink("PrismLive/Arena shafts","Arena aerial rays",0,write);
        var hit=Ink("PrismLive/Arena shafts","Arena landing pools",1,write);
        var casing=Ink("PrismLive/Arena lamp","Arena nested optics",0,write);
        var metal=new Material(Shader.Find("Standard"));metal.color=new Color(.115f,.135f,.175f);
        metal.SetFloat("_Glossiness",.31f);metal=Asset(metal,"Arena scenic metal",write);
        for(int s=-1;s<=1;s+=2) {
            Metal(root,layer,"Scenic wing reflector",new Vector3(s*6.56f,3.80f,7.79f),new Vector3(1.99f,5.64f,.18f),metal);
            Metal(root,layer,"Boom spine",new Vector3(s*6.82f,3.36f,5.36f),new Vector3(.14f,5.16f,.17f),metal);
            Metal(root,layer,"Floor pipe",new Vector3(s*5.54f,1f,3.53f),new Vector3(.15f,.14f,3.75f),metal);
        }
        Metal(root,layer,"Upstage carrier",new Vector3(0,6.58f,5.38f),new Vector3(12.1f,.16f,.24f),metal);
        Metal(root,layer,"Downstage carrier",new Vector3(0,6.34f,.40f),new Vector3(12.1f,.16f,.24f),metal);
        MarkSurfaces(root,parent,layer,metal,write);
        pivots=new Transform[24];beams=new MeshRenderer[24];hardware=new MeshRenderer[24];footprints=new MeshRenderer[24];origins=new Vector3[24];
        for(int i=0;i<24;i++) {
            int bank=i/6, slot=i%6, pair=slot<3?2-slot:slot-3;float s=slot<3?-1:1;
            Vector3 o=bank==0 ? new Vector3(s*(1.05f+pair*2.27f),6.20f,5.38f)
                     :bank==1 ? new Vector3(s*(1.02f+pair*2.38f),5.96f,.40f)
                     :bank==2 ? new Vector3(s*5.54f,1.34f,1.92f+1.60f*pair)
                     :new Vector3(s*6.82f,2.08f+pair*1.44f,5.0f);
            origins[i]=o;
            var pivot=Node(root,layer,"Optic "+(i+1).ToString("00"),o);pivots[i]=pivot;
            hardware[i]=Optic(Node(pivot,layer,"Barrel and iris",Vector3.zero),headMeshes[bank],casing);
            beams[i]=Optic(Node(pivot,layer,"Shaft",Vector3.zero),ray,haze);beams[i].enabled=false;
            footprints[i]=Optic(Node(root,layer,"Focus "+(i+1).ToString("00"),Vector3.zero),hitMesh,hit);footprints[i].enabled=false;
        }
    }
}

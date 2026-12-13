using UnityEngine;
using UnityEngine.Rendering;

// Generated in the rig's local coordinate system on both the portable world
// prefab and the standalone virtual stage. Receiver faces are real surfaces.
public static class ArenaLaserMounts
{
    public static Vector3 Emitter(float side) { return new Vector3(6.53f*side,3.85f,.89f); }

    public static void FitRoom(Transform root,Material metal,Material optical,int layer,bool physical)
    {
        var group=new GameObject("Laser receiver architecture").transform;
        group.SetParent(root,false);
        Part(group,"Beam receiver | rear portal",PrimitiveType.Cube,new Vector3(0,6.23f,7.435f),
            new Vector3(11.76f,.22f,.15f),metal,layer,physical);
        for(int s=-1;s<=1;s+=2)
        {
            Part(group,"Beam receiver | "+(s<0?"left":"right")+" wing",PrimitiveType.Cube,
                new Vector3(s*6.79f,4.44f,6.62f),new Vector3(.31f,3.16f,.20f),metal,layer,physical);
            Strut(group,new Vector3(s*6.79f,5.87f,6.62f),new Vector3(s*5.79f,6.23f,7.435f),.13f,metal,layer);
            Strut(group,new Vector3(s*6.79f,3.29f,6.61f),new Vector3(s*7.04f,3.29f,6.35f),.09f,metal,layer);
            Strut(group,new Vector3(s*6.53f,3.98f,.89f),new Vector3(s*7.02f,4.24f,.65f),.10f,metal,layer);
            Strut(group,new Vector3(s*6.53f,3.94f,.89f),new Vector3(s*7.02f,3.79f,.65f),.055f,metal,layer);
            Strut(group,new Vector3(s*4.05f,6.62f,-3.35f),new Vector3(s*6.84f,6.43f,.65f),.070f,metal,layer);
        }
        // This backlit diffuser is visible from both sides of the arch.
        Part(group,"Beam receiver | audience arch",PrimitiveType.Cube,new Vector3(0,6.62f,-3.37f),
            new Vector3(8.24f,.18f,.12f),optical,layer,physical);
        for(int s=-1;s<=1;s+=2)
            Part(group,"Arch lens bezel",PrimitiveType.Cube,new Vector3(0,6.62f+s*.113f,-3.37f),
                new Vector3(8.34f,.046f,.13f),metal,layer,false);
    }

    public static void FitEmitter(Transform pivot,Material metal,Material optical,int layer,
        out MeshRenderer lens,out MeshRenderer footprint,out MeshRenderer guide,Transform rig)
    {
        Part(pivot,"Scanner body",PrimitiveType.Cube,new Vector3(0,0,-.234f),
            new Vector3(.47f,.285f,.435f),metal,layer,false);
        Part(pivot,"Aperture barrel",PrimitiveType.Cylinder,new Vector3(0,0,-.086f),
            new Vector3(.205f,.085f,.205f),metal,layer,false).transform.localRotation=Quaternion.Euler(90,0,0);
        // The convex face and its thin sidewall remain readable from a
        // glancing audience view even when the barrel faces upstage.
        lens=Part(pivot,"Launch aperture",PrimitiveType.Sphere,Vector3.zero,new Vector3(.174f,.128f,.082f),optical,layer,false);
        footprint=Part(rig,"Receiver contact | "+pivot.name,PrimitiveType.Quad,Vector3.zero,
            new Vector3(.48f,.226f,1f),optical,layer,false);
        guide=Part(pivot,"Scanner axial ray",PrimitiveType.Cylinder,Vector3.zero,Vector3.one,optical,layer,false);
        guide.transform.localRotation=Quaternion.Euler(90f,0f,0f);
        lens.enabled=false;footprint.enabled=false;guide.enabled=false;
    }

    static void Strut(Transform group,Vector3 a,Vector3 b,float width,Material material,int layer)
    {
        var delta=b-a;
        Part(group,"Receiver rigging",PrimitiveType.Cube,(a+b)*.5f,new Vector3(width,width,delta.magnitude),
            material,layer,false).transform.localRotation=Quaternion.LookRotation(delta);
    }

    static MeshRenderer Part(Transform parent,string name,PrimitiveType shape,Vector3 position,
        Vector3 size,Material mat,int layer,bool receiverCollider)
    {
        var item=GameObject.CreatePrimitive(shape);
        item.name=name;item.layer=receiverCollider?11:layer;
        item.transform.SetParent(parent,false);
        item.transform.localPosition=position;item.transform.localScale=size;
        var collider=item.GetComponent<Collider>();
        if(!receiverCollider){collider.enabled=false;if(Application.isPlaying)Object.Destroy(collider);else Object.DestroyImmediate(collider);}
        var renderer=item.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        return renderer;
    }
}

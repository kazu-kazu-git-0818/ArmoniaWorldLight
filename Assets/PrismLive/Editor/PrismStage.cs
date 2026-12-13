using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The rehearsal room stays separate from the portable lighting rig.
internal sealed class PrismStage
{
    const string Art = "Assets/PrismLive/Art/";
    readonly Transform room;
    readonly Transform luminous;
    readonly Material graphite, steel, deck, pale, line, practical, aisle;
    public MeshRenderer LampBank { get; private set; }
    readonly Dictionary<Material, List<MeshFilter>> batches = new Dictionary<Material, List<MeshFilter>>();

    public PrismStage(Transform parent)
    {
        room = parent;
        luminous = new GameObject("Scenic display and trim").transform;
        luminous.SetParent(room, false);
        graphite = Finish("Graphite", new Color(.122f,.128f,.15f), .14f);
        deck = Finish("Deck", new Color(.23f,.225f,.245f), .27f);
        steel = Finish("Rigging", new Color(.32f,.34f,.36f), .38f);
        pale = Finish("Aluminium", new Color(.50f,.51f,.53f), .51f);
        line = Finish("Inlay", new Color(.34f,.42f,.42f), 0, true);
        aisle = Finish("Aisle glow",new Color(.28f,.275f,.24f),0,true);
        practical = AssetDatabase.LoadAssetAtPath<Material>(Art+"Scenic lamps.mat");
        if (!practical)
        {
            practical = new Material(Shader.Find("PrismLive/Scenic lamp bank"));
            AssetDatabase.CreateAsset(practical,Art+"Scenic lamps.mat");
        }
    }

    Material Finish(string name, Color color, float smooth, bool unlit = false)
    {
        string path = Art + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find(unlit ? "Unlit/Color" : "Standard"));
            AssetDatabase.CreateAsset(mat,path);
        }
        mat.color = color;
        if (!unlit)
        {
            mat.SetFloat("_Glossiness", smooth);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color.linear * .21f);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    GameObject Shape(string name, PrimitiveType type, Vector3 pos, Vector3 size, Material mat, bool solid = false)
    {
        var o = GameObject.CreatePrimitive(type);
        o.name = name;
        o.transform.SetParent(mat == line || mat == practical ? luminous : room, false);
        o.transform.localPosition = pos;
        o.transform.localScale = size;
        if (solid) o.layer = 11;
        else Object.DestroyImmediate(o.GetComponent<Collider>());
        o.GetComponent<Renderer>().sharedMaterial = mat;
        if (!solid)
        {
            if (!batches.ContainsKey(mat)) batches[mat] = new List<MeshFilter>();
            batches[mat].Add(o.GetComponent<MeshFilter>());
        }
        return o;
    }

    void Box(string name, float x,float y,float z,float sx,float sy,float sz,Material mat,bool solid=false)
    {
        Shape(name,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(sx,sy,sz),mat,solid);
    }

    void Bar(Vector3 a, Vector3 b, float radius, Material mat)
    {
        Vector3 delta = b-a;
        var o = Shape("Tube", PrimitiveType.Cylinder,(a+b)*.5f,new Vector3(radius*2,delta.magnitude*.5f,radius*2),mat);
        o.transform.rotation = Quaternion.FromToRotation(Vector3.up, delta);
    }

    void Gantry(float z)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s*7;
            for(int leg = -1; leg <= 1; leg += 2)
                Bar(new Vector3(x+leg*.13f,.8f,z),new Vector3(x+leg*.13f,6.53f,z),.047f,steel);
            for(int i=0;i<9;i++)
                Bar(new Vector3(x-.13f,.82f+i*.61f,z),new Vector3(x+.13f,1.43f+i*.61f,z),.018f,pale);
        }
        for(int s=-1;s<=1;s+=2)
            Bar(new Vector3(-7,6.35f+s*.15f,z),new Vector3(7,6.35f+s*.15f,z),.042f,steel);
        Bar(new Vector3(-7,6.48f,z+.26f),new Vector3(7,6.48f,z+.26f),.04f,steel);
        for(int i=0;i<28;i++)
        {
            float x=-7+i*.5f;
            Bar(new Vector3(x,6.2f,z),new Vector3(x+.25f,6.5f,z),.018f,pale);
            Bar(new Vector3(x+.25f,6.5f,z),new Vector3(x+.5f,6.2f,z),.018f,pale);
        }
    }

    public GameObject Build()
    {
        Box("Audience floor",0,-.14f,-1,25,.28f,26,deck,true);
        Box("Stage deck",0,.4f,4.65f,16,.8f,8.3f,deck,true);
        Box("Rear wall",0,4.8f,8.85f,25,9.6f,.32f,graphite,true);
        Box("Rear of auditorium",0,4.8f,-13.8f,25,9.6f,.24f,graphite,true);
        Box("Ceiling",0,8.8f,-2.4f,25,.25f,23,graphite,true);
        for(int sign=-1;sign<=1;sign+=2)
        {
            Box("Side wall",sign*12.3f,4.4f,-2.4f,.25f,8.8f,23,graphite,true);
            for(int i=0;i<4;i++)
            {
                float h=.16f*(i+1), z=-.82f+i*.36f;
                Box("Stage access "+(i+1),sign*6.45f,h*.5f,z,2.7f,h,.37f,deck,true);
                Box("Step marking",sign*6.45f,h+.002f,z-.136f,2.4f,.004f,.026f,line);
            }
            // Fluted black masking catches side light from the moving heads.
            for(int i=0;i<23;i++)
                Box("Wing fin",sign*(5.45f+.152f*i),3.6f,7.8f+(i%2)*.09f,.085f,5.6f,.24f,steel);
            for(int i=0;i<3;i++)
            {
                float x=sign*(7.95f+i*.72f);
                Box("Side blade",x,3.38f,6.64f,.45f,5.15f,.24f,graphite);
                Box("Blade inlay",x-sign*.12f,3.38f,6.50f,.028f,4.85f,.018f,line);
            }
            for(int bank=0;bank<2;bank++)
            {
                float bx=sign*(5.85f+.85f*bank), by=1.7f+bank*.72f;
                Box("Six-lamp case",bx,by,7.02f,.68f,1.0f,.22f,graphite);
                Shape("Six-lamp lenses",PrimitiveType.Quad,new Vector3(bx,by,6.9f),new Vector3(.62f,.93f,1),practical);
            }
            // Low houselights mark the room perimeter and remain visible in blackout.
            for(int i=0;i<10;i++)
                Box("Aisle inlay",sign*8.9f,.002f,-10+i*1.5f,.058f,.006f,.55f,aisle);
            for(int i=0;i<6;i++)
            {
                float z=-11+i*2.85f;
                Box("Acoustic baffle",sign*12.1f,2.1f,z,.16f,3.8f,2.44f,steel);
                Box("Sconce housing",sign*11.98f,1.1f,z,.14f,.22f,.65f,graphite);
                Box("Low side light",sign*11.9f,1.07f,z,.012f,.037f,.57f,aisle);
            }
            Box("Rear exit surround",sign*6.4f,1.13f,-13.57f,1.58f,2.26f,.09f,steel);
            Box("Access door",sign*6.4f,1.07f,-13.50f,1.41f,2.13f,.07f,graphite);
            Box("Rear wall light",sign*6.4f,2.35f,-13.46f,.75f,.047f,.04f,aisle);
        }
        Gantry(.65f); Gantry(6.35f);
        Bar(new Vector3(0,6.22f,.65f),new Vector3(0,6.22f,6.35f),.046f,steel);
        // A full-size vocal mic gives lighting operators a fixed performer mark.
        var basePoint = new Vector3(0,.84f,3.05f);
        for (int i=0;i<3;i++)
        {
            Vector3 foot = Quaternion.Euler(0,i*120f,0) * new Vector3(0,0,.28f);
            Bar(basePoint+Vector3.up*.085f,basePoint+foot,.019f,steel);
        }
        var micTop = basePoint + new Vector3(0,1.40f,0);
        Bar(basePoint,micTop,.017f,pale);
        var tip = micTop+new Vector3(.08f,.15f,.13f);
        Bar(micTop,tip,.025f,graphite);
        Shape("Microphone grille",PrimitiveType.Sphere,tip,new Vector3(.057f,.066f,.057f),pale);
        for(int side=-1;side<=1;side+=2)
        {
            var wedge=Shape("Stage monitor",PrimitiveType.Cube,new Vector3(side*3.25f,1.04f,1.18f),
                new Vector3(.89f,.33f,.50f),graphite);
            wedge.transform.localRotation=Quaternion.Euler(-19f,side*8f,0);
        }
        Box("Deck lip",0,.67f,.485f,15.9f,.037f,.028f,line);
        Box("Screen housing",0,3.57f,8.13f,10.96f,4.85f,.18f,graphite);
        Box("Frame left",-5.47f,3.57f,8.01f,.024f,4.8f,.03f,line);
        Box("Frame right",5.47f,3.57f,8.01f,.024f,4.8f,.03f,line);
        var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        screen.name = "Prism • centre screen";
        screen.transform.SetParent(luminous,false);
        screen.transform.localPosition = new Vector3(0,3.57f,8.014f);
        screen.transform.localScale = new Vector3(10.9f,4.77f,1);
        Object.DestroyImmediate(screen.GetComponent<Collider>());
        const string artPath = Art + "KeyArt.mat";
        var art = AssetDatabase.LoadAssetAtPath<Material>(artPath);
        if (!art) {art=new Material(Shader.Find("Unlit/Texture"));AssetDatabase.CreateAsset(art,artPath);}
        art.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"PrismKeyArt.png");
        EditorUtility.SetDirty(art);screen.GetComponent<Renderer>().sharedMaterial=art;
        CombineDecor();
        return luminous.gameObject;
    }

    void CombineDecor()
    {
        foreach(var item in batches)
        {
            var parts=new CombineInstance[item.Value.Count];
            for(int i=0;i<parts.Length;i++)
            {
                var f=item.Value[i]; parts[i].mesh=f.sharedMesh;
                parts[i].transform=room.worldToLocalMatrix*f.transform.localToWorldMatrix;
            }
            var mesh=new Mesh {name="Stage "+item.Key.name,indexFormat=IndexFormat.UInt32};
            mesh.CombineMeshes(parts);
            string path=Art+"/Stage_"+item.Key.name+".asset";
            path=path.Replace("//","/");
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing) {EditorUtility.CopySerialized(mesh,existing); Object.DestroyImmediate(mesh);mesh=existing;}
            else AssetDatabase.CreateAsset(mesh,path);
            var combined=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            combined.transform.SetParent(item.Key==line||item.Key==practical?luminous:room,false);
            combined.GetComponent<MeshFilter>().sharedMesh=mesh;
            combined.GetComponent<MeshRenderer>().sharedMaterial=item.Key;
            if (item.Key==practical) LampBank=combined.GetComponent<MeshRenderer>();
            foreach(var f in item.Value) Object.DestroyImmediate(f.gameObject);
        }
    }
}

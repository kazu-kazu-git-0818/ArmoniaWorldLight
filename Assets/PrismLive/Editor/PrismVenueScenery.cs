using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Venue coordinates are metres measured from the deck lip: +Z is upstage, +Y is up.
public static partial class PrismVenueScenery
{
    const string Folder = "Assets/PrismLive/VenueKits";
    const string Art = "Assets/PrismLive/Art/";
    static readonly string[] Ids = {"Expo", "Wide", "Club"};

    public static void BuildAll()
    {
        EnsureFolder(Folder);
        EnsureFolder(Folder+"/Geometry");
        EnsureFolder(Folder+"/Surfaces");
        for(int i=0;i<Ids.Length;i++)
        {
            var venue = new Venue(i);
            try { venue.Build(); }
            finally { Object.DestroyImmediate(venue.root.gameObject); }
        }
        AssetDatabase.SaveAssets();
    }

    public static Transform InstallExpo()
    {
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/ExpoScenery.prefab");
        var instance=(GameObject)PrefabUtility.InstantiatePrefab(source);
        instance.transform.position=new Vector3(0,.80f,.50f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
        return instance.transform;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        int split=folder.LastIndexOf('/');
        AssetDatabase.CreateFolder(folder.Substring(0,split),folder.Substring(split+1));
    }

    static Vector3 V(float x,float y,float z) {return new Vector3(x,y,z);}
    static Transform Node(Transform parent,string name)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        return t;
    }

    static Material Finish(string name,Color color,float gloss,float metal,float emission)
    {
        var path=Folder+"/Surfaces/"+name+".mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material){material=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(material,path);}
        material.color=color;
        material.SetFloat("_Glossiness",gloss);
        material.SetFloat("_Metallic",metal);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor",color.linear*emission);
        material.enableInstancing=true;
        EditorUtility.SetDirty(material);
        return material;
    }

    sealed class Batch
    {
        public Transform group;
        public Material finish;
        public readonly List<CombineInstance> pieces=new List<CombineInstance>();
    }

    sealed partial class Venue
    {
        public readonly Transform root;
        readonly int kind;
        readonly string id;
        readonly float width,depth,rise,roof,frontY,frontZ,rearY,rearZ,sideX,sideY,sideZ,
            floorX,floorY,floorBegin,floorEnd,wingX,wingY,wingZ,wingW,wingH,wingD,screenY,screenZ,screenW,screenH,houseHalf,houseEnd;
        readonly Transform scenery,anchors;
        Transform current;
        readonly Dictionary<string,Batch> groups=new Dictionary<string,Batch>();
        readonly Material concrete,zinc,iron,deck,black,brass,houselight,wood,brick,velvet,practicals;
        readonly Mesh cube,tube,quad;
        public Venue(int index)
        {
            kind=index;id=Ids[index];
            width=Pick(22,26,11);depth=Pick(11,7,6.2f);rise=Pick(.80f,.80f,.60f);
            roof=Pick(11.65f,7.05f,4.95f);houseHalf=Pick(30f,19.2f,7.65f);houseEnd=Pick(-99f,-21,-13);
            frontY=Pick(7,5.4f,4.2f);frontZ=Pick(.65f,.45f,.40f);
            rearY=Pick(7.35f,5.20f,3.90f);rearZ=Pick(8.5f,5.60f,5.10f);
            sideX=Pick(9.45f,11.6f,4.70f);sideY=Pick(3.35f,2.60f,1.92f);sideZ=Pick(6.15f,4.2f,3.50f);
            floorX=Pick(7.95f,10.10f,4.10f);floorY=Pick(.20f,.20f,.18f);
            floorBegin=Pick(1.30f,.70f,.75f);floorEnd=Pick(7.40f,5.25f,4.60f);
            wingX=Pick(8.10f,9.40f,4.10f);wingY=Pick(3.16f,2.35f,1.72f);
            wingZ=Pick(8.95f,5.92f,5.16f);wingW=Pick(2.5f,2.90f,1.30f);
            wingH=Pick(6.10f,4.42f,3.22f);wingD=Pick(.16f,.16f,.12f);
            screenY=Pick(3.42f,2.60f,1.93f);screenZ=Pick(9.35f,6.15f,5.65f);
            screenW=Pick(10.24f,10.08f,5.76f);screenH=Pick(5.76f,3.94f,3.24f);
            root=Node(null,id+"Scenery");scenery=Node(root,"Scenic display and trim");anchors=Node(root,"RigAnchors");
            current=root;
            concrete=Finish("Cast concrete",new Color(.33f,.36f,.37f),.23f,.03f,.40f);
            zinc=Finish("Galvanised steel",new Color(.49f,.55f,.59f),.46f,.40f,.41f);
            iron=Finish("Gunmetal",new Color(.22f,.265f,.30f),.38f,.30f,.37f);
            deck=Finish("Graphite stage ply",new Color(.205f,.215f,.23f),.25f,.04f,.37f);
            black=Finish("Acoustic black",new Color(.095f,.105f,.125f),.12f,0,.38f);
            brass=Finish("Amber nosing",new Color(.63f,.42f,.20f),.44f,.28f,.48f);
            houselight=Finish("Frosted aisle light",new Color(.69f,.68f,.54f),.16f,0,.70f);
            wood=Finish("Oiled oak",new Color(.38f,.254f,.165f),.26f,0,.52f);
            brick=Finish("Clinker brick",new Color(.27f,.18f,.17f),.17f,0,.54f);
            velvet=Finish("Oxblood velour",new Color(.28f,.105f,.145f),.12f,0,.55f);
            practicals=AssetDatabase.LoadAssetAtPath<Material>(Art+"Scenic lamps.mat");
            cube=Template(PrimitiveType.Cube);tube=Template(PrimitiveType.Cylinder);quad=Template(PrimitiveType.Quad);
        }
        float Pick(float expo,float wide,float club){return kind==0?expo:kind==1?wide:club;}
        static Mesh Template(PrimitiveType type)
        {
            var primitive=GameObject.CreatePrimitive(type);
            var shape=primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            return shape;
        }
        void Section(string title){current=Node(root,title);}
        void Part(Material mat,Mesh shape,Vector3 position,Vector3 size,Quaternion rotation)
        {
            string key=current.name+"-"+mat.name;
            if(!groups.TryGetValue(key,out var batch))
            {
                batch=new Batch{group=current,finish=mat};groups.Add(key,batch);
            }
            batch.pieces.Add(new CombineInstance{mesh=shape,transform=Matrix4x4.TRS(position,rotation,size)});
        }
        void Box(Material mat,float x,float y,float z,float w,float h,float d)
        {
            Part(mat,cube,V(x,y,z),V(w,h,d),Quaternion.identity);
        }
        void Pipe(Vector3 a,Vector3 b,float radius,Material mat)
        {
            var difference=b-a;
            if(difference.sqrMagnitude<.000001f)return;
            Part(mat,tube,(a+b)*.5f,V(2*radius,difference.magnitude*.5f,2*radius),Quaternion.FromToRotation(Vector3.up,difference));
        }
        void Beam(Vector3 a,Vector3 b,float face,float side,Material mat)
        {
            var d=b-a;
            Part(mat,cube,(a+b)*.5f,V(face,side,d.magnitude),Quaternion.LookRotation(d,Mathf.Abs(d.normalized.y)>.97f?Vector3.forward:Vector3.up));
        }
        Transform Marker(string name,Vector3 center,Vector3 dimensions)
        {
            var t=Node(anchors,name);t.localPosition=center;t.localScale=dimensions;return t;
        }
        void Surface(string name,Vector3 center,Vector3 size,Material mat)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name=name;g.transform.SetParent(root,false);g.transform.localPosition=center;g.transform.localScale=size;
            g.layer=11;g.GetComponent<MeshRenderer>().sharedMaterial=mat;
        }
        void Barrier(Vector3 center,Vector3 size)
        {
            var collider=current.gameObject.AddComponent<BoxCollider>();collider.center=center;collider.size=size;
            current.gameObject.layer=11;
        }

        public void Build()
        {
            float far=depth+2.5f;
            Surface("Audience floor",V(0,-rise-.15f,(far+houseEnd)*.5f),V(houseHalf*2,.3f,far-houseEnd),kind==2?wood:concrete);
            Surface("Stage deck",V(0,-rise*.5f,depth*.5f),V(width,rise,depth),deck);
            // The exhibition roof soars above the lighting system. The solid flown baffle is the
            // calibrated upward aim surface. Its 14.8 x 8.8 m area leaves the hall roof exposed.
            float wallTop = kind==0 ? 15f-rise : roof;
            if(kind==0) Surface("Ceiling",V(0,roof+.08f,-4.1f),V(14.8f,.16f,8.8f),black);
            else Surface("Ceiling",V(0,roof+.08f,(houseEnd+far)*.5f),V(houseHalf*2,.16f,far-houseEnd),black);
            foreach(int side in new[]{-1,1})
            {
                Surface("House wall "+side,V(side*(houseHalf+.11f),(wallTop-rise)*.5f,(far+houseEnd)*.5f),
                    V(.22f,wallTop+rise,far-houseEnd),kind==2?brick:kind==1?black:concrete);
            }
            Surface("House rear",V(0,(wallTop-rise)*.5f,houseEnd-.10f),V(houseHalf*2,wallTop+rise,.20f),kind==2?brick:iron);
            Surface("Upstage wall",V(0,(wallTop-rise)*.5f,far+.10f),V(houseHalf*2,wallTop+rise,.20f),kind==2?brick:black);
            Markers();StageAccess();Mounting();VideoWall();Audience();
            SoundAndDeck();
            if(kind==0)Expo();
            else if(kind==1)Wide();
            else Club();
            Flush();
            PrismConcertSet.Build(kind, scenery);
            string path=Folder+"/"+id+"Scenery.prefab";
            if(!PrefabUtility.SaveAsPrefabAsset(root.gameObject,path))throw new IOException(path);
        }
        void Markers()
        {
            Marker("Deck front",Vector3.zero,Vector3.one);
            Marker("Front truss",V(0,frontY,frontZ),Vector3.one);
            Marker("Rear truss",V(0,rearY,rearZ),Vector3.one);
            Marker("Floor line",V(0,floorY,(floorBegin+floorEnd)*.5f),Vector3.one);
            Marker("Video",V(0,screenY,screenZ),V(screenW,screenH,1));
            foreach(int side in new[]{-1,1})
            {
                string name=side<0?"Left ":"Right ";
                Marker(name+"side truss",V(side*sideX,sideY,sideZ),Vector3.one);
                Marker(name+"floor rail",V(side*floorX,floorY,(floorBegin+floorEnd)*.5f),Vector3.one);
                Marker(name+"wing",V(side*wingX,wingY,wingZ),V(wingW,wingH,wingD));
            }
        }
        void StageAccess()
        {
            Section("Deck edge and stairs");
            Box(iron,0,-rise+.12f,depth*.5f,width+.05f,.22f,depth+.04f);
            Box(iron,0,-.056f,-.018f,width+.04f,.102f,.034f);
            int cases=Mathf.CeilToInt(width/1.9f);
            for(int i=0;i<cases;i++){
                float x=width*((i+.5f)/cases-.5f);
                Box(black,x,-rise*.53f,-.020f,width/cases-.035f,rise*.66f,.031f);
                Box(zinc,x,-.13f,-.037f,.066f,.055f,.017f);
            }
            int steps=Mathf.RoundToInt(rise/.16f);
            float stairWidth=kind==2?1.18f:1.75f;
            foreach(int s in new[]{-1,1})
            {
                float cx=s*(width*.5f-stairWidth*.5f-.28f);
                for(int i=0;i<steps-1;i++){
                    float h=rise*(i+1)/steps,z=-.34f*(steps-1-i)+.17f;
                    Vector3 pos=V(cx,-rise+h*.5f,z),dimensions=V(stairWidth,h,.342f);
                    Box(deck,pos.x,pos.y,pos.z,dimensions.x,dimensions.y,dimensions.z);
                    Barrier(pos,dimensions);
                    Box(brass,cx,-rise+h+.002f,z-.139f,stairWidth-.10f,.005f,.036f);
                }
            }
            if(kind==0)Thrust(0,3.45f,2.9f);
            if(kind==1){Thrust(-7.5f,2.8f,1.8f);Thrust(7.5f,2.8f,1.8f);}
        }
        void Thrust(float x,float w,float d)
        {
            var c=V(x,-rise*.5f,-d*.5f);var size=V(w,rise,d);
            Box(deck,c.x,c.y,c.z,size.x,size.y,size.z);Barrier(c,size);
            Box(iron,x,-.08f,-d-.012f,w,.14f,.022f);
            Box(brass,x,-.033f,-d-.025f,w-.10f,.015f,.012f);
            foreach(int s in new[]{-1,1})Box(iron,x+s*w*.50f,-.08f,-d*.5f,.03f,.14f,d);
        }
        void Lattice(Vector3 a,Vector3 b,float depthM,Material material)
        {
            Vector3 along=(b-a).normalized;
            Vector3 u=Vector3.Cross(along,Mathf.Abs(along.y)>.96f?Vector3.forward:Vector3.up).normalized*depthM*.5f;
            Vector3 v=Vector3.Cross(along,u).normalized*depthM*.5f;
            float radius=Mathf.Clamp(depthM*.073f,.025f,.070f);
            for(int s=-1;s<=1;s+=2)for(int t=-1;t<=1;t+=2)Pipe(a+s*u+t*v,b+s*u+t*v,radius,material);
            int bays=Mathf.CeilToInt(Vector3.Distance(a,b)/(depthM*2.1f));
            for(int i=0;i<bays;i++)
            {
                var p=Vector3.Lerp(a,b,i/(float)bays);var q=Vector3.Lerp(a,b,(i+1)/(float)bays);
                float z=i%2==0?1:-1;
                Pipe(p+u+z*v,q+u-z*v,radius*.54f,material);Pipe(p-u-z*v,q-u+z*v,radius*.54f,material);
                Pipe(p+v-z*u,q+v+z*u,radius*.54f,material);
                if(i%3==0){Pipe(p+u-v,p+u+v,radius*.67f,material);Pipe(p-u+v,p+u+v,radius*.67f,material);}
            }
        }
        void Mounting()
        {
            Section("Lighting points and rails");
            foreach(var row in new[]{V(0,frontY,frontZ),V(0,rearY,rearZ)})
            {
                if(kind!=2)Lattice(V(-sideX,row.y+.17f,row.z),V(sideX,row.y+.17f,row.z),.37f,zinc);
                else Pipe(V(-sideX-.2f,row.y,row.z),V(sideX+.2f,row.y,row.z),.047f,iron);
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*sideX;
                    if(kind==0) { // Fly bars from load-bearing roof nodes using bridles.
                        float gridZ=houseEnd+Mathf.Round((row.z-houseEnd)/7.5f)*7.5f;
                        Pipe(V(x,row.y+.28f,row.z),V(x-.56f,ExpoPitch(x-.56f)-1.10f,gridZ),.030f,iron);
                        Pipe(V(x,row.y+.28f,row.z),V(x+.56f,ExpoPitch(x+.56f)-1.10f,gridZ),.030f,iron);
                    } else if(kind==1) {
                        Lattice(V(x,.12f,row.z),V(x,row.y+.31f,row.z),.42f,zinc);
                        Box(iron,x,.065f,row.z,.75f,.13f,.75f);
                    } else {
                        Beam(V(x,row.y,row.z),V(s*(houseHalf-.06f),row.y,row.z),.13f,.16f,iron);
                        Beam(V(x,row.y+.05f,row.z),V(x,roof-.02f,row.z),.08f,.08f,iron);
                    }
                }
            }
            foreach(int s in new[]{-1,1})
            {
                float x=s*sideX,top=Pick(7.15f,5.42f,3.90f);
                Box(iron,x,.07f,sideZ,.62f,.14f,.60f);
                if(kind!=2)Lattice(V(x,.13f,sideZ),V(x,top,sideZ),.30f,iron);
                else Pipe(V(x,.14f,sideZ),V(x,top,sideZ),.063f,iron);
                Pipe(V(s*floorX,floorY,floorBegin),V(s*floorX,floorY,floorEnd),.058f,zinc);
                foreach(float z in new[]{floorBegin+.10f,floorEnd-.10f})
                {
                    Box(iron,s*floorX,.045f,z,.34f,.09f,.29f);
                    Pipe(V(s*floorX,.05f,z),V(s*floorX,floorY,z),.043f,iron);
                }
            }
        }
        void VideoWall()
        {
            Section("Screen frame and masking");
            Box(black,0,screenY,screenZ+.14f,screenW+.27f,screenH+.27f,.23f);
            for(int s=-1;s<=1;s+=2)
            {
                Box(iron,s*(screenW*.5f+.06f),screenY,screenZ+.025f,.11f,screenH+.22f,.12f);
                // Blank masking starts behind the rig's calibrated reflector face.
                Box(black,s*wingX,wingY,wingZ+.135f,wingW+.23f,wingH+.15f,.10f);
            }
            var matte=GameObject.CreatePrimitive(PrimitiveType.Quad);
            matte.name="Screen standby";matte.transform.SetParent(scenery,false);
            matte.transform.localPosition=V(0,screenY,screenZ+.006f);
            matte.transform.localScale=V(screenW,screenH,1);
            Object.DestroyImmediate(matte.GetComponent<Collider>());
            matte.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"KeyArt.mat");
            current=scenery;
            foreach(int s in new[]{-1,1})for(int i=0;i<3;i++)
            {
                float x=s*(screenW*.50f+.55f+i*.18f);
                Part(practicals,quad,V(x,.85f+i*.34f,screenZ-.04f),V(.26f,.40f,1),Quaternion.identity);
            }
        }
        void Audience()
        {
            Section("Audience aisles");
            float x=Pick(12.6f,14.25f,6.23f);
            for(int s=-1;s<=1;s+=2)for(float z=houseEnd+1;z<-.8f;z+=1.9f)
            {
                Box(iron,s*x,-rise+.004f,z,.072f,.008f,.74f);
                Box(houselight,s*x,-rise+.011f,z,.031f,.009f,.39f);
            }
            // Low crash barriers leave a clear 3.8 m FOH crossover, side stair approaches and thrust.
            if(kind!=2)for(int s=-1;s<=1;s+=2)for(int i=0;i<3;i++){
                float z=kind==0?-3.96f:-2.9f;
                float x0=s*(2.45f+i*2.11f),x1=s*(4.5f+i*2.11f);
                Pipe(V(x0,.18f-rise,z),V(x0,1.01f-rise,z),.025f,iron);
                Pipe(V(x1,.18f-rise,z),V(x1,1.01f-rise,z),.025f,iron);
                Pipe(V(x0,1.01f-rise,z),V(x1,1.01f-rise,z),.033f,zinc);
                for(int j=0;j<10;j++)Box(iron,Mathf.Lerp(x0,x1,(j+.5f)/10),.54f-rise,z,.023f,.72f,.028f);
                Box(iron,(x0+x1)*.5f,.028f-rise,z,2.12f,.055f,.49f);
                Barrier(V((x0+x1)*.5f,.50f-rise,z),V(2.12f,1,.13f));
            }
        }

        float ExpoPitch(float x)
        {
            float a=Mathf.Abs(x);
            if(a<8f)return Mathf.Lerp(29.2f,27.8f,a/8f);
            if(a<22.5f)return Mathf.Lerp(27.8f,19.3f,(a-8f)/14.5f);
            return Mathf.Lerp(19.3f,14.2f,(a-22.5f)/7.5f);
        }

        void ExpoRoof()
        {
            Section("Exhibition roof bays");
            var grid=new[]{-30f,-22.5f,-8f,0f,8f,22.5f,30f};
            float far=depth+2.5f, mid=(houseEnd+far)*.5f;
            for(int cell=0;cell<grid.Length-1;cell++)
            {
                float a=grid[cell],b=grid[cell+1];
                var left=V(a,ExpoPitch(a)+.10f,0);var right=V(b,ExpoPitch(b)+.10f,0);
                Part(iron,cube,V((a+b)*.5f,(left.y+right.y)*.5f,mid),
                    V(Vector3.Distance(left,right),.20f,far-houseEnd),Quaternion.FromToRotation(Vector3.right,(right-left).normalized));
            }
            // 15 structural bays at 7.5 m. Full 60 m spans leave the entire floor column-free.
            for(int bay=0;bay<=15;bay++)
            {
                float z=houseEnd+bay*7.5f;
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*(houseHalf-.31f);
                    Beam(V(x,-rise,z),V(x,14.20f,z),.45f,.60f,zinc);
                    Beam(V(x,10.48f,z),V(s*27.1f,16.0f,z),.36f,.49f,zinc);
                    Box(zinc,x,-rise+.24f,z,.85f,.48f,1.05f);
                    Box(iron,x,7.45f,z,.62f,.20f,.75f);
                }
                for(int panel=0;panel<grid.Length-1;panel++)
                {
                    float xa=grid[panel],xb=grid[panel+1];
                    var a=V(xa,ExpoPitch(xa)-.23f,z);var b=V(xb,ExpoPitch(xb)-.23f,z);
                    Beam(a,b,.33f,.42f,zinc);Beam(a-Vector3.up*.90f,b-Vector3.up*.90f,.23f,.27f,zinc);
                    int n=Mathf.CeilToInt((xb-xa)/2.3f);
                    for(int j=0;j<n;j++)
                    {
                        Vector3 p=Vector3.Lerp(a,b,j/(float)n),q=Vector3.Lerp(a,b,(j+1)/(float)n);
                        if(j%2==0)Beam(p,q-Vector3.up*.90f,.11f,.14f,iron);
                        else Beam(p-Vector3.up*.90f,q,.11f,.14f,iron);
                    }
                }
                if(bay<15)for(int s=-1;s<=1;s+=2)
                {
                    float x=s*22.5f;
                    Beam(V(x,ExpoPitch(x)-1.14f,z),V(x+s*2.0f,ExpoPitch(x+s*2.0f)-1.12f,z+7.5f),.085f,.12f,iron);
                    Pipe(V(x,ExpoPitch(x)-1.15f,z),V(x,11.6f,z),.025f,iron);
                    Box(iron,x,11.52f,z,.36f,.20f,2.8f);
                    Box(houselight,x,11.36f,z,.26f,.07f,2.61f);
                }
            }
            // Longitudinal purlins tie the arches together; the end wall closes the gable above the eaves.
            for(float x=-27;x<=27;x+=3f)
                Beam(V(x,ExpoPitch(x)-.13f,houseEnd),V(x,ExpoPitch(x)-.13f,far),.12f,.19f,iron);
            foreach(float z in new[]{houseEnd,far})for(float x=-29.25f;x<30;x+=1.5f)
            {
                float high=ExpoPitch(x)+.10f, height=high-14.20f;
                Box(iron,x,14.20f+height*.5f,z,1.50f,height,.16f);
                Box(zinc,x-.74f,14.20f+height*.5f,z+(z<0?.12f:-.12f),.05f,height,.05f);
            }
            Section("Flown return canopy");
            foreach(int s in new[]{-1,1})foreach(float z in new[]{-8.25f,.05f})
            {
                float x=s*7.12f;
                float archZ=houseEnd+Mathf.Round((z-houseEnd)/7.5f)*7.5f;
                Pipe(V(x,roof+.17f,z),V(x,ExpoPitch(x)-1.10f,archZ),.031f,iron);
            }
            for(int s=-1;s<=1;s+=2)
                Beam(V(s*7.38f,roof+.22f,-8.5f),V(s*7.38f,roof+.22f,.30f),.12f,.21f,iron);
        }

        void ExpoServices()
        {
            Section("Loading shutters and service galleries");
            for(int s=-1;s<=1;s+=2)
            {
                float wall=s*(houseHalf-.16f);
                for(int i=0;i<6;i++)
                {
                    float z=houseEnd+11+i*17.25f;
                    Box(black,wall,2.59f,z,.14f,6.80f,6.28f);
                    Box(iron,wall-s*.10f,2.53f,z,.10f,6.52f,5.98f);
                    for(int k=0;k<26;k++)Box(zinc,wall-s*.16f,-.60f+k*.25f,z,.023f,.028f,5.92f);
                    Box(brass,wall-s*.20f,6.0f,z,.09f,.115f,6.10f);
                    Box(black,wall-s*.08f,.36f,z+4.34f,.21f,2.30f,1.56f);
                    Box(iron,wall-s*.20f,.28f,z+4.34f,.07f,2.14f,1.36f);
                    Box(houselight,wall-s*.25f,1.63f,z+4.34f,.04f,.14f,.48f);
                    foreach(int q in new[]{-1,1}){
                        Pipe(V(wall-s*.75f,-rise,z+q*3.3f),V(wall-s*.75f,-rise+.85f,z+q*3.3f),.065f,brass);
                        Box(black,wall-s*.80f,-rise+.46f,z+q*3.3f,.12f,.10f,.12f);
                    }
                }
                const float galleryStart=-92,galleryEnd=10;
                Box(iron,s*(houseHalf-.85f),6.10f,(galleryStart+galleryEnd)*.5f,1.12f,.20f,galleryEnd-galleryStart);
                Pipe(V(s*(houseHalf-1.37f),7.10f,galleryStart),V(s*(houseHalf-1.37f),7.10f,galleryEnd),.042f,zinc);
                for(float z=galleryStart;z<=galleryEnd;z+=2)
                    Pipe(V(s*(houseHalf-1.37f),6.20f,z),V(s*(houseHalf-1.37f),7.10f,z),.023f,zinc);
            }
            Section("Hall floor service pits and event blocks");
            // Pit access plates form continuous lines in the concrete. Narrow removable tape is flush with the floor.
            for(float x=-22;x<=22;x+=11)for(float z=houseEnd+3;z<-10;z+=3f)
            {
                Box(iron,x,-rise+.005f,z,.30f,.010f,2.78f);
                Box(zinc,x-.08f,-rise+.012f,z-1.20f,.09f,.004f,.025f);
            }
            for(int s=-1;s<=1;s+=2)for(int row=0;row<7;row++)for(int col=0;col<2;col++)
            {
                float x=s*(6.35f+col*11.35f),z=-14.5f-row*11.25f;
                for(int end=-1;end<=1;end+=2)
                {
                    Box(brass,x,-rise+.006f,z+end*4.48f,9.15f,.009f,.049f);
                    Box(brass,x+end*4.55f,-rise+.006f,z,.049f,.009f,8.99f);
                }
            }
        }

        void Expo()
        {
            ExpoRoof();
            ExpoServices();

            // Large segmented upstage portals frame the LED without encroaching on the laser wings.
            Section("Upstage portals");
            for(int s=-1;s<=1;s+=2)for(int i=0;i<3;i++)
            {
                var a=V(s*(10.05f+i*.92f),.15f,10.22f+i*.48f);
                var b=V(s*(10.05f+i*.92f),5.40f+i*.30f,10.22f+i*.48f);
                var c=V(s*(6.60f+i*.91f),8.56f+i*.26f,10.22f+i*.48f);
                Beam(a,b,.26f,.31f,zinc);Beam(b,c,.26f,.31f,zinc);
                Beam(a+V(-s*.16f,0,-.12f),b+V(-s*.16f,0,-.12f),.055f,.07f,brass);
                Beam(c,V(s*.20f,c.y,c.z),.22f,.29f,iron);
            }
        }

        void Wide()
        {
            Section("Touring goalposts");
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*15.15f;
                Lattice(V(x,-rise+.12f,.18f),V(x,6.62f,.18f),.65f,zinc);
                Lattice(V(x,-rise+.12f,5.82f),V(x,6.10f,5.82f),.52f,zinc);
                Lattice(V(x,6.54f,.18f),V(x,6.03f,5.82f),.44f,iron);
                Lattice(V(x,5.69f,4.25f),V(s*11.88f,5.69f,4.25f),.32f,zinc);
                Box(iron,x,-rise+.14f,.18f,1.32f,.28f,1.2f);
                Box(iron,x,-rise+.14f,5.82f,1.32f,.28f,1.2f);
                for(int i=0;i<3;i++){
                    float xx=s*(10.95f+i*.73f),y=1.8f+i*.36f;
                    Box(iron,xx,y,6.84f,.39f,3.4f+i*.64f,.30f);
                    Box(brass,xx-s*.16f,y,6.66f,.036f,3.2f+i*.64f,.037f);
                }
                for(float z=-14;z<=6;z+=3.6f)
                {
                    // Side tent framing, independent of the touring trusses.
                    Beam(V(s*(houseHalf-.16f),-rise,z),V(s*(houseHalf-.16f),6.85f,z),.13f,.16f,iron);
                    Beam(V(s*(houseHalf-.15f),6.80f,z),V(s*14.6f,7.0f,z),.11f,.16f,zinc);
                }
            }
            Section("Flightcase wings");
            for(int s=-1;s<=1;s+=2)for(int i=0;i<4;i++)
            {
                float x=s*(12.1f+(i%2)*1.22f),z=1.8f+(i/2)*1.2f;
                Box(black,x,-.32f,z,1.03f,.72f,.68f);
                for(int f=-1;f<=1;f+=2){
                    Box(zinc,x+.47f*f,-.32f,z-.343f,.043f,.69f,.022f);
                    Box(zinc,x,-.32f+.29f*f,z-.343f,1.0f,.043f,.022f);
                }
            }
            Section("Stepped panorama");
            for(int s=-1;s<=1;s+=2)for(int i=0;i<4;i++){
                float x=s*(5.92f+i*.77f),h=3.55f-i*.42f;
                Box(black,x,h*.52f,6.49f,.67f,h,.19f);
                Box(iron,x,h*.52f,6.36f,.63f,h-.13f,.04f);
                for(int j=0;j<5;j++)Box(brass,x,((h-.20f)/5f)*(j+.5f),6.333f,.56f,.024f,.025f);
            }
        }

        void Club()
        {
            Section("Club balcony");
            // Front rail is behind the operator, above the rear standing area.
            Box(iron,0,2.08f,-10.25f,14.9f,.36f,4.75f);
            Barrier(V(0,2.08f,-10.25f),V(14.9f,.36f,4.75f));
            Box(wood,0,2.32f,-7.92f,14.95f,.43f,.15f);
            Pipe(V(-7.3f,3.31f,-7.90f),V(7.3f,3.31f,-7.90f),.043f,brass);
            for(float x=-7.2f;x<=7.21f;x+=.62f)Pipe(V(x,2.48f,-7.90f),V(x,3.30f,-7.90f),.023f,iron);
            Barrier(V(0,2.87f,-7.90f),V(14.8f,.9f,.11f));
            for(int s=-1;s<=1;s+=2)
            {
                Box(iron,s*6.95f,.68f,-8.23f,.28f,2.55f,.28f);
                Box(iron,s*6.95f,.70f,-11.50f,.28f,2.60f,.28f);
                for(float z=-6.6f;z<6;z+=1.15f){
                    Box(wood,s*(houseHalf-.13f),.85f,z,.17f,2.9f,.73f);
                    for(int j=0;j<4;j++)
                        Box(black,s*(houseHalf-.24f),.90f,z-.28f+j*.185f,.035f,2.7f,.044f);
                }
                for(int i=0;i<13;i++){
                    float x=s*(3.06f+i*.237f);
                    Part(velvet,tube,V(x,2.32f,6.4f+.06f*(i%2)),V(.31f,2.26f,.28f),Quaternion.identity);
                }
            }
            // Access to the gallery uses the left wall; the operator retains both aisles.
            const int steps=17;
            for(int i=0;i<steps;i++)
            {
                float h=(2.26f+rise)*(i+1)/steps, z=-3.03f-i*.302f;
                Vector3 centre=V(-6.36f,-rise+h*.5f,z),size=V(1.28f,h,.305f);
                Box(wood,centre.x,centre.y,centre.z,size.x,size.y,size.z);Barrier(centre,size);
                Box(brass,centre.x,-rise+h+.003f,z+.124f,1.2f,.006f,.033f);
            }
            Section("Club ceiling joists");
            for(float z=-11.0f;z<7;z+=1.32f)
            {
                Box(iron,0,4.75f,z,15.1f,.26f,.12f);
                Box(wood,0,4.60f,z,15.0f,.065f,.17f);
            }
            foreach(int s in new[]{-1,1})for(int i=0;i<3;i++)
            {
                float x=s*(3.20f+.62f*i);
                Box(black,x,.20f,5.96f,.54f,.40f,.43f);
            }
        }

        void Flush()
        {
            string meshFolder=Folder+"/Geometry/"+id;
            EnsureFolder(meshFolder);
            foreach(var entry in groups)
            {
                Batch b=entry.Value;
                var mesh=new Mesh{name=entry.Key,indexFormat=IndexFormat.UInt32};
                mesh.CombineMeshes(b.pieces.ToArray(),true,true);
                var path=meshFolder+"/"+entry.Key+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(existing);mesh=existing;}
                else AssetDatabase.CreateAsset(mesh,path);
                var t=Node(b.group,b.finish==practicals?"Practical lens bank":b.finish.name);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=b.finish;renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
        }
    }
}

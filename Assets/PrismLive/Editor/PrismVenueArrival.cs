using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Coordinates in the public circulation model are metres. The stage lip is deck level.
// The entry frame has its origin on the threshold, +Z into the house, Y=0 on the foyer floor.
public static class PrismVenueArrival
{
    const string Folder = "Assets/PrismLive/VenueArrival";
    const string SurfaceFolder = Folder + "/Finishes";
    const string MeshFolder = Folder + "/Meshes";

    public static Transform[] Build(int venue, Transform stageLip)
    {
        if (venue < 0 || venue > 2 || !stageLip) throw new ArgumentException("A venue index and a stage lip are required.");
        if (!AssetDatabase.IsValidFolder(SurfaceFolder)) AssetDatabase.CreateFolder(Folder, "Finishes");
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(Folder, "Meshes");
        return new Hall(venue, stageLip).Build();
    }

    static Transform Node(Transform parent, string name, Vector3 pos, float yaw = 0)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localRotation = Quaternion.Euler(0,yaw,0);
        return t;
    }
    static Vector3 V(float x, float y, float z) { return new Vector3(x,y,z); }

    sealed class Hall
    {
        readonly int v;
        readonly string code;
        readonly Transform stage, extension, entry, house;
        readonly float w, len, high, door, clear, rise, deskZ, stairX;
        readonly Material dark, shell, stone, alloy, timber, light, accent, inlay;
        readonly Mesh cube;
        readonly Dictionary<string, List<CombineInstance>> pieces = new Dictionary<string, List<CombineInstance>>();
        readonly Dictionary<string, Material> finishes = new Dictionary<string, Material>();
        readonly Dictionary<string, Transform> batches = new Dictionary<string, Transform>();
        Transform work;
        float Pick(float a, float b, float c) { return v == 0 ? a : v == 1 ? b : c; }

        public Hall(int kind, Transform stageLip)
        {
            v=kind;
            code=new[]{"Expo","Wide","Club"}[v];
            stage=stageLip;
            extension=Node(stage,"Venue circulation",Vector3.zero);
            rise=PrismVenueMounts.DeckHeight[v];
            w=Pick(13,11.4f,7.6f);
            len=Pick(12,9.4f,7.4f);
            high=Pick(5.55f,4.65f,3.10f);
            door=Pick(5,4.4f,3.30f);
            clear=Pick(4.3f,3.55f,2.42f);
            stairX=PrismVenueMounts.Width[v]*.5f-Pick(.875f,.875f,.59f)-.28f;
            deskZ=Pick(-26.8f,-15.8f,-11.3f);
            entry=Node(extension,"Entrance foyer",v==0?V(-30,-rise,-27.65f):v==1?V(6.8f,-rise,-21):V(4.42f,-rise,-13),v==0?90:0);
            house=Node(extension,"House circulation",V(0,-rise,0));
            var sample=GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube=sample.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(sample);
            dark=ColorFinish("Carbon", new Color(.11f,.135f,.16f), .35f, .20f);
            shell=ColorFinish(code+" wall",v==0?new Color(.44f,.51f,.52f):v==1?new Color(.32f,.27f,.31f):new Color(.33f,.16f,.20f),.2f,.06f);
            stone=ColorFinish(code+" floor",v==0?new Color(.45f,.50f,.52f):v==1?new Color(.40f,.38f,.37f):new Color(.27f,.22f,.24f),.28f,.06f);
            alloy=ColorFinish("Satin metal",new Color(.45f,.50f,.51f),.45f,.38f);
            timber=ColorFinish(v==2?"Walnut":"Honey oak",v==2?new Color(.48f,.30f,.20f):new Color(.61f,.46f,.33f),.3f,.05f);
            light=ColorFinish("Warm diffuser",new Color(.89f,.85f,.73f),.2f,0,1.10f);
            accent=ColorFinish(code+" route",v==0?new Color(.39f,.84f,.78f):v==1?new Color(.94f,.67f,.39f):new Color(.94f,.51f,.64f),.25f,.05f,1.0f);
            inlay=ColorFinish("Floor joint",new Color(.22f,.24f,.25f),.30f,.08f);
        }

        Material ColorFinish(string title,Color color,float gloss,float metal,float emission=.47f)
        {
            string path=SurfaceFolder+"/"+title+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat)
            {
                mat=new Material(Shader.Find("Standard")) {name=title};
                AssetDatabase.CreateAsset(mat,path);
            }
            mat.color=color;
            mat.enableInstancing=true;
            // Practical diffusers are directly visible even when a show cue takes all stage lamps out.
            if(emission>=1f)
            {
                mat.shader=Shader.Find("Unlit/Color");
                mat.color=color;
                EditorUtility.SetDirty(mat);
                return mat;
            }
            mat.SetFloat("_Glossiness",gloss);
            mat.SetFloat("_Metallic",metal);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",Color.Lerp(color.linear,color,.38f)*emission);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        void Box(Material mat, Vector3 p, Vector3 size, bool solid=false, Quaternion rotation=default)
        {
            if(rotation.Equals(default(Quaternion))) rotation=Quaternion.identity;
            string key=work.name+" "+mat.name;
            if(!pieces.ContainsKey(key))
            {
                pieces[key]=new List<CombineInstance>();
                finishes[key]=mat;
                batches[key]=work;
            }
            pieces[key].Add(new CombineInstance{mesh=cube,transform=Matrix4x4.TRS(p,rotation,size)});
            if(!solid) return;
            var solidParent=work;
            if(rotation!=Quaternion.identity)
                solidParent=Node(work,"Rotated barrier",p);
            var box=solidParent.gameObject.AddComponent<BoxCollider>();
            if(solidParent!=work){solidParent.localRotation=rotation;box.center=Vector3.zero;}
            else box.center=p;
            box.size=size;
            solidParent.gameObject.layer=11;
        }

        void Flush()
        {
            foreach(var pair in pieces)
            {
                string path=MeshFolder+"/"+code+" "+pair.Key+".asset";
                var mesh=new Mesh{name=code+" "+pair.Key};
                mesh.CombineMeshes(pair.Value.ToArray(),true,true);
                mesh.RecalculateBounds();
                var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(saved){EditorUtility.CopySerialized(mesh,saved);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);}
                else{AssetDatabase.CreateAsset(mesh,path);saved=mesh;}
                var part=Node(batches[pair.Key],finishes[pair.Key].name,Vector3.zero).gameObject;
                part.AddComponent<MeshFilter>().sharedMesh=saved;
                var mr=part.AddComponent<MeshRenderer>();mr.sharedMaterial=finishes[pair.Key];
                mr.shadowCastingMode=ShadowCastingMode.Off;
                mr.receiveShadows=false;
            }
        }

        public Transform[] Build()
        {
            OpenHouseWall();
            work=entry;
            LobbyShell();
            EntryDeskAndSeating();
            HallIdentity();
            FoyerLighting();
            Portal();
            work=house;
            HouseAccess();
            ArtistBay();
            Transform[] destinations=Navigation();
            Flush();
            return destinations;
        }

        void OpenHouseWall()
        {
            var scenic=stage.Find(code+"Scenery");
            if(!scenic) throw new InvalidOperationException("Stage scenery missing in "+stage.name);
            var old=scenic.Find(v==0?"House wall -1":"House rear");
            if(!old)throw new InvalidOperationException("Hall wall missing in "+stage.name);
            work=Node(extension,"Door reveal",Vector3.zero);
            Material material=old.GetComponent<MeshRenderer>().sharedMaterial;
            var p=old.localPosition;
            var s=old.localScale;
            float mid=v==0?p.z:p.x, span=v==0?s.z:s.x;
            float centre=v==0?entry.localPosition.z:entry.localPosition.x;
            float left=centre-door*.5f, right=centre+door*.5f;
            float ymin=p.y-s.y*.5f, ymax=p.y+s.y*.5f;
            void Segment(float a,float b,float low,float top)
            {
                if(b<=a||top<=low)return;
                Vector3 pos=v==0?V(p.x,(low+top)*.5f,(a+b)*.5f):V((a+b)*.5f,(low+top)*.5f,p.z);
                Vector3 dim=v==0?V(s.x,top-low,b-a):V(b-a,top-low,s.z);
                Box(material,pos,dim,true);
            }
            Segment(mid-span*.5f,left,ymin,ymax);
            Segment(right,mid+span*.5f,ymin,ymax);
            Segment(left,right,-rise+clear,ymax);
            old.gameObject.SetActive(false);
            if(PrefabUtility.IsPartOfPrefabInstance(old.gameObject))
                PrefabUtility.RecordPrefabInstancePropertyModifications(old.gameObject);
        }

        void LobbyShell()
        {
            Box(stone,V(0,-.10f,-len*.5f),V(w+.24f,.20f,len+.02f),true);
            Box(dark,V(0,high+.09f,-len*.5f),V(w+.24f,.18f,len),true);
            Box(shell,V(0,high*.5f,-len-.09f),V(w+.30f,high,.18f),true);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(w*.5f+.085f);
                Box(shell,V(x,high*.5f,-len*.5f),V(.17f,high,len+.12f),true);
                Box(dark,V(side*(w*.5f-.028f),.13f,-len*.5f),V(.056f,.26f,len));
                Box(accent,V(side*(w*.5f-.063f),.20f,-len*.5f),V(.018f,.021f,len-.15f));
            }
            // Slab joints and narrow inset lane guides allow the floor to read in full blackout.
            for(float z=-1.2f;z>-len;z-=1.6f)
                Box(inlay,V(0,.002f,z),V(w-.14f,.004f,.012f));
            for(float x=-w*.5f+1.25f;x<w*.5f-.2f;x+=1.6f)
                Box(inlay,V(x,.003f,-len*.5f),V(.012f,.004f,len-.04f));
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(door*.42f);
                Box(dark,V(x,.007f,-len*.47f),V(.094f,.009f,len*.88f));
                for(float z=-.52f;z>-len+.65f;z-=1.32f)
                    Box(accent,V(x,.015f,z),V(.033f,.006f,.86f));
            }
            // Repeated chevrons inlaid in the threshold point toward the actual entrance.
            for(int i=0;i<3;i++)
                for(int s=-1;s<=1;s+=2)
                    Box(accent,V(s*.115f,.015f,-1.0f-i*.40f),V(.05f,.007f,.31f),false,Quaternion.Euler(0,-s*49f,0));
        }

        void EntryDeskAndSeating()
        {
            float cx=-w*.5f+Pick(1.05f,.90f,.62f);
            float deskW=Pick(1.50f,1.25f,.82f);
            float z=-len*.36f;
            Box(dark,V(cx,.50f,z),V(deskW,.94f,2.1f),true);
            Box(timber,V(cx,1.00f,z),V(deskW+.08f,.09f,2.22f));
            Box(accent,V(cx+deskW*.5f+.007f,.76f,z),V(.019f,.039f,2.03f));
            Sign(entry,"info",V(cx,.63f,z-1.057f),0,deskW*.85f,deskW*.206f);
            Box(dark,V(cx+.02f,1.16f,z-.48f),V(.37f,.085f,.26f),false,Quaternion.Euler(-15,0,0));
            Box(light,V(cx+.02f,1.205f,z-.48f),V(.24f,.012f,.16f),false,Quaternion.Euler(-15,0,0));
            // A narrow padded bench on the wall opposite the ticket station leaves the entry lane clear.
            float bx=w*.5f-.45f,bz=-len*.40f,bd=Pick(3.5f,2.8f,1.65f);
            Box(timber,V(bx,.44f,bz),V(.58f,.105f,bd),true);
            Box(timber,V(bx+.23f,.74f,bz),V(.085f,.40f,bd));
            for(int side=-1;side<=1;side+=2)
                Box(alloy,V(bx,.19f,bz+side*bd*.34f),V(.37f,.38f,.08f));
        }
        void HallIdentity()
        {
            float left=-w*.5f+.065f;
            float right=-left;
            float pw=Pick(2.2f,1.7f,1.12f);
            Sign(entry,"poster",V(left,Pick(2.28f,1.95f,1.83f),-len*.68f),-90,pw,pw*4/3);
            if(v==0)
            {
                // Exhibition concourse: exposed portal frames and translucent continuous roof strips.
                for(float z=-1.0f;z>-len;z-=2.55f)
                {
                    Box(alloy,V(0,high-.075f,z),V(w,.15f,.21f));
                    foreach(int s in new[]{-1,1})
                    {
                        Box(alloy,V(s*(w*.5f-.10f),high*.5f,z),V(.16f,high,.22f));
                        Box(dark,V(s*(w*.5f-.18f),1.35f,z),V(.03f,2.70f,.24f));
                        Box(light,V(s*(w*.26f),high-.18f,z-.65f),V(w*.42f,.075f,.20f));
                    }
                }
                // Frosted clerestory windows with metal mullions over the ticket counter.
                for(float z=-1.20f;z>-len;z-=1.25f)
                    Box(alloy,V(right-.05f,3.55f,z),V(.05f,1.27f,1.16f));
            }
            else if(v==1)
            {
                // The foyer repeats the V-folds of the concert shell at architectural scale.
                for(float z=-1;z>-len;z-=1.05f)
                {
                    foreach(int s in new[]{-1,1})
                    {
                        var angle=Quaternion.Euler(0,0,s*5.5f);
                        Box(timber,V(s*w*.25f,high-.39f,z),V(w*.509f,.15f,.28f),false,angle);
                        Box(light,V(s*w*.25f,high-.478f,z),V(w*.486f,.024f,.072f),false,angle);
                    }
                }
                for(float z=-1.4f;z>-len+.20f;z-=.30f)
                    Box(timber,V(right-.016f,1.10f,z),V(.055f,1.95f,.095f));
            }
            else
            {
                // Club: illuminated marquee bulbs, oxblood plaster, staggered brick relief and a low pendulum rail.
                for(int row=0;row<6;row++)for(float z=-.41f-(row%2)*.27f;z>-len+.1f;z-=.54f)
                    Box(row%3==0?dark:shell,V(right-.015f,.31f+row*.23f,z),V(.035f,.195f,.50f));
                for(float z=-.65f;z>-len+.10f;z-=1.2f)
                {
                    Box(dark,V(0,high-.10f,z),V(w,.17f,.16f));
                    foreach(int s in new[]{-1,1})
                    {
                        float x=s*w*.33f;
                        Box(alloy,V(x,high-.23f,z),V(.06f,.22f,.06f));
                        Box(light,V(x,high-.37f,z),V(.25f,.085f,.22f));
                    }
                }
            }
            float mapWidth=Pick(2.65f,2.16f,1.62f);
            Sign(entry,"map",V(right-.085f,1.73f,-len*.42f),90,mapWidth,mapWidth*.625f);
        }

        void FoyerLighting()
        {
            // The two practicals separate the ticket counter from the cooler public circulation lane.
            // Their ranges terminate in the foyer/threshold; the stage and auditorium keep show lighting.
            void Pendant(string name,float x,float z,float y,Color tint,float range,float intensity)
            {
                Box(alloy,V(x,(high+y+.15f)*.5f,z),V(.045f,high-y-.15f,.045f));
                Box(dark,V(x,y+.15f,z),V(.85f,.12f,.46f));
                Box(light,V(x,y+.079f,z),V(.74f,.036f,.36f));
                var lamp=Node(entry,name,V(x,y-.08f,z)).gameObject.AddComponent<Light>();
                lamp.type=LightType.Point;
                lamp.color=tint;
                lamp.intensity=intensity;
                lamp.range=range;
                lamp.shadows=LightShadows.None;
                lamp.renderMode=LightRenderMode.ForcePixel;
                lamp.cullingMask=(1<<0)|(1<<9)|(1<<10)|(1<<11);
            }
            Pendant("Information counter practical",-w*.245f,-len*.35f,Pick(3.35f,3.0f,2.39f),
                new Color(1.0f,.85f,.69f),Pick(9.6f,8.4f,5.8f),Pick(4.2f,3.6f,2.6f));
            Pendant("Public concourse practical",w*.225f,-len*.65f,Pick(3.82f,3.35f,2.51f),
                v==2?new Color(.98f,.80f,.85f):new Color(.77f,.90f,1.0f),Pick(9.5f,8.4f,6.0f),Pick(3.9f,3.5f,2.65f));
        }

        void Portal()
        {
            float headH=Pick(1.04f,.90f,.59f);
            float gateWidth=Pick(5.25f,4.68f,3.2f);
            float wing=(w-door)*.5f;
            for(int s=-1;s<=1;s+=2)
            {
                Box(shell,V(s*(door*.5f+wing*.5f),high*.5f,-.125f),V(wing,high,.23f),true);
                Box(alloy,V(s*(door*.5f+.105f),clear*.5f,-.16f),V(.21f,clear,.42f));
                Box(accent,V(s*(door*.5f+.075f),clear*.5f,-.376f),V(.055f,clear,.023f));
                // Door leaves remain parked along the reveal. The full posted opening is walkable.
                for(float x=door*.5f+.91f;x<w*.5f-.1f;x+=Pick(1.08f,.78f,.63f))
                {
                    Box(v==1?timber:alloy,V(s*x,high*.46f,-.262f),V(v==1?.075f:.034f,high*.91f,.032f));
                    Box(dark,V(s*(x+.04f),high*.46f,-.247f),V(.034f,high*.91f,.026f));
                }
                Box(dark,V(s*(door*.5f+.45f),clear*.49f,-.285f),V(.49f,clear*.98f,.12f));
                Box(light,V(s*(door*.5f+.45f),clear*.63f,-.354f),V(.22f,.52f,.015f));
            }
            Box(dark,V(0,(clear+high)*.5f,-.13f),V(door+.25f,high-clear,.28f),true);
            // Suspend the fascia above the aperture. Club headroom also accounts for its balcony beyond.
            Box(dark,V(0,clear+headH*.48f,-.25f),V(gateWidth+.13f,headH+.05f,.31f));
            Sign(entry,"gate",V(0,clear+headH*.48f,-.416f),0,gateWidth,headH);
            if(v==2)for(int i=0;i<15;i++)
                Box(light,V((-7+i)*gateWidth/15,clear+.024f,-.417f),V(.045f,.045f,.027f));
            Sign(entry,"exit",V(0,clear+.22f,.16f),180,Pick(2.35f,1.95f,1.22f),Pick(.75f,.62f,.39f));
            // At the incoming side of the portal the sign faces the guest, with a diagonal left
            // arrow in the side-loading Expo and a straight arrow at the two end-loading houses.
            Sign(entry,"floor",V(-door*.5f-.65f,1.58f,-.377f),0,Pick(1.46f,1.28f,1.12f),Pick(.465f,.408f,.357f));
        }

        void HouseAccess()
        {
            // Short segmented guide strips hug one side of each circulation route, flush with the floor.
            Vector3 a=v==0?V(-29.8f,.02f,-26.45f):v==1?V(5.71f,.02f,-20.95f):V(3.60f,.02f,-12.92f);
            Vector3 b=v==0?V(-15,.02f,-26.45f):v==1?V(5.71f,.02f,-9):V(3.60f,.02f,-5.3f);
            Stripe(a,b);
            if(v==0)
            {
                Stripe(b,V(-3.70f,.02f,-14.5f));
                ExpoHouseSigns();
            }
            var exit=entry.TransformPoint(V(-door*.5f-.80f,1.81f,.40f));
            Sign(work,"exit",work.InverseTransformPoint(exit),v==0?-90:180,Pick(1.95f,1.7f,1.23f),Pick(.62f,.54f,.39f));
            // A slim blade hangs away from the sightline of the three control screens.
            float postX=v==2?-4.15f:-4.45f;
            Box(dark,V(postX,1.08f,deskZ+1.38f),V(.055f,2.16f,.06f));
            Sign(work,"foh",V(postX,2.10f,deskZ+1.33f),0,v==2?1.08f:1.38f,v==2?.344f:.44f);
        }

        void ExpoHouseSigns()
        {
            // Viewed from the side loading portal, house-left is the turn toward the stage.
            // The signs are cantilevered on the far side of the walking lanes.
            void Blade(string key,float x,float z,float width,float height,float elevation,Material edge)
            {
                Box(dark,V(x,.10f,z),V(.46f,.20f,.76f),true);
                Box(alloy,V(x,elevation*.5f,z),V(.075f,elevation,.13f),true);
                Box(dark,V(x,elevation,z),V(.13f,height+.10f,width+.10f),true);
                Box(edge,V(x-.078f,elevation+height*.50f+.022f,z),V(.017f,.032f,width+.055f));
                Sign(house,key,V(x-.078f,elevation,z),90,width,height);
            }
            Blade("junction",-15.50f,-24.50f,3.25f,1.40f,1.84f,accent);
            Sign(house,"exit",V(-15.42f,1.83f,-24.50f),-90,2.11f,.67f);
            Blade("floor",-8.70f,-18.10f,2.02f,.645f,1.76f,accent);
            Blade("foh",-5.50f,-29.10f,1.90f,.606f,1.74f,light);
        }

        void Stripe(Vector3 a,Vector3 b)
        {
            var delta=b-a;
            int count=Mathf.CeilToInt(delta.magnitude/1.75f);
            for(int i=0;i<count;i++)
                Box(accent,Vector3.Lerp(a,b,(i+.5f)/count),V(.041f,.008f,delta.magnitude/count*.66f),
                    false,Quaternion.LookRotation(delta,Vector3.up));
        }

        void ArtistBay()
        {
            float cx=Pick(17.55f,17.65f,6.53f),z=Pick(3.8f,3.50f,7.46f);
            float width=Pick(4.2f,2.45f,1.82f),depth=Pick(3.9f,3.45f,1.48f),h=Pick(2.65f,2.5f,2.15f);
            Box(shell,V(cx,h*.5f,z+depth*.5f),V(width,h,.13f),true);
            Box(dark,V(cx+width*.5f,h*.5f,z),V(.13f,h,depth),true);
            Box(alloy,V(cx,h-.11f,z-depth*.5f),V(width,.11f,.09f));
            foreach(int s in new[]{-1,1})
                Box(alloy,V(cx+s*(width*.5f-.06f),h*.5f,z-depth*.5f),V(.07f,h,.07f));
            Box(light,V(cx,h-.11f,z+depth*.5f-.09f),V(width*.69f,.07f,.08f));
            // Work counter and illuminated make-up plate are along the back wall.
            Box(timber,V(cx,.91f,z+depth*.5f-.31f),V(width*.86f,.10f,.49f),true);
            Box(alloy,V(cx,1.47f,z+depth*.5f-.10f),V(width*.66f,.78f,.04f));
            for(int s=-1;s<=1;s+=2)
                for(int i=0;i<3;i++)
                    Box(light,V(cx+s*width*.35f,1.23f+i*.23f,z+depth*.5f-.137f),V(.05f,.065f,.035f));
            Sign(work,"stage",V(cx,h-.25f,z-depth*.5f-.055f),0,Mathf.Min(width*.90f,1.62f),Mathf.Min(width*.90f,1.62f)*.31875f);
            // A small ground ribbon leads from the wing apron to the actual stage access stair.
            float aisleX=v==2?7.05f:cx;
            Stripe(V(aisleX,.022f,z-depth*.5f-.12f),V(aisleX,.022f,-1.9f));
            Stripe(V(aisleX,.022f,-1.9f),V(stairX+.52f,.022f,-1.9f));
        }

        void Sign(Transform parent,string key,Vector3 p,float yaw,float width,float height)
        {
            string id=code+"-"+key;
            string matPath=SurfaceFolder+"/"+id+".mat";
            Material mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!mat)
            {
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/Signs/"+id+".png");
                if(!tex)throw new InvalidOperationException("Missing architectural sign "+id);
                mat=new Material(Shader.Find("Unlit/Texture")){name=id,mainTexture=tex,enableInstancing=true};
                AssetDatabase.CreateAsset(mat,matPath);
            }
            var face=GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name=id;
            Object.DestroyImmediate(face.GetComponent<Collider>());
            face.transform.SetParent(parent,false);
            face.transform.localPosition=p;
            face.transform.localRotation=Quaternion.Euler(0,yaw,0);
            face.transform.localScale=V(width,height,1);
            var renderer=face.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }

        Transform[] Navigation()
        {
            var station=Node(house,"Destinations",Vector3.zero);
            float doorToSpawn=len-Pick(1.4f,1.1f,1.1f);
            Vector3 spawnLocal=V(0,.06f,-doorToSpawn);
            var spawn=Node(entry,"Entrance spawn",spawnLocal);
            var floorPos=V(0,.05f,Pick(-13,-7.8f,-4.4f));
            var floor=Node(station,"Main audience",floorPos);
            var desk=Node(station,"FOH operator",V(0,.05f,deskZ));
            var performer=Node(station,"Stage right landing",V(stairX,rise+.05f,.58f),-90);
            var lobbyReturn=Node(entry,"Lobby return",V(-.43f,.06f,-doorToSpawn+.24f));
            float dirX=Pick(1.62f,1.59f,1.43f);
            Node(entry,"Guest directory mount",V(dirX,1.47f,-doorToSpawn+1.94f),30);
            Node(house,"House return mount",floorPos+V(Pick(-4.0f,-3.25f,-2.25f),1.39f,-1.45f),-29);
            Node(house,"FOH return mount",V(-3.65f,1.45f,deskZ+.75f),-20);
            Node(house,"Stage return mount",V(stairX-.59f,rise+1.45f,1.37f),-50);
            var foyerStart=house.InverseTransformPoint(spawn.position);
            var threshold=house.InverseTransformPoint(entry.TransformPoint(V(0,.055f,0)));
            var first=house.InverseTransformPoint(entry.TransformPoint(V(0,.055f,1.1f)));
            var aisle=v==0?V(-15,.055f,-26.95f):V(first.x,.055f,floorPos.z);
            var common=new[]{foyerStart,threshold,first,aisle,floorPos};
            Path("Guest walk",common);
            var deskPath=new List<Vector3>{foyerStart,threshold,first};
            if(v==0)deskPath.Add(V(-7.2f,.055f,deskZ-.74f));
            if(v!=0)deskPath.Add(V(first.x,.055f,deskZ-.74f));
            deskPath.Add(V(0,.055f,deskZ-.74f));
            deskPath.Add(desk.localPosition);
            Path("Desk walk",deskPath);
            var castPath=new List<Vector3>(common);
            castPath.Add(V(stairX,.055f,Pick(-5.3f,-4.45f,-2.34f)));
            castPath.Add(V(stairX,.055f,-1.54f));
            int steps=Mathf.RoundToInt(rise/.16f);
            for(int i=0;i<steps-1;i++)
                castPath.Add(V(stairX,rise*(i+1)/steps+.055f,-.34f*(steps-1-i)+.17f));
            castPath.Add(performer.localPosition);
            Path("Performer walk",castPath);
            return new[]{spawn,floor,desk,performer,lobbyReturn};
        }
        void Path(string name,IEnumerable<Vector3> points)
        {
            var path=Node(house,name,Vector3.zero);
            int i=0;
            foreach(Vector3 pos in points)
                Node(path,"W"+(++i).ToString("00"),pos);
        }
    }
}

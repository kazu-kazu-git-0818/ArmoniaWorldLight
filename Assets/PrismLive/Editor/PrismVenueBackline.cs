using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Adds audience-facing scenery and live lamp cells to a scene instance of the existing venue kit.
// Both photometric bars are measured in metres from the edge and top of the original stage.
public static partial class PrismVenueBackline
{
    const string Folder="Assets/PrismLive/VenueArrival/Backline";
    public static readonly float[] Width={30,32,13};
    public static void Build(int venue,Transform stageLip)
    {
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/PrismLive/VenueArrival","Backline");
        new Wings(venue,stageLip).Build();
        if(venue==2) OpenBalconyLanding(stageLip);
    }

    sealed class Wings
    {
        readonly int v;
        readonly Transform stage,root;
        readonly Mesh cube,quad;
        readonly string code;
        readonly float half,baseHalf,depth,rise,span,frontZ,frontY,backZ,backY;
        readonly Material steel,black,ply,bronze;
        readonly Dictionary<Material,List<CombineInstance>> batches=new Dictionary<Material,List<CombineInstance>>();
        readonly List<CombineInstance> lampCells=new List<CombineInstance>();
        readonly MeshFilter originalLenses;
        float Pick(float a,float b,float c){return v==0?a:v==1?b:c;}
        static Vector3 P(float x,float y,float z){return new Vector3(x,y,z);}
        static Mesh Template(PrimitiveType type)
        {
            var g=GameObject.CreatePrimitive(type);
            var mesh=g.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(g);
            return mesh;
        }
        static Material Finish(string name)
        {
            var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/PrismLive/VenueKits/Surfaces/"+name+".mat");
            if(!mat)throw new InvalidOperationException("Missing stage finish "+name);
            return mat;
        }
        public Wings(int venue,Transform existing)
        {
            v=venue;stage=existing;code=PrismVenueRigLayouts.Codes[v];
            root=new GameObject("Extended wings and show bridge").transform;root.SetParent(stage,false);root.gameObject.layer=11;
            cube=Template(PrimitiveType.Cube);quad=Template(PrimitiveType.Quad);
            half=Width[v]*.5f;baseHalf=PrismVenueMounts.Width[v]*.5f;depth=PrismVenueMounts.Depth[v];rise=PrismVenueMounts.DeckHeight[v];
            span=Pick(14.50f,15.35f,6.10f);
            frontZ=Pick(.8f,.70f,.64f);frontY=Pick(7.90f,5.92f,4.15f);
            backZ=Pick(8.8f,5.85f,5.1f);backY=Pick(8.45f,6.25f,4.38f);
            steel=Finish("Galvanised steel");black=Finish("Gunmetal");ply=Finish("Graphite stage ply");bronze=Finish("Amber nosing");
            var desk=stage.GetComponentInChildren<PrismDesk>(true);
            if(!desk||!desk.scenicLamps)throw new InvalidOperationException("Missing programmable scenic dimmer.");
            originalLenses=desk.scenicLamps.GetComponent<MeshFilter>();
        }
        void Body(Material m,Vector3 p,Vector3 s,Quaternion r)
        {
            if(!batches.TryGetValue(m,out var list)){list=new List<CombineInstance>();batches[m]=list;}
            list.Add(new CombineInstance{mesh=cube,transform=Matrix4x4.TRS(p,r,s)});
        }
        void Box(Material m,Vector3 p,Vector3 s){Body(m,p,s,Quaternion.identity);}
        void Beam(Material m,Vector3 a,Vector3 b,float w,float h)
        {
            var delta=b-a;
            var up=Mathf.Abs(delta.normalized.y)>.99f?Vector3.forward:Vector3.up;
            Body(m,(a+b)*.5f,P(w,h,delta.magnitude),Quaternion.LookRotation(delta,up));
        }
        void Cells(Vector3 p,float w,float h)
        {
            var local=MToL*Matrix4x4.TRS(p,Quaternion.identity,P(w,h,1));
            lampCells.Add(new CombineInstance{mesh=quad,transform=local});
        }
        Matrix4x4 MToL=>originalLenses.transform.worldToLocalMatrix*stage.localToWorldMatrix;

        public void Build()
        {
            foreach(int side in new[]{-1,1})
            {
                Deck(side);
                Tower(side);
                ScenicWing(side);
            }
            Catwalk(frontY,frontZ);
            Catwalk(backY,backZ);
            Crown();
            foreach(var entry in batches)
            {
                var child=new GameObject(entry.Key.name);
                child.transform.SetParent(root,false);
                child.AddComponent<MeshFilter>().sharedMesh=Save(entry.Key.name,entry.Value);
                var renderer=child.AddComponent<MeshRenderer>();renderer.sharedMaterial=entry.Key;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            }
            lampCells.Insert(0,new CombineInstance{mesh=originalLenses.sharedMesh,transform=Matrix4x4.identity});
            originalLenses.sharedMesh=Save("Scenic dimmer cells",lampCells);
            PrefabUtility.RecordPrefabInstancePropertyModifications(originalLenses);
        }

        void Deck(int side)
        {
            float width=half-baseHalf,x=side*(half+baseHalf)*.5f;
            var center=P(x,-rise*.5f,depth*.5f);
            var size=P(width,rise,depth);
            // Matching top lip and solid infill are continuous across the historical wing seam.
            Box(ply,center,size);var collider=root.gameObject.AddComponent<BoxCollider>();collider.center=center;collider.size=size;
            int tiles=Mathf.CeilToInt(width/.90f);
            for(int i=0;i<tiles;i++)
            {
                float xx=side*(baseHalf+width*(i+.5f)/tiles);
                Box(black,P(xx,-rise*.55f,-.018f),P(width/tiles-.035f,rise*.71f,.038f));
                Box(steel,P(xx,-.11f,-.042f),P(.07f,.045f,.019f));
                Cells(P(xx,-.35f,-.046f),Mathf.Min(.29f,width/tiles*.72f),.14f);
            }
            Box(bronze,P(x,-.035f,-.034f),P(width,.026f,.025f));
            for(float z=.60f;z<depth;z+=1.25f)
            {
                Box(black,P(side*(half-.08f),-.32f,z),P(.24f,.53f,.26f));
                Box(steel,P(side*(half-.08f),-.055f,z),P(.32f,.045f,.34f));
            }
        }
        void Tower(int s)
        {
            float x=s*span,t=Pick(.38f,.30f,.19f);
            foreach(float z in new[]{frontZ,backZ})
            {
                float y=z==frontZ?frontY:backY;
                Box(black,P(x,.07f,z),P(t*2.25f,.14f,t*2.25f));
                for(int p=-1;p<=1;p+=2)for(int q=-1;q<=1;q+=2)
                    Beam(steel,P(x+p*t/2,.15f,z+q*t/2),P(x+p*t/2,y+.26f,z+q*t/2),t*.15f,t*.15f);
                int n=Mathf.CeilToInt(y/Pick(.87f,.76f,.65f));
                for(int i=0;i<n;i++)
                {
                    float lo=.15f+(y-.15f)*i/n,hi=.15f+(y-.15f)*(i+1)/n;
                    float a=i%2==0?-.5f:.5f;
                    Beam(black,P(x+t*a,lo,z-t*.5f),P(x-t*a,hi,z-t*.5f),t*.13f,t*.13f);
                    Beam(black,P(x+s*t*.5f,lo,z+t*a),P(x+s*t*.5f,hi,z-t*a),t*.13f,t*.13f);
                }
            }
            Beam(steel,P(x,frontY+.2f,frontZ),P(x,backY+.2f,backZ),.09f,.10f);
        }
        void Catwalk(float y,float z)
        {
            float t=Pick(.34f,.31f,.21f);
            for(int k=-1;k<=1;k+=2)
            {
                Beam(steel,P(-span,y,z+k*t*.50f),P(span,y,z+k*t*.50f),.062f,.070f);
                Beam(black,P(-span,y+t,z+k*t*.50f),P(span,y+t,z+k*t*.50f),.06f,.063f);
            }
            int n=Mathf.CeilToInt(span*2/Pick(.95f,.92f,.66f));
            for(int i=0;i<n;i++)
            {
                float a=Mathf.Lerp(-span,span,i/(float)n),b=Mathf.Lerp(-span,span,(i+1f)/n);
                Beam(steel,P(a,y,z-t*.5f),P(b,y+t,z-t*.5f),.033f,.037f);
                if(i%2==0)Beam(black,P(a,y+t,z-t*.5f),P(a,y+t,z+t*.5f),.03f,.035f);
            }
        }
        void ScenicWing(int s)
        {
            float add=half-baseHalf;
            // Rear chevrons, stepped blades and short club fins have different silhouettes at distance.
            for(int i=0;i<4;i++)
            {
                float t=(i+.5f)/4, x=s*(baseHalf+add*(.08f+.79f*t)), z=backZ+.23f+i*.24f;
                float h=v==0?3.2f+2.65f*t:v==1?2.0f+2.55f*(1-t):.90f+1.6f*t;
                float stretch=Pick(.38f,.23f,.09f);
                var a=P(x-s*stretch,.14f,z);var b=P(x+s*stretch,h,z);
                var axis=(b-a).normalized;
                var face=Quaternion.LookRotation(axis, Vector3.back);
                var mid=(a+b)*.5f;
                float w=Pick(.42f,.32f,.17f), length=(b-a).magnitude;
                Body(black,mid,P(w,.20f,length),face);
                Body(steel,mid+P(s*(w*.5f-.015f),0,-.060f),P(.036f,.04f,length),face);
                for(int j=0;j<4;j++)
                {
                    var pt=Vector3.Lerp(a,b,(j+.5f)/4)+Vector3.back*.124f;
                    Cells(pt,Pick(.29f,.26f,.14f),Pick(.30f,.27f,.21f));
                }
            }
        }
        void Crown()
        {
            float z=backZ+.23f;
            int n=v==0?22:v==1?16:12;
            Vector3 Vertex(int i)
            {
                float t=i/(float)n;
                float arch=v==0?.75f*Mathf.Sin(t*Mathf.PI):v==1?.52f*(1-Mathf.Abs(2*t-1)): .24f*Mathf.Sin(t*Mathf.PI);
                return P(Mathf.Lerp(-span,span,t),backY+.25f+arch,z);
            }
            for(int i=0;i<n;i++)
            {
                var a=Vertex(i);var b=Vertex(i+1);
                Beam(black,a,b,.13f,.18f);
                var mid=(a+b)*.5f+P(0,-.15f,-.105f);
                Cells(mid,Pick(.48f,.44f,.27f),Pick(.23f,.21f,.15f));
            }
        }
        Mesh Save(string label,List<CombineInstance> pieces)
        {
            string path=Folder+"/"+code+" "+label+".asset";
            var mesh=new Mesh{name=code+" "+label};
            mesh.CombineMeshes(pieces.ToArray(),true,true);mesh.RecalculateBounds();
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!old){AssetDatabase.CreateAsset(mesh,path);return mesh;}
            EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(old);return old;
        }
    }
}

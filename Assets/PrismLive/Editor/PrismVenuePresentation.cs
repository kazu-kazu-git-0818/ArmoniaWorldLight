using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class PrismVenueScenery
{
    sealed partial class Venue
    {
        Material grille,returnTile;
        static Texture2D SteelWeave()
        {
            string path=Folder+"/Surfaces/Perforated steel.asset";
            var saved=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(saved)return saved;
            const int size=128;
            var tex=new Texture2D(size,size,TextureFormat.RGB24,true,false){name="Perforated steel",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=3};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float row=(y+.5f)/16f;
                float dx=Mathf.Repeat((x+.5f)/16f+.5f*(Mathf.FloorToInt(row)%2),1)-.5f;
                float dy=Mathf.Repeat(row,1)-.5f;
                float r=Mathf.Sqrt(dx*dx+dy*dy);
                byte value=(byte)Mathf.RoundToInt(Mathf.Lerp(48,221,Mathf.SmoothStep(0,1,(r-.238f)*20)));
                pixels[y*size+x]=new Color32(value,value,value,255);
            }
            tex.SetPixels32(pixels);tex.Apply(true,false);
            AssetDatabase.CreateAsset(tex,path);
            return tex;
        }

        void SoundAndDeck()
        {
            grille=Finish("Speaker grille",new Color(.31f,.35f,.38f),.35f,.35f,.34f);
            grille.mainTexture=SteelWeave();grille.mainTextureScale=new Vector2(7,4);EditorUtility.SetDirty(grille);
            returnTile=Finish("Perforated overhead tile",new Color(.47f,.51f,.53f),.30f,.24f,.44f);
            returnTile.mainTexture=grille.mainTexture;returnTile.mainTextureScale=new Vector2(10,12);EditorUtility.SetDirty(returnTile);
            SpeakerArrays();DeckTexture();Masks();
            if(kind==0){OverheadPanels();CasesAndFeed();}
        }

        void Rigid(Material material,Vector3 origin,Quaternion rotation,Vector3 offset,Vector3 dimensions)
        {
            Part(material,cube,origin+rotation*offset,dimensions,rotation);
        }
        void SpeakerArrays()
        {
            Section("Line arrays and flying frames");
            int cabinets=kind==0?10:kind==1?8:4;
            float x=Pick(10.30f,13.65f,4.81f),z=Pick(.44f,.15f,.24f);
            float y=Pick(6.35f,5.35f,3.87f);
            float w=Pick(1.17f,1.10f,.70f),h=Pick(.34f,.30f,.245f),d=Pick(.65f,.56f,.40f);
            for(int s=-1;s<=1;s+=2)
            {
                float px=s*x;
                float mountX=kind==1?15.15f:sideX;
                Beam(V(s*mountX,frontY+.21f,frontZ),V(px,frontY+.21f,frontZ),.16f,.19f,zinc);
                Beam(V(px,frontY+.21f,frontZ),V(px,frontY+.21f,z),.16f,.19f,zinc);
                foreach(int q in new[]{-1,1})
                {
                    foreach(int e in new[]{-1,1})
                        Pipe(V(px,frontY+.18f,z),V(px+q*w*.42f,y+.26f,z+e*d*.40f),.022f,zinc);
                    Box(iron,px+q*w*.44f,y+.22f,z,.072f,.095f,d*.94f);
                }
                Box(iron,px,y+.22f,z-d*.40f,w*.94f,.09f,.07f);
                Box(iron,px,y+.22f,z+d*.40f,w*.94f,.09f,.07f);
                for(int i=0;i<cabinets;i++)
                {
                    float t=i/(float)(cabinets-1);
                    float tilt=Mathf.Lerp(1,29,t*t);
                    var rotation=Quaternion.Euler(-tilt,-s*4f,0);
                    var centre=V(px,y-i*h*1.045f,z+.40f*t*t);
                    Rigid(black,centre,rotation,Vector3.zero,V(w,h,d));
                    float front=-d*.508f;
                    for(int q=-1;q<=1;q+=2)
                    {
                        Rigid(grille,centre,rotation,V(q*w*.269f,.003f,front),V(w*.392f,h*.82f,.018f));
                        Rigid(iron,centre,rotation,V(q*w*.488f,0,-d*.17f),V(.028f,h*.96f,d*.76f));
                        Rigid(zinc,centre,rotation,V(q*w*.497f,h*.04f,d*.26f),V(.026f,h*.62f,.09f));
                        Rigid(black,centre,rotation,V(q*w*.245f,0,front-.013f),V(w*.38f,.017f,.014f));
                    }
                    Rigid(grille,centre,rotation,V(0,0,front+.004f),V(w*.084f,h*.82f,.032f));
                    Rigid(iron,centre,rotation,V(0,h*.45f,front-.008f),V(w*.94f,.026f,.028f));
                }
            }
            Section("Subwoofers and foldback");
            int subs=kind==0?3:kind==1?3:1;
            float pitch=kind==2?.78f:1.07f;
            for(int s=-1;s<=1;s+=2)
            {
                float first=Pick(3.75f,3.20f,3.10f),sz=Pick(-.46f,-.43f,-.36f);
                for(int i=0;i<subs;i++)
                {
                    float sx=s*(first+i*pitch),sw=pitch*.972f,sh=rise*.86f,sd=kind==2?.56f:.73f;
                    var pos=V(sx,-rise+sh*.5f,sz);
                    Box(black,sx,pos.y,sz,sw,sh,sd);Barrier(pos,V(sw,sh,sd));
                    Box(grille,sx,pos.y+.015f,sz-sd*.51f,sw*.91f,sh*.72f,.027f);
                    Box(iron,sx,pos.y-sh*.41f,sz-sd*.526f,sw*.88f,.035f,.018f);
                    for(int e=-1;e<=1;e+=2)Box(iron,sx+e*sw*.46f,pos.y,sz-sd*.52f,.026f,sh*.9f,.034f);
                }
            }
            var xs=kind==2?new[]{-1.95f,1.95f}:kind==1?new[]{-4.85f,0,4.85f}:new[]{-3.70f,.64f,3.70f};
            Mesh wedgeMesh=MonitorMesh();
            float monitorW=kind==2?.73f:.94f;
            foreach(float sx in xs)
            {
                Vector3 origin=V(sx,.025f,kind==2?.81f:1.06f);
                var rot=Quaternion.Euler(0,-sx*2.5f,0);
                Part(black,wedgeMesh,origin,V(monitorW,1,1),rot);
                // Surface rises at its downstage edge, facing the performer.
                var angle=Quaternion.Euler(113.2f,0,0);
                Part(grille,quad,origin+rot*V(0,.255f,.005f),V(monitorW*.91f,.654f,1),rot*angle);
                for(int edge=-1;edge<=1;edge+=2)
                    Rigid(iron,origin,rot,V(edge*monitorW*.48f,.048f,.04f),V(.035f,.047f,.51f));
            }
        }

        static Mesh MonitorMesh()
        {
            const string path=Folder+"/Surfaces/Foldback cabinet.asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved)return saved;
            Vector3[] corners={V(-.5f,0,-.31f),V(.5f,0,-.31f),V(.5f,0,.31f),V(-.5f,0,.31f),
                V(-.5f,.392f,-.31f),V(.5f,.392f,-.31f),V(.5f,.116f,.31f),V(-.5f,.116f,.31f)};
            int[] indices={0,1,2,3, 0,4,5,1, 2,6,7,3, 0,3,7,4, 1,5,6,2, 4,7,6,5};
            var v=new Vector3[24];var tr=new int[36];
            for(int face=0;face<6;face++)
            {
                int offset=face*4;
                for(int j=0;j<4;j++)v[offset+j]=corners[indices[offset+j]];
                int tri=face*6;tr[tri]=offset;tr[tri+1]=offset+1;tr[tri+2]=offset+2;
                tr[tri+3]=offset;tr[tri+4]=offset+2;tr[tri+5]=offset+3;
            }
            var mesh=new Mesh{name="Foldback cabinet",vertices=v,triangles=tr};
            mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);return mesh;
        }

        void DeckTexture()
        {
            Section("Modular stage carpentry");
            for(float x=-width*.5f+2;x<width*.5f-.13f;x+=2)
                Box(iron,x,.002f,depth*.5f,.011f,.004f,depth);
            for(float z=1;z<depth-.12f;z+=1)
                Box(black,0,.003f,z,width,.004f,.009f);
            for(float x=-width*.5f+1;x<width*.5f;x+=2)
            {
                Box(iron,x,-rise*.43f,-.043f,.122f,.115f,.025f);
                Box(zinc,x,-rise*.43f+.027f,-.061f,.072f,.014f,.015f);
                for(int j=0;j<3;j++)Box(black,x+.22f,-rise*.66f+j*.046f,-.041f,.31f,.018f,.012f);
            }
        }

        void Masks()
        {
            Section("Wing acoustic frames");
            for(int s=-1;s<=1;s+=2)
            {
                float xx=s*wingX;
                for(int j=-1;j<=1;j+=2)
                {
                    float rim=xx+j*(wingW*.52f+.055f);
                    Box(iron,rim,wingY,wingZ+.020f,.064f,wingH+.22f,.12f);
                    Box(zinc,rim,wingY+wingH*.51f,wingZ+.13f,.11f,.16f,.18f);
                }
                const int pleats=6;
                for(int j=0;j<pleats;j++){
                    float edge=xx+s*(wingW*.55f+.19f+j*.16f);
                    if(Mathf.Abs(edge)>width*.5f-.10f)break;
                    float hh=wingH*(1f-.045f*j);
                    Part(kind==2?velvet:iron,tube,V(edge,hh*.5f+.04f,wingZ+.28f+j*.055f),V(.17f,hh*.5f,.24f),Quaternion.identity);
                }
            }
        }

        void OverheadPanels()
        {
            Section("Inspection grid under flown acoustic return");
            // Yeardown panels meet at the physical return plane. Shadow gaps reveal the black acoustic body beyond.
            const float w=14.8f,d=8.8f,cz=-4.1f;
            int cols=8,rows=5;
            float dx=w/cols,dz=d/rows;
            for(int a=0;a<cols;a++)for(int b=0;b<rows;b++)
            {
                float x=-w*.5f+(a+.5f)*dx,z=cz-d*.5f+(b+.5f)*dz;
                Part(returnTile,quad,V(x,roof-.007f,z),V(dx-.085f,dz-.075f,1),Quaternion.Euler(-90,0,0));
                if((a==1 || a==6) && b%2==1){
                    Box(iron,x,roof-.026f,z,.82f,.035f,.16f);
                    Box(houselight,x,roof-.049f,z,.64f,.010f,.082f);
                }
            }
            foreach(int s in new[]{-1,1})
            {
                Lattice(V(s*w*.5f,roof+.015f,cz-d*.5f),V(s*w*.5f,roof+.015f,cz+d*.5f),.28f,iron);
                Lattice(V(-w*.5f,roof+.015f,cz+s*d*.5f),V(w*.5f,roof+.015f,cz+s*d*.5f),.28f,iron);
            }
        }

        void CasesAndFeed()
        {
            Section("Stage power and road cases");
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<3;i++)
                {
                    float x=s*(width*.5f+1.08f+(i%2)*1.39f),z=3.33f+(i/2)*1.06f;
                    var p=V(x,-rise+.54f,z);
                    Box(black,x,p.y,z,1.23f,.80f,.74f);Barrier(p,V(1.23f,.80f,.74f));
                    for(int e=-1;e<=1;e+=2)
                    {
                        Box(zinc,x,p.y+e*.36f,z-.375f,1.24f,.033f,.039f);
                        Box(zinc,x+e*.58f,p.y,z-.375f,.034f,.76f,.039f);
                        Box(iron,x+e*.23f,p.y+.10f,z-.398f,.135f,.14f,.048f);
                        Box(zinc,x+e*.23f,p.y+.10f,z-.428f,.082f,.023f,.020f);
                        for(int t=-1;t<=1;t+=2)
                        {
                            Part(black,tube,V(x+e*.47f,-rise+.095f,z+t*.23f),V(.15f,.032f,.15f),Quaternion.Euler(0,0,90));
                            Box(zinc,x+e*.57f,p.y+.375f,z+t*.341f,.10f,.077f,.08f);
                        }
                    }
                }
                for(int i=0;i<5;i++){
                    float x=s*(width*.5f+.70f),z=5.15f+i*.93f;
                    Box(black,x,-rise+.029f,z,.36f,.058f,.90f);
                    Box(brass,x,-rise+.064f,z,.18f,.014f,.83f);
                }
            }
        }
    }
}


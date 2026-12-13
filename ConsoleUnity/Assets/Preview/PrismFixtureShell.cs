using System.Collections.Generic;
using UnityEngine;

// Metres, from the intersection of pan and tilt. The head emits along +Z.
// XY of UV0 are optical emission and finish. UV1 identifies the mechanical joint.
public static class PrismFixtureShell
{
    public enum Joint { Head, Yoke, Base }
    public const float Cheek = .225f;
    const float Black = .09f, Graphite = .25f, Grey = .46f, Alloy = .69f, Copper = .84f;
    const float Glass = .96f;

    public sealed class Parts
    {
        public readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        public readonly List<Vector2> surface = new List<Vector2>(), joints = new List<Vector2>();
        public readonly List<Vector3> optics=new List<Vector3>();
        public readonly List<int> triangles = new List<int>();
        public Joint joint;
        int Point(Vector3 v, Vector3 n, float finish, float lamp)
        {
            points.Add(v); normals.Add(n); optics.Add(Vector3.zero); surface.Add(new Vector2(lamp,finish)); joints.Add(new Vector2((int)joint,0));
            return points.Count-1;
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float finish,float lamp=0)
        {
            var n=Vector3.Cross(b-a,c-a).normalized;
            int k=Point(a,n,finish,lamp); Point(b,n,finish,lamp); Point(c,n,finish,lamp); Point(d,n,finish,lamp);
            triangles.Add(k); triangles.Add(k+1); triangles.Add(k+2); triangles.Add(k); triangles.Add(k+2); triangles.Add(k+3);
        }
        public void Tri(Vector3 a,Vector3 b,Vector3 c,float finish,float lamp=0)
        {
            var n=Vector3.Cross(b-a,c-a).normalized;
            int k=Point(a,n,finish,lamp); Point(b,n,finish,lamp); Point(c,n,finish,lamp);
            triangles.Add(k); triangles.Add(k+1); triangles.Add(k+2);
        }
        public void SmoothLast(int count, Vector3 center, float z1, float z2, float r1, float r2, float h1, float h2, bool axisX)
        {
            float dz=z2-z1;
            if(Mathf.Abs(dz)<.00001f) return;
            for(int i=points.Count-count;i<points.Count;i++)
            {
                Vector3 v=points[i]-center;
                Vector2 radial=axisX?new Vector2(v.z,v.y):new Vector2(v.x,v.y);
                float r=Mathf.Max(.0001f,(r1+r2)*.5f),h=Mathf.Max(.0001f,(h1+h2)*.5f);
                Vector2 unit=new Vector2(radial.x/r,radial.y/h).normalized;
                float slope=-(unit.x*unit.x*(r2-r1)+unit.y*unit.y*(h2-h1))/dz;
                Vector3 n=unit.sqrMagnitude<.001f?Vector3.forward:new Vector3(unit.x,unit.y*r/h,slope).normalized;
                normals[i]=axisX?new Vector3(n.z,n.y,n.x):n;
            }
        }
        public Mesh Bake(string name)
        {
            var m=new Mesh{name=name};
            m.SetVertices(points); m.SetNormals(normals); m.SetUVs(0,surface); m.SetUVs(1,joints); m.SetUVs(3,optics);
            m.SetTriangles(triangles,0); m.RecalculateBounds(); return m;
        }
    }

    // Extruded clipped octagon. Each level is half-width, half-depth, corner inset, height.
    static void Case(Parts p,Vector4[] levels,float[] finishes)
    {
        Vector3[] previous=null;
        for(int i=0;i<levels.Length;i++)
        {
            var v=levels[i];float w=v.x,d=v.y,r=v.z,y=v.w;
            var ring=new[]{new Vector3(-w+r,y,-d),new Vector3(-w,y,-d+r),new Vector3(-w,y,d-r),new Vector3(-w+r,y,d),
                new Vector3(w-r,y,d),new Vector3(w,y,d-r),new Vector3(w,y,-d+r),new Vector3(w-r,y,-d)};
            for(int j=0;j<8;j++)
            {
                int k=(j+1)%8;
                if(previous!=null)p.Quad(previous[j],ring[j],ring[k],previous[k],finishes[i-1]);
                if(i==0)p.Tri(new Vector3(0,y,0),ring[k],ring[j],finishes[0]);
                if(i==levels.Length-1)p.Tri(new Vector3(0,y,0),ring[j],ring[k],finishes[i-1]);
            }
            previous=ring;
        }
    }

    // Polygon lies in YZ, with true thickness across X.
    static void SidePlate(Parts p,float x,float thickness,Vector2[] zy,float finish,float rim)
    {
        float lo=x-thickness*.5f,hi=x+thickness*.5f;
        Vector3 Vertex(float side,int i)=>new Vector3(side,zy[i].y,zy[i].x);
        for(int i=0;i<zy.Length;i++)
        {
            int j=(i+1)%zy.Length;
            if(i>0 && i+1<zy.Length)
            {
                p.Tri(Vertex(lo,0),Vertex(lo,i),Vertex(lo,j),finish);
                p.Tri(Vertex(hi,0),Vertex(hi,j),Vertex(hi,i),finish);
            }
            p.Quad(Vertex(lo,i),Vertex(hi,i),Vertex(hi,j),Vertex(lo,j),rim);
        }
    }

    static Vector3 Hoop(Vector3 center,float radius,float height,float z,int i,int sides,bool axisX)
    {
        float angle=2*Mathf.PI*i/sides;
        float x=radius*Mathf.Cos(angle), y=height*Mathf.Sin(angle);
        return center+(axisX?new Vector3(z,y,x):new Vector3(x,y,z));
    }
    static void Ring(Parts p,Vector3 center,float z1,float r1,float h1,float z2,float r2,float h2,int sides,float finish,float lamp=0,bool axisX=false)
    {
        for(int i=0;i<sides;i++)
        {
            var a=Hoop(center,r1,h1,z1,i,sides,axisX);var b=Hoop(center,r1,h1,z1,i+1,sides,axisX);
            var c=Hoop(center,r2,h2,z2,i+1,sides,axisX);var d=Hoop(center,r2,h2,z2,i,sides,axisX);
            if(r2==0)p.Tri(a,b,d,finish,lamp);else p.Quad(a,b,c,d,finish,lamp);
            if(sides>=14)p.SmoothLast(r2==0?3:4,center,z1,z2,r1,r2,h1,h2,axisX);
        }
    }
    static void Lens(Parts p,Vector3 center,float r,int n,bool detail)
    {
        int first=p.points.Count;
        // Recessed gunmetal bezel, prismatic coloured edge, convex glass with a bright core.
        Ring(p,center,-.003f,r,r,.002f,r*.91f,r*.91f,n,Alloy);
        Ring(p,center,.002f,r*.91f,r*.91f,.000f,r*.76f,r*.76f,n,Black,.045f);
        if(detail)
        {
            const int steps=6;
            for(int i=0;i<steps;i++)
            {
                float a=i/(float)steps,b=(i+1)/(float)steps;
                float ra=1-a,rb=1-b;
                float za=.014f*(1-ra*ra),zb=.014f*(1-rb*rb);
                float arc=.28f+.53f*Mathf.Sin((a+b)*Mathf.PI*.25f);
                Ring(p,center,za,r*.76f*ra,r*.76f*ra,zb,r*.76f*rb,r*.76f*rb,n,Glass,arc);
            }
        }
        else Ring(p,center,0,r*.76f,r*.76f,.009f,0,0,n,Glass,.82f);
        // Continuous lens-local coordinates share the production geometry between all finish passes.
        for(int i=first;i<p.points.Count;i++)
        {
            Vector3 q=(p.points[i]-center)/(r*.76f);
            p.optics[i]=new Vector3(q.x,q.y,r>.070f?1f:2f);
        }
    }
    static void WashCassette(Parts p, bool detail)
    {
        // A shallow, chamfered seven-cell face; the staggered rows remain legible on the rear bridge.
        int start = p.points.Count;
        Case(p, new[] {
            new Vector4(.140f,.095f,.035f,-.152f), new Vector4(.179f,.119f,.038f,-.122f),
            new Vector4(.192f,.122f,.035f,-.040f), new Vector4(.207f,.118f,.037f,-.015f),
            new Vector4(.207f,.118f,.037f,.070f), new Vector4(.209f,.120f,.036f,.078f),
            new Vector4(.202f,.114f,.034f,.094f)
        }, new[] {Grey,Graphite,Grey,Graphite,Alloy,Black});
        for (int i=start;i<p.points.Count;i++)
        {
            var v=p.points[i]; var n=p.normals[i];
            p.points[i]=new Vector3(v.x,-v.z,v.y);
            p.normals[i]=new Vector3(n.x,-n.z,n.y);
        }
        for (int row=0;row<2;row++)
        {
            int count=4-row;
            for (int i=0;i<count;i++)
            {
                var centre=new Vector3((i-(count-1)*.5f)*.092f,row==0?.043f:-.042f,.095f);
                Lens(p,centre,.046f,detail?18:10,detail);
            }
        }
        for (int side=-1;side<=1;side+=2)
        {
            Rail(p,new Vector3(side*.195f,.062f,-.032f),new Vector3(side*.204f,.066f,.063f),.007f,Alloy);
            if (detail)
                for (int l=0;l<4;l++)
                    Rail(p,new Vector3(side*.169f,-.079f,-.122f+l*.017f),new Vector3(side*.169f,.077f,-.122f+l*.017f),.006f,Grey);
        }
    }

    public static void AddHead(Parts p,bool wash,bool detail)
    {
        p.joint=Joint.Head;
        if (wash) { WashCassette(p,detail); return; }
        int n=detail?24:14;
        float rear=-.233f, length=.132f;
        float w=.147f, h=.147f;
        // A cast rear heatsink, scalloped shoulder, separate focus sleeve and protective front lip.
        float[] z={rear-.010f,rear,rear+.024f,-.048f,-.027f,.031f,.046f,length-.024f,length-.014f,length-.004f,length};
        float[] radii={.49f,.70f,.87f,.99f,1f,.92f,.98f,.99f,1.035f,1.035f,.95f};
        float[] skin={Black,Grey,Graphite,Grey,Graphite,Black,Graphite,Grey,Alloy,Black};
        for(int j=0;j<skin.Length;j++)Ring(p,Vector3.zero,z[j],w*radii[j],h*radii[j],z[j+1],w*radii[j+1],h*radii[j+1],n,skin[j]);
        Ring(p,Vector3.zero,rear-.01f,w*.49f,h*.49f,rear-.01f,0,0,n,Black);
        Ring(p,Vector3.zero,length,w*.95f,h*.95f,length,0,0,n,Black);
        Lens(p,Vector3.forward*(length+.002f),w*.87f,detail?32:14,detail);
        // Narrow focus rails and an amber anodised collar identify the single-eye long-throw head.
        Ring(p,Vector3.zero,.069f,w*1.015f,h*1.015f,.079f,w*1.015f,h*1.015f,n,Copper);
        for (int side=-1;side<=1;side+=2)
            Rail(p,new Vector3(side*.092f,.107f,-.120f),new Vector3(side*.106f,.103f,.034f),.012f,Alloy);
        if(!detail)return;
        for(int k=0;k<5;k++)
        {
            float zed=Mathf.Lerp(rear+.021f,-.055f,k/4f); float rr=Mathf.Lerp(.84f,.995f,k/4f);
            Ring(p,Vector3.zero,zed,w*rr,h*rr,zed+.004f,w*(rr+.021f),h*(rr+.021f),n,Black);
            Ring(p,Vector3.zero,zed+.004f,w*(rr+.021f),h*(rr+.021f),zed+.008f,w*rr,h*rr,n,Grey);
        }
    }
    public static void AddYoke(Parts p,bool detail)
    {
        p.joint=Joint.Yoke;
        Case(p,new[]{new Vector4(.244f,.088f,.036f,.224f),new Vector4(.257f,.102f,.037f,.239f),
            new Vector4(.246f,.098f,.032f,.267f),new Vector4(.216f,.083f,.03f,.281f)},new[]{Graphite,Grey,Black});
        for(int hand=-1;hand<=1;hand+=2)
        {
            float x=hand*Cheek;
            // Raked shoulder, knuckle and open triangular rear clearance.
            SidePlate(p,x,.050f,new[]{new Vector2(-.083f,.255f),new Vector2(.068f,.255f),new Vector2(.080f,.223f),new Vector2(.055f,.11f),
                new Vector2(.059f,.018f),new Vector2(.043f,-.035f),new Vector2(.007f,-.059f),new Vector2(-.047f,-.045f),
                new Vector2(-.072f,.004f),new Vector2(-.057f,.092f),new Vector2(-.105f,.206f)},Graphite,Grey);
            Vector3 c=new Vector3(x,0,0);
            // The tilt spindle crosses the open gap from the shell cheek into each bearing.
            Ring(p,c,-hand*.104f,.025f,.025f,-hand*.017f,.025f,.025f,detail?16:10,Alloy,0,true);
            Ring(p,c,hand*.022f,.061f,.061f,hand*.035f,.052f,.052f,detail?24:12,Grey,0,true);
            Ring(p,c,hand*.035f,.052f,.052f,hand*.038f,.038f,.038f,detail?24:12,Black,0,true);
            Ring(p,c,hand*.038f,.038f,.038f,hand*.039f,0,0,detail?24:12,Alloy,0,true);
            if(!detail)continue;
            SidePlate(p,x+hand*.026f,.004f,new[]{new Vector2(-.075f,.223f),new Vector2(.044f,.223f),
                new Vector2(.037f,.193f),new Vector2(-.018f,.067f),new Vector2(-.038f,.083f),new Vector2(-.038f,.129f)},Grey,Black);
            SidePlate(p,x+hand*.029f,.003f,new[]{new Vector2(.035f,.210f),new Vector2(.039f,.205f),
                new Vector2(-.008f,.115f),new Vector2(-.014f,.11f)},Copper,Copper);
            Ring(p,c,hand*.040f,.013f,.013f,hand*.041f,0,0,6,Black,0,true);
        }
    }
    static void Rail(Parts p,Vector3 a,Vector3 b,float radius,float finish)
    {
        Vector3 direction=(b-a).normalized;
        Vector3 side=Vector3.Cross(direction,Mathf.Abs(direction.y)>.9f?Vector3.forward:Vector3.up).normalized;
        Vector3 top=Vector3.Cross(direction,side);
        const int sides=8;
        for(int i=0;i<sides;i++)
        {
            float u=i*Mathf.PI*2/sides,v=(i+1)*Mathf.PI*2/sides;
            Vector3 q=(side*Mathf.Cos(u)+top*Mathf.Sin(u))*radius;
            Vector3 r=(side*Mathf.Cos(v)+top*Mathf.Sin(v))*radius;
            p.Quad(a+q,a+r,b+r,b+q,finish);
        }
    }
    public static void AddBase(Parts p,bool detail)
    {
        p.joint=Joint.Base;
        Case(p,new[]{new Vector4(.135f,.102f,.044f,.280f),new Vector4(.144f,.105f,.048f,.290f),
            new Vector4(.136f,.102f,.048f,.304f)},new[]{Alloy,Black});
        Case(p,new[]{new Vector4(.221f,.129f,.029f,.303f),new Vector4(.267f,.147f,.038f,.322f),
            new Vector4(.276f,.148f,.040f,.346f),new Vector4(.272f,.146f,.04f,.367f),
            new Vector4(.267f,.145f,.038f,.401f),new Vector4(.249f,.136f,.034f,.411f)},
            new[]{Graphite,Grey,Black,Graphite,Grey});
        if(!detail)return;
        for(int hand=-1;hand<=1;hand+=2)
        {
            // Two hand holds and their offset mounting bosses leave room for the operator's fingers.
            Vector3 a=new Vector3(hand*.260f,.351f,-.087f),d=new Vector3(hand*.260f,.351f,.087f);
            Vector3 b=a+new Vector3(hand*.052f,-.011f,.014f),c=d+new Vector3(hand*.052f,-.011f,-.014f);
            Rail(p,a,b,.011f,Alloy);Rail(p,b,c,.013f,Black);Rail(p,c,d,.011f,Alloy);
            for(int j=0;j<5;j++)
            {
                float z=-.088f+j*.037f;
                SidePlate(p,hand*.273f,.002f,new[]{new Vector2(z,.368f),new Vector2(z+.014f,.368f),
                    new Vector2(z+.005f,.389f),new Vector2(z-.009f,.389f)},Black,Graphite);
            }
        }
        // XLR and power connections on the rear service side.
        for(int i=0;i<3;i++)
        {
            Vector3 at=new Vector3((i-1)*.060f,.356f,-.147f);
            Ring(p,at,0,.016f,.016f,-.003f,.012f,.012f,12,Alloy);
            Ring(p,at,-.003f,.012f,.012f,-.003f,0,0,12,Black);
        }
        // The service panel sits flush in the base fascia, with a smoked display and four encoders.
        p.Quad(new Vector3(-.091f,.339f,.149f),new Vector3(.113f,.339f,.149f),
            new Vector3(.113f,.375f,.149f),new Vector3(-.091f,.375f,.149f),Black);
        p.Quad(new Vector3(-.077f,.348f,.150f),new Vector3(-.006f,.348f,.150f),
            new Vector3(-.006f,.367f,.150f),new Vector3(-.077f,.367f,.150f),Glass,.06f);
        // Active patch indicator and its channel meter are engraved under the same cover.
        for(int i=0;i<5;i++)
        {
            float x=-.070f+i*.0074f;
            p.Quad(new Vector3(x,.352f,.1504f),new Vector3(x+.0045f,.352f,.1504f),
                new Vector3(x+.0045f,.359f,.1504f),new Vector3(x,.359f,.1504f),i<3?Alloy:Graphite);
        }
        for(int i=0;i<4;i++)Ring(p,new Vector3(.017f+i*.023f,.358f,.150f),0,.006f,.006f,.002f,0,0,8,Alloy);
    }
    public static Parts Create(bool wash,bool detail)
    {
        var m=new Parts();AddHead(m,wash,detail); AddYoke(m,detail); AddBase(m,detail);return m;
    }
}

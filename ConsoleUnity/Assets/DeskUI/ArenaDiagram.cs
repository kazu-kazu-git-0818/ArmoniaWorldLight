using UnityEngine;
using UnityEngine.UI;

public sealed class ArenaDiagram : MaskableGraphic
{
    public int kind;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r=GetPixelAdjustedRect();
        for(int i=0;i<8;i++)
        {
            float t=i/7f;
            Vector2 from=new Vector2(.08f+.84f*t,.16f);
            Vector2 to;
            switch(kind)
            {
                case 1: from.x=.39f+.22f*t;to=new Vector2(.02f+.96f*t,.9f-.19f*Mathf.Abs(2*t-1));break;
                case 2: to=new Vector2(.93f-.86f*t,.80f);break;
                case 3: to=new Vector2(.18f+.80f*t,.65f+.22f*Mathf.Sin(t*Mathf.PI*2));break;
                case 4: to=new Vector2(Mathf.Lerp(.32f,.68f,t),.88f);break;
                case 5: float angle=t*Mathf.PI*2;from=new Vector2(.50f+.38f*Mathf.Cos(angle),.26f+.12f*Mathf.Sin(angle));
                    to=new Vector2(.50f+.46f*Mathf.Cos(angle),.72f+.16f*Mathf.Sin(angle));break;
                default: to=new Vector2(.15f+.70f*t,(i%3==0?.62f:.87f));from.x=.25f+.50f*t;break;
            }
            Vector2 a=Rect.NormalizedToPoint(r,from),b=Rect.NormalizedToPoint(r,to);
            Vector2 n=Vector2.Perpendicular((b-a).normalized)*.8f;
            int v=mesh.currentVertCount;
            mesh.AddVert(a-n,color,Vector2.zero);mesh.AddVert(a+n,color,Vector2.zero);
            mesh.AddVert(b+n,color,Vector2.zero);mesh.AddVert(b-n,color,Vector2.zero);
            mesh.AddTriangle(v,v+1,v+2);mesh.AddTriangle(v,v+2,v+3);
        }
    }
}

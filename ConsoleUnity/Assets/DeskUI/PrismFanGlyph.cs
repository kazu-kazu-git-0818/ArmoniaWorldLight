using UnityEngine;
using UnityEngine.UI;

// Optical diagrams on shape keys. These use the same twelve pattern indices
// as the wire format and never appear in the stage camera or encoded video.
public sealed class PrismFanGlyph : MaskableGraphic
{
    public int kind;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r=GetPixelAdjustedRect();
        Vector2 tip=new Vector2(r.center.x,Mathf.Lerp(r.yMin,r.yMax,.88f));
        float half=Mathf.Min(r.width*.46f,r.height*1.27f);
        // Each chart depicts a flat fan. Width illustrates the selected aperture envelope.
        float[] widths={.65f,.94f,.34f,.76f,1f,.83f,.91f,.52f,.69f,.17f,.57f,.77f};
        half*=widths[Mathf.Clamp(kind,0,widths.Length-1)];
        int lines=kind==5?2:kind==9?4:8;
        for(int i=0;i<lines;i++)
        {
            float t=i/(float)(lines-1),u=t*2-1;
            Vector2 end=new Vector2(r.center.x+half*u,r.yMin+r.height*.13f);
            Segment(mesh,tip,end,Mathf.Max(.8f,r.height*.044f));
        }
    }
    void Segment(VertexHelper mesh,Vector2 a,Vector2 b,float thickness)
    {
        Vector2 d=(b-a).normalized;
        Vector2 n=new Vector2(-d.y,d.x)*(.5f*thickness);
        int k=mesh.currentVertCount;
        mesh.AddVert(a-n,color,Vector2.zero);mesh.AddVert(a+n,color,Vector2.zero);
        mesh.AddVert(b+n,color,Vector2.zero);mesh.AddVert(b-n,color,Vector2.zero);
        mesh.AddTriangle(k,k+1,k+2);mesh.AddTriangle(k,k+2,k+3);
    }
}

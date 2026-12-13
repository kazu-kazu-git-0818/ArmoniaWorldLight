using UnityEngine;
using UnityEngine.UI;

// Two axis editors use the exact waveform sampler that aims the stage heads.
public sealed class MotionAxisCurve : MaskableGraphic
{
    int shape, offset, cursor;
    public void Display(int newShape,int newOffset,float clock)
    {
        int position=Mathf.RoundToInt(Mathf.Repeat(clock,1f)*100);
        if(shape==newShape && offset==newOffset && cursor==position)return;
        shape=newShape;offset=newOffset;cursor=position;SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r=GetPixelAdjustedRect();
        var origin=new Vector2(r.xMin,r.center.y);
        var ink=(Color32)color;
        var muted=color;muted.a=.17f;
        Segment(mesh,origin,origin+Vector2.right*r.width,.6f,muted);
        Vector2 previous=Read(0,r);
        for(int s=1;s<=48;s++){
            var next=Read(s/48f,r);
            Segment(mesh,previous,next,.9f,ink);
            previous=next;
        }
        Vector2 sample=Read(cursor*.01f,r);
        Segment(mesh,sample+Vector2.down*2.3f,sample+Vector2.up*2.3f,2.1f,Color.white);
    }
    Vector2 Read(float t,Rect r)
    {
        return new Vector2(r.xMin+r.width*t,r.center.y+r.height*.37f*MotionProgram.Wave(shape,t+offset/255f));
    }

    static void Segment(VertexHelper mesh,Vector2 a,Vector2 b,float width,Color32 c)
    {
        var n=Vector2.Perpendicular((b-a).normalized)*width;
        int i=mesh.currentVertCount;
        mesh.AddVert(a+n,c,Vector2.zero);mesh.AddVert(b+n,c,Vector2.zero);
        mesh.AddVert(b-n,c,Vector2.zero);mesh.AddVert(a-n,c,Vector2.zero);
        mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
    }
}
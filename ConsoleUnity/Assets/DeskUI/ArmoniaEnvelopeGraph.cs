using UnityEngine;
using UnityEngine.UI;

// Time within the programmed sequence on X, optical aperture on Y.
internal sealed class ArmoniaEnvelopeGraph : MaskableGraphic
{
    int mode,hold,opening,dwell,closing,rest;
    float phase,minimum,maximum;
    public void Display(int kind,int held,int a,int b,int c,int d,double beat,int lo,int hi)
    {
        mode=kind;hold=held;opening=a;dwell=b;closing=c;rest=d;
        double length=(a+b+c+d)*.25;
        phase=(float)(beat%length/length);if(phase<0f)phase+=1f;
        minimum=lo*.01f;maximum=hi*.01f;
        SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var rect=rectTransform.rect;
        Color32 grid=new Color32(53,68,73,255),curve=new Color32(148,227,201,255);
        for(int i=0;i<=4;i++)
        {
            float x=Mathf.Lerp(rect.xMin,rect.xMax,i*.25f);
            Line(vh,new Vector2(x,rect.yMin),new Vector2(x,rect.yMax),1,grid);
        }
        Line(vh,new Vector2(rect.xMin,rect.yMin+1),new Vector2(rect.xMax,rect.yMin+1),1,grid);
        if(mode==0)return;
        Vector2 previous=Point(rect,0);
        for(int i=1;i<=100;i++){
            Vector2 next=Point(rect,i*.01f);Line(vh,previous,next,2.6f,curve);previous=next;
        }
        if(mode==1){
            Vector2 marker=Point(rect,phase);
            Line(vh,new Vector2(marker.x,rect.yMin),new Vector2(marker.x,rect.yMax),1,new Color32(120,142,145,235));
            Line(vh,marker-Vector2.right*3,marker+Vector2.right*3,6,new Color32(245,239,212,255));
        }
    }
    Vector2 Point(Rect rect,float x)
    {
        float y=ArmoniaMix.Aperture(x*(opening+dwell+closing+rest)*.25d,mode,hold,opening,dwell,closing,rest);
        return new Vector2(rect.xMin+rect.width*x,rect.yMin+3+(rect.height-6)*Mathf.Lerp(minimum,maximum,y));
    }
    static void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color32 colour)
    {
        Vector2 u=(b-a).normalized, n=new Vector2(-u.y,u.x)*width*.5f;
        int i=vh.currentVertCount;
        vh.AddVert(a+n,colour,Vector2.zero);vh.AddVert(b+n,colour,Vector2.zero);
        vh.AddVert(b-n,colour,Vector2.zero);vh.AddVert(a-n,colour,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
    }
}

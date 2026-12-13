using UnityEngine;
using UnityEngine.UI;

// A quiet outline marks full travel; the lit outline shows the current trim.
public sealed class PrismResponseGlyph : MaskableGraphic
{
    public int channel;
    int level=-1;
    public void SetLevel(int percent)
    {
        if(percent==level)return;
        level=percent;SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float gain=Mathf.Clamp01(level*.01f);
        Color muted=new Color(.30f,.38f,.40f);
        Vector2 c=rectTransform.rect.center;
        if(channel==0)
        {
            Ring(mesh,c,new Vector2(22,11),muted,1);
            Ring(mesh,c,new Vector2(3+19*gain,2+9*gain),color,2);
        }
        else if(channel<3)
        {
            Vector2 origin=c+new Vector2(-20,-14),end=c+new Vector2(20,7);
            Vector2 spread=new Vector2(-5,12);
            Stroke(mesh,origin,end+spread,muted,1);Stroke(mesh,origin,end-spread,muted,1);
            if(channel==1)
            {
                spread*=.12f+.88f*gain;
                Stroke(mesh,origin,end+spread,color,1.8f);Stroke(mesh,origin,end-spread,color,1.8f);
            }
            else
            {
                var veil=color;veil.a=.65f*gain;
                Tri(mesh,origin,end+spread,end-spread,veil);
                Stroke(mesh,origin,end+spread,color,1.6f);Stroke(mesh,origin,end-spread,color,1.6f);
            }
        }
        else
        {
            Ring(mesh,c,Vector2.one*17,muted,1);
            Ring(mesh,c,Vector2.one*5,color,2);
            Color halo=color;halo.a=gain;
            Ring(mesh,c,Vector2.one*(7+9*gain),halo,1.8f);
        }
    }
    static void Ring(VertexHelper mesh,Vector2 center,Vector2 radii,Color tint,float width)
    {
        Vector2 last=center+new Vector2(radii.x,0);
        for(int n=1;n<=28;n++)
        {
            float a=n*Mathf.PI*2/28;
            Vector2 next=center+new Vector2(Mathf.Cos(a)*radii.x,Mathf.Sin(a)*radii.y);
            Stroke(mesh,last,next,tint,width);last=next;
        }
    }
    static void Stroke(VertexHelper mesh,Vector2 a,Vector2 b,Color tint,float width)
    {
        var d=(b-a).normalized;
        var edge=new Vector2(-d.y,d.x)*width*.5f;
        int start=mesh.currentVertCount;
        mesh.AddVert(a+edge,tint,Vector2.zero);mesh.AddVert(a-edge,tint,Vector2.zero);
        mesh.AddVert(b-edge,tint,Vector2.zero);mesh.AddVert(b+edge,tint,Vector2.zero);
        mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
    }
    static void Tri(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Color tint)
    {
        int start=mesh.currentVertCount;
        mesh.AddVert(a,tint,Vector2.zero);mesh.AddVert(b,tint,Vector2.zero);mesh.AddVert(c,tint,Vector2.zero);
        mesh.AddTriangle(start,start+1,start+2);
    }
}

using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A relative encoder, independent of the knob's absolute screen position.
public sealed class CueLabEncoder : MaskableGraphic, IPointerDownHandler, IBeginDragHandler, IDragHandler, IScrollHandler
{
    public Func<int> read, step;
    public Action<int> change;
    public int low,high;
    public float pixelsPerStep=5f;
    Vector2 down;
    int initial,display=-1;
    public void Sample(int value){if(display!=value){display=value;SetVerticesDirty();}}
    public void OnPointerDown(PointerEventData e)
    {
        if(e.button!=PointerEventData.InputButton.Left)return;
        EventSystem.current.SetSelectedGameObject(gameObject,e);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out down);
        initial=read();
    }
    public void OnBeginDrag(PointerEventData e){}
    public void OnDrag(PointerEventData e)
    {
        if(e.button!=PointerEventData.InputButton.Left)return;
        Vector2 current;
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out current))return;
        Vector2 delta=current-down;
        change(Mathf.Clamp(initial+Mathf.RoundToInt((delta.y+delta.x*.45f)/pixelsPerStep)*step(),low,high));
    }
    public void OnScroll(PointerEventData e)
    {
        if(Mathf.Abs(e.scrollDelta.y)<.01f)return;
        EventSystem.current.SetSelectedGameObject(gameObject,e);
        change(Mathf.Clamp(read()+(e.scrollDelta.y>0?1:-1)*step(),low,high));
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear(); Rect r=GetPixelAdjustedRect();
        Vector2 c=r.center;float radius=Mathf.Min(r.width,r.height)*.41f;
        float fraction=Mathf.InverseLerp(low,high,display);
        var rim=new Color32(53,67,72,255);var face=new Color32(36,45,49,255);
        for(int i=0;i<48;i++){
            float start=225f+i*7.5f,end=start+7.5f;
            Vector2 a=Direction(start),b=Direction(end);
            Quad(mesh,c,c+a*radius,c+b*radius,c,face);
            if(i<36){
                var tint=i<Mathf.RoundToInt(fraction*36)?(Color32)color:rim;
                Quad(mesh,c+a*(radius+2),c+a*(radius+5),c+b*(radius+5),c+b*(radius+2),tint);
                if(i%6==0){Vector2 tick=Vector2.Perpendicular(a)*.7f;
                    Quad(mesh,c+a*(radius+6)+tick,c+a*(radius+8)+tick,c+a*(radius+8)-tick,c+a*(radius+6)-tick,rim);}
            }
        }
        Vector2 direction=Direction(225f+270f*fraction);
        Vector2 n=Vector2.Perpendicular(direction)*1.75f;
        Quad(mesh,c+direction*(radius*.33f)+n,c+direction*(radius-.8f)+n,c+direction*(radius-.8f)-n,c+direction*(radius*.33f)-n,new Color32(233,243,238,255));
    }
    static Vector2 Direction(float angle){float a=angle*Mathf.Deg2Rad;return new Vector2(Mathf.Sin(a),Mathf.Cos(a));}
    static void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 tint){
        int i=vh.currentVertCount;vh.AddVert(a,tint,Vector2.zero);vh.AddVert(b,tint,Vector2.zero);vh.AddVert(c,tint,Vector2.zero);vh.AddVert(d,tint,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
    }
}
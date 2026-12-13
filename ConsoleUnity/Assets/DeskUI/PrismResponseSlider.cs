using System;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PrismResponseSlider : Slider
{
    public Action firstChange;
    public bool Dragging {get;private set;}
    bool saved;
    public override void OnPointerDown(PointerEventData e)
    {
        if(e.button!=PointerEventData.InputButton.Left)return;
        Dragging=true;saved=false;
        base.OnPointerDown(e);
    }
    public void RememberChange()
    {
        if(!Dragging || saved)return;
        firstChange?.Invoke();saved=true;
    }
    public override void OnPointerUp(PointerEventData e)
    {
        base.OnPointerUp(e);
        Dragging=false;saved=false;
    }
    protected override void OnDisable()
    {
        Dragging=false;saved=false;
        base.OnDisable();
    }
}

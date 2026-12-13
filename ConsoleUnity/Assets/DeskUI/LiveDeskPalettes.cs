using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    RectTransform paletteShelf;
    int selectedPalette=-1;

    string PaletteName()
    {
        return selectedPalette>=0 ? ShowPalettes.Name(selectedPalette) : show.GetConductor(20)==0 ? "キュー配色" : "カスタム";
    }

    void OpenPaletteShelf()
    {
        focusPicker.gameObject.SetActive(false);
        gelPicker.gameObject.SetActive(false);
        paletteShelf.gameObject.SetActive(true);
        paletteShelf.SetAsLastSibling();
        Refresh();
    }

    void UsePalette(int id)
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        show.ApplyPalette(id);
        Refresh();
    }

    void BuildPaletteShelf(Transform parent)
    {
        var plate=Box(parent,"配色ライブラリ",15,51,819,624,Board);
        plate.raycastTarget=true;
        paletteShelf=plate.rectTransform;
        Label(paletteShelf,"配色ライブラリ",20,4,246,45,23,Ink,true);
        var status=Label(paletteShelf,"",274,13,401,30,15,Mint,true,TextAnchor.MiddleRight);
        status.name="Palette on air";
        refresh.Add(()=>{if(paletteShelf.gameObject.activeSelf)status.text="本番   "+PaletteName();});
        ButtonAt(paletteShelf,"閉じる",702,12,101,32,()=>paletteShelf.gameObject.SetActive(false),14).name="Close palette";
        for(int group=0;group<ShowPalettes.GroupCount;group++) {
            float top=54+group*80;
            Box(paletteShelf,"Rule",17,top,785,1,Edge);
            Label(paletteShelf,ShowPalettes.GroupName(group),19,top+8,102,50,15,Quiet,true);
            for(int column=0;column<ShowPalettes.PerGroup;column++) {
                int id=group*ShowPalettes.PerGroup+column;
                float x=122+column*171;
                var card=ButtonAt(paletteShelf,"",x,top+8,164,63,()=>UsePalette(id),15);
                card.name="Palette card "+id;
                var selected=Box(card.transform,"本番",0,0,3,63,Mint);
                var title=Label(card.transform,ShowPalettes.Name(id),9,4,146,27,15,Ink,true);
                title.resizeTextForBestFit=true;title.resizeTextMinSize=11;title.resizeTextMaxSize=15;
                int count=ShowPalettes.ColorCount(id);
                bool rainbow=ShowPalettes.Mode(id)==3;
                int bands=rainbow?12:count;
                Color.RGBToHSV(Hex(ShowPalettes.RGB(id,0)),out float hue,out float saturation,out float value);
                for(int slot=0;slot<bands;slot++) {
                    float width=146f/bands;
                    Color chip=rainbow ? Color.HSVToRGB(Mathf.Repeat(hue+(float)slot/bands,1f),Mathf.Max(.66f,saturation),value) : Hex(ShowPalettes.RGB(id,slot));
                    Box(card.transform,"色 "+(slot+1),9+slot*width,39,width+.1f,12,chip);
                }
                refresh.Add(()=>{
                    if(!paletteShelf.gameObject.activeSelf)return;
                    bool active=selectedPalette==id;
                    card.image.color=active?Selected:Pad;
                    selected.enabled=active;
                });
            }
        }
        Box(paletteShelf,"Rule",17,534,785,1,Edge);
        var mode=Label(paletteShelf,"",20,550,115,47,15,Quiet,true);
        refresh.Add(()=>{if(paletteShelf.gameObject.activeSelf)mode.text=show.GetConductor(20)==0?"キュー配色":show.GetConductor(21)==3?"虹・A色が起点":show.GetConductor(20)+" 色   "+PaletteModes[show.GetConductor(21)];});
        for(int slot=0;slot<3;slot++) {
            int index=slot;
            float x=146+slot*222;
            var swatch=Box(paletteShelf,"配色見本 "+(slot+1),x,552,48,40,Pad);
            var code=Label(paletteShelf,"",x+59,550,144,44,16,Ink,true);
            refresh.Add(()=>{
                if(!paletteShelf.gameObject.activeSelf)return;
                bool enabled=index<show.GetConductor(20);
                swatch.enabled=enabled;code.enabled=enabled;
                if(enabled) {
                    int start=22+index*3;
                    int value=(show.GetConductor(start)<<16)|(show.GetConductor(start+1)<<8)|show.GetConductor(start+2);
                    swatch.color=Hex(value);code.text=((char)('A'+index))+"   "+SwatchHex(start);
                }
            });
        }
        paletteShelf.gameObject.SetActive(false);
    }
}

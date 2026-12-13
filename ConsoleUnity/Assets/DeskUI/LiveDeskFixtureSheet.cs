using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    bool sheetTab,rowsEdited,selectedPatchEdited,sheetFadeEdited;
    byte[] rowDraft;
    int sheetId;
    static readonly string[] SheetGroups={"舞台","アリーナ","後方"};
    static readonly int[] SheetBanks={0,6,18,34};
    static readonly int[] SheetBits={0,1,2,4,4,4,8};
    static readonly int[] SheetInitial={0,90,90,255,255,255,100};
    static readonly int[] SheetColors={0xff0000,0xffa63d,0xffdc74,0x00ff00,0x00ffff,0x0000ff,0xba69ff,0xff68c8,0xffffff};
    static readonly string[] SheetSwatches={"赤","橙","金","緑","シアン","青","紫","桃","白"};

    void SyncFixtureRows(){rowDraft=show.FixtureRowsCopy();ensembleDraft=show.EnsembleCopy();}
    int CountFixtureRows()
    {
        return CountIndividualAttributes(rowDraft,ensembleDraft);
    }
    int[] ProgramForFixtureRecord()
    {
        return !programEdited && (sheetTab || showDeskTab || modulationTab || noiseDraft!=null || rowsEdited || CountFixtureRows()>0)?show.ProgramCopy():programDraft;
    }
    void MarkSelectionEdit()
    {
        // Choosing an address stages the traditional group target but sends no packet, in either mode.
        selectedPatchEdited=true;selectOverwrite=false;Refresh();
    }
    void SelectSheetId(int id){sheetId=id;selectOverwrite=false;Refresh();}
    bool HasSheet(int mask){return (rowDraft[sheetId*7]&mask)!=0;}
    int SheetValue(int offset)
    {
        return HasSheet(SheetBits[offset])?rowDraft[sheetId*7+offset]:SheetInitial[offset];
    }
    void MarkSheetEdit()
    {
        rowsEdited=true;selectOverwrite=false;programFeedback="";
        if(liveWrite && !link.MonitorOnly)liveWriteQueued=true;
        Refresh();
    }
    void EnableSheetGroup(int bit)
    {
        int at=sheetId*7;
        if((rowDraft[at]&bit)!=0)return;
        for(int offset=1;offset<7;offset++)if(SheetBits[offset]==bit)rowDraft[at+offset]=(byte)SheetInitial[offset];
        rowDraft[at]|=(byte)bit;
    }
    void ToggleSheetGroup(int bit)
    {
        if(HasSheet(bit))rowDraft[sheetId*7]&=(byte)~bit;else EnableSheetGroup(bit);
        MarkSheetEdit();
    }
    void SetSheetValue(int offset,int raw)
    {
        int bit=SheetBits[offset];
        EnableSheetGroup(bit);
        rowDraft[sheetId*7+offset]=(byte)Mathf.Clamp(raw,0,offset<=2?180:offset==6?100:255);
        MarkSheetEdit();
    }
    void SetSheetColor(int rgb)
    {
        int at=sheetId*7;EnableSheetGroup(4);
        rowDraft[at+3]=(byte)(rgb>>16);rowDraft[at+4]=(byte)(rgb>>8);rowDraft[at+5]=(byte)rgb;MarkSheetEdit();
    }
    static string SheetBank(int id){return SheetGroups[id<6?0:id<18?1:2];}

    void BuildFixtureSheet(RectTransform parent)
    {
        var p=Rect(parent,"個灯仕込み",0,48,841,547);
        refresh.Add(()=>p.gameObject.SetActive(sheetTab));
        var surface=p;
        BuildEnsembleSheet(surface);
        var movers=Rect(surface,"Moving head programmer",0,0,841,471);
        p=movers;
        bool Visible(){return sheetTab && page==ProgrammerDesk && ensembleFamily==0 && !groupTab;}
        refresh.Add(()=>movers.gameObject.SetActive(Visible()));
        for(int bank=0;bank<3;bank++){
            int y=44+bank*40,start=SheetBanks[bank],end=SheetBanks[bank+1];
            Label(p,SheetGroups[bank],23,y,90,32,14,Quiet,true);
            for(int id=start;id<end;id++){
                int n=id;
                var btn=ButtonAt(p,(n+1).ToString("00"),113+(id-start)*44.5f,y,41,34,()=>SelectSheetId(n),15);
                btn.name="Sheet ID "+(n+1);
                var chip=Box(btn.transform,"属性の色",3,28,35,3,Quiet);
                refresh.Add(()=>{
                    if(!Visible())return;
                    int at=n*7;bool has=rowDraft[at]!=0;
                    btn.image.color=n==sheetId?Selected:Pad;chip.enabled=has;
                    chip.color=(rowDraft[at]&4)!=0?(Color)new Color32(rowDraft[at+3],rowDraft[at+4],rowDraft[at+5],255):Amber;
                });
            }
        }
        Box(p,"Row divider",21,170,806,1,Edge);
        var target=Label(p,"",22,179,529,41,23,Ink,true);
        refresh.Add(()=>{if(Visible())target.text="FIX "+(sheetId+1).ToString("00")+"　"+SheetBank(sheetId);});
        var release=ButtonAt(p,"この灯体を解除",641,184,185,33,()=>{rowDraft[sheetId*7]=0;MarkSheetEdit();},14);
        release.name="Sheet release fixture";refresh.Add(()=>{if(Visible())release.interactable=rowDraft[sheetId*7]!=0;});
        var aim=Box(p,"照準・ディマー",22,229,378,237,Board).rectTransform;
        Label(aim,"照準・ディマー",13,5,350,31,17,Ink,true);
        SheetNumber(aim,"PAN",1,12,48,true);
        SheetNumber(aim,"TILT",2,12,104,true);
        SheetNumber(aim,"光量",6,12,160,true);
        var color=Box(p,"カラー",410,229,417,237,Board).rectTransform;
        Label(color,"カラー",12,5,78,32,17,Ink,true);
        var preview=Box(color,"指定色",103,11,40,21,Quiet);
        var rgb=Label(color,"",150,5,139,32,15,Ink,true);
        var mode=ButtonAt(color,"キュー追従",292,5,112,32,()=>ToggleSheetGroup(4),14);
        mode.name="Sheet mask 4";var modeText=mode.GetComponentInChildren<Text>();
        refresh.Add(()=>{if(!Visible())return;int r=SheetValue(3),g=SheetValue(4),b=SheetValue(5);preview.color=new Color32((byte)r,(byte)g,(byte)b,255);
            rgb.text="#"+r.ToString("X2")+g.ToString("X2")+b.ToString("X2");mode.image.color=HasSheet(4)?Selected:Pad;modeText.text=HasSheet(4)?"個別 ✓":"キュー追従";});
        for(int i=0;i<3;i++)SheetNumber(color,new[]{"R","G","B"}[i],3+i,12,48+i*45,false);
        for(int i=0;i<SheetColors.Length;i++){
            int index=i;var key=ButtonAt(color,SheetSwatches[i],8+i*45,192,42,33,()=>SetSheetColor(SheetColors[index]),12);
            key.name="Sheet swatch "+i;Box(key.transform,"色",3,27,36,3,Hex(SheetColors[i]));
        }
        p=surface;
        Label(p,"FADE",22,484,58,37,16,Quiet,true);
        var fade=Field(p,"Fixture sheet fade",81,485,80,36,"秒",false);
        fade.contentType=InputField.ContentType.DecimalNumber;fade.characterLimit=5;
        CommitTyped(fade,()=>0,s=>{
            float v;if(float.TryParse(s.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out v) && !float.IsNaN(v) && !float.IsInfinity(v)){
                patchDraft[6]=Mathf.RoundToInt(Mathf.Clamp(v,0,10)*10);sheetFadeEdited=true;MarkSheetEdit();
            }
            fade.SetTextWithoutNotify((patchDraft[6]*.1f).ToString("0.0",CultureInfo.InvariantCulture));
        });
        Label(p,"秒",166,484,40,37,14,Quiet);
        Label(p,"個灯の指定とグループ調整を同じキューに記録します。",225,483,601,40,14,Quiet);
        refresh.Add(()=>{if(Visible())Sync(fade,(patchDraft[6]*.1f).ToString("0.0",CultureInfo.InvariantCulture));});
    }
    void SheetNumber(RectTransform parent,string label,int offset,float x,float y,bool controls)
    {
        int shift=offset<=2?90:0;
        Label(parent,label,x,y,54,35,16,Ink,true);
        float left=x+(controls?55:38);
        ButtonAt(parent,"−",left,y,36,35,()=>SetSheetValue(offset,SheetValue(offset)-1),16).name="Sheet less "+offset;
        var field=Field(parent,"Fixture sheet value "+offset,left+41,y,66,35,"",false);
        field.contentType=InputField.ContentType.IntegerNumber;field.characterLimit=4;
        field.textComponent.alignment=TextAnchor.MiddleCenter;
        CommitTyped(field,()=>sheetId,s=>{int v;if(int.TryParse(s,out v))SetSheetValue(offset,v+shift);field.SetTextWithoutNotify((SheetValue(offset)-shift).ToString());});
        ButtonAt(parent,"＋",left+112,y,36,35,()=>SetSheetValue(offset,SheetValue(offset)+1),16).name="Sheet more "+offset;
        Label(parent,offset<=2?"°":offset==6?"%":" / 255",left+153,y,55,35,13,Quiet);
        refresh.Add(()=>{if(sheetTab && page==ProgrammerDesk)Sync(field,(SheetValue(offset)-shift).ToString());});
        if(!controls){
            var rail=Box(parent,"RGB rail "+offset,260,y+14,143,6,Ground);
            var bar=Box(rail.transform,"RGB "+offset,0,0,143,6,offset==3?Hex(0xE88781):offset==4?Mint:Hex(0x829FED));
            refresh.Add(()=>{if(sheetTab && page==ProgrammerDesk){var size=bar.rectTransform.sizeDelta;size.x=143f*SheetValue(offset)/255f;bar.rectTransform.sizeDelta=size;}});
            return;
        }
        int bit=SheetBits[offset];var mode=ButtonAt(parent,"キュー追従",253,y,111,35,()=>ToggleSheetGroup(bit),14);
        mode.name="Sheet mask "+bit;var txt=mode.GetComponentInChildren<Text>();
        refresh.Add(()=>{if(!sheetTab || page!=ProgrammerDesk)return;mode.image.color=HasSheet(bit)?Selected:Pad;txt.text=HasSheet(bit)?"個別 ✓":"キュー追従";});
    }
}
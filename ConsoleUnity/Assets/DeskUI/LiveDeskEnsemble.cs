using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    // Each family remembers its last focus. Choosing a number never commits the programmer.
    int ensembleFamily;
    bool groupTab;
    readonly int[] ensembleId=new int[4],ensemblePage=new int[4];
    byte[] ensembleDraft;
    static readonly string[] FamilyTitle={"ムービング","ウォッシュ","バー","レーザー"};
    static readonly string[] FamilyCode={"M","W","B","L"};
    static readonly string[] FamilyWidth={"振り幅","照射幅","発光幅","開口幅"};
    static readonly int[] GroupDefaults={120,100,100};
    static readonly string[] GroupTitles={"色相","光量",""};
    static readonly string[] UnitSuffix={"°","%","%"};

    static byte[] NeutralEnsemble(){return new byte[EnsembleChannels.Length];}
    static int CountIndividualAttributes(byte[] moving,byte[] ensemble)
    {
        int count=0;
        for(int n=0;n<34;n++)if(moving[n*7]!=0)count++;
        for(int f=1;f<4;f++)for(int n=0;n<EnsembleChannels.Count(f);n++)
            if(ensemble[EnsembleChannels.Offset(f,n)]!=0)count++;
        return count;
    }
    int IncludedCount(int f)
    {
        int total=0;
        for(int i=0;i<EnsembleChannels.Count(f);i++)if(EnsembleChannels.Included(ensembleDraft,f,i))total++;
        return total;
    }
    int SelectedEnsembleId(){return ensembleFamily==0?sheetId:ensembleId[ensembleFamily];}
    bool EnsembleVisible(){return page==ProgrammerDesk && sheetTab;}
    bool OtherVisible(){return EnsembleVisible() && ensembleFamily!=0 && !groupTab;}
    int FamilyBase(){return EnsembleChannels.Offset(ensembleFamily,SelectedEnsembleId());}
    void SelectEnsembleFamily(int f)
    {
        ensembleFamily=f;selectOverwrite=false;programFeedback="";Refresh();
    }
    void SetGroupMode(bool enabled)
    {
        groupTab=enabled;ensemblePage[ensembleFamily]=SelectedEnsembleId()/32;selectOverwrite=false;Refresh();
    }
    void ToggleMember(int f,int id)
    {
        if(link.MonitorOnly)return;
        int ordinal=EnsembleChannels.Ordinal(f,id);
        ensembleDraft[EnsembleChannels.Membership+ordinal/8]^=(byte)(1<<(ordinal%8));MarkSheetEdit();
    }
    static int ExtraBit(int offset){return offset<4?1:offset==4?2:4;}
    int ExtraValue(int offset)
    {
        int p=FamilyBase(),mask=ExtraBit(offset);
        return (ensembleDraft[p]&mask)!=0?ensembleDraft[p+offset]:offset<4?255:offset==4?100:50;
    }
    void InitExtra(int bit)
    {
        int p=FamilyBase();if((ensembleDraft[p]&bit)!=0)return;
        if(bit==1){ensembleDraft[p+1]=255;ensembleDraft[p+2]=255;ensembleDraft[p+3]=255;}
        else if(bit==2)ensembleDraft[p+4]=100;else ensembleDraft[p+5]=50;
        ensembleDraft[p]|=(byte)bit;
    }
    void SetExtra(int offset,int value)
    {
        if(link.MonitorOnly || ensembleFamily==0 || (offset==5 && ensembleFamily!=3))return;
        InitExtra(ExtraBit(offset));ensembleDraft[FamilyBase()+offset]=(byte)Mathf.Clamp(value,0,offset<4?255:100);
        MarkSheetEdit();
    }
    void ToggleExtra(int bit)
    {
        if(link.MonitorOnly)return;
        int p=FamilyBase();
        if((ensembleDraft[p]&bit)!=0)ensembleDraft[p]&=(byte)~bit;else InitExtra(bit);
        MarkSheetEdit();
    }
    void ExtraColour(int rgb)
    {
        if(link.MonitorOnly)return;
        int p=FamilyBase();ensembleDraft[p]|=1;ensembleDraft[p+1]=(byte)(rgb>>16);ensembleDraft[p+2]=(byte)(rgb>>8);ensembleDraft[p+3]=(byte)rgb;
        MarkSheetEdit();
    }
    int GroupValue(int axis)
    {
        int p=EnsembleChannels.Group(ensembleFamily);
        return (ensembleDraft[p]&(1<<axis))!=0?ensembleDraft[p+1+axis]:GroupDefaults[axis];
    }
    void SetGroupAxis(int axis,int value){SetFamilyAxis(ensembleFamily,axis,value);}
    void SetFamilyAxis(int family,int axis,int value)
    {
        if(link.MonitorOnly)return;
        int p=EnsembleChannels.Group(family);ensembleDraft[p]|=(byte)(1<<axis);
        ensembleDraft[p+1+axis]=(byte)Mathf.Clamp(value,0,axis==0?240:200);MarkSheetEdit();
    }
    void ResetAxis(int axis)
    {
        if(link.MonitorOnly)return;
        int p=EnsembleChannels.Group(ensembleFamily);ensembleDraft[p]&=(byte)~(1<<axis);MarkSheetEdit();
    }
    static string GroupText(int axis,int raw)
    {
        if(axis!=0)return raw.ToString();
        return ((raw-120)*1.5f).ToString("0.#",CultureInfo.InvariantCulture);
    }

    // InputField also sends onEndEdit when Unity hides a page. A focus transition must
    // never write a previous fixture's displayed number to the newly selected one.
    static void CommitTyped(InputField field,Func<int> target,Action<string> apply)
    {
        bool changed=false;int initialTarget=-1;
        field.onValueChanged.AddListener(_=>{if(!changed)initialTarget=target();changed=true;});
        field.onEndEdit.AddListener(text=>{
            bool commit=changed && target()==initialTarget && !field.wasCanceled;
            changed=false;
            if(commit)apply(text);
        });
    }
    void BuildEnsembleSheet(RectTransform p)
    {
        Label(p,"灯種",23,2,52,34,15,Quiet,true);
        for(int f=0;f<4;f++){
            int family=f;
            Choice(p,FamilyTitle[f],71+111*f,2,106,34,()=>ensembleFamily==family,()=>SelectEnsembleFamily(family),16).name="Ensemble family "+f;
        }
        Choice(p,"個灯",549,2,110,34,()=>!groupTab,()=>SetGroupMode(false),16).name="Ensemble individual";
        Choice(p,"グループ",665,2,161,34,()=>groupTab,()=>SetGroupMode(true),16).name="Ensemble group";
        var picker=Rect(p,"Ensemble patch",0,41,841,136);
        refresh.Add(()=>picker.gameObject.SetActive(EnsembleVisible() && (ensembleFamily!=0 || groupTab)));
        var count=Label(picker,"",22,0,495,28,15,Quiet,true);
        var prev=ButtonAt(picker,"‹",533,0,48,29,()=>{ensemblePage[ensembleFamily]--;Refresh();},18);prev.name="Ensemble prev";
        var pageNumber=Label(picker,"",582,0,163,29,15,Ink,true,TextAnchor.MiddleCenter);
        var next=ButtonAt(picker,"›",749,0,76,29,()=>{ensemblePage[ensembleFamily]++;Refresh();},18);next.name="Ensemble next";
        refresh.Add(()=>{
            if(!picker.gameObject.activeInHierarchy)return;
            int total=EnsembleChannels.Count(ensembleFamily),nr=ensemblePage[ensembleFamily],start=nr*32+1,last=Mathf.Min(total,start+31);
            prev.interactable=nr>0;next.interactable=last<total;
            count.text=groupTab?"グループ対象　"+IncludedCount(ensembleFamily)+" / "+total+" 灯　　番号で参加・除外":"灯体を選択　　"+total+" 灯";
            pageNumber.text=FamilyCode[ensembleFamily]+start.ToString("00")+" – "+FamilyCode[ensembleFamily]+last.ToString("00");
        });
        for(int i=0;i<32;i++){
            int slot=i;
            var key=ButtonAt(picker,"00",22+i%16*50.5f,35+i/16*42,47,38,()=>{
                int id=ensemblePage[ensembleFamily]*32+slot;
                if(id>=EnsembleChannels.Count(ensembleFamily))return;
                if(groupTab)ToggleMember(ensembleFamily,id);
                else{ensembleId[ensembleFamily]=id;selectOverwrite=false;Refresh();}
            },15);
            key.name="Ensemble address "+i;var label=key.GetComponentInChildren<Text>();
            var chip=Box(key.transform,"Colour flag",5,32,37,3,Amber);
            refresh.Add(()=>{
                if(!picker.gameObject.activeInHierarchy)return;
                int f=ensembleFamily,id=ensemblePage[f]*32+slot;
                bool have=id<EnsembleChannels.Count(f);key.gameObject.SetActive(have);if(!have)return;
                bool member=EnsembleChannels.Included(ensembleDraft,f,id);label.text=(id+1).ToString("00");
                key.image.color=(groupTab?member:id==SelectedEnsembleId())?Selected:Pad;
                label.color=groupTab && !member?Quiet:Ink;
                var rows=f==0?rowDraft:ensembleDraft;int at=f==0?id*7:EnsembleChannels.Offset(f,id),rgb=f==0?at+3:at+1;
                chip.enabled=rows[at]!=0;chip.color=(rows[at]&(f==0?4:1))!=0?(Color)new Color32(rows[rgb],rows[rgb+1],rows[rgb+2],255):Amber;
            });
        }
        var individual=Rect(p,"Wash bar laser editor",0,177,841,295);
        refresh.Add(()=>individual.gameObject.SetActive(OtherVisible()));
        var fixture=Label(individual,"",22,0,410,41,21,Ink,true);
        refresh.Add(()=>{if(OtherVisible())fixture.text=FamilyCode[ensembleFamily]+(SelectedEnsembleId()+1).ToString("00")+"　"+FamilyTitle[ensembleFamily];});
        var inclusion=ButtonAt(individual,"グループに参加",435,3,179,34,()=>ToggleMember(ensembleFamily,SelectedEnsembleId()),15);
        inclusion.name="Ensemble membership";var inclusionText=inclusion.GetComponentInChildren<Text>();
        var release=ButtonAt(individual,"この灯体を解除",622,3,205,34,()=>{
            if(!link.MonitorOnly){ensembleDraft[FamilyBase()]=0;MarkSheetEdit();}
        },15);release.name="Ensemble release";
        refresh.Add(()=>{if(!OtherVisible())return;
            bool member=EnsembleChannels.Included(ensembleDraft,ensembleFamily,SelectedEnsembleId());
            inclusionText.text=member?"グループに参加 ✓":"グループから除外";inclusion.image.color=member?Selected:Pad;release.interactable=ensembleDraft[FamilyBase()]!=0 && !link.MonitorOnly;});
        var attrs=Box(individual,"Fixture encoders",22,51,378,239,Board).rectTransform;
        Label(attrs,"個灯設定",12,4,350,30,17,Ink,true);
        BuildExtraNumber(attrs,"光量",4,50,true);
        var aperture=Rect(attrs,"Flat fan",0,0,378,215);BuildExtraNumber(aperture,"開口",5,106,true);refresh.Add(()=>aperture.gameObject.SetActive(ensembleFamily==3));
        var context=Label(attrs,"",13,168,350,57,14,Quiet);
        refresh.Add(()=>{if(OtherVisible())context.text=ensembleFamily==3?"開口を指定すると、レーザーはその幅の平面で保持します。":ensembleFamily==1?"照射幅はウォッシュのグループノブで調整できます。":"発光幅はバーのグループノブで調整できます。";});
        var col=Box(individual,"Fixture colour",410,51,417,239,Board).rectTransform;
        Label(col,"カラー",12,5,80,32,17,Ink,true);var swatch=Box(col,"Current RGB",100,10,38,22,Ink);
        var hex=Label(col,"",147,5,145,32,16,Ink,true);
        ExtraMode(col,1,291,5,113);
        refresh.Add(()=>{if(!OtherVisible())return;int r=ExtraValue(1),g=ExtraValue(2),b=ExtraValue(3);
            swatch.color=new Color32((byte)r,(byte)g,(byte)b,255);hex.text="#"+r.ToString("X2")+g.ToString("X2")+b.ToString("X2");});
        for(int i=0;i<3;i++)BuildExtraNumber(col,new[]{"R","G","B"}[i],i+1,49+i*45,false);
        for(int i=0;i<SheetColors.Length;i++){
            int index=i;var sample=ButtonAt(col,SheetSwatches[i],8+i*45,194,42,33,()=>ExtraColour(SheetColors[index]),12);
            sample.name="Ensemble swatch "+i;Box(sample.transform,"色",3,27,36,3,Hex(SheetColors[i]));
        }
        BuildGroupConsole(p);
    }

    void ExtraMode(RectTransform p,int bit,int x,int y,int width)
    {
        var b=ButtonAt(p,"キュー追従",x,y,width,34,()=>ToggleExtra(bit),14);b.name="Ensemble mask "+bit;
        var text=b.GetComponentInChildren<Text>();
        refresh.Add(()=>{if(!OtherVisible())return;bool set=(ensembleDraft[FamilyBase()]&bit)!=0;text.text=set?"個別 ✓":"キュー追従";b.image.color=set?Selected:Pad;});
    }
    void BuildExtraNumber(RectTransform p,string name,int offset,int y,bool hasMode)
    {
        Label(p,name,12,y,53,35,16,Ink,true);int x=hasMode?67:50;
        ButtonAt(p,"−",x,y,36,35,()=>SetExtra(offset,ExtraValue(offset)-1),16).name="Ensemble less "+offset;
        var field=Field(p,"Ensemble value "+offset,x+41,y,66,35,"",false);
        field.contentType=InputField.ContentType.IntegerNumber;field.characterLimit=3;field.textComponent.alignment=TextAnchor.MiddleCenter;
        CommitTyped(field,()=>ensembleFamily*100+SelectedEnsembleId(),s=>{if(OtherVisible() && (offset!=5 || ensembleFamily==3)){int value;if(int.TryParse(s,out value))SetExtra(offset,value);field.SetTextWithoutNotify(ExtraValue(offset).ToString());}});
        ButtonAt(p,"＋",x+112,y,36,35,()=>SetExtra(offset,ExtraValue(offset)+1),16).name="Ensemble more "+offset;
        Label(p,hasMode?"%":" / 255",x+153,y,55,35,13,Quiet);
        if(hasMode)ExtraMode(p,ExtraBit(offset),253,y,111);
        var bar=hasMode?null:Box(p,"RGB level",261,y+16,141,5,offset==1?Hex(0xe88781):offset==2?Mint:Hex(0x829fed));
        refresh.Add(()=>{
            if(!OtherVisible() || (offset==5 && ensembleFamily!=3))return;
            int v=ExtraValue(offset);Sync(field,v.ToString());if(bar)bar.rectTransform.sizeDelta=new Vector2(141f*v/255f,5);
        });
    }

    void BuildGroupConsole(RectTransform p)
    {
        var group=Rect(p,"Ensemble group encoders",0,177,841,294);
        refresh.Add(()=>group.gameObject.SetActive(EnsembleVisible() && groupTab));
        var name=Label(group,"",22,0,535,41,21,Ink,true);
        var reset=ButtonAt(group,"3ノブを標準に戻す",622,3,204,34,()=>{
            if(link.MonitorOnly)return;
            ensembleDraft[EnsembleChannels.Group(ensembleFamily)]=0;MarkSheetEdit();
        },15);reset.name="Ensemble group reset";
        refresh.Add(()=>{if(!group.gameObject.activeInHierarchy)return;name.text=FamilyTitle[ensembleFamily]+"グループ";reset.interactable=ensembleDraft[EnsembleChannels.Group(ensembleFamily)]!=0 && !link.MonitorOnly;});
        for(int i=0;i<3;i++){
            int axis=i;var card=Box(group,"Group channel "+i,22+i*270,49,261,240,Board).rectTransform;
            var title=Label(card,"",12,5,237,30,19,Ink,true,TextAnchor.MiddleCenter);
            var wheel=Rect(card,"Group knob "+i,66,34,129,102).gameObject.AddComponent<CueLabEncoder>();
            wheel.low=0;wheel.high=axis==0?240:200;wheel.pixelsPerStep=1.5f;wheel.color=axis==0?Amber:axis==1?Mint:Hex(0x99B6DF);
            wheel.read=()=>GroupValue(axis);wheel.step=()=>1;wheel.change=v=>SetGroupAxis(axis,v);
            ButtonAt(card,"−",12,146,40,36,()=>SetGroupAxis(axis,GroupValue(axis)-1),18).name="Group less "+i;
            var field=Field(card,"Group value "+i,59,146,87,36,"",false);
            field.contentType=InputField.ContentType.DecimalNumber;field.characterLimit=6;field.textComponent.alignment=TextAnchor.MiddleCenter;
            CommitTyped(field,()=>ensembleFamily,s=>{
                if(!groupTab)return;
                float v;if(float.TryParse(s.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out v) && !float.IsInfinity(v) && !float.IsNaN(v))
                    SetGroupAxis(axis,Mathf.RoundToInt(axis==0?v/1.5f+120:v));
                field.SetTextWithoutNotify(GroupText(axis,GroupValue(axis)));
            });
            Label(card,UnitSuffix[i],151,146,45,36,16,Quiet);
            ButtonAt(card,"＋",207,146,42,36,()=>SetGroupAxis(axis,GroupValue(axis)+1),18).name="Group more "+i;
            var clear=ButtonAt(card,"標準に戻す",12,193,237,35,()=>ResetAxis(axis),14);clear.name="Group reset "+i;
            var state=clear.GetComponentInChildren<Text>();
            refresh.Add(()=>{if(!group.gameObject.activeInHierarchy)return;
                title.text=axis==2?FamilyWidth[ensembleFamily]:GroupTitles[axis];int v=GroupValue(axis);
                wheel.Sample(v);Sync(field,GroupText(axis,v));
                bool set=(ensembleDraft[EnsembleChannels.Group(ensembleFamily)]&(1<<axis))!=0;
                clear.interactable=set && !link.MonitorOnly;state.text=set?"標準に戻す":"標準　"+(axis==0?"0°":"100%");
            });
        }
    }
}

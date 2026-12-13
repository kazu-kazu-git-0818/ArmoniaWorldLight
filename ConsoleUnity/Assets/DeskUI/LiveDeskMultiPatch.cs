using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    readonly bool[,] multiHeads = new bool[4,66];
    readonly int[] multiPage = new int[4];
    int multiFamily, multiChannel, multiAnchor = -1;
    static readonly string[] MultiNames = {"光量","R","G","B","PAN","TILT","開度"};
    static readonly int[] MultiMoverOffset = {6,3,4,5,1,2};
    static readonly int[] MultiOtherOffset = {4,1,2,3,0,0,5};

    int MultiCount()
    {
        int count=0;
        for(int i=0;i<EnsembleChannels.Count(multiFamily);i++)
            if(multiHeads[multiFamily,i]) count++;
        return count;
    }

    void MultiApply(int start,int end,bool release=false,int colour=-1)
    {
        int count=MultiCount();
        if(link.MonitorOnly || count==0)return;
        bool mover=multiFamily==0;
        var data=mover?rowDraft:ensembleDraft;
        int channel=colour>=0?1:multiChannel;
        int offset=mover?MultiMoverOffset[channel]:MultiOtherOffset[channel];
        int mask=mover?SheetBits[offset]:ExtraBit(offset);
        int rank=0;
        for(int i=0;i<EnsembleChannels.Count(multiFamily);i++){
            if(!multiHeads[multiFamily,i])continue;
            int at=mover?i*7:EnsembleChannels.Offset(multiFamily,i);
            if(release){data[at]&=(byte)~mask;continue;}
            if(channel>=1 && channel<=3){
                int rgb=at+(mover?3:1);
                if(colour>=0 || (data[at]&mask)==0){
                    int value=colour>=0?colour:0xffffff;
                    data[rgb]=(byte)(value>>16);
                    data[rgb+1]=(byte)(value>>8);
                    data[rgb+2]=(byte)value;
                }
            }
            data[at]|=(byte)mask;
            float t=count==1?0:rank/(float)(count-1);
            if(colour<0)data[at+offset]=(byte)(Mathf.RoundToInt(Mathf.Lerp(start,end,t))+(channel==4 || channel==5?90:0));
            rank++;
        }
        MarkSheetEdit();
    }

    void BuildMultiPatch(RectTransform parent)
    {
        var p=Rect(parent,"Multi patch",167,150,816,335);
        var left=Field(p,"Patch start",89,252,82,34,"",false);
        var right=Field(p,"Patch end",212,252,82,34,"",false);
        foreach(var input in new[]{left,right}){
            input.contentType=InputField.ContentType.IntegerNumber;
            input.characterLimit=4;
            input.textComponent.alignment=TextAnchor.MiddleCenter;
        }
        void Channel(int index){
            multiChannel=index;
            bool axis=index==4 || index==5;
            left.SetTextWithoutNotify(axis?"-30":"100");
            right.SetTextWithoutNotify(axis?"30":"0");
        }
        Channel(0);
        for(int i=0;i<4;i++){
            int f=i;
            Choice(p,FamilyTitle[f],i*114,0,109,34,()=>multiFamily==f,()=>{
                multiFamily=f;multiAnchor=-1;Channel(0);Refresh();
            },15).name="Patch family "+i;
        }
        var tally=Label(p,"",461,0,164,34,15,Mint,true,TextAnchor.MiddleCenter);
        var prev=ButtonAt(p,"‹",627,0,44,34,()=>{multiPage[multiFamily]--;Refresh();},19);
        var bank=Label(p,"",673,0,95,34,15,Ink,true,TextAnchor.MiddleCenter);
        var next=ButtonAt(p,"›",770,0,44,34,()=>{multiPage[multiFamily]++;Refresh();},19);
        for(int i=0;i<32;i++){
            int slot=i;
            var key=ButtonAt(p,"00",i%16*51,40+i/16*39,47,35,()=>{
                int id=multiPage[multiFamily]*32+slot;
                if(multiAnchor>=0){
                    for(int n=Mathf.Min(id,multiAnchor);n<=Mathf.Max(id,multiAnchor);n++)multiHeads[multiFamily,n]=true;
                    multiAnchor=-1;
                }else multiHeads[multiFamily,id]=!multiHeads[multiFamily,id];
                Refresh();
            },15);
            key.name="Patch ID "+slot;
            var label=key.GetComponentInChildren<Text>();
            var strip=Box(key.transform,"Patch colour",3,30,41,3,Amber);
            refresh.Add(()=>{
                if(!p.gameObject.activeInHierarchy)return;
                int f=multiFamily,id=multiPage[f]*32+slot;
                bool valid=id<EnsembleChannels.Count(f);
                key.gameObject.SetActive(valid);
                if(!valid)return;
                label.text=(id+1).ToString("00");
                key.image.color=multiHeads[f,id]?Selected:Pad;
                var rows=f==0?rowDraft:ensembleDraft;
                int at=f==0?id*7:EnsembleChannels.Offset(f,id);
                int rgb=at+(f==0?3:1);
                strip.enabled=rows[at]!=0;
                strip.color=(rows[at]&(f==0?4:1))==0?Amber:(Color)new Color32(rows[rgb],rows[rgb+1],rows[rgb+2],255);
            });
        }
        var modes=new[]{"全灯","奇数","偶数","反転","グループ","選択解除"};
        for(int i=0;i<modes.Length;i++){
            int mode=i;
            ButtonAt(p,modes[i],i*109,121,104,33,()=>{
                int f=multiFamily;
                for(int n=0;n<EnsembleChannels.Count(f);n++){
                    bool selected=mode==0 || (mode==1 && n%2==0) || (mode==2 && n%2==1)
                        || (mode==3 && !multiHeads[f,n]) || (mode==4 && EnsembleChannels.Included(ensembleDraft,f,n));
                    multiHeads[f,n]=selected;
                }
                multiAnchor=-1;Refresh();
            },14).name="Patch selection "+i;
        }
        var range=Choice(p,"THRU",654,121,160,33,()=>multiAnchor>=0,()=>{
            if(multiAnchor>=0)multiAnchor=-1;
            else for(int n=0;n<EnsembleChannels.Count(multiFamily);n++)if(multiHeads[multiFamily,n])multiAnchor=n;
            Refresh();
        },14);
        var rangeText=range.GetComponentInChildren<Text>();
        for(int i=0;i<SheetColors.Length;i++){
            int index=i;
            var swatch=ButtonAt(p,SheetSwatches[i],i*91,164,86,34,()=>MultiApply(0,0,false,SheetColors[index]),14);
            swatch.name="Patch swatch "+i;
            Box(swatch.transform,"RGB",4,27,78,4,Hex(SheetColors[i]));
        }
        for(int i=0;i<MultiNames.Length;i++){
            int index=i;
            var attr=Choice(p,MultiNames[i],i*96,207,91,34,()=>multiChannel==index,()=>{Channel(index);Refresh();},15);
            attr.name="Patch attribute "+i;
            refresh.Add(()=>attr.gameObject.SetActive(index<4 || (index==6?multiFamily==3:multiFamily==0)));
        }
        var unit=Label(p,"",668,207,146,34,14,Quiet,true,TextAnchor.MiddleRight);
        Label(p,"開始",0,252,78,34,15,Ink,true);
        Label(p,"→",173,252,37,34,16,Quiet,true,TextAnchor.MiddleCenter);
        void Apply(bool fan){
            bool angle=multiChannel==4 || multiChannel==5;
            int min=angle?-90:0,max=angle?90:multiChannel>0 && multiChannel<4?255:100;
            int a,b=0;
            if(!int.TryParse(left.text,out a) || (fan && !int.TryParse(right.text,out b)))return;
            a=Mathf.Clamp(a,min,max);b=Mathf.Clamp(b,min,max);
            left.SetTextWithoutNotify(a.ToString());
            if(fan)right.SetTextWithoutNotify(b.ToString());
            MultiApply(a,fan?b:a);
        }
        var flat=ButtonAt(p,"開始値で統一",306,252,157,34,()=>Apply(false),15);
        var spread=ButtonAt(p,"FAN  均等に展開",469,252,173,34,()=>Apply(true),15);
        var reset=ButtonAt(p,"属性を解除",648,252,166,34,()=>MultiApply(0,0,true),15);
        Label(p,"範囲選択は先頭番号 → THRU → 終端番号。FAN は選択した灯体の番号順に開始値から終了値へ配分します。",0,293,815,34,13,Quiet);
        refresh.Add(()=>{
            if(!p.gameObject.activeInHierarchy)return;
            int count=MultiCount(),first=multiPage[multiFamily]*32,total=EnsembleChannels.Count(multiFamily);
            tally.text=count+" / "+total+" 灯選択";
            bank.text=(first+1).ToString("00")+" – "+Mathf.Min(first+32,total).ToString("00");
            prev.interactable=first>0;next.interactable=first+32<total;
            flat.interactable=reset.interactable=count>0 && !link.MonitorOnly;
            spread.interactable=count>1 && !link.MonitorOnly;
            range.interactable=count>0;rangeText.text=multiAnchor<0?"THRU　範囲":(multiAnchor+1).ToString("00")+" → 終端を選択";
            unit.text=multiChannel==4 || multiChannel==5?"−90 ～ 90°":multiChannel>0 && multiChannel<4?"0 ～ 255":"0 ～ 100%";
        });
    }
}

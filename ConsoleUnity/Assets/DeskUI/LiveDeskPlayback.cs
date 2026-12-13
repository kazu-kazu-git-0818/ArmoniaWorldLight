using System;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    static readonly int[] SetList={0,1,7,18,13,20,26,24};
    static readonly int[] HouseColours={5,6,12,4,16,10,17,21};
    static readonly string[] HouseColourNames={"琥珀と群青","ライラック","いちごソーダ","シアンと珊瑚","アークブルー","ローズ","クロム","オーロラ"};
    bool userStack;
    int stackSelection;

    string StackTitle(int slot){return StackName(slot+(userStack?8:0));}
    string StackName(int key)
    {
        int slot=key%8;
        if(key<8)return FocusLooks.Name(SetList[slot]);
        var entry=programShelf.Slots[slot];
        return entry==null?"未記録":entry.label;
    }

    bool Playable(int index){return !userStack || programShelf.Slots[index]!=null;}

    void ChangeStack(bool custom)
    {
        userStack=custom;
        stackSelection=0;
        if(!Playable(stackSelection))StepStack(1);
        Refresh();
    }

    void StepStack(int delta)
    {
        for(int n=1;n<=8;n++){
            int candidate=(stackSelection+8+delta*n)%8;
            if(!Playable(candidate))continue;
            stackSelection=candidate;
            break;
        }
        Refresh();
    }

    void FireStack()
    {
        if(link.MonitorOnly || !Playable(stackSelection))return;
        if(!userStack)StopProgramFollow();
        else followRemaining=0;
        show.RequestStack(stackSelection+(userStack?8:0));
        if(!RunStack(false))Refresh();
    }

    bool RunStack(bool force)
    {
        if(link.MonitorOnly){show.CancelStack();return false;}
        int key=show.PopStack(force);
        if(key<0)return false;
        int slot=key%8;
        if(key>=8)RecallProgramCue(slot);
        else{
            lastProgramSlot=-1;
            TakeFocus(SetList[slot]);
        }
        // A different row may already be selected for the following cue.
        if(userStack==(key>=8) && slot==stackSelection)StepStack(1);
        return true;
    }

    void OpenProgrammer(int tab)
    {
        ChangeDeskSurface(tab);
        GoPage(ProgrammerDesk);
    }

    RectTransform Bay(RectTransform body,string name,float x,float y,float width,float height)
    {
        var plate=Box(body,name,x,y,width,height,Board).rectTransform;
        Box(plate,"Frame",0,0,width,1,Edge);
        return plate;
    }

    void BuildPlayback()
    {
        var plate=Box(root,"Playback desk",0,68,1440,694,Ground);
        plate.raycastTarget=true;
        var p=pages[PlaybackDesk]=plate.rectTransform;
        var monitorBay=Bay(p,"Stage",14,8,710,438);
        Readout(monitorBay,"PROGRAM",12,1,96,36,17,Mint);
        var place=Label(monitorBay,"",111,1,220,36,15,Ink,true);
        int[] views={4,1,5,6};
        string[] viewNames={"客席後方","正面","天井","床面"};
        for(int i=0;i<views.Length;i++){
            int view=views[i];
            Choice(monitorBay,viewNames[i],349+i*90,5,84,28,()=>angle==view,
                ()=>{angle=view;link.SetView(view);Refresh();},14).name="Playback view "+view;
        }
        var picture=Rect(monitorBay,"Stage feed",0,39,710,399).gameObject.AddComponent<RawImage>();
        picture.raycastTarget=false;
        refresh.Add(()=>{
            if(page!=PlaybackDesk)return;
            picture.texture=link.Program;
            place.text=(link.Rehearsal?"動画デモ    /    ":"")+StageLookLibrary.Venues[link.looks.Bank]+(link.MonitorOnly?"   /   受信":"");
        });
        BuildStack(Bay(p,"Cue stack",734,8,419,438));
        BuildBusking(Bay(p,"Show controls",1163,8,263,438));
        BuildDimmerSection(Bay(p,"Submasters",14,456,710,232));
        BuildColourKeys(Bay(p,"Colour bank",734,456,419,232));
        BuildAttributeDials(Bay(p,"Optics",1163,456,263,232));
    }

    void BuildStack(RectTransform panel)
    {
        Readout(panel,"CUE STACK",13,2,155,37,17,Mint);
        Choice(panel,"演出",190,6,100,29,()=>!userStack,()=>ChangeStack(false),14).name="Playback factory";
        Choice(panel,"保存キュー",295,6,114,29,()=>userStack,()=>ChangeStack(true),14).name="Playback user";
        var legend=Box(panel,"Columns",9,42,401,25,Gutter).rectTransform;
        Readout(legend,"NO.",12,0,48,25,13,Quiet);
        Label(legend,"キュー名",72,0,155,25,13,Quiet,true);
        var detail=Readout(legend,"",228,0,92,25,13,Quiet,TextAnchor.MiddleCenter);
        refresh.Add(()=>detail.text=userStack?"FADE":"COLOUR");
        for(int n=0;n<8;n++)
        {
            int slot=n,look=SetList[n];
            var line=ButtonAt(panel,"",9,68+37*n,401,35,()=>{stackSelection=slot;Refresh();});
            line.name="Playback slot "+n;
            var accent=Box(line.transform,"Status",0,0,3,35,Quiet);
            var number=Readout(line.transform,(n+1).ToString("00"),12,0,41,35,17,Quiet);
            var name=Label(line.transform,"",72,0,162,35,16,Ink,true);
            FitCaption(name,11);
            var flag=Readout(line.transform,"",321,0,69,35,14,Quiet,TextAnchor.MiddleRight);
            var colours=Rect(line.transform,"Gels",242,12,63,11);
            int count=Mathf.Clamp(FocusLooks.Control(look,20),1,3);
            for(int c=0;c<count;c++){
                int rgb=22+c*3;
                var tint=new Color32((byte)FocusLooks.Control(look,rgb),(byte)FocusLooks.Control(look,rgb+1),(byte)FocusLooks.Control(look,rgb+2),255);
                Box(colours,"Gel",c*63/count,0,63/count,11,tint);
            }
            var fade=Readout(line.transform,"",227,0,93,35,15,Quiet,TextAnchor.MiddleCenter);
            refresh.Add(()=>{
                if(page!=PlaybackDesk)return;
                bool active=userStack?lastProgramSlot==slot && ActiveProgramSlot():focusId==look && !ActiveProgramSlot();
                bool queued=cueState.Stack==slot+(userStack?8:0);
                bool armed=slot==stackSelection && Playable(slot);
                var entry=programShelf.Slots[slot];
                line.interactable=Playable(slot);
                name.text=StackTitle(slot);
                name.color=line.interactable?Ink:Quiet;
                number.color=active?GoGreen:armed?Amber:Quiet;
                accent.enabled=active || armed;
                accent.color=active?GoGreen:Amber;
                line.image.color=active?Hex(0x21362D):armed?Hex(0x403324):slot%2==0?Steel:Board;
                flag.text=queued?"WAIT":active && armed?"REPLAY":active?"LIVE":armed?"NEXT":"";
                flag.color=active?GoGreen:Amber;
                colours.gameObject.SetActive(!userStack);
                fade.text=userStack && entry!=null?(entry.patch[6]*.1f).ToString("0.0")+" s":"";
            });
        }
        ButtonAt(panel,"前へ",9,373,74,55,()=>StepStack(-1),15).name="Playback previous";
        ButtonAt(panel,"次へ",88,373,74,55,()=>StepStack(1),15).name="Playback next";
        var go=ButtonAt(panel,"",168,373,242,55,FireStack);
        go.name="Playback go";
        var caption=Readout(go.transform,"GO  +",15,0,153,54,26,Ground);
        Readout(go.transform,"SPACE",170,0,60,54,16,Ground);
        refresh.Add(()=>{
            if(page!=PlaybackDesk)return;
            go.interactable=Playable(stackSelection) && !link.MonitorOnly;
            go.image.color=go.interactable?GoGreen:Edge;
            caption.text=cueState.Stack==stackSelection+(userStack?8:0)?"WAIT  "+(stackSelection+1).ToString("00"):go.interactable?"GO   "+(stackSelection+1).ToString("00"):link.MonitorOnly?"MONITOR":"EMPTY";
        });
    }

    void BuildBusking(RectTransform panel)
    {
        Readout(panel,"TEMPO",12,2,89,35,17,Mint);
        var tempo=Readout(panel,"",104,2,147,35,20,Ink,TextAnchor.MiddleRight);
        var bpm=Field(panel,"Playback BPM",12,43,78,36,"BPM",false);
        bpm.contentType=InputField.ContentType.IntegerNumber;bpm.characterLimit=3;
        bpm.textComponent.alignment=TextAnchor.MiddleCenter;
        bpm.onEndEdit.AddListener(value=>{if(!bpm.wasCanceled && int.TryParse(value,out int speed))show.Put(6,speed);Refresh();});
        ButtonAt(panel,"TAP",95,43,71,36,()=>{show.Tap();Refresh();},15).name="Playback tap";
        var set=ButtonAt(panel,"SET",171,43,80,36,CommitDraft,15);
        set.name="Playback set";
        var marks=new Image[4];
        for(int i=0;i<4;i++)marks[i]=Box(panel,"Beat",12+61*i,88,56,5,Edge);
        refresh.Add(()=>{
            if(page!=PlaybackDesk)return;
            tempo.text=show.Get(6)+" BPM";
            Sync(bpm,show.DraftTempo.ToString());
            set.image.color=show.DraftTempo==show.Get(6)?Selected:Standby;
            int beat=(int)show.Beat%4;
            for(int i=0;i<4;i++)marks[i].color=i==beat?Mint:Edge;
        });
        Readout(panel,"SCENE",12,102,185,30,16,Mint);
        string[] titles={"イントロ","歌","サビ"};
        for(int n=0;n<3;n++){
            int part=n;
            Choice(panel,titles[n],12+n*81,136,77,38,()=>cueState.Stage==3*StagedBank+part,()=>{
                StopProgramFollow();
                lastProgramSlot=-1;
                RecallStagePart(StagedBank,part);
            },14).name="Playback section "+part;
        }
        Readout(panel,"WASH CHASE",12,184,224,30,16,Mint);
        for(int i=0;i<6;i++){
            int mode=i;
            Choice(panel,washNames[i],12+i%2*122,218+i/2*36,117,32,()=>show.GetConductor(31)==mode,
                ()=>DeskSet(31,mode),14).name="Playback wash "+i;
        }
        var hold=Choice(panel,"動き停止",12,335,117,36,()=> (show.GetConductor(0)&128)!=0,ToggleMoverHold,14);
        hold.name="Playback hold";
        var holdLabel=hold.GetComponentInChildren<Text>();
        refresh.Add(()=>holdLabel.text=(show.GetConductor(0)&128)==0?"動き停止":"動き再開");
        ButtonAt(panel,"白フラッシュ",134,335,117,36,()=>{if(!link.MonitorOnly)show.FlashOnce();},14).name="Playback flash";
        var editor=ButtonAt(panel,"灯体を仕込む    ›",12,383,239,43,()=>OpenProgrammer(4),17);
        editor.name="Playback program";editor.image.color=Selected;
    }

    void BuildColourKeys(RectTransform panel)
    {
        Readout(panel,"COLOUR",12,2,106,34,17,Mint);
        var active=Label(panel,"",110,2,193,34,13,Quiet,true,TextAnchor.MiddleRight);
        refresh.Add(()=>{if(page==PlaybackDesk)active.text=PaletteName();});
        ButtonAt(panel,"全24色",318,5,91,28,()=>{GoPage(MainDesk);OpenPaletteShelf();},13).name="Playback palette library";
        for(int i=0;i<8;i++){
            int key=i,id=HouseColours[i],count=ShowPalettes.ColorCount(id);
            var card=Choice(panel,HouseColourNames[i],10+i%4*101,41+i/4*66,96,61,()=>selectedPalette==id,()=>UsePalette(id),13);
            card.name="Playback color "+key;
            var label=card.GetComponentInChildren<Text>();
            label.rectTransform.anchoredPosition=new Vector2(1,-27);
            label.rectTransform.sizeDelta=new Vector2(94,33);
            FitCaption(label);
            for(int c=0;c<count;c++)Box(card.transform,"Gel",5+c*86f/count,6,86f/count+.1f,22,Hex(ShowPalettes.RGB(id,c)));
        }
        for(int i=0;i<4;i++){
            int mode=i;
            Choice(panel,PaletteModes[i],10+i*101,177,96,42,()=>show.GetConductor(21)==mode,()=>SetPaletteMotion(mode),14).name="Playback colour mode "+i;
        }
    }

    void BuildAttributeDials(RectTransform panel)
    {
        Readout(panel,"ENCODERS",12,2,149,33,17,Mint);
        string[] labels={"ズーム","レーザー幅","アバター受光","ブルーム"};
        for(int i=0;i<4;i++){
            int index=i;
            float x=11+123*(i%2),y=36+95*(i/2);
            var slot=Box(panel,"Attribute",x,y,118,91,Gutter).rectTransform;
            Label(slot,labels[i],2,1,114,23,13,Quiet,true,TextAnchor.MiddleCenter);
            var dial=Rect(slot,labels[i]+" encoder",3,26,60,60).gameObject.AddComponent<CueLabEncoder>();
            dial.color=index<2?Mint:Hex(0xADADFC);
            dial.low=0;dial.high=100;dial.step=()=>1;dial.pixelsPerStep=1.8f;
            dial.read=()=>index==0?show.GetConductor(9):index==1?show.GetConductor(11):index==2?show.GetSpectrum(21):show.Bloom;
            dial.change=value=>{
                if(link.MonitorOnly)return;
                if(index==0)show.SetConductor(9,value);
                if(index==1)show.SetConductor(11,value);
                if(index==2)show.SetSpectrum(21,value);
                if(index==3)show.SetBloom(value);
                nextPoll=0;
            };
            var exact=Field(slot,"Playback encoder "+index,64,37,51,34,"",false);
            exact.characterLimit=3;exact.contentType=InputField.ContentType.IntegerNumber;
            exact.textComponent.alignment=TextAnchor.MiddleCenter;
            exact.onEndEdit.AddListener(v=>{if(!exact.wasCanceled && int.TryParse(v,out int n))dial.change(Mathf.Clamp(n,0,100));Refresh();});
            refresh.Add(()=>{
                if(page!=PlaybackDesk)return;
                int value=dial.read();dial.Sample(value);Sync(exact,value.ToString());
            });
        }
    }
}

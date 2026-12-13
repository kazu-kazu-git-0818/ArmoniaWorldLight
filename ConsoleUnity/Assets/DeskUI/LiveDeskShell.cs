using System;
using UnityEngine;
using UnityEngine.UI;
using PrismLive.Control;

public sealed partial class LiveDeskUI
{
    const int PlaybackDesk=17;
    static readonly Color GoGreen=Hex(0xBBF36B),Steel=Hex(0x1B2533),Gutter=Hex(0x101620);
    static readonly int[] DirectGels={0x8CB1FF,0x53CDE1,0xB998EE,0xE09755,0xFF7393,0xF1D381,0x73D6AB,0xAC9CFF};
    Font digits;
    int keyBank;

    Text Readout(Transform parent,string title,float x,float y,float w,float h,int size,Color tint,TextAnchor anchor=TextAnchor.MiddleLeft)
    {
        var field=Label(parent,title,x,y,w,h,size,tint,true,anchor);
        field.font=digits;
        field.fontStyle=FontStyle.Bold;
        return field;
    }

    static void FitCaption(Text label,int small=11)
    {
        label.resizeTextMaxSize=label.fontSize;
        label.resizeTextMinSize=small;
        label.resizeTextForBestFit=true;
    }

    void CreateConsoleHeader()
    {
        digits=Font.CreateDynamicFontFromOSFont(new[]{"Consolas","Cascadia Mono","Segoe UI"},16);
        if(!digits)digits=bold;
        var panel=Box(root,"Console status",-160,0,1600,66,Gutter).rectTransform;
        var mark=Rect(panel,"Armonia",14,10,43,44).gameObject.AddComponent<PrismFanGlyph>();
        mark.color=Mint;mark.kind=4;mark.raycastTarget=false;
        Label(panel,"ArmoniaWorldLight",64,6,230,51,20,Ink,true);
        Choice(panel,"本番卓",289,12,92,40,()=>page==PlaybackDesk,()=>GoPage(PlaybackDesk),15).name="Top playback";
        Choice(panel,"ライブ卓",385,12,94,40,()=>page==MainDesk,()=>GoPage(MainDesk),15);
        Choice(panel,"PRO",483,12,76,40,()=>page==ProgrammerDesk,()=>GoPage(ProgrammerDesk),15);
        Choice(panel,"MIDI",563,12,74,40,()=>page==5,()=>GoPage(5),15);
        Box(panel,"Cue separator",655,10,1,44,Edge);
        Readout(panel,"ON STAGE",676,5,204,22,14,Mint);
        currentLook=Label(panel,"",676,23,215,34,19,Ink,true);
        FitCaption(currentLook);
        Readout(panel,"NEXT",908,5,164,22,14,Amber);
        var next=Label(panel,"",908,23,196,34,17,Ink,true);
        FitCaption(next);
        refresh.Add(()=>{
            int index=cueState.Pending;
            if(cueState.Stack>=0)next.text=StackName(cueState.Stack);
            else if(index>=0)next.text=index>=12?StageLookLibrary.Titles[StagedBank][StagedPart]:Show.Pads[index];
            else next.text=page==PlaybackDesk?StackTitle(stackSelection):"待機なし";
        });
        Box(panel,"Status separator",1114,10,1,44,Edge);
        liveLamp=Box(panel,"Output light",1133,29,8,8,Quiet);
        liveLabel=Label(panel,"",1150,11,93,42,15,Quiet,true);
        var blackout=ButtonAt(panel,"暗転",1246,11,165,42,()=>Set(27,show.Get(27)==0?1:0),15);
        blackoutFace=blackout.image;blackoutText=blackout.GetComponentInChildren<Text>();
        Box(blackout.transform,"Blackout edge",0,0,3,42,Alert);
        var output=ButtonAt(panel,"配信開始",1421,11,163,42,ToggleOutput,15);
        outputFace=output.image;outputText=output.GetComponentInChildren<Text>();
        Box(panel,"Header seam",0,65,1600,1,Edge);
    }

    void WorkspaceRail()
    {
        var rail=Box(root,"Workspaces",-160,66,160,746,Gutter).rectTransform;
        Box(rail,"Edge",159,0,1,746,Edge);
        RailGroup(rail,"OPERATE",6);
        RailKey(rail,PlaybackDesk,"本番卓",33);
        RailKey(rail,ProgrammerDesk,"灯体卓・FX",70);
        RailKey(rail,MainDesk,"ライブ卓",107);
        RailKey(rail,0,"場面・キュー",144);
        RailKey(rail,8,"進行表",181);
        RailGroup(rail,"FIXTURES",221);
        RailKey(rail,11,"光量ミキサー",247);
        RailKey(rail,12,"曲の配色",283);
        RailKey(rail,1,"ムービング",319);
        RailKey(rail,4,"演者スポット",355);
        RailKey(rail,13,"レーザー開閉",391);
        RailKey(rail,2,"レーザー形状",427);
        RailKey(rail,14,"床のゴボ",463);
        RailKey(rail,7,"アリーナ灯",499);
        RailKey(rail,6,"バー・特効",535);
        RailGroup(rail,"SETUP",574);
        RailKey(rail,10,"反応調整",600);
        RailKey(rail,9,"プリセット",636);
        RailKey(rail,5,"MIDI割当",672);
        RailKey(rail,3,"映像配信",708);
    }

    void RailGroup(RectTransform rail,string title,float y)
    {
        Readout(rail,title,16,y,100,23,14,Quiet);
        Box(rail,"Group",106,y+11,36,1,Edge);
    }
    void RailKey(RectTransform rail,int index,string title,float y)
    {
        var b=ButtonAt(rail,"",7,y,145,33,()=>GoPage(index));
        b.name="Workspace "+index;
        var text=Label(b.transform,title,15,0,127,33,16,Ink,true);
        var edge=Box(b.transform,"Selection",0,2,3,29,Mint);
        refresh.Add(()=>{
            bool selected=page==index;
            b.image.color=selected?Selected:Gutter;
            edge.enabled=selected;
            text.color=selected?Mint:Ink;
        });
    }

    void BuildDirectKeys()
    {
        var strip=Box(root,"Direct playbacks",-160,812,1600,88,Gutter).rectTransform;
        Box(strip,"Rim",0,0,1600,1,Edge);
        Readout(strip,"EXECUTORS",14,7,139,27,15,Quiet);
        string[] names={"F","A","B"};
        for(int i=0;i<3;i++){
            int bank=i;
            Choice(strip,names[i],10+i*47,40,43,35,()=>keyBank==bank,()=>{
                keyBank=bank;
                if(bank>0)ChooseExecBank(bank-1);
                Refresh();
            },16).name="Direct bank "+i;
        }
        for(int i=0;i<8;i++){
            int key=i;
            var b=ButtonAt(strip,"",173+i*164,10,157,67,()=>PlayDirect(key));
            b.name="Direct key "+i;
            var accent=Box(b.transform,"Key gel",0,0,157,3,Quiet);
            var id=Readout(b.transform,"",10,7,48,22,16,Quiet);
            var state=Readout(b.transform,"",58,7,90,22,13,Mint,TextAnchor.MiddleRight);
            var caption=Label(b.transform,"",10,27,138,34,16,Ink,true);
            FitCaption(caption);
            refresh.Add(()=>{
                int slot=(keyBank-1)*8+key;
                bool direct=keyBank==0;
                int command=direct?0:executorMap.actions[slot];
                bool empty=!direct && (command==0 || (command<=8 && programShelf.Slots[command-1]==null));
                bool playing=direct?cueState.Current==key && cueState.Stage<0 && focusId<0 && !ActiveProgramSlot():
                    command>0 && command<=8 && lastProgramSlot==command-1 && ActiveProgramSlot();
                bool pending=direct && cueState.Pending==key;
                id.text=direct?"F"+(key+1):ExecutorProfile.Id(slot);
                state.text=pending?"NEXT":playing?"LIVE":empty?"EMPTY":"";
                state.color=pending?Amber:playing?GoGreen:Quiet;
                caption.text=direct?Show.Pads[key]:KeyTitle(slot);
                caption.color=empty?Quiet:Ink;
                accent.color=empty?Edge:direct?Hex(DirectGels[key]):Mint;
                b.image.color=playing?Selected:pending?Standby:Steel;
                b.interactable=!ExecutorConfiguring && !empty;
            });
        }
        var edit=ButtonAt(strip,"キー割当",1486,10,99,67,()=>{
            ChangeDeskSurface(2);GoPage(ProgrammerDesk);
            if(keyBank>0)ChooseExecBank(keyBank-1);
            SetAssignMode(true);
        },15);
        edit.name="Direct edit";
        refresh.Add(()=>edit.interactable=!ExecutorConfiguring);
    }

    void PlayDirect(int index)
    {
        if(ExecutorConfiguring)return;
        if(keyBank==0)Recall(index);
        else TriggerExecutor((keyBank-1)*8+index);
    }

    bool PlaybackKeys()
    {
        if(page!=PlaybackDesk)return false;
        if(Input.GetKeyDown(KeyCode.Space)){FireStack();return true;}
        if(Input.GetKeyDown(KeyCode.UpArrow)){StepStack(-1);return true;}
        if(Input.GetKeyDown(KeyCode.DownArrow)){StepStack(1);return true;}
        for(int i=0;i<8;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))){PlayDirect(i);return true;}
        return false;
    }
}

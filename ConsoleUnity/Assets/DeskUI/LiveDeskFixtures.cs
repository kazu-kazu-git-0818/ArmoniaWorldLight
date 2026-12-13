using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    int[] patchDraft;
    int zoomDraft, fixtureOperation, rangeAnchor=-1;
    bool precisionTab, fineEncoder, liveWrite, liveWriteQueued, zoomEdited, fixtureThru;
    float nextDeskWrite;
    const int FadeEncoder=100, ZoomEncoder=101;
    static readonly int[] EncoderChannels={7,8,9,10,ZoomEncoder,FadeEncoder};
    readonly InputField[] encoderEntries=new InputField[6];
    readonly int[] fixtureRigs=new int[34],fixtureIndices=new int[34];

    void BuildDeskTabs(RectTransform shell)
    {
        Choice(shell,"一括・FX",14,7,99,33,()=>showDeskTab,()=>ChangeDeskSurface(4),15).name="Show desk surface";
        Choice(shell,"変調",117,7,67,33,()=>modulationTab,()=>ChangeDeskSurface(5),15).name="Modulation surface";
        Choice(shell,"個灯",188,7,70,33,()=>sheetTab,()=>ChangeDeskSurface(3),15).name="Fixture sheet surface";
        Choice(shell,"エンコーダー",262,7,125,33,()=>!precisionTab && !executorTab && !sheetTab && !showDeskTab && !modulationTab,()=>ChangeDeskSurface(0),14).name="Fixture surface";
        Choice(shell,"波形・位相",391,7,102,33,()=>precisionTab,()=>ChangeDeskSurface(1),14).name="Precision surface";
        Choice(shell,"実行キー",503,7,96,33,()=>executorTab,()=>ChangeDeskSurface(2),15).name="Executor surface";
        Choice(shell,"BLIND",606,7,100,33,()=>!liveWrite,()=>{LeaveFixtureDesk();Refresh();},15).name="Desk blind";
        var live=ButtonAt(shell,"LIVE",712,7,116,33,ArmDeskLive,15);
        live.name="Desk live";refresh.Add(()=>{live.interactable=!link.MonitorOnly && !ExecutorConfiguring;live.image.color=liveWrite?Standby:Pad;});
    }

    void BuildFixtureDesk(RectTransform parent)
    {
        var p=Rect(parent,"灯体とエンコーダー",0,0,841,600);
        refresh.Add(()=>p.gameObject.SetActive(!precisionTab && !executorTab && !sheetTab && !showDeskTab && !modulationTab));
        var strip=Box(p,"Fixture palette",21,54,805,256,Board).rectTransform;
        Label(strip,"フィクスチャー",12,3,165,31,17,Ink,true);
        var count=Label(strip,"",410,3,380,31,15,Mint,true,TextAnchor.MiddleRight);
        int[] lengths={8,24,32};
        for(int rig=0;rig<lengths.Length;rig++)
        for(int id=0;id<lengths[rig];id++)
        {
            int fixture=MotionProgram.FixtureNumber(rig,id)-1;
            if(fixture<0)continue;
            fixtureRigs[fixture]=rig;fixtureIndices[fixture]=id;
        }
        refresh.Add(()=>{
            if(page!=ProgrammerDesk || precisionTab || executorTab)return;
            int effective=0;
            for(int n=0;n<34;n++)if(FixtureActive(n))effective++;
            count.text=(patchDraft[5]==0?"全パッチ":"番号選択")+"　·　グループ "+ProgramGroups[programDraft[1]]+"　　"+effective+" / 34 灯";
        });
        string[] banks={"A　舞台","B　アリーナ","C　後方"};
        int[] offsets={0,6,18,34};
        for(int bank=0;bank<3;bank++)
        {
            int start=offsets[bank],end=offsets[bank+1];
            int y=42+bank*42;
            var b=ButtonAt(strip,banks[bank],8,y,100,36,()=>ChooseFixtureRange(start,end-1),13);b.name="Fixture bank "+bank;
            for(int n=start;n<end;n++)
            {
                int number=n;
                var key=ButtonAt(strip,(n+1).ToString("00"),116+(n-start)*42,y,39,36,()=>FixtureKey(number),15);
                key.name="Fixture ID "+(n+1);
                var marker=Box(key.transform,"ID state",3,30,33,2,Mint);
                refresh.Add(()=>{
                    if(page!=ProgrammerDesk || precisionTab || executorTab)return;
                    bool masked=patchDraft[5]==0 || (patchDraft[number/8]&(1<<(number%8)))!=0;
                    bool active=masked && FixtureActive(number);
                    key.image.color=active?Selected:Pad;
                    marker.enabled=masked;marker.color=active?Mint:Quiet;
                });
            }
        }
        string[] operations={"単独","＋ ADD","− REMOVE"};
        for(int i=0;i<3;i++){int mode=i;Choice(strip,operations[i],8+i*97,177,91,31,()=>fixtureOperation==mode,()=>{fixtureOperation=mode;fixtureThru=false;Refresh();},13).name="Fixture operation "+i;}
        var thru=Choice(strip,"THRU",303,177,93,31,()=>fixtureThru,()=>{fixtureThru=!fixtureThru;Refresh();},14);
        thru.name="Fixture thru";refresh.Add(()=>thru.interactable=rangeAnchor>=0);
        ButtonAt(strip,"ALL",404,177,74,31,()=>SelectAllFixtures(true),14).name="Fixture all";
        ButtonAt(strip,"CLEAR",484,177,86,31,()=>SelectAllFixtures(false),14).name="Fixture clear";
        ButtonAt(strip,"グループへ",576,177,103,31,BypassFixtures,13).name="Fixture bypass";
        ButtonAt(strip,"LOCATE",685,177,104,31,LocateFixtures,14).name="Fixture locate";
        var guide=Label(strip,"",8,213,788,32,14,Quiet);
        refresh.Add(()=>{if(page==ProgrammerDesk && !precisionTab)guide.text=fixtureThru?"終点を選択　"+(rangeAnchor+1).ToString("00")+"  THRU  …":"BANKで列を選択　／　始点 → THRU → 終点で範囲指定";});
        Label(p,"エンコーダー",23,318,189,34,19,Ink,true);
        Label(p,"上下ドラッグ・ホイールで調整",211,319,354,33,14,Quiet);
        Choice(p,"粗調整",612,319,103,30,()=>!fineEncoder,()=>{fineEncoder=false;Refresh();},14).name="Encoder coarse";
        Choice(p,"微調整",721,319,104,30,()=>fineEncoder,()=>{fineEncoder=true;Refresh();},14).name="Encoder fine";
        string[] labels={"PAN","TILT","PAN 振幅","TILT 振幅","ZOOM","FADE"};
        string[] descriptions={"照準角度","照準角度","左右の振れ","上下の振れ","全プロファイル","キュー切替時間"};
        for(int i=0;i<EncoderChannels.Length;i++)FixtureEncoder(p,EncoderChannels[i],labels[i],descriptions[i],21+i*135);
        Label(p,"演出の下書き",22,552,121,36,14,Quiet,true);
        for(int i=0;i<RecipeNames.Length;i++){
            int recipe=i;ButtonAt(p,RecipeNames[i],147+i*171,553,164,34,()=>StageProgramRecipe(recipe),14).name="Fixture recipe "+i;
        }
    }
    bool FixtureActive(int n){return MotionProgram.LaneForPatch(programDraft,fixtureRigs[n],fixtureIndices[n],patchDraft)>=0;}
    void FixtureKey(int number)
    {
        int start=fixtureThru && rangeAnchor>=0?rangeAnchor:number;
        ChooseFixtureRange(start,number);
    }
    void ChooseFixtureRange(int start,int end)
    {
        if(fixtureOperation==0 || (patchDraft[5]==0 && fixtureOperation==1))for(int i=0;i<5;i++)patchDraft[i]=0;
        if(patchDraft[5]==0 && fixtureOperation==2)for(int i=0;i<5;i++)patchDraft[i]=i==4?3:255;
        patchDraft[5]=1;
        for(int n=Math.Min(start,end);n<=Math.Max(start,end);n++){
            int bit=1<<(n%8);
            if(fixtureOperation==2)patchDraft[n/8]&=~bit;else patchDraft[n/8]|=bit;
        }
        rangeAnchor=end;sheetId=end;fixtureThru=false;MarkSelectionEdit();
    }
    void SelectAllFixtures(bool all)
    {
        for(int i=0;i<5;i++)patchDraft[i]=all?(i==4?3:255):0;
        patchDraft[5]=1;
        if(all)programDraft[1]=0;
        rangeAnchor=-1;fixtureThru=false;MarkSelectionEdit();
    }
    void BypassFixtures(){patchDraft[5]=0;rangeAnchor=-1;fixtureThru=false;MarkSelectionEdit();}
    void LocateFixtures()
    {
        programDraft[0]=100;programDraft[5]=programDraft[6]=0;programDraft[7]=programDraft[8]=90;
        MarkDeskEdit();programFeedback="選択灯を基準照準に固定";
    }
    int EncoderValue(int channel){return channel==ZoomEncoder?zoomDraft:channel==FadeEncoder?patchDraft[6]:programDraft[channel];}
    void SetEncoder(int channel,int value)
    {
        if(value==EncoderValue(channel))return;
        if(channel==ZoomEncoder){zoomDraft=value;zoomEdited=true;}
        else if(channel==FadeEncoder)patchDraft[6]=value;
        else programDraft[channel]=value;
        // Keep the encoder's numeric editor coherent even before the next UI tick. A delayed end-edit must not restore the old number.
        var entry=encoderEntries[Array.IndexOf(EncoderChannels,channel)];
        if(entry)entry.SetTextWithoutNotify(EncoderDisplay(channel,value));
        MarkDeskEdit(true,channel==ZoomEncoder);
    }
    static string EncoderDisplay(int channel,int raw)
    {
        if(channel==FadeEncoder)return (raw*.1f).ToString("0.0",CultureInfo.InvariantCulture);
        if(channel==ZoomEncoder)return raw.ToString();
        return ProgramDisplay(channel,raw);
    }

    void FixtureEncoder(RectTransform p,int channel,string title,string description,float x)
    {
        var card=Box(p,"Encoder module "+channel,x,357,130,181,Board).rectTransform;
        Color tint=channel==FadeEncoder?Amber:channel==8 || channel==10?FamilyInk[2]:Mint;
        Label(card,title,8,4,114,24,16,tint,true,TextAnchor.MiddleCenter);
        Label(card,description,2,27,126,20,12,Quiet,false,TextAnchor.MiddleCenter);
        var wheel=Rect(card,"Wheel "+channel,15,47,100,83).gameObject.AddComponent<CueLabEncoder>();
        wheel.color=tint;wheel.low=0;wheel.high=channel==7||channel==8?180:channel==9||channel==10?90:100;
        wheel.read=()=>EncoderValue(channel);wheel.step=()=>fineEncoder?1:5;wheel.change=v=>SetEncoder(channel,v);
        var entry=Field(card,"Encoder value "+channel,10,135,81,34,"",false);
        encoderEntries[Array.IndexOf(EncoderChannels,channel)]=entry;
        entry.textComponent.alignment=TextAnchor.MiddleCenter;entry.contentType=InputField.ContentType.DecimalNumber;entry.characterLimit=6;
        entry.onEndEdit.AddListener(s=>{
            float v;
            if(float.TryParse(s.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out v) && !float.IsNaN(v) && !float.IsInfinity(v)){
                int raw=channel==FadeEncoder?Mathf.RoundToInt(Mathf.Clamp(v,0,10)*10):channel==ZoomEncoder?Mathf.RoundToInt(Mathf.Clamp(v,0,100)):ProgramRaw(channel,v);
                SetEncoder(channel,Mathf.Clamp(raw,0,wheel.high));
            }
            entry.SetTextWithoutNotify(EncoderDisplay(channel,EncoderValue(channel)));
        });
        Label(card,channel==FadeEncoder?"秒":channel==ZoomEncoder?"%":"°",96,134,25,34,14,Quiet,true);
        refresh.Add(()=>{if(page!=ProgrammerDesk || precisionTab || executorTab)return;int raw=EncoderValue(channel);wheel.Sample(raw);Sync(entry,EncoderDisplay(channel,raw));});
    }

    void ApplyEncoderMidi(int action,int value)
    {
        int channel=EncoderChannels[action-89],maximum=action<=90?180:action<=92?90:100;
        SetEncoder(channel,Mathf.RoundToInt(value*maximum/127f));
    }

    void MarkDeskEdit(bool deferDisplay=false,bool zoomOnly=false)
    {
        if(!zoomOnly)programEdited=true;
        selectOverwrite=false;programFeedback="";
        if(liveWrite && !link.MonitorOnly)liveWriteQueued=true;
        if(deferDisplay)nextPoll=0f;else Refresh();
    }
    void ArmDeskLive()
    {
        if(link.MonitorOnly)return;
        liveWrite=true;liveWriteQueued=programEdited || zoomEdited || rowsEdited || noiseDraft!=null;
        TickDeskWrite();Refresh();
    }
    void DisarmLiveWrite(){liveWrite=false;liveWriteQueued=false;}
    void LeaveFixtureDesk(){if(liveWriteQueued && !link.MonitorOnly)FlushDeskLive();DisarmLiveWrite();}
    void TickDeskWrite()
    {
        if(!liveWrite)return;
        if(link.MonitorOnly || page!=ProgrammerDesk){DisarmLiveWrite();return;}
        if(liveWriteQueued && Time.unscaledTime>=nextDeskWrite)FlushDeskLive();
    }
    void FlushDeskLive()
    {
        if(programEdited || rowsEdited){StopProgramFollow();lastProgramSlot=-1;}
        WriteDeskOutput();
        nextDeskWrite=Time.unscaledTime+.05f;
        programEdited=false;
    }
    void WriteDeskOutput()
    {
        lock(show.Gate){
            bool effectOnly=noiseDraft!=null && !rowsEdited && !programEdited;
            CommitNoiseDraft();
            if(rowsEdited || sheetTab){
                if(programEdited)show.ApplyMotionCue(programDraft,patchDraft,rowDraft,ensembleDraft);
                else show.ApplyFixtureRows(rowDraft,patchDraft[6],ensembleDraft);
                rowsEdited=false;sheetFadeEdited=false;
            }
            else if(!effectOnly && (programEdited || !zoomEdited))show.ApplyMotionCue(programDraft,patchDraft);
            if(programEdited || !sheetTab && !rowsEdited && !zoomEdited)selectedPatchEdited=false;
            if(zoomEdited)show.SetConductor(9,zoomDraft);
        }
        zoomEdited=false;liveWriteQueued=false;
    }
    bool PatchMatchesLive(int[] patch)
    {
        var actual=show.PatchCopy();
        for(int i=0;i<actual.Length;i++)if(actual[i]!=patch[i])return false;
        return true;
    }
}
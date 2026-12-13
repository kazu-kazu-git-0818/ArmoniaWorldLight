using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    const int ProgrammerDesk = 16;
    static readonly string[] ProgramGroups = {"全灯","左","右","奇数","偶数","内側","外側"};
    static readonly string[] ProgramOrders = {"左 → 右","右 → 左","中央 → 外","外 → 中央"};
    static readonly string[] ProgramWaves = {"固定","正弦","三角","イーズ","鋸歯","逆鋸歯"};
    static readonly float[] ProgramPeriods = {.5f,1,2,4,8,16,32,64};
    static readonly string[] RecipeNames = {"歌・床なぞり","サビ・旋回","対称ファン","交差する8の字"};
    static readonly int[][] MotionRecipes = {
        new[]{100,0,0,2,1,1,3,90,78,21,5,6,6,0,64,45},
        new[]{100,0,2,1,2,1,1,90,94,56,29,3,3,0,64,180},
        new[]{95,0,3,2,2,1,0,90,88,42,0,5,5,0,0,160},
        new[]{90,0,0,1,1,1,1,90,92,43,24,5,4,0,0,115}
    };
    int[] programDraft;
    bool programEdited;
    int selectedProgramSlot, lastProgramSlot=-1;
    MotionCueShelf programShelf;
    InputField programCueName;
    string programFeedback="";
    bool selectOverwrite, followArmed;
    int draftDwell;
    double followRemaining, followLastBeat;
    static readonly int[] DwellOptions={0,1,2,4,8,16,32};
    internal string MotionCueDirectory { get; private set; }

    void ProgrammerPage()
    {
        string inherited=Path.Combine(Application.persistentDataPath,"FixtureCue","MotionCues");
        MotionCueDirectory=Path.Combine(Application.persistentDataPath,link.Rehearsal?"EncoreRehearsal":"EncoreDesk","MotionCues");
        string[] args=Environment.GetCommandLineArgs();
        int test=Array.IndexOf(args,"-programmer-desk-check");
        if(test>=0 && test+2<args.Length)MotionCueDirectory=Path.Combine(args[test+2],"MotionCues");
        programShelf=link.Rehearsal
            ? new MotionCueShelf(MotionCueDirectory,Path.Combine(Application.streamingAssetsPath,"EncoreDemo"))
            : new MotionCueShelf(MotionCueDirectory,test>=0?null:Path.Combine(Application.persistentDataPath,"EnsembleCue","MotionCues"),test>=0?null:inherited,test>=0?null:Path.Combine(Application.persistentDataPath,"CueLab","MotionCues"));
        for(int f=0;f<7;f++){
            activeNoise[12+3*f]=25;
            activeNoise[13+3*f]=3;
        }
        ReadLiveProgram();
        var panel=Box(root,"ムービング詳細",0,68,1440,694,Ground);
        panel.raycastTarget=true;
        var p=pages[ProgrammerDesk]=panel.rectTransform;
        var shell=p;
        BuildDeskTabs(shell);
        p=Rect(shell,"精密エディター",0,0,841,622);
        var precision=p;refresh.Add(()=>precision.gameObject.SetActive(precisionTab));
        var state=Label(shell,"",21,605,805,27,14,Amber,true);
        refresh.Add(()=>{
            if(page!=ProgrammerDesk)return;
            if(!programEdited) SyncLiveProgram();
            if(!rowsEdited)SyncFixtureRows();
            int weight=show.Program(0);
            bool changed=noiseDraft!=null || programEdited || zoomEdited || rowsEdited && (!show.MatchesFixtureRows(rowDraft) || !show.MatchesEnsemble(ensembleDraft) || show.PatchCopy()[6]!=patchDraft[6]) || selectedPatchEdited && !PatchMatchesLive(patchDraft);
            var mode=link.MonitorOnly?"受信モニター":liveWrite?"LIVE　操作を出力":sheetTab?"BLIND　個灯を仕込み":"BLIND　次の動きを編集";
            string liveSummary=weight==0?"本番は通常の動き":"本番の適用量 "+weight+"%";
            if(sheetTab || showDeskTab || modulationTab)liveSummary="本番の個別指定 "+CountIndividualAttributes(show.FixtureRowsCopy(),show.EnsembleCopy())+" 灯";
            state.text=mode+"　·　"+liveSummary+(changed?"　／　未反映":"");
            state.color=changed?Amber:Mint;
        });
        Label(p,"下書きの出発点",22,54,149,32,15,Quiet,true);
        for(int i=0;i<RecipeNames.Length;i++){
            int recipe=i;
            ButtonAt(p,RecipeNames[i],170+i*164,53,157,34,()=>StageProgramRecipe(recipe),14).name="Program recipe "+i;
        }
        Box(p,"Selection line",20,102,807,1,Edge);
        Label(p,"灯体選択",22,115,110,31,17,Mint,true);
        ProgramChoices(p,1,ProgramGroups,136,115,690,34,7);
        Label(p,"位相の順序",22,158,111,31,16,Quiet,true);
        ProgramChoices(p,2,ProgramOrders,136,156,690,34,4);
        ProgramNumber(p,3,"ブロック",21,201,239,1,8,"灯");
        ProgramNumber(p,4,"ウイング",273,201,242,1,4,"分割");
        ProgramNumber(p,15,"位相の広がり",530,201,296,0,255,"°");
        ProgramAxis(p,0,21);
        ProgramAxis(p,1,428);
        Box(p,"Program weight rule",20,561,807,1,Edge);
        ProgramNumber(p,0,"動きの適用量",20,577,340,0,100,"%");
        Label(p,"0%で既存演出、100%で詳細の軌道",377,578,449,34,15,Quiet);
        p=shell;
        BuildFixtureDesk(shell);
        BuildFixtureSheet(shell);
        var matrix=Rect(shell,"一括・FX",-154,-88,1000,800);
        matrix.localScale=new Vector3(1f,.90f,1f);
        refresh.Add(()=>matrix.gameObject.SetActive(showDeskTab));
        BuildMultiPatch(matrix);
        BuildNoiseFX(matrix);
        var modulation=Rect(shell,"ノイズ変調",0,0,841,600);
        refresh.Add(()=>modulation.gameObject.SetActive(modulationTab));
        BuildModulation(modulation);
        ButtonAt(p,"出力値を読込",21,633,178,39,()=>{ReadLiveProgram();programFeedback="出力値を下書きに読込";Refresh();},15).name="Read live program";
        ButtonAt(p,"解除",207,633,118,39,ReleaseProgram,15).name="Release motion";
        var apply=ButtonAt(p,"TAKE　下書きを反映",335,633,226,39,ApplyDraftProgram,17);
        apply.name="Apply motion";apply.image.color=Selected;
        ButtonAt(p,"ライブ卓へ戻る",635,633,190,39,()=>GoPage(MainDesk),15).name="Program to main";
        Box(p,"Program divider",845,10,1,666,Edge);
        ProgramMonitorAndShelf(p);
        BuildExecutorRack(shell);
        if(!string.IsNullOrEmpty(programShelf.ReadError))programFeedback=programShelf.ReadError;
    }

    void ProgramAxis(RectTransform p,int axis,float x)
    {
        var card=Box(p,axis==0?"Pan editor":"Tilt editor",x,251,399,297,Board).rectTransform;
        Color tint=axis==0?Mint:FamilyInk[2];
        Box(card,"Axis edge",0,13,3,25,tint);
        Label(card,axis==0?"PAN　左右":"TILT　上下",13,4,224,43,21,tint,true);
        var curve=Rect(card,"Draft axis curve",160,8,71,30).gameObject.AddComponent<MotionAxisCurve>();
        curve.color=tint;curve.raycastTarget=false;
        refresh.Add(()=>{if(page==ProgrammerDesk)curve.Display(programDraft[5+axis],programDraft[13+axis],(float)(show.Beat%ProgramPeriods[programDraft[11+axis]])/ProgramPeriods[programDraft[11+axis]]);});
        var sec=Label(card,"",242,6,144,36,14,Quiet,false,TextAnchor.MiddleRight);
        refresh.Add(()=>{if(page==ProgrammerDesk)sec.text=(60f*ProgramPeriods[programDraft[11+axis]]/show.Get(6)).ToString("0.##",CultureInfo.InvariantCulture)+" 秒 / 周";});
        ProgramChoices(card,5+axis,ProgramWaves,12,48,375,27,3);
        ProgramNumber(card,7+axis,"照準オフセット",12,115,375,0,180,"°");
        ProgramNumber(card,9+axis,"振幅 ±",12,158,375,0,90,"°");
        ProgramNumber(card,11+axis,"周期",12,201,375,0,7,"拍");
        ProgramNumber(card,13+axis,"開始位相",12,244,375,0,255,"°");
    }

    void ProgramChoices(RectTransform p,int channel,string[] labels,float x,float y,float width,float height,int columns)
    {
        float w=(width-5*(columns-1))/columns;
        for(int i=0;i<labels.Length;i++)
        {
            int value=i;
            var b=Choice(p,labels[i],x+i%columns*(w+5),y+i/columns*(height+4),w,height,()=>programDraft[channel]==value,()=>EditProgram(channel,value),14);
            b.name="Program choice "+channel+" "+value;
        }
    }

    void ProgramNumber(RectTransform p,int channel,string label,float x,float y,float width,int low,int high,string unit)
    {
        var row=Rect(p,"Parameter "+channel,x,y,width,35);
        float number=width<270?52f:74f;
        float at=width-number-91f;
        Label(row,label,0,0,at-4,34,15,Ink,true);
        ButtonAt(row,"−",at,1,28,32,()=>EditProgram(channel,Mathf.Max(low,programDraft[channel]-1)),17).name="Program less "+channel;
        var input=Field(row,"Program value "+channel,at+32,1,number,32,"",false);
        input.contentType=InputField.ContentType.DecimalNumber;input.characterLimit=7;
        input.textComponent.alignment=TextAnchor.MiddleCenter;
        input.onEndEdit.AddListener(text=>{
            float v;
            if(float.TryParse(text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&!float.IsNaN(v)&&!float.IsInfinity(v))
                EditProgram(channel,Mathf.Clamp(ProgramRaw(channel,v),low,high));
            input.SetTextWithoutNotify(ProgramDisplay(channel,programDraft[channel]));
        });
        ButtonAt(row,"＋",at+number+36,1,28,32,()=>EditProgram(channel,Mathf.Min(high,programDraft[channel]+1)),17).name="Program more "+channel;
        Label(row,unit,at+number+68,0,33,34,12,Quiet,true);
        refresh.Add(()=>{if(page==ProgrammerDesk)Sync(input,ProgramDisplay(channel,programDraft[channel]));});
    }

    static int ProgramRaw(int channel,float value)
    {
        if(channel==11 || channel==12){
            int best=0;
            for(int i=1;i<ProgramPeriods.Length;i++)if(Mathf.Abs(ProgramPeriods[i]-value)<Mathf.Abs(ProgramPeriods[best]-value))best=i;
            return best;
        }
        if(channel==7 || channel==8)return Mathf.RoundToInt(Mathf.Clamp(value,-90,90))+90;
        if(channel>=13)return Mathf.RoundToInt(Mathf.Clamp(value,0,360)*255f/360f);
        return Mathf.RoundToInt(Mathf.Clamp(value,0,255));
    }

    static string ProgramDisplay(int channel,int raw)
    {
        if(channel==7 || channel==8)return (raw-90).ToString();
        if(channel==11 || channel==12)return ProgramPeriods[raw].ToString("0.#",CultureInfo.InvariantCulture);
        if(channel>=13)return (raw*360f/255f).ToString("0.#",CultureInfo.InvariantCulture);
        return raw.ToString();
    }

    void EditProgram(int channel,int value)
    {
        if(programDraft[channel]==value)return;
        programDraft[channel]=value;
        MarkDeskEdit();
    }

    void StageProgramRecipe(int recipe)
    {
        programDraft=(int[])MotionRecipes[recipe].Clone();
        MarkDeskEdit();
        programFeedback=RecipeNames[recipe]+" を下書きに読込";
        Refresh();
    }

    void ReadLiveProgram()
    {
        noiseDraft=null;
        programDraft=show.ProgramCopy();
        patchDraft=show.PatchCopy();
        rowsEdited=false;sheetFadeEdited=false;selectedPatchEdited=false;SyncFixtureRows();
        zoomDraft=show.GetConductor(9);zoomEdited=false;
        liveWriteQueued=false;
        // RELEASE keeps the last usable programmer position ready for the next take.
        if(programDraft[0]==0)programDraft[0]=100;
        programEdited=false;selectOverwrite=false;
    }

    void SyncLiveProgram()
    {
        if(!selectedPatchEdited){int fade=patchDraft[6];patchDraft=show.PatchCopy();if(sheetFadeEdited)patchDraft[6]=fade;}
        if(!zoomEdited)zoomDraft=show.GetConductor(9);
        for(int i=0;i<programDraft.Length;i++)
        {
            int raw=show.Program(i);
            if((i!=0 || raw>0) && (i!=1 || !selectedPatchEdited))programDraft[i]=raw;
        }
    }

    void ApplyDraftProgram()
    {
        if(programDraft==null)return;
        if(link.MonitorOnly){DisarmLiveWrite();programFeedback="受信中。卓のプレビューへ戻すと操作できます";Refresh();return;}
        if((showDeskTab || modulationTab) && !zoomEdited && !programEdited && !rowsEdited && noiseDraft==null && !selectedPatchEdited){
            programFeedback="変更はありません。灯体かFXを編集してから TAKE します";Refresh();return;
        }
        if(zoomEdited && !programEdited && !rowsEdited){WriteDeskOutput();programFeedback="全プロファイルの軸幅を反映";Refresh();return;}
        StopProgramFollow();
        WriteDeskOutput();
        programEdited=false;selectOverwrite=false;lastProgramSlot=-1;
        programFeedback=showDeskTab || modulationTab?"灯体とFXを反映":sheetTab?"個灯・グループの下書きを反映":programDraft[0]>0?"ムービングの軌道を反映":"既存のムービング演出を再生";
        Refresh();
    }

    void ReleaseProgram()
    {
        if(link.MonitorOnly){DisarmLiveWrite();return;}
        StopProgramFollow();DisarmLiveWrite();
        lock(show.Gate){show.SetProgram(0,0);show.ApplyFixtureRows(new byte[238],show.PatchCopy()[6],NeutralEnsemble());}
        rowsEdited=CountFixtureRows()>0 || !show.MatchesEnsemble(ensembleDraft);sheetFadeEdited=false;selectedPatchEdited=false;
        lastProgramSlot=-1;selectOverwrite=false;
        programFeedback="詳細を解除　下書きは保持";
        Refresh();
    }

    void ProgramMonitorAndShelf(RectTransform p)
    {
        Label(p,"舞台モニター",864,7,185,32,18,Ink,true);
        int[] views={4,1,6};string[] names={"客席後方","正面","床面"};
        for(int i=0;i<views.Length;i++){
            int view=views[i];
            Choice(p,names[i],1126+i*97,7,90,30,()=>angle==view,
                ()=>{angle=view;link.SetView(view);Refresh();},14).name="Program view "+view;
        }
        var screen=Rect(p,"Motion program monitor",864,44,549,309).gameObject.AddComponent<RawImage>();
        screen.raycastTarget=false;
        refresh.Add(()=>{if(page==ProgrammerDesk)screen.texture=link.Program;});
        Label(p,"照明キュー",864,365,187,38,21,Ink,true);
        var slotState=Label(p,"",1054,367,359,34,14,Mint,true,TextAnchor.MiddleRight);
        refresh.Add(()=>{
            if(page!=ProgrammerDesk)return;
            bool matching=ActiveProgramSlot();
            slotState.text="選択 "+(selectedProgramSlot+1).ToString("00")+(matching?"　／　再生 "+(lastProgramSlot+1).ToString("00"):"");
        });
        for(int i=0;i<MotionCueShelf.Capacity;i++){
            int slot=i;
            var b=ButtonAt(p,"",864+i%4*139,407+i/4*43,133,38,()=>SelectProgramSlot(slot));
            b.name="Program slot "+i;
            var number=Label(b.transform,(i+1).ToString("00"),5,0,24,38,12,Quiet,true);
            var label=Label(b.transform,"",32,0,96,38,14,Ink,true);
            label.horizontalOverflow=HorizontalWrapMode.Wrap;label.resizeTextForBestFit=true;label.resizeTextMinSize=9;label.resizeTextMaxSize=14;
            refresh.Add(()=>{
                if(page!=ProgrammerDesk)return;
                var cue=programShelf.Slots[slot];
                label.text=cue==null?"空き":cue.label;label.color=cue==null?Quiet:Ink;
                b.image.color=slot==selectedProgramSlot?Selected:Pad;
                number.color=slot==lastProgramSlot && ActiveProgramSlot()?Amber:Quiet;
            });
        }
        Label(p,"キュー名",864,503,75,33,14,Quiet,true);
        programCueName=Field(p,"Motion cue name",942,503,235,35,"名前を入力",false);
        programCueName.characterLimit=24;
        var store=ButtonAt(p,"下書きを記録",1183,503,230,35,StoreProgramCue,14);store.name="Store motion cue";
        var storeText=store.GetComponentInChildren<Text>();
        refresh.Add(()=>{if(page==ProgrammerDesk){storeText.text=selectOverwrite?"上書きを確定":"下書きを記録";store.image.color=selectOverwrite?Standby:Pad;}});
        var load=ButtonAt(p,"選択を編集",864,553,143,41,LoadProgramCue,15);load.name="Edit motion cue";
        var go=ButtonAt(p,"GO　選択",1014,553,173,41,()=>RecallProgramCue(selectedProgramSlot),16);go.name="Go motion cue";
        var next=ButtonAt(p,"GO NEXT　[Space]",1194,553,219,41,NextProgramCue,17);next.name="Next motion cue";
        refresh.Add(()=>{
            if(page!=ProgrammerDesk)return;
            load.interactable=programShelf.Slots[selectedProgramSlot]!=null;
            go.interactable=load.interactable && !link.MonitorOnly;
            next.interactable=!link.MonitorOnly && Array.Exists(programShelf.Slots,cue=>cue!=null);
            next.image.color=next.interactable?Selected:Pad;
        });
        Label(p,"次まで",864,604,59,32,14,Quiet,true);
        ButtonAt(p,"−",926,604,28,32,()=>NudgeDwell(-1),16).name="Program dwell less";
        var dwell=Label(p,"",956,604,85,32,15,Ink,true,TextAnchor.MiddleCenter);
        ButtonAt(p,"＋",1043,604,28,32,()=>NudgeDwell(1),16).name="Program dwell more";
        var arm=ButtonAt(p,"",1082,604,331,32,ToggleFollow);
        arm.name="Program follow";
        var armText=Label(arm.transform,"",4,0,323,32,14,Ink,true,TextAnchor.MiddleCenter);
        refresh.Add(()=>{
            if(page!=ProgrammerDesk)return;
            dwell.text=draftDwell>0?draftDwell+" 拍":"手動 GO";
            arm.image.color=followArmed?Selected:Pad;
            armText.text=followArmed?(followRemaining>0?"FOLLOW　次まで "+Math.Ceiling(followRemaining)+" 拍":"FOLLOW　待機"):"FOLLOW　オフ";
        });
        var note=Label(p,"",864,644,549,38,14,Quiet);
        refresh.Add(()=>{if(page==ProgrammerDesk)note.text=string.IsNullOrEmpty(programFeedback)?"選んだ記録先に、全灯種の個灯・グループ・FADEを保存します。":programFeedback;});
    }

    bool ActiveProgramSlot()
    {
        if(lastProgramSlot<0)return false;
        var cue=programShelf.Slots[lastProgramSlot];
        if(cue==null)return false;
        if(cue.noise!=null)for(int i=0;i<cue.noise.Length;i++)if(cue.noise[i]!=ReadBaseNoise(i))return false;
        if(!PatchMatchesLive(cue.patch) || !show.MatchesFixtureRows(cue.fixtureRows) || !show.MatchesEnsemble(cue.ensemble))return false;
        for(int i=0;i<cue.program.Length;i++)if(cue.program[i]!=show.Program(i))return false;
        return true;
    }

    void SelectProgramSlot(int slot)
    {
        selectedProgramSlot=slot;selectOverwrite=false;
        var cue=programShelf.Slots[slot];
        programCueName.SetTextWithoutNotify(cue==null?"":cue.label);
        draftDwell=cue==null?0:cue.followBeats;
        programFeedback="";
        Refresh();
    }

    void StoreProgramCue()
    {
        if(programShelf.Slots[selectedProgramSlot]!=null && !selectOverwrite){
            selectOverwrite=true;programFeedback="選択キューに上書きするには、もう一度「上書きを確定」を押します";Refresh();return;
        }
        try{
            programShelf.Store(selectedProgramSlot,programCueName.text,ProgramForFixtureRecord(),draftDwell,patchDraft,rowDraft,ensembleDraft,NoiseSnapshot());
            var cue=programShelf.Slots[selectedProgramSlot];
            programCueName.SetTextWithoutNotify(cue.label);
            programFeedback=cue.label+" を記録";
        }
        catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException){
            programFeedback="保存できません　"+ex.Message;
        }
        selectOverwrite=false;
        Refresh();
    }

    void LoadProgramCue()
    {
        var cue=programShelf.Slots[selectedProgramSlot];
        if(cue==null)return;
        DisarmLiveWrite(); // Edit a stored cue off air, even after a live take.
        programDraft=(int[])cue.program.Clone();patchDraft=(int[])cue.patch.Clone();rowDraft=(byte[])cue.fixtureRows.Clone();ensembleDraft=(byte[])cue.ensemble.Clone();selectedPatchEdited=false;sheetFadeEdited=false;rowsEdited=true;programEdited=true;selectOverwrite=false;
        noiseDraft=cue.noise==null?null:(int[])cue.noise.Clone();
        draftDwell=cue.followBeats;
        programFeedback=cue.label+" を下書きに読込";Refresh();
    }

    void RecallProgramCue(int slot)
    {
        var cue=programShelf.Slots[slot];
        if(cue==null)return;
        if(link.MonitorOnly){DisarmLiveWrite();return;}
        show.CancelStack();
        liveWriteQueued=false;zoomEdited=false;zoomDraft=show.GetConductor(9);
        lock(show.Gate){
            show.ApplyMotionCue(cue.program,cue.patch,cue.fixtureRows,cue.ensemble);
            noiseDraft=cue.noise;
            CommitNoiseDraft();
        }
        rowDraft=(byte[])cue.fixtureRows.Clone();ensembleDraft=(byte[])cue.ensemble.Clone();rowsEdited=false;sheetFadeEdited=false;selectedPatchEdited=false;programDraft=(int[])cue.program.Clone();patchDraft=(int[])cue.patch.Clone();
        programEdited=false;selectOverwrite=false;selectedProgramSlot=lastProgramSlot=slot;
        programCueName.SetTextWithoutNotify(cue.label);
        draftDwell=cue.followBeats;
        followRemaining=followArmed?cue.followBeats:0;
        followLastBeat=show.Beat;
        programFeedback=cue.label+" を再生";Refresh();
    }

    void NudgeDwell(int step)
    {
        int index=Mathf.Clamp(Array.IndexOf(DwellOptions,draftDwell)+step,0,DwellOptions.Length-1);
        draftDwell=DwellOptions[index];selectOverwrite=false;
        programFeedback="次までの拍数を変更。「下書きを記録」でキューに保存";Refresh();
    }

    void ToggleFollow()
    {
        followArmed=!followArmed;
        followRemaining=followArmed && ActiveProgramSlot()?programShelf.Slots[lastProgramSlot].followBeats:0;
        followLastBeat=show.Beat;
        Refresh();
    }

    void StopProgramFollow(){followArmed=false;followRemaining=0;}

    void TickProgramFollow()
    {
        if(!followArmed || lastProgramSlot<0)return;
        if(!ActiveProgramSlot() || link.MonitorOnly){StopProgramFollow();return;}
        if(followRemaining<=0)return;
        double now=show.Beat;
        // Explicit BPM SET can rewind the beat. Resume counting from its new origin.
        followRemaining-=Math.Max(0,now-followLastBeat);
        followLastBeat=now;
        if(followRemaining<=0)NextProgramCue();
    }

    void NextProgramCue()
    {
        int start=ActiveProgramSlot()?lastProgramSlot:selectedProgramSlot-1;
        for(int offset=1;offset<=MotionCueShelf.Capacity;offset++){
            int slot=(start+offset)%MotionCueShelf.Capacity;
            if(programShelf.Slots[slot]!=null){RecallProgramCue(slot);return;}
        }
    }
}
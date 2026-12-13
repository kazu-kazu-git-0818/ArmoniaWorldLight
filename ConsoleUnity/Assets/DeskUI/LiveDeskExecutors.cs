using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    bool executorTab,executorAssign,executorFiles;
    int executorBank,editSlot,proposedAction,executorCategory,executorOptionPage,lastExecuted=-1;
    bool confirmTour;
    static readonly string[] CategoryNames={"卓操作","キュー","灯体","演出","配色","ゴボ","ウォッシュ"};
    static readonly int[] CategoryStart={0,1,101,201,241,301,311};
    static readonly int[] CategoryCounts={7,8,34,30,24,5,6};
    ExecutorProfile executorMap;
    string executorProfilePath,executorFeedback="",overwriteExport="";
    InputField executorName,executorPath;
    static readonly string[] ExecActions={"空き","GO NEXT","HOLD","RESUME","TAKE","RELEASE","LOCATE"};
    bool ExecutorConfiguring {get{return page==ProgrammerDesk && executorTab && (executorAssign || executorFiles);}}

    void ChangeDeskSurface(int surface)
    {
        CloseExecutorEdit();precisionTab=surface==1;executorTab=surface==2;sheetTab=surface==3;showDeskTab=surface==4;modulationTab=surface==5;Refresh();
    }
    void CloseExecutorEdit(){executorAssign=false;executorFiles=false;confirmTour=false;overwriteExport="";}
    string ExecutorFunction(int command)
    {
        if(command>=311)return "ウォッシュ ／ "+washNames[command-311];
        if(command>=301)return "ゴボ ／ "+GoboNames[command-301];
        if(command>=241)return ShowPalettes.Name(command-241);
        if(command>=201)return FocusLooks.Name(command-201);
        if(command>=101)return "灯体 "+(command-100).ToString("00");
        if(command>=1 && command<=8)return "キュー "+command.ToString("00");
        return command==0?"未割当":ExecActions[command-8];
    }
    static int CategoryOf(int code)
    {
        for(int g=CategoryStart.Length-1;g>=1;g--)if(code>=CategoryStart[g] && code<CategoryStart[g]+CategoryCounts[g])return g;
        return 0;
    }
    string ExecSubtitle(int code)
    {
        if(code>=201)return CategoryNames[CategoryOf(code)]+"  "+(code-CategoryStart[CategoryOf(code)]+1).ToString("00");
        if(code>=101)return "個別セレクト";
        if(code>=1 && code<=8)return "動きキュー  "+code.ToString("00");
        return code==0?"空きキー":code==9?"次の動きキュー":code==10?"ムービングを停止":code==11?"ムービングを再開":code==12?"編集値を出力":code==13?"動きを引き渡す":"基準の照準を準備";
    }
    string KeyTitle(int slot)
    {
        string title=executorMap.labels[slot];
        if(!string.IsNullOrEmpty(title))return title;
        int action=executorMap.actions[slot];
        if(action>=1 && action<=8 && programShelf.Slots[action-1]!=null)return programShelf.Slots[action-1].label;
        return ExecutorFunction(action);
    }
    void BuildExecutorRack(RectTransform shell)
    {
        executorProfilePath=Path.Combine(Path.GetDirectoryName(MotionCueDirectory),"Operator","Executors"+ExecutorProfile.Suffix);
        executorMap=ExecutorProfile.Defaults();
        string source=executorProfilePath;
        bool checking=Array.IndexOf(Environment.GetCommandLineArgs(),"-programmer-desk-check")>=0;
        if(!checking && !link.Rehearsal && !File.Exists(source)){
            string inherited=Path.Combine(Application.persistentDataPath,"EnsembleCue","Operator","Executors"+ExecutorProfile.Suffix);
            if(!File.Exists(inherited))inherited=Path.Combine(Application.persistentDataPath,"FixtureCue","Operator","Executors"+ExecutorProfile.Suffix);
            if(!File.Exists(inherited))inherited=Path.Combine(Application.persistentDataPath,"CueLab","Operator","Executors"+ExecutorProfile.Suffix);
            if(File.Exists(inherited))source=inherited;
        }
        if(File.Exists(source))try{executorMap=ExecutorProfile.Read(source);if(source!=executorProfilePath)executorMap.Activate(executorProfilePath);}
        catch(Exception e) when(ExecutorProfile.FileError(e)){executorFeedback="保存した割当を読み込めないため初期割当で起動しました";}
        var rack=Rect(shell,"エグゼキューター",0,49,841,548);
        refresh.Add(()=>rack.gameObject.SetActive(executorTab));
        Label(rack,"エグゼキューター",21,1,219,38,22,Ink,true);
        for(int bank=0;bank<2;bank++){int b=bank;
            Choice(rack,b==0?"BANK A":"BANK B",249+b*94,3,89,34,()=>executorBank==b,()=>ChooseExecBank(b),15).name="Exec bank "+b;
        }
        var mode=Choice(rack,"割当を編集",516,3,139,34,()=>executorAssign,()=>SetAssignMode(!executorAssign),15);
        mode.name="Exec edit";
        var modeText=mode.GetComponentInChildren<Text>();
        refresh.Add(()=>{if(executorTab)modeText.text=executorAssign?"割当を終了":"割当を編集";});
        Choice(rack,"ファイル",661,3,165,34,()=>executorFiles,()=>SetExecFiles(!executorFiles),15).name="Exec files";
        var pads=Rect(rack,"Playback keys",20,50,810,172);
        var accents=new[]{Mint,FamilyInk[2],FamilyInk[0]};
        for(int n=0;n<8;n++){
            int number=n;
            var key=ButtonAt(pads,"",n%4*203,n/4*86,196,79,()=>TriggerExecutor(executorBank*8+number));
            key.name="Exec pad "+(n+1);
            var strip=Box(key.transform,"Function strip",0,7,3,64,Quiet);
            var id=Label(key.transform,"",10,3,41,20,13,Mint,true);
            var state=Label(key.transform,"",50,3,136,20,11,Quiet,true,TextAnchor.MiddleRight);
            var title=Label(key.transform,"",10,24,176,30,18,Ink,true);
            title.resizeTextForBestFit=true;title.resizeTextMinSize=11;title.resizeTextMaxSize=18;
            var action=Label(key.transform,"",10,56,177,18,12,Quiet);
            refresh.Add(()=>{
                if(page!=ProgrammerDesk || !executorTab)return;
                int slot=executorBank*8+number,code=executorMap.actions[slot];
                bool empty=code==0 || (code>=1 && code<=8 && programShelf.Slots[code-1]==null);
                Color accent=code>=201?Amber:code>=101?accents[2]:code>=9?accents[1]:accents[0];
                id.text=ExecutorProfile.Id(slot);strip.color=empty?Edge:accent;id.color=empty?Quiet:accent;
                title.text=KeyTitle(slot);action.text=string.IsNullOrEmpty(executorMap.labels[slot])?ExecSubtitle(code):ExecutorFunction(code);
                state.text=executorAssign && editSlot==slot?"割当先":code>=1 && code<=8 && empty?"未記録":slot==lastExecuted?"最終実行":"";
                key.image.color=executorAssign && editSlot==slot?Standby:slot==lastExecuted && !empty?Selected:Pad;
                key.interactable=!executorFiles;
            });
        }
        var edit=Rect(rack,"割当編集",20,236,805,277);
        refresh.Add(()=>edit.gameObject.SetActive(executorAssign && !executorFiles));
        BuildExecEditor(edit);
        var performance=Rect(rack,"実行パネル",20,236,805,277);
        refresh.Add(()=>performance.gameObject.SetActive(!executorAssign && !executorFiles));
        Label(performance,"別バンクの割当",1,0,242,34,18,Ink,true);
        var switchBank=ButtonAt(performance,"バンクを切替",623,0,182,31,()=>ChooseExecBank(1-executorBank),14);
        switchBank.name="Exec swap";
        for(int n=0;n<8;n++){
            int index=n;
            var tile=Box(performance,"Bank listing "+n,n%4*203,49+n/4*54,196,47,Board).rectTransform;
            var id=Label(tile,"",8,4,31,36,13,Quiet,true);
            var title=Label(tile,"",39,4,150,36,14,Ink,true);
            title.resizeTextForBestFit=true;title.resizeTextMinSize=10;title.resizeTextMaxSize=14;
            refresh.Add(()=>{if(!executorTab || executorAssign || executorFiles)return;int s=(1-executorBank)*8+index;id.text=ExecutorProfile.Id(s);title.text=KeyTitle(s);});
        }
        var loadExample=ButtonAt(performance,"本番パッド例を読み込む",498,179,307,43,LoadTourLayout,15);
        loadExample.name="Exec example";var loadText=loadExample.GetComponentInChildren<Text>();
        refresh.Add(()=>{if(executorTab)loadText.text=confirmTour?"現在の割当を置換する":"本番パッド例を読み込む";});
        Label(performance,"数字キー 1–8　現在のバンクを実行",1,174,440,32,15,Quiet);
        Label(performance,"HOLD・RESUME はムービングの停止・再開",1,210,804,29,14,Quiet);
        var files=Rect(rack,"可搬ファイル",20,236,805,277);
        refresh.Add(()=>files.gameObject.SetActive(executorFiles));BuildExecFiles(files);
        var message=Label(rack,"",21,511,804,37,15,Quiet);
        refresh.Add(()=>{if(executorTab)message.text=executorFeedback;});
        var lockBox=Box(shell,"Executor playback interlock",864,548,549,94,Board);
        lockBox.raycastTarget=true;
        Label(lockBox.transform,"キー設定中　再生操作はロックされています",9,12,527,59,17,Quiet,true,TextAnchor.MiddleCenter);
        var takeLock=Box(shell,"Executor take interlock",20,628,547,50,Ground);
        takeLock.raycastTarget=true;
        Label(takeLock.transform,"割当中のキーは選択だけを受け付けます",3,5,530,42,15,Quiet);
        refresh.Add(()=>{lockBox.gameObject.SetActive(ExecutorConfiguring);takeLock.gameObject.SetActive(ExecutorConfiguring);});
    }

    void BuildExecEditor(RectTransform p)
    {
        var selected=Label(p,"",0,0,137,34,17,Amber,true);
        refresh.Add(()=>{if(ExecutorConfiguring)selected.text=ExecutorProfile.Id(editSlot)+" の割当";});
        for(int group=0;group<CategoryNames.Length;group++){int g=group;
            Choice(p,CategoryNames[g],141+g*95,1,90,32,()=>executorCategory==g,()=>{executorCategory=g;executorOptionPage=0;Refresh();},14).name="Exec type "+g;
        }
        for(int group=0;group<CategoryNames.Length;group++){
            int g=group;
            var options=Rect(p,"Functions "+g,0,48,805,88);
            refresh.Add(()=>options.gameObject.SetActive(executorCategory==g));
            bool paged=g==3 || g==4;
            int count=CategoryCounts[g];
            int columns=paged?4:g==2?17:count;
            float width=((paged?672:805)-(columns-1)*4f)/columns;
            int pages=paged?(count+7)/8:1;
            for(int pageIndex=0;pageIndex<pages;pageIndex++){
                int current=pageIndex;
                var choices=Rect(options,"Options "+pageIndex,0,0,paged?672:805,81);
                refresh.Add(()=>choices.gameObject.SetActive(!paged || executorOptionPage==current));
                int first=paged?pageIndex*8:0;
                for(int i=first;i<(paged?Math.Min(count,first+8):count);i++){
                    int code=g==0?(i==0?0:i+8):CategoryStart[g]+i;
                    int pos=i-first;
                    string caption=g==2?(i+1).ToString("00"):g==1?"CUE "+(i+1).ToString("00"):g==0?ExecActions[i]:g==5?GoboNames[i]:g==6?washNames[i]:ExecutorFunction(code);
                    var key=Choice(choices,caption,pos%columns*(width+4),pos/columns*40,width,36,()=>proposedAction==code,()=>{proposedAction=code;Refresh();},14);
                    key.name="Exec action "+code;
                    var letter=key.GetComponentInChildren<Text>();letter.resizeTextForBestFit=true;letter.resizeTextMinSize=11;letter.resizeTextMaxSize=14;
                }
            }
            if(!paged)continue;
            var indexLabel=Label(options,"",675,0,129,31,15,Quiet,true,TextAnchor.MiddleCenter);
            var back=ButtonAt(options,"前",680,40,57,36,()=>{executorOptionPage=Math.Max(0,executorOptionPage-1);Refresh();},16);
            var next=ButtonAt(options,"次",744,40,60,36,()=>{executorOptionPage=Math.Min(pages-1,executorOptionPage+1);Refresh();},16);
            back.name="Previous exec list "+g;next.name="Next exec list "+g;
            refresh.Add(()=>{if(executorCategory!=g)return;indexLabel.text=(executorOptionPage+1)+" / "+pages;back.interactable=executorOptionPage>0;next.interactable=executorOptionPage<pages-1;});
        }
        Label(p,"キー名",0,142,81,36,15,Quiet,true);
        executorName=Field(p,"Executor label",86,142,341,37,"空欄で自動名",false);
        executorName.characterLimit=24;
        var pending=Label(p,"",438,142,364,37,15,Mint,true,TextAnchor.MiddleRight);
        refresh.Add(()=>{if(ExecutorConfiguring)pending.text="割当候補　"+ExecutorFunction(proposedAction);});
        ButtonAt(p,"変更を戻す",0,198,154,40,()=>SelectExecForEdit(editSlot),15).name="Exec undo edit";
        var save=ButtonAt(p,"このキーに保存",476,197,329,43,SaveExecKey,17);
        save.image.color=Selected;save.name="Exec save";
    }

    void BuildExecFiles(RectTransform p)
    {
        Label(p,"16キーの割当ファイル",0,1,361,39,21,Ink,true);
        var sample=ButtonAt(p,"本番パッド例",371,4,273,33,LoadTourLayout,14);
        sample.name="Exec tour";var sampleLabel=sample.GetComponentInChildren<Text>();
        refresh.Add(()=>{if(executorFiles)sampleLabel.text=confirmTour?"現在の割当を置換する":"本番パッド例を読み込む";});
        ButtonAt(p,"戻る",656,4,149,33,()=>SetExecFiles(false),14).name="Exec close files";
        Label(p,"読み込み・書き出し先",1,58,754,26,15,Quiet,true);
        executorPath=Field(p,"Executor file path",0,87,805,39,".awlexec.json の絶対パス",false);
        executorPath.characterLimit=1024;
        executorPath.SetTextWithoutNotify(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"ArmoniaWorldLight-Keys"+ExecutorProfile.Suffix));
        executorPath.onValueChanged.AddListener(_=>overwriteExport="");
        ButtonAt(p,"16キーを読み込む",0,144,258,41,ImportExecutors,16).name="Exec import";
        var export=ButtonAt(p,"書き出す",267,144,252,41,ExportExecutors,16);
        export.name="Exec export";var text=export.GetComponentInChildren<Text>();
        refresh.Add(()=>{if(executorFiles)text.text=string.IsNullOrEmpty(overwriteExport)?"書き出す":"上書きを確定";});
        Label(p,"Unityと共有するキー割当・表示名を保存します。キューの内容は各卓のキュー棚に保持されます。",1,195,801,56,15,Quiet);
    }

    void LoadTourLayout()
    {
        const string sub="Presets/ExecutorLayouts/ライブ即出し.awlexec.json";
        string path=Path.GetFullPath(Path.Combine(Application.dataPath,"..",sub));
        if(!File.Exists(path) && Application.isEditor)path=Path.GetFullPath(Path.Combine(Application.dataPath,"../..",sub));
        try{
            var next=ExecutorProfile.Read(path);
            var initial=ExecutorProfile.Defaults();
            bool customised=false;
            for(int i=0;i<16;i++)customised|=executorMap.actions[i]!=initial.actions[i] || executorMap.labels[i]!=initial.labels[i];
            if(customised && !confirmTour){confirmTour=true;executorFeedback="現在の16キーを本番パッド例に置き換えます。もう一度押して確定";Refresh();return;}
            next.Activate(executorProfilePath);executorMap=next;lastExecuted=-1;confirmTour=false;overwriteExport="";executorFeedback="本番パッド例の16キーを読み込みました";
        }catch(Exception e) when(ExecutorProfile.FileError(e)){confirmTour=false;executorFeedback="本番パッド例を読み込めません　"+e.Message;}
        Refresh();
    }
    void ChooseExecBank(int bank)
    {
        executorBank=bank;overwriteExport="";confirmTour=false;
        if(executorAssign)SelectExecForEdit(bank*8+editSlot%8);
        Refresh();
    }
    void SetAssignMode(bool active)
    {
        DisarmLiveWrite();executorFiles=false;executorAssign=active;overwriteExport="";
        executorFeedback=active?"割当先のキーを選び、機能と名前を指定して保存します":"操作モード";
        if(active)SelectExecForEdit(executorBank*8+editSlot%8);Refresh();
    }
    void SetExecFiles(bool active)
    {
        DisarmLiveWrite();executorAssign=false;executorFiles=active;confirmTour=false;overwriteExport="";executorFeedback="";Refresh();
    }
    void SelectExecForEdit(int slot)
    {
        editSlot=slot;executorBank=slot/8;proposedAction=executorMap.actions[slot];
        executorCategory=CategoryOf(proposedAction);executorOptionPage=executorCategory==3 || executorCategory==4?(proposedAction-CategoryStart[executorCategory])/8:0;
        executorName.SetTextWithoutNotify(executorMap.labels[slot]);Refresh();
    }
    void SaveExecKey()
    {
        if(!ExecutorConfiguring || !executorAssign)return;
        string name=executorName.text.Trim();
        try{
            executorMap=ExecutorProfile.UpdateKey(executorProfilePath,editSlot,proposedAction,name);
            executorFeedback=ExecutorProfile.Id(editSlot)+" に "+ExecutorFunction(proposedAction)+" を保存しました";
        }catch(Exception e) when(ExecutorProfile.FileError(e)){executorFeedback="保存できません　"+e.Message;}
        Refresh();
    }
    void ExportExecutors()
    {
        try{
            string path=ExecutorProfile.PortablePath(executorPath.text);
            if(string.Equals(path,executorProfilePath,StringComparison.OrdinalIgnoreCase)){executorFeedback="別の書き出し先を指定してください";Refresh();return;}
            bool exists=File.Exists(path);
            if(exists && overwriteExport!=path){overwriteExport=path;executorFeedback="同名ファイルがあります。もう一度押すと上書きします";Refresh();return;}
            executorMap.Write(path,exists);overwriteExport="";executorFeedback="16キーを書き出しました";
        }catch(Exception e) when(ExecutorProfile.FileError(e)){overwriteExport="";executorFeedback="書き出せません　"+e.Message;}
        Refresh();
    }
    void ImportExecutors()
    {
        try{
            var next=ExecutorProfile.Read(ExecutorProfile.PortablePath(executorPath.text));
            next.Activate(executorProfilePath);executorMap=next;lastExecuted=-1;overwriteExport="";executorFeedback="16キーを読み込みました";
        }catch(Exception e) when(ExecutorProfile.FileError(e)){executorFeedback="読み込めません　"+e.Message;}
        Refresh();
    }

    void TriggerExecutor(int slot)
    {
        if(executorMap==null || slot<0 || slot>=ExecutorProfile.Count)return;
        if(ExecutorConfiguring){if(executorAssign)SelectExecForEdit(slot);return;}
        confirmTour=false;
        int command=executorMap.actions[slot];
        if(command==0){executorFeedback=ExecutorProfile.Id(slot)+" は未割当";Refresh();return;}
        bool single=command>=101 && command<=134;
        bool localEdit=single || command==14;
        if(link.MonitorOnly && !localEdit){executorFeedback="受信モニター中は出力キーを操作できません";Refresh();return;}
        if(command>=1 && command<=8){
            if(programShelf.Slots[command-1]==null){executorFeedback=ExecutorFunction(command)+" は未記録";Refresh();return;}
            RecallProgramCue(command-1);
        }else if(single){
            int id=command-101;
            programDraft[1]=0;for(int i=0;i<5;i++)patchDraft[i]=0;
            patchDraft[id/8]=1<<(id%8);patchDraft[5]=1;rangeAnchor=id;fixtureThru=false;sheetId=id;ensembleFamily=0;groupTab=false;MarkSelectionEdit();
            ChangeDeskSurface(3);GoPage(ProgrammerDesk);
        }else if(command==9){
            if(!Array.Exists(programShelf.Slots,c=>c!=null)){executorFeedback="記録済みの動きキューがありません";Refresh();return;}
            NextProgramCue();
        }else if(command==10 || command==11){
            bool hold=command==10;
            lock(show.Gate){if(((show.GetConductor(0)&128)!=0)!=hold)show.SwitchGate(0,7);}
        }else if(command==12)ApplyDraftProgram();
        else if(command==13)ReleaseProgram();
        else if(command==14)LocateFixtures();
        else if(command>=311)DeskSet(31,command-311);
        else if(command>=301)SelectGobo(command-301);
        else if(command>=241)UsePalette(command-241);
        else if(command>=201){DisarmLiveWrite();StopProgramFollow();TakeFocus(command-201);}
        lastExecuted=slot;executorFeedback=ExecutorProfile.Id(slot)+"　"+ExecutorFunction(command)+(localEdit && !liveWrite?" を下書きに反映":" を実行");Refresh();
    }
    bool ExecutorShortcuts()
    {
        if(page!=ProgrammerDesk || !executorTab)return false;
        if(ExecutorConfiguring && Input.GetKeyDown(KeyCode.Escape)){CloseExecutorEdit();Refresh();return true;}
        for(int index=0;index<8;index++)
            if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+index)) || Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1+index))){
                TriggerExecutor(executorBank*8+index);return true;
            }
        return ExecutorConfiguring;
    }
}
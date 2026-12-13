using System;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    internal static readonly string[] MidiActions={
        "オープニング","Aメロ","バラード","ビルド","サビ","フィナーレ","ソロ","デュエット","月明かり","間奏","ダンスブレイク","アンコール",
        "GO","予約取消","暗転／復帰","明るさ","ムービング幅","変化速度","幅ノイズ","フォグ","色ノイズ","レーザー形",
        "紙吹雪","スモークジェット","星の瞬き","足元チェイス","ビーム本数","ビーム構図",
        "白フラッシュ","バー点灯","光のにじみ","灯体配色","レーザー本数",
        "会場イントロ","会場・歌","会場サビ","軌道の効き","開閉の効き","光膜の効き","にじみの効き",
        "プロファイル","ウォッシュ","レーザー光量","LEDバー","ブラインダー","演者スポット",
        "プロファイル ON/OFF","ウォッシュ ON/OFF","レーザー ON/OFF","バー ON/OFF","ブラインド ON/OFF","スポット ON/OFF","マスター ON/OFF",
        "プロファイル 点滅","ウォッシュ 点滅","レーザー 点滅","バー 点滅","ブラインド 点滅","スポット 点滅","マスター 点滅",
        "プロファイル ノイズ","ウォッシュ ノイズ","レーザー ノイズ","バー ノイズ","ブラインド ノイズ","スポット ノイズ","マスター ノイズ",
        "プロファイル 軸幅","ウォッシュ 軸幅","レーザー 軸幅","バー 軸幅","ブラインド 軸幅","スポット 軸幅","マスター 軸幅",
        "運動","左右角","上下角","レーザー線数","パレット色数","配色変化","洗い交互",
        "BPM下書き","BPM SET","動き停止／再開","床ゴボ",
        "動き GO","動き GO NEXT","動き 解除","動き 反映","PAN 角度","TILT 角度","PAN 振幅","TILT 振幅","全体 ZOOM","キュー FADE",
        "EXEC A1","EXEC A2","EXEC A3","EXEC A4","EXEC A5","EXEC A6","EXEC A7","EXEC A8",
        "EXEC B1","EXEC B2","EXEC B3","EXEC B4","EXEC B5","EXEC B6","EXEC B7","EXEC B8",
        "ムービング 色相","ムービング 光量","ムービング 振り幅","ウォッシュ 色相","ウォッシュ 光量","ウォッシュ 照射幅",
        "バー 色相","バー 光量","バー 発光幅","レーザー 色相","レーザー 光量","レーザー 開口幅"
    };
    static readonly string[] FxNames={"紙吹雪","ジェット","星の瞬き","足元チェイス"};
    static readonly int[][] MidiGroups={
        new[]{0,1,2,3,4,5,6,7,8,9,10,11},new[]{12,13,14,33,34,35},
        new[]{15,16,17,18,19,20,21,26,27,32},new[]{22,23,24,25,28,29,30,31},new[]{36,37,38,39},new[]{40,41,42,43,44,45},
        new[]{46,47,48,49,50,51,52},
        new[]{53,54,55,56,57,58,59},
        new[]{60,61,62,63,64,65,66},
        new[]{67,68,69,70,71,72,73},
        new[]{74,75,76,77,78,79,80,81,82,83,84},new[]{85,86,87,88,89,90,91,92,93,94},new[]{95,96,97,98,99,100,101,102},new[]{103,104,105,106,107,108,109,110},new[]{111,112,113,114,115,116,117,118,119,120,121,122}
    };
    static readonly int[] MidiCc={7,16,17,18,19,20,21};
    internal WinMidiInput midi;
    int[] midiKeys;
    readonly bool[] midiDown=new bool[MidiActions.Length*16];
    int midiDevice,midiGroup,midiLearning=-1,lastMidiAction=-1;
    int midiResponseChannel=-1;
    float midiResponseTime;
    string midiEvent="入力待ち",midiPrefs;
    internal bool qaMidiProfile;
    internal int MidiLastAction {get{return lastMidiAction;}}
    internal int MidiKey(int action) {return midiKeys[action];}
    const string LegacyMidiConfigKey="armonia.programmer.midi.v1";
    const string MidiConfigKey="armonia.encoredesk.midi.v1";

    void InitMidi()
    {
        midi=new WinMidiInput();
        // A rehearsal uses its own preference slot, preserving the operator's learned bindings.
        string[] args=Environment.GetCommandLineArgs();
        qaMidiProfile=Array.IndexOf(args,"-programmer-desk-check")>=0 || Array.IndexOf(args,"-wash-desk-check")>=0 || Array.IndexOf(args,"-focus-desk-check")>=0 || Array.IndexOf(args,"-conductor-desk-check")>=0 || Array.IndexOf(args,"-armonia-desk-check")>=0 || Array.IndexOf(args,"-prism-atelier-check")>=0 || Array.IndexOf(args,"-prism-preset-check")>=0 || Array.IndexOf(args,"-prism-encore-check")>=0 || Array.IndexOf(args,"-prism-arena-check")>=0 ||
            Array.IndexOf(args,"-prism-arena-views")>=0 || Array.IndexOf(args,"-prism-arena-feed")>=0 ||
            Array.Exists(args,name=>name.StartsWith("-prism-tour-",StringComparison.Ordinal) || name.StartsWith("-prism-ribbon-",StringComparison.Ordinal));
        midiPrefs=qaMidiProfile?MidiConfigKey+".qa":link.Rehearsal?MidiConfigKey+".demo":MidiConfigKey;
        midiKeys=new int[MidiActions.Length];
        for(int i=0;i<midiKeys.Length;i++) midiKeys[i]=DefaultMidiKey(i);
        if(!qaMidiProfile) LoadMidi();
        string previous=PlayerPrefs.GetString(midiPrefs+".device",InheritedMidi(".device"));
        int match=midi.Names.IndexOf(previous);
        if(!qaMidiProfile && match>=0) {midiDevice=match;midi.Open(match);}
    }
    string InheritedMidi(string suffix)
    {
        if(qaMidiProfile || link.Rehearsal)return "";
        if(PlayerPrefs.HasKey("armonia.ensemble.midi.v1"+suffix))return PlayerPrefs.GetString("armonia.ensemble.midi.v1"+suffix);
        return PlayerPrefs.GetString("armonia.fixturecue.executors.midi.v1"+suffix, PlayerPrefs.GetString("armonia.cuelab.executors.midi.v1"+suffix,PlayerPrefs.GetString("armonia.cuelab.midi.v1"+suffix,PlayerPrefs.GetString(LegacyMidiConfigKey+suffix,PlayerPrefs.GetString("prism.encore.midi.v1"+suffix,"")))));
    }
    internal void LoadMidi()
    {
        string inherited=InheritedMidi("");
        var restored=ReadMidiBindings(PlayerPrefs.GetString(midiPrefs,inherited));
        if(restored!=null)midiKeys=restored;
    }
    internal static int[] ReadMidiBindings(string text)
    {
        string[] saved=text.Split(',');
        if(saved.Length!=26 && saved.Length!=28 && saved.Length!=33 && saved.Length!=36 && saved.Length!=40 && saved.Length!=46 && saved.Length!=83 && saved.Length!=85 && saved.Length!=89 && saved.Length!=95 && saved.Length!=111 && saved.Length!=MidiActions.Length)return null;
        var restored=new int[MidiActions.Length];
        for(int i=0;i<saved.Length;i++)
        {
            int key;
            if(!int.TryParse(saved[i],out key) || (key!=0 && (key>>12)!=9 && (key>>12)!=11))return null;
            restored[i]=key;
        }
        for(int i=saved.Length;i<restored.Length;i++)
        {
            int candidate=DefaultMidiKey(i);
            bool used=false;
            for(int old=0;old<saved.Length;old++)
                if((restored[old]>>12)==(candidate>>12) && (restored[old]&127)==(candidate&127))used=true;
            restored[i]=used?0:candidate;
        }
        return restored;
    }
    void SaveMidi()
    {
        PlayerPrefs.SetString(midiPrefs,string.Join(",",Array.ConvertAll(midiKeys,x=>x.ToString())));
        PlayerPrefs.Save();
    }
    static int Code(int type,int channel,int control) {return (type<<12)|((channel+1)<<7)|control;}
    static int DefaultMidiKey(int i)
    {
        if(i>=85)return 0; // New playback keys are assigned by MIDI Learn.
        if(i>=46 && i<60)return Code(9,-1,i+25);
        if(i==82 || i==83)return Code(9,-1,i+3);
        if(i>=40)return Code(11,-1,i);
        if(i>=36)return Code(11,-1,28+i-36);
        if(i>=33)return Code(9,-1,65+i-33);
        if(i<15) return Code(9,-1,36+i);
        if(i==28)return Code(9,-1,64);
        if(i>=29)return Code(11,-1,i-5);
        if(i>=26)return Code(11,-1,i==26?22:23);
        return i<22?Code(11,-1,MidiCc[i-15]):Code(9,-1,60+i-22);
    }
    static string MidiName(int key)
    {
        if(key==0) return "未割当";
        int ch=(key>>7)&31;
        return ((key>>12)==9?"Note ":"CC ")+(key&127)+" / "+(ch==0?"全Ch":"Ch "+ch);
    }
    static bool MatchesMidi(int key,int type,int ch,int number)
    {
        return key==Code(type,ch,number) || key==Code(type,-1,number);
    }
    void ProcessMidi()
    {
        if(midi==null)return;
        bool responseChanged=false;
        int raw;
        for(int i=0;i<1024 && midi.Next(out raw);i++)
        {
            int type=(raw>>4)&15,ch=raw&15,control=(raw>>8)&127,value=(raw>>16)&127;
            if(type==8 || (type==9 && value==0))continue;
            if(type!=9 && type!=11)continue;
            int code=Code(type,ch,control);
            midiEvent=MidiName(code)+"   "+value;
            if(midiLearning>=0)
            {
                int dest=midiLearning;
                for(int n=0;n<midiKeys.Length;n++)
                    if(n!=dest && MatchesMidi(midiKeys[n],type,ch,control)) midiKeys[n]=0;
                midiKeys[dest]=code;midiLearning=-1;
                Array.Clear(midiDown,0,midiDown.Length);
                if(type==11 && value>=64) midiDown[dest*16+ch]=true;
                SaveMidi();Refresh();continue;
            }
            for(int n=0;n<midiKeys.Length;n++)
            {
                if(!MatchesMidi(midiKeys[n],type,ch,control))continue;
                bool continuous=(n>=15 && n<22) || (n>=26 && n<=32 && n!=28) || (n>=36 && n<46) || (n>=60 && n<82) || n==84 || (n>=89 && n<95) || n>=111;
                if(type==11 && !continuous)
                {
                    int index=n*16+ch;
                    bool high=value>=64, was=midiDown[index];midiDown[index]=high;
                    if(!high || was)break;
                }
                lastMidiAction=n;
                if(n>=111){
                    if(!ExecutorConfiguring && !link.MonitorOnly){
                        int channel=n-111,axis=channel%3;SetFamilyAxis(channel/3,axis,Mathf.RoundToInt(value*(axis==0?240f:200f)/127f));
                    }
                }
                else if(n>=95){TriggerExecutor(n-95);}
                else if(ExecutorConfiguring)break;
                else if(n<12)Recall(n);
                else if(n==12)GoPending();
                else if(n==13)CancelPending();
                else if(n==14)Set(27,show.Get(27)==0?1:0);
                else if(n>=89){ApplyEncoderMidi(n,value);}
                else if(n>=85)
                {
                    if(n==85)RecallProgramCue(selectedProgramSlot);
                    if(n==86)NextProgramCue();
                    if(n==87)ReleaseProgram();
                    if(n==88)ApplyDraftProgram();
                }
                else if(n>=46)
                {
                    if(link.MonitorOnly)link.UseLocalPreview();
                    if(n<60)show.SwitchGate(n<53?0:1,(n-46)%7);
                    else if(n<74)show.SetConductor(2+n-60,Mathf.RoundToInt(value*100f/127));
                    else if(n==81)show.Put(6,40+Mathf.RoundToInt(value*200f/127));
                    else if(n==82)show.CommitTempo();
                    else if(n==83)ToggleMoverHold();
                    else if(n==84)SelectGobo(Mathf.RoundToInt(value*4f/127));
                    else {
                        int[] fields={17,18,19,16,20,21,31};
                        int field=fields[n-74];
                        lock(show.Gate){if(field==17)show.SetProgram(0,0);show.SetConductor(field,Mathf.RoundToInt(value*ConductorChannels.Limit(field,255)/127f));}
                    }
                    responseChanged=true;
                }
                else if(n>=40)
                {
                    if(link.MonitorOnly)link.UseLocalPreview();
                    show.SetSpectrum(n-40,Mathf.RoundToInt(value*100f/127));
                    responseChanged=true;
                }
                else if(n>=36)
                {
                    int chn=n-36,percent=Mathf.RoundToInt(value*100f/127);
                    if(percent!=show.GetInfluence(chn))
                    {
                        bool first=chn!=midiResponseChannel || Time.unscaledTime-midiResponseTime>.35f || !canUndoResponse;
                        SetResponse(chn,percent,first,false);
                        midiResponseChannel=chn;midiResponseTime=Time.unscaledTime;responseChanged=true;
                    }
                }
                else if(n>=33)RecallStagePart(StagedBank,n-33);
                else if(n>=26)
                {
                    if(link.MonitorOnly)link.UseLocalPreview();
                    if(n==26)show.SetArenaDensity(value*4/128);
                    else if(n==27)show.SetArenaLook(value*6/128);
                    else if(n==28)show.FlashOnce();
                    else if(n==29)show.SetBarMode(value*4/128);
                    else if(n==30)show.SetBloom(Mathf.RoundToInt(value*100f/127));
                    else if(n==31)show.SetColorScheme(value*4/128);
                    else show.Put(17,value*5/128);
                    Refresh();
                }
                else if(n>=22)ToggleVenueFx(n-22);
                else
                {
                    int channel=new[]{13,14,15,19,20,26,24}[n-15];
                    int max=channel==19||channel==20?2:channel==24?12:100;
                    if(channel==24 && show.Get(17)==0) Set(17,1);
                    Set(channel,Mathf.RoundToInt(value*max/127f));
                }
                break;
            }
        }
        if(responseChanged)Refresh();
    }
    void ToggleVenueFx(int n)
    {
        if(link.MonitorOnly) link.UseLocalPreview();
        show.ToggleFx(n);Refresh();
    }
    void MidiPage(RectTransform p)
    {
        Heading(p,"MIDI 入力機器",0);
        var device=Label(p,"",53,37,297,40,16,Ink,true,TextAnchor.MiddleCenter);
        ButtonAt(p,"‹",0,40,43,37,()=>CycleDevice(-1),21);
        ButtonAt(p,"›",357,40,43,37,()=>CycleDevice(1),21);
        ButtonAt(p,"更新",411,40,121,37,()=>{midi.Scan();midiDevice=Mathf.Clamp(midiDevice,0,Mathf.Max(0,midi.Names.Count-1));Refresh();});
        var connect=ButtonAt(p,"接続",0,90,119,35,()=>
        {
            if(midi.Open(midiDevice)){PlayerPrefs.SetString(midiPrefs+".device",midi.Connected);PlayerPrefs.Save();}Refresh();
        });
        ButtonAt(p,"切断",125,90,105,35,()=>{midi.Close();PlayerPrefs.SetString(midiPrefs+".device","");PlayerPrefs.Save();Refresh();},14);
        var deviceStatus=Label(p,"",241,85,291,46,14,Quiet,false,TextAnchor.MiddleRight);
        Label(p,"割当先を選び、実機のキーまたはつまみを操作",0,151,532,28,15,Quiet,true);
        string[] groups={"キュー","卓操作","フェーダー","会場FX","反応調整","灯種光量","出力","高速点滅","ノイズ","軸幅","ライブ卓","動きキュー","EXEC A","EXEC B","灯種ノブ"};
        for(int i=0;i<groups.Length;i++)
        {
            int g=i;
            var tab=Choice(p,groups[g],(g%6)*89,181+(g/6)*31,86,29,()=>midiGroup==g,()=>{midiGroup=g;midiLearning=-1;Refresh();},14);
            if(g==4)tab.name="MIDI "+groups[g];
        }
        for(int group=0;group<MidiGroups.Length;group++)
        {
            int g=group;
            var grid=Rect(p,groups[g]+" 割当",0,279,532,184);
            refresh.Add(()=>grid.gameObject.SetActive(midiGroup==g));
            for(int i=0;i<MidiGroups[g].Length;i++)
            {
                int n=MidiGroups[g][i];
                var key=ButtonAt(grid,"",(i%4)*134,(i/4)*57,128,53,()=>{midiLearning=n;Refresh();});
                if(n>=85)key.name="Learn motion MIDI "+n;
                Label(key.transform,MidiActions[n],4,2,120,25,14,Ink,true,TextAnchor.MiddleCenter);
                var mapping=Label(key.transform,"",2,26,124,24,11,Quiet,false,TextAnchor.MiddleCenter);
                refresh.Add(()=>{key.image.color=midiLearning==n?Standby:Pad;mapping.text=MidiName(midiKeys[n]);});
            }
        }
        var learn=Label(p,"",0,461,395,44,16,Amber,true);
        ButtonAt(p,"学習取消",401,465,131,37,()=>{midiLearning=-1;Refresh();},14);
        var last=Label(p,"",0,519,532,63,15,Quiet);
        refresh.Add(()=>
        {
            if(page!=5)return;
            device.text=midi.Names.Count==0?"入力機器なし":midi.Names[midiDevice];
            connect.interactable=midi.Names.Count>0;deviceStatus.text=midi.Status;
            learn.text=midiLearning<0?"":MidiActions[midiLearning]+"  のMIDI入力を待機中";
            last.text="最終入力　"+midiEvent;
        });
    }
    void CycleDevice(int change)
    {
        if(midi.Names.Count>0)midiDevice=(midiDevice+change+midi.Names.Count)%midi.Names.Count;
        Refresh();
    }
    void OnDestroy() {if(midi!=null)midi.Dispose();}
}

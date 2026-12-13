using System;
using System.Collections;
using System.Collections.Generic;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class LiveDeskUI : MonoBehaviour
{
    static readonly Color Ground=Hex(0x0B0F16), Board=Hex(0x151C26), Pad=Hex(0x252F3F),
        Edge=Hex(0x344254), Ink=Hex(0xEFF5FA), Quiet=Hex(0xA0AEC2), Mint=Hex(0x56DDEB),
        Selected=Hex(0x184956), Alert=Hex(0xCE384B), Film=Hex(0x070A0F);
    static readonly Color[] Gels={Hex(0xF2BC71),Hex(0xEF8EAA),Hex(0xA3CCFF),Hex(0xB59BEE),Hex(0x7EDAD4),Hex(0xEDFAF5)};
    static readonly Color Standby=Hex(0x5F401E), Amber=Hex(0xFFB959);
    static readonly string[] Turns={"固定","オービット","二重らせん","∞クロス","渦の波"};
    static readonly int[] BeatsPerTurn={2,4,8,16};
    static readonly string[] PageNames={"EASY LIVE","ビーム旋回","レーザー・詳細","映像配信","演者スポット"};
    readonly List<Action> refresh = new List<Action>();
    readonly List<Selectable> transportFields = new List<Selectable>();
    StudioLink link;
    Show show;
    Font bold, regular;
    RectTransform root;
    readonly RectTransform[] pages = new RectTransform[18];
    RawImage monitor;
    AspectRatioFitter monitorAspect;
    Text emptyView, status, monitorStatus, currentLook, beatLabel, liveLabel;
    Image liveLamp, outputFace, blackoutFace;
    Text outputText, blackoutText;
    readonly Image[] beatLamps = new Image[4];
    InputField sourceField, pushField, recordingField, monitorField, tempoField;
    Text urlLabel;
    int page=PlaybackDesk, monitorMode, angle=4;
    int currentStageLook=-1;
    bool ready, wasTyping, pro;
    Show.CueStatus cueState;
    float nextPoll;

    IEnumerator Start()
    {
        link=GetComponent<StudioLink>();
        while(link==null || link.show==null)
        {
            yield return null;
            link=GetComponent<StudioLink>();
        }
        show=link.show;
        InitMidi();
        bold=Resources.Load<Font>("NotoSansJP-Bold");
        regular=Font.CreateDynamicFontFromOSFont(new[]{"Yu Gothic UI","Meiryo UI","Segoe UI"},16);
        if(!regular) regular=bold ? bold : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if(!bold) bold=regular;
        var canvas=new GameObject("ArmoniaWorldLight control surface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform,false);
        var surface=canvas.GetComponent<Canvas>();
        surface.renderMode=RenderMode.ScreenSpaceOverlay;
        surface.sortingOrder=100;
        var scaler=canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1600,900);
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        var back=canvas.AddComponent<Image>();back.color=Ground;back.raycastTarget=false;
        root=Rect(canvas.transform,"Desk",0,0,1440,900);
        root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);
        root.anchoredPosition=new Vector2(80,0);
        if(!EventSystem.current) new GameObject("Console Event System",typeof(EventSystem),typeof(StandaloneInputModule));
        CreateConsoleHeader();
        Monitor();
        BeatStrip();
        Inspector();
        WorkspaceRail();
        CueTransport();
        MainSurface();
        ProgrammerPage();
        if(link.Rehearsal){
            userStack=true;
            stackSelection=2;
            angle=1;
        }
        BuildPlayback();
        BuildDirectKeys();
        link.SetView(angle);
        ready=true;
        Refresh();
    }

    void Monitor()
    {
        Label(root,"モニター",24,81,155,41,20,Ink,true);
        string[] names={"舞台 3D","VJ 映像","受信信号"};
        for(int i=0;i<3;i++)
        {
            int n=i;
            Choice(root,names[i],197+i*111,84,105,34,()=>monitorMode==n,()=>{monitorMode=n;Refresh();});
        }
        TourTransport();
        monitorStatus=Label(root,"",24,648,815,18,12,Quiet);
        var frame=Box(root,"Program monitor",24,130,838,471,Film).rectTransform;
        var image=new GameObject("Monitor picture",typeof(RectTransform),typeof(RawImage),typeof(AspectRatioFitter));
        image.transform.SetParent(frame,false);
        var irect=(RectTransform)image.transform; irect.anchorMin=Vector2.zero;irect.anchorMax=Vector2.one;
        irect.offsetMin=irect.offsetMax=Vector2.zero;
        monitor=image.GetComponent<RawImage>();monitor.raycastTarget=false;
        monitorAspect=image.GetComponent<AspectRatioFitter>();monitorAspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
        monitorAspect.aspectRatio=16f/9;
        emptyView=Label(frame,"",34,189,770,80,19,Quiet,false,TextAnchor.MiddleCenter);
        Box(root,"Monitor baseline",24,601,838,2,Edge);
        Label(root,"カメラ",24,614,77,38,15,Quiet,true);
        string[] cameras={"3D","正面","上面","側面","後方"};
        for(int i=0;i<cameras.Length;i++)
        {
            int n=i;
            Choice(root,cameras[i],101+i*64,617,60,33,()=>angle==n,()=>{angle=n;monitorMode=0;link.SetView(n);Refresh();});
        }
        var local=ButtonAt(root,"卓のプレビューに戻る",640,617,222,33,()=>{link.UseLocalPreview();monitorMode=0;Refresh();},14);
        refresh.Add(()=>local.gameObject.SetActive(link.MonitorOnly));
        status=Label(root,"",421,607,441,51,14,Quiet,false,TextAnchor.MiddleRight);
        Box(root,"Timing seam",24,668,838,1,Edge);
    }

    void BeatStrip()
    {
        Label(root,"テンポ",24,678,100,29,15,Quiet,true);
        beatLabel=Label(root,"",111,678,140,29,14,Quiet);
        for(int i=0;i<4;i++) beatLamps[i]=Box(root,"Beat "+(i+1),246+i*30,687,24,7,Pad);
        ButtonAt(root,"−",24,712,40,42,()=>Set(6,Mathf.Max(40,show.DraftTempo-1)),20);
        tempoField=Field(root,"BPM",69,712,87,42,"",false);
        tempoField.characterLimit=3;tempoField.contentType=InputField.ContentType.IntegerNumber;
        tempoField.onEndEdit.AddListener(s=>{int value;if(int.TryParse(s,out value))Set(6,Mathf.Clamp(value,40,240));Refresh();});
        Label(root,"BPM",164,715,53,36,15,Quiet,true);
        ButtonAt(root,"＋",213,712,40,42,()=>Set(6,Mathf.Min(240,show.DraftTempo+1)),19);
        ButtonAt(root,"タップ",264,712,89,42,()=>{show.Tap();Refresh();});
        var legacy=Rect(root,"形状の周期",399,678,344,80);
        Label(legacy,"扇の開閉周期",0,0,234,29,15,Quiet,true);
        string[] normalDivisions={"半拍","1拍","2拍","4拍"};
        for(int n=0;n<4;n++)
        {
            int slot=n;
            var key=Choice(legacy,normalDivisions[n],85*n,34,80,42,()=>show.Get(25)==slot,()=>Set(25,slot),14);
            var caption=key.GetComponentInChildren<Text>();
            refresh.Add(()=>caption.text=show.Get(24)==12?(2<<slot)+"拍":normalDivisions[slot]);
        }
        var timing=Rect(root,"開閉タイミング",399,678,344,80);
        Label(timing,"レーザー開閉",0,0,234,29,15,Quiet,true);
        string[] recipes={"ゆったり","標準","短め","固定"};
        for(int n=0;n<4;n++)
        {
            int index=n,tick=n==0?16:n==1?8:4;
            Choice(timing,recipes[n],85*n,34,80,42,
                ()=>index==3?show.GetSpectrum(7)==2:show.GetSpectrum(7)==1 &&
                    show.GetSpectrum(9)==tick && show.GetSpectrum(10)==tick &&
                    show.GetSpectrum(11)==tick*3/2 && show.GetSpectrum(12)==tick/2,
                ()=>{
                    if(link.MonitorOnly)link.UseLocalPreview();
                    lock(show.Gate){
                        show.SetSpectrum(7,index==3?2:1);
                        if(index!=3){show.SetSpectrum(9,tick);show.SetSpectrum(10,tick);show.SetSpectrum(11,tick*3/2);show.SetSpectrum(12,tick/2);}
                    }
                    Refresh();
                },14).name="Aperture recipe "+n;
        }
        refresh.Add(()=>{bool follows=show.GetSpectrum(7)==0;legacy.gameObject.SetActive(follows);timing.gameObject.SetActive(!follows);});
        ButtonAt(root,"BPM SET",748,712,114,42,CommitDraft,15);
    }

    void CueTransport()
    {
        Box(root,"Cue transport line",24,765,1392,1,Edge);
        Label(root,"キュー送り",24,771,98,33,16,Ink,true);
        string[] names={"即時","次の拍","次の小節"};
        for(int i=0;i<names.Length;i++)
        {
            var timing=(Show.CueTiming)i;
            Choice(root,names[i],125+i*102,771,96,33,()=>cueState.Timing==timing,
                ()=>{show.SetTiming(timing);Refresh();},15);
        }
        var pending=Label(root,"",460,771,489,33,17,Quiet,true);
        var go=ButtonAt(root,"GO  今すぐ  [G]",969,771,228,33,GoPending,16);
        var cancel=ButtonAt(root,"予約取消  [Esc]",1205,771,211,33,CancelPending,15);
        refresh.Add(()=>
        {
            bool waiting=cueState.Pending>=0 || cueState.Stack>=0;
            go.interactable=cancel.interactable=waiting;
            go.image.color=waiting?Selected:Pad;
            pending.color=waiting?Amber:Quiet;
            string title=cueState.Stack>=0?StackName(cueState.Stack):cueState.Pending>=12?StageLookLibrary.Venues[StagedBank]+"／"+StageLookLibrary.Titles[StagedBank][StagedPart]:
                waiting?"F"+(cueState.Pending+1)+"  "+Show.Pads[cueState.Pending]:"";
            pending.text=waiting?"待機   "+title+
                "    あと"+Math.Max(1,(int)Math.Ceiling(cueState.RemainingBeats))+"拍":TourProgress();
        });
    }

    void Inspector()
    {
        const float left=884,width=532;
        Box(root,"Inspector divider",875,82,1,672,Edge);
        for(int i=0;i<PageNames.Length;i++)
        {
            pages[i]=Rect(root,PageNames[i],left,140,width,620);
        }
        CueRow(left);
        pages[11]=Rect(root,"光量ミキサー",left,140,width,620);MixerPage(pages[11]);
        pages[12]=Rect(root,"曲の配色",left,140,width,620);PalettePage(pages[12]);
        pages[14]=Rect(root,"床の投影",left,140,width,620);ProjectionPage(pages[14]);
        pages[13]=Rect(root,"レーザー時間",left,140,width,620);EnvelopePage(pages[13]);
        pages[10]=Rect(root,"反応調整パネル",left,140,width,620);InfluencePage(pages[10]);
        pages[9]=Rect(root,"照明プリセット",left,140,width,620);PresetPage(pages[9]);
        LivePage(pages[0]); TurnPage(pages[1]); ShapePage(pages[2]); OutputPage(pages[3]); PerformerPage(pages[4]);
        pages[5]=Rect(root,"MIDI",left,140,width,620);MidiPage(pages[5]);
        pages[6]=Rect(root,"会場FX",left,140,width,620);FxPage(pages[6]);
        pages[8]=Rect(root,"本番進行表",left,140,width,620);TourPage(pages[8]);
        pages[7]=Rect(root,"アリーナ",left,140,width,620);ArenaPage(pages[7]);
    }

    void LivePage(RectTransform p)
    {
        var title=Label(p,"",0,0,158,26,16,Ink,true);
        refresh.Add(()=>title.text=pro?"ライブキュー":"曲の場面");
        ButtonAt(p,"バー・特効",165,-5,115,31,()=>{page=6;Refresh();},14);
        ButtonAt(p,"プリセット",402,-5,130,31,()=>{page=9;Refresh();},14);
        var arenaButton=ButtonAt(p,"",285,-5,111,31,()=>{page=7;Refresh();});
        var arenaLabel=Label(arenaButton.transform,"",3,0,105,31,13,Mint,true,TextAnchor.MiddleCenter);
        refresh.Add(()=>
        {
            int cue=show.Get(10);
            int active=8+ArenaPatch.Extra(show.ArenaDensity,cue)+PrismRearScore.Count(show.ArenaDensity,cue);
            arenaLabel.text="アリーナ "+active+"灯　›";
        });
        var cueBank=Rect(p,"Live cue pads",0,34,532,155);
        var songBank=Rect(p,"Song sections",0,34,532,155);
        PerformanceSections(songBank);
        refresh.Add(()=>{songBank.gameObject.SetActive(!pro);cueBank.gameObject.SetActive(pro);});
        for(int i=0;i<12;i++)
        {
            int n=i, col=i%4,row=i/4;
            var b=ButtonAt(cueBank,"",col*134,row*53,128,47,()=>Recall(n));
            Box(b.transform,"Cue edge",0,0,3,47,Gels[Show.PadColor(n)]);
            var state=Label(b.transform,"F"+(n+1),11,1,114,18,12,Quiet,true);
            Label(b.transform,Show.Pads[n],11,17,114,27,15,Ink,true);
            refresh.Add(()=>
            {
                bool next=cueState.Pending==n, current=cueState.Current==n && currentStageLook<0;
                b.image.color=next?Standby:current?Selected:Pad;
                state.color=next?Amber:current?Mint:Quiet;
                state.text="F"+(n+1)+(next?(current?"  現在・待機":"  待機"):current?"  現在":"");
            });
        }
        var easy=Rect(p,"Easy mix",0,203,532,415);
        EasyMix(easy);
        var manual=Rect(p,"Manual mix",0,0,532,620);
        refresh.Add(()=>{easy.gameObject.SetActive(!pro);manual.gameObject.SetActive(pro);});
        p=manual;
        Heading(p,"照明色",203);
        string[] colors={"ゴールド","ローズ","アイス","バイオレット","シアン","白"};
        for(int i=0;i<6;i++)
        {
            int n=i;float x=i*89.5f;
            var b=Choice(p,colors[n],x,235,84,36,()=>show.Get(16)==n,()=>Set(16,n),13);
            Box(b.transform,"Gel swatch",7,30,70,3,Gels[n]);
        }
        Heading(p,"ターゲット",284);
        var land=Label(p,"",143,282,389,30,14,Quiet,false,TextAnchor.MiddleRight);
        refresh.Add(()=>land.text="レーザー　"+ArenaTargets[Mathf.Clamp(show.Get(11),0,5)]);
        Row(p,11,new[]{"中央","左","右","ワイド","客席上","演者追尾"},0,318,532,35);
        Fader(p,13,"明るさ",373);
        var detailed=Rect(p,"ムービング フェーダー",0,415,532,93);
        Fader(detailed,14,"ムービング幅",4); Fader(detailed,15,"変化速度",50);
        // Manual trim stays available when the operator is riding song-section cues.
        Heading(p,"フォグ",530); Heading(p,"ミラーボール",530,275);
        Row(p,20,new[]{"切","薄","濃"},0,564,249,39);
        Row(p,18,new[]{"切","低速","高速"},275,564,257,39);
    }
    void FxPage(RectTransform p)
    {
        Heading(p,"LEDバー",0);
        RibbonModes(p);
        Heading(p,"会場の特効",377);
        for(int i=0;i<4;i++)
        {
            int n=i;
            var b=ButtonAt(p,FxNames[n],(i%2)*269,412+(i/2)*55,263,48,()=>ToggleVenueFx(n));
            SelectColor(b,()=>(show.FxMask&(1<<n))!=0);
        }
        var readout=Label(p,"",0,531,532,37,15,Quiet);
        refresh.Add(()=>readout.text=link.Signal?"受信 PL"+link.ReceivedVersion+"　"+BarNames[link.ReceivedBarMode]+"　にじみ "+link.ReceivedBloom+"%　"+SchemeNames[link.ReceivedScheme]:"配信の受信待ち");
        ButtonAt(p,"EASYに戻る",0,574,532,40,()=>{page=0;Refresh();});
    }

    static readonly string[] BarNames={"常灯","ストロボ","左 → 右","下 → 上"};
    static readonly string[] SchemeNames={"キューの色","単色","類似3色","虹色"};
    void RibbonModes(RectTransform p)
    {
        for(int i=0;i<4;i++)
        {
            int n=i;
            Choice(p,BarNames[n],i*134,34,128,43,()=>show.BarMode==n,()=>RibbonAction(()=>show.SetBarMode(n)));
            Choice(p,SchemeNames[n],i*134,297,128,43,()=>show.colorScheme==n,()=>RibbonAction(()=>show.SetColorScheme(n)));
        }
        ButtonAt(p,"白フラッシュ（単発）",0,93,259,46,()=>RibbonAction(show.FlashOnce));
        Label(p,"1回押して元のパターンに戻る",271,93,261,46,14,Quiet);
        Heading(p,"光のにじみ",160);
        for(int i=0;i<5;i++)
        {
            int amount=i*25;
            Choice(p,amount+"%",i*107,195,102,40,()=>show.Bloom==amount,()=>RibbonAction(()=>show.SetBloom(amount)));
        }
        Heading(p,"灯体の配色",259);
    }
    void RibbonAction(Action action)
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        action();Refresh();
    }
    void TwinVeil()
    {
        RibbonAction(()=>
        {
            lock(show.Gate)
            {
                show.Put(17,1);show.Put(24,0);show.Put(21,14);show.Put(22,78);
                show.Put(23,65);show.Put(25,2);show.Put(19,0);
            }
        });
    }

    void TurnPage(RectTransform p)
    {
        Heading(p,"ムーバーの旋回軌道",0);
        ButtonAt(p,"F11  ダンスブレイク",289,-3,243,33,()=>Recall(10),14);
        for(int mode=1;mode<Turns.Length;mode++)
        {
            int n=mode;
            float x=((n-1)%2)*269,y=47+((n-1)/2)*88;
            var card=ButtonAt(p,"",x,y,263,78,()=>SelectTurn(n));
            var icon=Rect(card.transform,"軌道",9,10,98,58).gameObject.AddComponent<PrismOrbitGlyph>();
            icon.mode=n;icon.raycastTarget=false;
            var name=Label(card.transform,Turns[n],111,7,147,64,17,Ink,true);
            SelectColor(card,()=>show.Get(28)==n);
            refresh.Add(()=>
            {
                if(page!=1) return;
                int cue=show.Get(10);
                name.text=MotionTitle(cue,n);
                icon.SetSection(cue,show.Get(30)*.01f,show.Get(15)*.01f);
                int period=TurnLength(cue,n,show.Get(29));
                icon.SetPosition(show.Get(28)==n?(float)((show.Beat/period)%1d):-1f);
            });
        }
        Choice(p,"固定  ·  旋回を止める",0,228,532,44,()=>show.Get(28)==0,()=>SelectTurn(0),15);
        Box(p,"Cycle divider",0,302,532,1,Edge);
        Heading(p,"旋回周期（1周の拍数）",319);
        for(int i=0;i<4;i++)
        {
            int setting=i;
            var key=Choice(p,(2<<i)+"拍",i*134,357,128,44,()=>show.Get(29)==setting,()=>Set(29,setting));
            var caption=key.GetComponentInChildren<Text>();
            refresh.Add(()=>{if(page==1)caption.text=TurnLength(show.Get(10),show.Get(28),setting)+"拍";});
        }
        Fader(p,30,"旋回の振れ幅",433);
        var timing=Label(p,"",0,496,532,34,16,Ink,true);
        var track=Box(p,"Rotation phase",0,547,532,5,Edge).rectTransform;
        var marker=Box(track,"Orbit position",0,-4,9,13,Mint).rectTransform;
        refresh.Add(()=>
        {
            if(page!=1) return;
            int bpm=show.Get(6);
            int beats=TurnLength(show.Get(10),show.Get(28),show.Get(29));
            bool moving=show.Get(28)!=0 && show.Get(30)>0;
            timing.text=moving?string.Format("{0} BPM   ·   1周 {1:0.00} 秒",bpm,beats*60f/Mathf.Max(1,bpm)):"旋回停止";
            marker.gameObject.SetActive(moving);
            marker.anchoredPosition=new Vector2((float)((show.Beat/beats)%1d)*523,4);
        });
    }

    void SelectTurn(int mode)
    {
        if(link.MonitorOnly) link.UseLocalPreview();
        lock(show.Gate)
        {
            show.SetProgram(0,0);
            if(mode>0 && show.Get(30)==0) show.Put(30,75);
            show.Put(28,mode);
        }
        Refresh();
    }

    void ShapePage(RectTransform p)
    {
        Heading(p,"レーザーの形",0);
        for(int i=0;i<12;i++)
        {
            int n=i;float x=(i%4)*134,y=34+(i/4)*60;
            var b=ButtonAt(p,"",x,y,128,54,()=>
            {
                if(link.MonitorOnly) link.UseLocalPreview();
                lock(show.Gate)
                {
                    if(show.Get(17)==0) show.Put(17,1);
                    show.Put(24,n);
                }
                Refresh();
            });
            var glyph=Rect(b.transform,"Film shape",7,4,115,25).gameObject.AddComponent<PrismFanGlyph>();
            glyph.kind=n;glyph.color=Mint;glyph.raycastTarget=false;
            Label(b.transform,Show.Shapes[n],2,29,124,22,13,Ink,true,TextAnchor.MiddleCenter);
            SelectColor(b,()=>show.Get(24)==n && show.Get(17)>0);
        }
        Heading(p,"レーザー1台あたりの本数",218);
        ButtonAt(p,"2本＋光の膜",317,212,215,30,TwinVeil,14);
        Row(p,17,new[]{"消灯","2本","4本","8本","16本"},0,249,532,34);
        Fader(p,21,"開き幅・最小",297);Fader(p,22,"開き幅・最大",340);
        Fader(p,23,"膜の濃さ",383);Fader(p,26,"色ノイズ",426);
        Heading(p,"幅ノイズ",476);
        Row(p,19,new[]{"滑らか","ゆらぎ","荒い"},0,506,532,32);
        Heading(p,"スポット手動（旋回を解除）",551);
        Row(p,12,new[]{"固定","スイープ","交差","扇形","チェイス"},0,582,532,32);
    }

    void OutputPage(RectTransform p)
    {
        Heading(p,"入力映像",0);
        sourceField=Field(p,"入力ファイル / URL",0,32,421,37,"動画ファイルまたはURL（空欄で内蔵映像）",false);
        sourceField.onValueChanged.AddListener(s=>link.source=s);
        transportFields.Add(sourceField);
        transportFields.Add(ButtonAt(p,"ファイル選択",429,32,103,37,()=>{link.Browse();Refresh();},13));
        Heading(p,"HLS 配信",84);
        var urlBox=Box(p,"Receiver URL",0,116,420,36,Film).rectTransform;
        urlLabel=Label(urlBox,"",9,0,402,36,14,Ink);
        ButtonAt(p,"URLコピー",429,116,103,36,()=>link.CopyUrl(),13);
        var lan=Choice(p,"同じLANにも配信",0,161,213,34,()=>link.lan,()=>{link.lan=!link.lan;Refresh();},14);
        transportFields.Add(lan);
        Heading(p,"外部配信先（任意）",212);
        pushField=Field(p,"RTMP",0,243,532,37,"RTMP / RTMPS のプッシュURL",true);
        pushField.onValueChanged.AddListener(s=>link.push=s);
        transportFields.Add(pushField);
        Heading(p,"同時録画（任意）",295);
        recordingField=Field(p,"録画先",0,327,532,37,"保存する MP4 のフルパス",false);
        recordingField.onValueChanged.AddListener(s=>link.recording=s);
        transportFields.Add(recordingField);
        Box(p,"Monitor separator",0,387,532,1,Edge);
        Heading(p,"受信モニター",405);
        monitorField=Field(p,"受信URL",0,437,532,37,"別の卓や配信の HLS / 動画URL",false);
        monitorField.onValueChanged.AddListener(s=>link.monitorUrl=s);
        ButtonAt(p,"受信開始",0,484,155,37,()=>{link.Watch();monitorMode=2;Refresh();},15);
        ButtonAt(p,"卓に戻る",165,484,155,37,()=>{link.UseLocalPreview();monitorMode=0;Refresh();},15);
        Label(p,"データを含む映像は「受信信号」、客席向けの映像は「VJ 映像」で確認できます。",0,540,512,62,14,Quiet);
    }

    void ToggleOutput()
    {
        if(link.Active) link.StopOutput();
        else
        {
            if(sourceField) link.source=sourceField.text.Trim();
            if(pushField) link.push=pushField.text.Trim();
            if(recordingField) link.recording=recordingField.text.Trim();
            link.StartOutput();
        }
        Refresh();
    }

    void Recall(int n)
    {
        if(link.MonitorOnly) link.UseLocalPreview();
        show.ChoosePad(n);
        Refresh();
    }
    void GoPending() {if(!RunStack(true))show.Go();Refresh();}
    void CancelPending() {show.Cancel();Refresh();}
    void Set(int channel,int value)
    {
        if(link.MonitorOnly) link.UseLocalPreview();
        lock(show.Gate)
        {
            if(channel==12){show.SetProgram(0,0);show.Put(28,0);}
            if(channel==24)show.SetSpectrum(7,0);
            show.Put(channel,value);
        }
        Refresh();
    }

    void Update()
    {
        if(!ready) return;
        RunStack(false);
        ProcessMidi();
        TickDeskWrite();
        TickNoiseModulation();
        TickProgramFollow();
        var selected=EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        var field=selected?selected.GetComponent<InputField>():null;
        bool typing=(field && field.isFocused) || !string.IsNullOrEmpty(Input.compositionString);
        if(!typing && !wasTyping && Application.isFocused) Shortcuts();
        wasTyping=typing;
        if(Time.unscaledTime>=nextPoll)
        {
            nextPoll=Time.unscaledTime+.08f;
            Refresh();
        }
    }
    void Shortcuts()
    {
        if(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)||
           Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt)||
           Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)||
           Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.RightCommand)||
           Input.GetKey(KeyCode.LeftWindows)||Input.GetKey(KeyCode.RightWindows))return;
        if(PlaybackKeys() || ExecutorShortcuts())return;
        if(Input.GetKeyDown(KeyCode.Escape)) {CancelPending();return;}
        if(page==ProgrammerDesk && Input.GetKeyDown(KeyCode.Space)){NextProgramCue();return;}
        if(Input.GetKeyDown(KeyCode.G)) {GoPending();return;}
        for(int n=0;n<12;n++)
            if(Input.GetKeyDown((KeyCode)((int)KeyCode.F1+n))) {Recall(n);return;}
    }

    void Refresh()
    {
        if(!ready) return;
        cueState=show.ReadCueStatus();
        ReadResponseStatus();
        selectedPalette=show.PaletteMatch;
        link.looks.Sync(cueState.Stage);
        link.SetVenueView(link.looks.Bank);
        currentStageLook=-1;
        for(int i=0;i<3;i++)if(show.SameLighting(link.looks.Get(link.looks.Bank,i))){currentStageLook=i;break;}
        for(int i=0;i<pages.Length;i++) pages[i].gameObject.SetActive(i==page);
        for(int i=0;i<refresh.Count;i++) refresh[i]();
        bool dark=show.Get(27)!=0, live=link.Active;
        liveLamp.color=live?Mint:Quiet; liveLabel.text=live?"配信中":"配信待機";
        outputFace.color=live?Selected:Pad; outputText.color=live?Mint:Ink;
        outputText.text=live?"配信停止":"配信開始";
        blackoutFace.color=dark?Alert:Hex(0x321C26); blackoutText.color=dark?Ink:Hex(0xFF8990);blackoutText.text=dark?"復帰   RESTORE":"暗転   BLACKOUT";
        bool receivedLook=link.MonitorOnly && link.Signal;
        string lookName=receivedLook?Show.Cues[Mathf.Clamp(link.ReceivedCue,0,5)]:
            currentStageLook>=0?StageLookLibrary.Titles[link.looks.Bank][currentStageLook]:Show.Pads[cueState.Current];
        if(!receivedLook && cueState.Stage>=0)
            lookName=StageLookLibrary.Titles[cueState.Stage/3][cueState.Stage%3];
        if(!receivedLook && focusId>=0)lookName=FocusLooks.Name(focusId);
        if(!receivedLook && ActiveProgramSlot())lookName=programShelf.Slots[lastProgramSlot].label;
        currentLook.text=(dark && !receivedLook?"暗転中　":"")+lookName;
        int beat=(int)Math.Floor(show.Beat)%4;
        beatLabel.text="拍  "+(beat+1)+" / 4";
        for(int i=0;i<4;i++) beatLamps[i].color=i==beat?Mint:Pad;
        if(!tempoField.isFocused) tempoField.SetTextWithoutNotify(show.DraftTempo.ToString());
        Texture texture=monitorMode==0?link.Program:monitorMode==1?link.VJ:link.Received;
        monitor.enabled=texture!=null; monitor.texture=texture;
        if(texture!=null && texture.height>0) monitorAspect.aspectRatio=texture.width/(float)texture.height;
        emptyView.enabled=texture==null;
        emptyView.text=monitorMode==0?"舞台プレビューを準備中":monitorMode==1?"VJ 映像を待機中":"受信信号を待機中";
        var signal=link.Signal;
        int apertureMode=show.GetSpectrum(7);
        string apertureReadout=apertureMode==2?"固定 "+show.GetSpectrum(8)+"%":apertureMode==1?
            "開閉 "+BeatValue(show.GetSpectrum(9)+show.GetSpectrum(10)+show.GetSpectrum(11)+show.GetSpectrum(12))+"拍":
            Show.Shapes[Mathf.Clamp(show.Get(24),0,Show.Shapes.Length-1)];
        monitorStatus.text=monitorMode==0?(link.MonitorOnly?(signal?"受信中の演出":"信号待ち  ·  卓の演出"):
            "卓の演出  ·  "+StageLookLibrary.Venues[link.looks.Bank]+"  ／  レーザー　"+apertureReadout):
            signal?"PL"+link.ReceivedVersion+" 受信中  ·  "+link.ReceivedPackets+" フレーム":"映像待機";
        status.text=link.Status;
        status.rectTransform.sizeDelta=new Vector2(link.MonitorOnly?208:441,51);
        urlLabel.text=link.Url;
        Sync(sourceField,link.source);Sync(pushField,link.push);Sync(recordingField,link.recording);Sync(monitorField,link.monitorUrl);
        foreach(var control in transportFields) control.interactable=!live;
    }
    static void Sync(InputField field,string value)
    {
        if(!field.isFocused && field.text!=(value??"")) field.SetTextWithoutNotify(value??"");
    }

    void Heading(Transform parent,string s,float y,float x=0)
    { Label(parent,s,x,y,240,26,15,Quiet,true); }
    void Row(Transform p,int channel,string[] labels,float x,float y,float w,float h)
    {
        float bw=(w-(labels.Length-1)*5)/labels.Length;
        for(int i=0;i<labels.Length;i++)
        {
            int n=i;
            Choice(p,labels[i],x+i*(bw+5),y,bw,h,()=>show.Get(channel)==n,()=>Set(channel,n),14);
        }
    }
    void Fader(Transform p,int channel,string title,float y)
    {
        Label(p,title,0,y,133,34,15,Ink,true);
        var value=Label(p,"",468,y,64,34,16,Ink,true,TextAnchor.MiddleRight);
        var r=Rect(p,title+" Fader",139,y+1,316,32);
        var hit=r.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,0);
        var slider=r.gameObject.AddComponent<Slider>();slider.minValue=0;slider.maxValue=100;slider.wholeNumbers=true;
        var line=Box(r,"Track",6,14,304,4,Edge).rectTransform;
        var fill=Box(line,"Fill",0,0,304,4,Mint).rectTransform;
        fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;fill.offsetMin=fill.offsetMax=Vector2.zero;
        slider.fillRect=fill;
        var bounds=Rect(r,"Handle travel",6,7,304,18);
        var handle=Box(bounds,"Handle",0,0,11,18,Ink).rectTransform;
        handle.anchorMin=Vector2.zero;handle.anchorMax=new Vector2(0,1);handle.pivot=new Vector2(.5f,.5f);
        handle.sizeDelta=new Vector2(11,0);handle.anchoredPosition=Vector2.zero;
        slider.targetGraphic=handle.GetComponent<Image>();slider.handleRect=handle;slider.navigation=new Navigation{mode=Navigation.Mode.None};
        slider.onValueChanged.AddListener(v=>Set(channel,(int)v));
        refresh.Add(()=>{int val=show.Get(channel);slider.SetValueWithoutNotify(val);value.text=val+"%";});
    }

    InputField Field(Transform p,string name,float x,float y,float w,float h,string hint,bool secret)
    {
        var panel=Box(p,name,x,y,w,h,Film);
        panel.raycastTarget=true;
        var field=panel.gameObject.AddComponent<InputField>();
        var content=Label(panel.transform,"",9,0,w-18,h,16,Ink);
        content.horizontalOverflow=HorizontalWrapMode.Wrap;
        var placeholder=Label(panel.transform,hint,9,0,w-18,h,14,Quiet);
        field.textComponent=content;field.placeholder=placeholder;field.targetGraphic=panel;
        field.selectionColor=new Color(.39f,.70f,.57f,.5f);
        field.caretColor=Mint;field.customCaretColor=true;
        field.lineType=InputField.LineType.SingleLine;
        if(secret)field.contentType=InputField.ContentType.Password;
        return field;
    }
    Button Choice(Transform p,string name,float x,float y,float w,float h,Func<bool> chosen,Action click,int size=15)
    { var b=ButtonAt(p,name,x,y,w,h,click,size);SelectColor(b,chosen);return b; }
    void SelectColor(Button b,Func<bool> chosen) {refresh.Add(()=>b.image.color=chosen()?Selected:Pad);}
    Button ButtonAt(Transform p,string name,float x,float y,float w,float h,Action click,int size=16)
    {
        var bg=Box(p,name.Length==0?"Cue pad":name,x,y,w,h,Pad);
        bg.raycastTarget=true;
        if(w>=36 && h>=27){
            Box(bg.transform,"Key bevel",0,0,w,1,new Color(1f,1f,1f,.085f));
            Box(bg.transform,"Key edge",0,h-1,w,1,new Color(0f,0f,0f,.4f));
        }
        var b=bg.gameObject.AddComponent<Button>();b.targetGraphic=bg;
        var colors=b.colors;colors.highlightedColor=new Color(1.12f,1.12f,1.12f);colors.pressedColor=new Color(.72f,.79f,.76f);
        colors.selectedColor=Color.white;colors.disabledColor=new Color(.65f,.65f,.65f,.7f);colors.fadeDuration=.05f;b.colors=colors;
        b.navigation=new Navigation{mode=Navigation.Mode.None};
        if(name.Length>0) Label(bg.transform,name,2,0,w-4,h,size,Ink,true,TextAnchor.MiddleCenter);
        b.onClick.AddListener(()=>click());return b;
    }
    Text Label(Transform p,string s,float x,float y,float w,float h,int size,Color c,bool heavy=false,TextAnchor align=TextAnchor.MiddleLeft)
    {
        var r=Rect(p,s.Length>0?s:"Readout",x,y,w,h);
        var text=r.gameObject.AddComponent<Text>();text.font=heavy?bold:regular;text.fontSize=size;text.color=c;
        text.alignment=align;text.text=s;text.supportRichText=false;text.raycastTarget=false;
        text.verticalOverflow=VerticalWrapMode.Truncate;return text;
    }
    static RectTransform Rect(Transform p,string name,float x,float y,float w,float h)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(p,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
    }
    static Image Box(Transform p,string name,float x,float y,float w,float h,Color c)
    {
        var image=Rect(p,name,x,y,w,h).gameObject.AddComponent<Image>();image.color=c;image.raycastTarget=false;return image;
    }
    static Color Hex(int code) {return new Color32((byte)(code>>16),(byte)(code>>8),(byte)code,255);}
}

using System;
using System.Globalization;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    const int MainDesk=15;
    static readonly string[] MotionKeys={"キュー","左右スイング","上下スイング","左 → 右 点灯","上下ウェーブ","前後ウェーブ","オービット","スポット"};
    static readonly string[] PaletteModes={"固定","ウェーブ","ブレス","虹"};
    InputField conductorTempo;
    RectTransform gelPicker;
    int gelSlot=-1;
    static readonly int[] StageSwatches={0xF8F3DF,0xFFD397,0xF69A46,0xF5564F,0xEA4689,0xCE5BF3,0x8973F4,0x596FFC,0x5EB3FF,0x57E4E8,0x8BE8A9,0xD4EF72};

    void MainSurface()
    {
        var panel=Box(root,"ライブ卓",0,68,1440,694,Ground);
        panel.raycastTarget=true;
        var p=pages[MainDesk]=panel.rectTransform;
        Label(p,"ライブ卓",22,4,127,44,28,Ink,true);
        ButtonAt(p,"クール",163,9,68,33,()=>TakeFocus(12),15).name="Quick cool";
        ButtonAt(p,"ポップ",237,9,68,33,()=>TakeFocus(6),15).name="Quick pop";
        ButtonAt(p,"演出を選ぶ ・ 30種",311,9,154,33,()=>{focusPicker.gameObject.SetActive(true);focusPicker.SetAsLastSibling();Refresh();},15).name="Choose Focus";
        ButtonAt(p,"配色を選ぶ ・ 24種",472,9,167,33,OpenPaletteShelf,15).name="Choose palette";
        var currentFocus=Label(p,"",644,9,188,33,14,Mint,true,TextAnchor.MiddleRight);
        refresh.Add(()=>currentFocus.text=focusId>=0?FocusLooks.Name(focusId):"");
        Label(p,"灯種ミキサー",22,54,135,30,17,Mint,true);
        string[] columns={"出力","高速点滅","光量","ノイズ","軸幅"};
        float[] xpos={160,225,322,493,664};
        for(int i=0;i<columns.Length;i++)Label(p,columns[i],xpos[i],54,98,30,14,Quiet,true);
        for(int r=0;r<7;r++)
        {
            int family=r==0?6:r-1;
            float y=90+r*40;
            string familyName=family==6?"全灯体":FixtureFamilies[family];
            var row=Box(p,"Channel "+family,19,y,814,38,r==0?Selected:r%2==0?Board:Ground).rectTransform;
            Box(row,"Family colour",0,6,3,26,family==6?Mint:FamilyInk[family]);
            Label(row,familyName,10,2,132,34,16,Ink,true);
            GateKey(row,family,0,137,57);GateKey(row,family,1,200,72);
            StripSlider(row,"Level "+family,286,4,161,0,100,
                ()=>family==6?show.Get(13):show.GetSpectrum(family),
                v=>{if(family==6)show.Put(13,v);else show.SetSpectrum(family,v);},v=>v+"%");
            StripSlider(row,"Noise "+family,457,4,161,0,100,()=>show.GetConductor(2+family),v=>show.SetConductor(2+family,v),v=>v+"%");
            StripSlider(row,"Width "+family,628,4,176,0,100,()=>show.GetConductor(9+family),v=>show.SetConductor(9+family,v),v=>v+"%");
        }
        Box(p,"Performance divider",20,380,810,1,Edge);
        Label(p,"ムービング",22,387,114,30,17,Mint,true);
        for(int i=0;i<MotionKeys.Length;i++)
        {
            int mode=i;
            Choice(p,MotionKeys[i],22+(i%4)*142,423+(i/4)*35,136,31,()=>show.GetConductor(17)==mode,()=>DeskSet(17,mode),14).name="Motion "+i;
        }
        Label(p,"歌の床軌道",137,387,78,30,14,Quiet,true);
        VerseFloorKey(p,2,218);
        VerseFloorKey(p,3,333);
        var hold=Choice(p,"動きを止める",450,386,118,32,()=> (show.GetConductor(0)&128)!=0,ToggleMoverHold,14);
        hold.name="Mover hold";
        var holdText=hold.GetComponentInChildren<Text>();
        refresh.Add(()=>holdText.text=(show.GetConductor(0)&128)!=0?"停止中 ・ 再開":"動きを止める");
        ButtonAt(p,"個灯仕込み",576,386,121,32,()=>{ChangeDeskSurface(3);GoPage(ProgrammerDesk);},14).name="Open fixture sheet";
        var programmer=ButtonAt(p,"灯体操作卓 ›",704,386,124,32,()=>GoPage(ProgrammerDesk),14);
        programmer.name="Open motion programmer";
        var programmerCaption=programmer.GetComponentInChildren<Text>();
        refresh.Add(()=>{
            int weight=show.Program(0);
            programmer.image.color=weight>0?Selected:Pad;
            programmerCaption.text=weight>0?"詳細 "+weight+"% ›":"灯体操作卓 ›";
        });
        Label(p,"左右",603,423,41,29,14,Ink);
        StripSlider(p,"Pan",647,423,180,0,180,()=>show.GetConductor(18),v=>show.SetConductor(18,v),v=>(v-90)+"°");
        Label(p,"上下",603,458,41,29,14,Ink);
        StripSlider(p,"Tilt",647,458,180,0,180,()=>show.GetConductor(19),v=>show.SetConductor(19,v),v=>(v-90)+"°");
        Label(p,"床のゴボ",22,502,105,32,16,Quiet,true);
        for(int i=0;i<GoboNames.Length;i++)
        {
            int shape=i;
            Choice(p,GoboNames[i],120+i*99,501,93,32,()=>show.GetSpectrum(17)==shape,()=>SelectGobo(shape),14).name="Direct gobo "+i;
        }
        ButtonAt(p,"投影を画像で確認",626,501,201,32,()=>GoPage(14),14);
        var patchLabel=Label(p,"",22,548,94,20,14,Mint,true);
        patchLabel.resizeTextForBestFit=true;patchLabel.resizeTextMinSize=9;patchLabel.resizeTextMaxSize=14;
        var patchKind=Label(p,"",22,568,94,17,10,Quiet,true);
        refresh.Add(()=>{patchLabel.text=PaletteName();patchKind.text="ライブ配色";});
        string[] counts={"キュー","1色","2色","3色"};
        for(int i=0;i<4;i++)
        {
            int n=i;
            Choice(p,counts[i],118+i*69,550,64,32,()=>show.GetConductor(20)==n,()=>DeskSet(20,n),14).name="Palette count "+i;
            Choice(p,PaletteModes[i],419+i*97,550,90,32,()=>show.GetConductor(21)==n,()=>SetPaletteMotion(n),14).name="Palette mode "+i;
        }
        for(int i=0;i<3;i++)SwatchInput(p,i,22+i*268,596);
        Label(p,"アバター受光",22,649,117,29,15,Quiet,true);
        StripSlider(p,"Avatar light",139,648,225,0,100,()=>show.GetSpectrum(21),v=>show.SetSpectrum(21,v),v=>v+"%");
        Label(p,"ブルーム",413,649,92,29,15,Quiet,true);
        StripSlider(p,"Final bloom",510,648,283,0,100,()=>show.Bloom,v=>show.SetBloom(v),v=>v+"%");

        Box(p,"Right divider",847,9,1,668,Edge);
        Label(p,"舞台モニター",864,6,230,36,18,Ink,true);
        Choice(p,"後方",1100,8,73,30,()=>angle==4,()=>{angle=4;link.SetView(4);Refresh();},14).name="Rear stage view";
        Choice(p,"正面",1178,8,73,30,()=>angle==1,()=>{angle=1;link.SetView(1);Refresh();},14).name="Front stage view";
        Choice(p,"天井",1256,8,73,30,()=>angle==5,()=>{angle=5;link.SetView(5);Refresh();},14).name="Canopy view";
        Choice(p,"床面",1334,8,73,30,()=>angle==6,()=>{angle=6;link.SetView(6);Refresh();},14).name="Footprint view";
        var screen=Rect(p,"Program output",864,48,549,309).gameObject.AddComponent<RawImage>();
        screen.raycastTarget=false;refresh.Add(()=>screen.texture=link.Program);
        for(int i=0;i<3;i++)
        {
            int n=i;
            Choice(p,new[]{"イントロ","歌","サビ"}[n],864+i*184,368,178,37,()=>cueState.Stage==3*StagedBank+n,()=>RecallStagePart(StagedBank,n)).name="Main cue "+i;
        }
        Label(p,"テンポ",864,423,66,32,17,Mint,true);
        Label(p,"入力",1058,422,44,35,14,Quiet,true);
        
        var onAir=Label(p,"",932,423,127,32,15,Ink,true);
        refresh.Add(()=>onAir.text="本番  "+show.Get(6)+" BPM");
        conductorTempo=Field(p,"Draft BPM",1103,422,77,35,"BPM",false);
        conductorTempo.contentType=InputField.ContentType.IntegerNumber;conductorTempo.characterLimit=3;
        conductorTempo.onEndEdit.AddListener(v=>{int bpm;if(int.TryParse(v,out bpm))show.Put(6,bpm);Refresh();});
        refresh.Add(()=>Sync(conductorTempo,show.DraftTempo.ToString()));
        ButtonAt(p,"TAP",1187,422,74,35,()=>{show.Tap();Refresh();},14);
        var set=ButtonAt(p,"SET ・ 1拍目",1269,422,144,35,CommitDraft,15);
        var setLabel=set.GetComponentInChildren<Text>();
        refresh.Add(()=>{
            bool pending=show.DraftTempo!=show.Get(6);
            set.image.color=pending?Standby:Selected;
            setLabel.color=pending?Amber:Ink;
            setLabel.text=pending?"SET → "+show.DraftTempo+" BPM":"SET ・ 1拍目";
        });
        Label(p,"レーザー",864,475,96,32,17,Mint,true);
        Label(p,"本数",972,477,51,30,14,Quiet);
        StripSlider(p,"Laser rays",1021,474,193,0,32,()=>show.GetConductor(16),v=>show.SetConductor(16,v),v=>v==0?"自動":v+"本");
        Choice(p,"連続開閉",1219,474,95,33,()=>show.GetSpectrum(7)==1 && show.GetSpectrum(10)==0 && show.GetSpectrum(12)==0,ContinuousLaser,14).name="Continuous fan";
        ButtonAt(p,"開閉設定",1320,474,93,33,()=>GoPage(13),14);
        Label(p,"ウォッシュ",864,518,111,32,17,Mint,true);
        var washState=Label(p,"",865,549,110,31,13,Quiet);
        refresh.Add(()=>washState.text=washNames[Mathf.Clamp(show.GetConductor(31),0,washNames.Length-1)]);
        for(int i=0;i<washNames.Length;i++)
        {
            int n=i;
            Choice(p,washNames[i],982+i%3*144,518+i/3*36,137,32,()=>show.GetConductor(31)==n,()=>DeskSet(31,n),14).name="Wash alternate "+i;
        }
        Box(p,"Connections divider",865,600,548,1,Edge);
        ButtonAt(p,"配信・URL設定",864,612,177,38,()=>GoPage(3),15);
        ButtonAt(p,"MIDI割当",1048,612,142,38,()=>GoPage(5),15);
        ButtonAt(p,"プリセット保存・読込",1197,612,216,38,()=>GoPage(9),15);
        var info=Label(p,"",864,652,549,28,13,Quiet);
        refresh.Add(()=>info.text=link.Status);
        BuildGelPicker(p);
        BuildFocusPicker(p);
        BuildPaletteShelf(p);
    }
    void VerseFloorKey(RectTransform parent,int period,float x)
    {
        int beats=PrismShowMotion.SectionBeats(1,period);
        var key=Choice(parent,beats+"拍",x,386,111,32,
            ()=>show.Get(10)==1 && show.GetConductor(17)==0 && show.Get(28)==2 && show.Get(29)==period,
            ()=>SelectVerseFloor(period),13);
        key.name="Verse floor "+beats;
        var caption=key.GetComponentInChildren<Text>();
        int displayedTempo=-1;
        refresh.Add(()=>
        {
            key.interactable=show.Get(10)==1;
            caption.color=key.interactable?Ink:Quiet;
            int tempo=show.Get(6);
            if(tempo==displayedTempo)return;
            displayedTempo=tempo;
            caption.text=beats+"拍 / "+(60f*beats/tempo).ToString("0.#",CultureInfo.InvariantCulture)+"秒";
        });
    }

    void SelectVerseFloor(int period)
    {
        lock(show.Gate)
        {
            if(show.Get(10)!=1)return;
            show.SetProgram(0,0);
            show.SetConductor(17,0);
            show.Put(28,2);
            show.Put(29,period);
        }
        if(link.MonitorOnly)link.UseLocalPreview();
        Refresh();
    }

    static readonly string[] washNames={"キュー","奇数・偶数","左右交互","左 → 右","中央 → 外","拍で点滅"};
    RectTransform focusPicker;
    int focusId {get{return show.ActiveFocus;}}
    void TakeFocus(int id)
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        show.TakeFocus(id);
        focusPicker.gameObject.SetActive(false);Refresh();
    }
    void BuildFocusPicker(Transform p)
    {
        var plate=Box(p,"演出ライブラリ",15,51,819,514,Board);
        plate.raycastTarget=true;focusPicker=plate.rectTransform;
        Label(focusPicker,"演出を選ぶ",15,8,420,40,22,Ink,true);
        ButtonAt(focusPicker,"閉じる",706,10,98,32,()=>focusPicker.gameObject.SetActive(false),14);
        string[] bands={"歌","ポップ","ロック","ダンス","フィナーレ"};
        for(int i=0;i<FocusLooks.Count;i++)
        {
            int id=i;
            int group=i/6,column=i%6;
            float y=54+group*90;
            if(column==0)Label(focusPicker,bands[group],15,y,770,22,14,Quiet,true);
            var b=Choice(focusPicker,FocusLooks.Name(id),15+column*133,y+25,127,50,()=>focusId==id,()=>TakeFocus(id),13);
            b.name="Focus look "+id;
            for(int c=0;c<FocusLooks.Control(id,20);c++)
            {
                int start=22+c*3;
                Color chip=new Color(FocusLooks.Control(id,start)/255f,FocusLooks.Control(id,start+1)/255f,FocusLooks.Control(id,start+2)/255f);
                Box(b.transform,"Gel",4+c*39,44,38,3,chip);
            }
        }
        focusPicker.gameObject.SetActive(false);
    }

    void ToggleMoverHold()
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        show.SwitchGate(0,7);
        Refresh();
    }

    void ContinuousLaser()
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        lock(show.Gate)
        {
            show.SetSpectrum(7,1);
            show.SetSpectrum(10,0);
            show.SetSpectrum(12,0);
        }
        Refresh();
    }

    void SelectGobo(int shape)
    {
        if(shape!=0 && show.GetSpectrum(18)==0)show.SetSpectrum(18,80);
        ApplySpectrum(17,shape);
    }

    void SetPaletteMotion(int mode)
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        lock(show.Gate)
        {
            int minimum=mode==3?1:mode>0?2:1;
            show.SetConductor(20,Mathf.Max(minimum,show.GetConductor(20)));
            show.SetConductor(21,mode);
        }
        Refresh();
    }
    void CommitDraft()
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        show.CommitTempo();Refresh();
    }
    void DeskSet(int field,int value)
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        lock(show.Gate){if(field==17)show.SetProgram(0,0);show.SetConductor(field,value);}
        Refresh();
    }
    void GateKey(Transform p,int family,int field,float x,float w)
    {
        var key=ButtonAt(p,"",x,4,w,30,()=>{
            if(link.MonitorOnly)link.UseLocalPreview();
            show.SwitchGate(field,family);Refresh();
        });
        key.name=(field==0?"Enable ":"Strobe ")+family;
        var caption=Label(key.transform,"",1,0,w-2,30,13,Ink,true,TextAnchor.MiddleCenter);
        refresh.Add(()=>{
            bool active=(show.GetConductor(field)&(1<<family))!=0;
            key.image.color=active?(field==0?Selected:Standby):Pad;
            caption.color=active?(field==0?Mint:Amber):Quiet;
            caption.text=field==0?(active?"ON":"OFF"):(active?"点滅中":"OFF");
        });
    }
    void SwatchInput(Transform p,int slot,float x,float y)
    {
        int start=22+slot*3;
        var swatchKey=ButtonAt(p,"",x,y+3,32,32,()=>{gelSlot=slot;gelPicker.gameObject.SetActive(true);gelPicker.SetAsLastSibling();Refresh();});
        swatchKey.name="Swatch "+slot;
        var swatch=swatchKey.image;
        Label(p,((char)('A'+slot)).ToString(),x+44,y,24,37,15,Quiet,true);
        var field=Field(p,"RGB "+slot,x+69,y,172,37,"#RRGGBB",false);
        field.characterLimit=7;
        field.onEndEdit.AddListener(s=>{
            string raw=s.Trim().TrimStart('#');int rgb;
            if(raw.Length==6 && int.TryParse(raw,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out rgb))
            {
                if(link.MonitorOnly)link.UseLocalPreview();
                lock(show.Gate){show.SetConductor(start,rgb>>16);show.SetConductor(start+1,(rgb>>8)&255);show.SetConductor(start+2,rgb&255);}
            }
            field.SetTextWithoutNotify(SwatchHex(start));Refresh();
        });
        refresh.Add(()=>{
            int rgb=(show.GetConductor(start)<<16)|(show.GetConductor(start+1)<<8)|show.GetConductor(start+2);
            swatch.color=Hex(rgb);Sync(field,SwatchHex(start));
        });
    }
    void BuildGelPicker(Transform p)
    {
        var plate=Box(p,"ゲル選択",20,435,810,150,Board);plate.raycastTarget=true;
        gelPicker=plate.rectTransform;
        var label=Label(plate.transform,"",14,4,430,30,17,Ink,true);
        refresh.Add(()=>{if(gelPicker.gameObject.activeSelf)label.text="色 "+(char)('A'+gelSlot)+" を選択";});
        ButtonAt(plate.transform,"閉じる",697,6,99,28,()=>gelPicker.gameObject.SetActive(false),13);
        string[] names={"白","アンバー","橙","朱","ローズ","マゼンタ","藤","藍","空","シアン","ミント","ライム"};
        for(int i=0;i<StageSwatches.Length;i++)
        {
            int rgb=StageSwatches[i];int id=i;
            var key=ButtonAt(plate.transform,names[i],13+(i%6)*132,42+(i/6)*50,125,43,()=>{
                int start=22+gelSlot*3;
                if(link.MonitorOnly)link.UseLocalPreview();
                lock(show.Gate)
                {
                    show.SetConductor(start,rgb>>16);show.SetConductor(start+1,(rgb>>8)&255);show.SetConductor(start+2,rgb&255);
                    if(show.GetConductor(20)<=gelSlot)show.SetConductor(20,gelSlot+1);
                }
                gelPicker.gameObject.SetActive(false);Refresh();
            },14);
            key.name="Gel "+id;Box(key.transform,"Chip",6,6,13,31,Hex(rgb));
        }
        gelPicker.gameObject.SetActive(false);
    }
    string SwatchHex(int start)
    {
        return "#"+show.GetConductor(start).ToString("X2")+show.GetConductor(start+1).ToString("X2")+show.GetConductor(start+2).ToString("X2");
    }
    void StripSlider(Transform p,string name,float x,float y,float w,int min,int max,Func<int> read,Action<int> write,Func<int,string> format)
    {
        var r=Rect(p,name,x,y,w-51,30);
        var hit=r.gameObject.AddComponent<Image>();hit.color=Color.clear;
        var slider=r.gameObject.AddComponent<Slider>();slider.minValue=min;slider.maxValue=max;slider.wholeNumbers=true;
        var track=Box(r,"Track",5,13,w-61,4,Edge).rectTransform;
        var fill=Box(track,"Fill",0,0,1,4,Mint).rectTransform;fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;fill.offsetMin=fill.offsetMax=Vector2.zero;
        if(name.StartsWith("Width ") || name=="Pan" || name=="Tilt")
        {
            var neutral=Box(r,"Neutral",5+(w-61)*.5f,7,1,16,Quiet);
            neutral.raycastTarget=false;
        }
        var travel=Rect(r,"Travel",5,6,w-61,18);
        var handle=Box(travel,"Handle",0,0,8,18,Ink).rectTransform;
        handle.anchorMin=Vector2.zero;handle.anchorMax=new Vector2(0,1);handle.pivot=new Vector2(.5f,.5f);handle.sizeDelta=new Vector2(8,0);handle.anchoredPosition=Vector2.zero;
        slider.fillRect=fill;slider.handleRect=handle;slider.targetGraphic=handle.GetComponent<Image>();slider.navigation=new Navigation{mode=Navigation.Mode.None};
        var value=Field(p,name+" exact",x+w-51,y+2,49,26,"",false);
        value.contentType=InputField.ContentType.Standard;value.characterLimit=5;
        value.textComponent.fontSize=13;value.textComponent.alignment=TextAnchor.MiddleCenter;
        value.textComponent.rectTransform.anchoredPosition=Vector2.zero;value.textComponent.rectTransform.sizeDelta=new Vector2(49,26);
        int offset=(name=="Pan" || name=="Tilt")?90:0;
        value.onEndEdit.AddListener(text=>{
            int v;
            if(int.TryParse(text.Trim().TrimEnd('%','°','本'),out v))
            {
                if(link.MonitorOnly)link.UseLocalPreview();
                write(Mathf.Clamp(v+offset,min,max));
            }
            value.SetTextWithoutNotify(format(read()));Refresh();
        });
        slider.onValueChanged.AddListener(v=>{if(link.MonitorOnly)link.UseLocalPreview();write((int)v);Refresh();});
        refresh.Add(()=>{int n=read();slider.SetValueWithoutNotify(n);Sync(value,format(n));});
    }
}

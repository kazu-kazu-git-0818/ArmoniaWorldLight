using System;
using System.Globalization;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    const int Mixer = 11, PaletteDesk = 12, EnvelopeDesk = 13;
    static readonly string[] FixtureFamilies = {"プロファイル","ウォッシュ","レーザー","LEDバー","ブラインダー","演者スポット"};
    static readonly string[] EnvelopeModes = {"キューの形状","時間を指定","開度を固定"};
    static readonly string[] ExchangeNames = {"通常","4拍交互","2拍交互","1拍交互","左右交互"};
    static readonly string[] NoiseNames = {"なし","霧","細い縞","波紋","乱流"};
    static readonly Color[] FamilyInk = {Hex(0x77BAFF),Hex(0x5AD6CA),Hex(0xB593FF),Hex(0xF387AC),Hex(0xFFB365),Hex(0xEBDB91)};

    void GoPage(int target)
    {
        if(target==ProgrammerDesk && page!=ProgrammerDesk && !programEdited && !zoomEdited && !rowsEdited && noiseDraft==null)ReadLiveProgram();
        if(page==ProgrammerDesk && target!=ProgrammerDesk){LeaveFixtureDesk();CloseExecutorEdit();}
        page=target;
        if(target==0)pro=false;
        if(target==1 || target==2 || target==5)pro=true;
        Refresh();
    }

    void CueRow(float x)
    {
        Label(root,"場面",x,84,53,38,15,Quiet,true);
        string[] titles={"イントロ","歌","サビ"};
        for(int i=0;i<3;i++)
        {
            int part=i;
            var b=ButtonAt(root,titles[i],x+56+i*160,84,154,38,()=>RecallStagePart(StagedBank,part),16);
            b.name="Quick cue "+i;
            refresh.Add(()=>{
                int id=3*StagedBank+part;
                b.image.color=cueState.Pending==12+id?Standby:cueState.Stage==id?Selected:Pad;
            });
        }
    }

    void ApplySpectrum(int index,int value)
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        show.SetSpectrum(index,value);
        Refresh();
    }
    void ResetBanks()
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        lock(show.Gate)for(int i=0;i<6;i++)show.SetSpectrum(i,100);
        Refresh();
    }
    void MixerPage(RectTransform p)
    {
        Label(p,"光量ミキサー",0,0,340,42,27,Ink,true);
        ButtonAt(p,"灯種を100%に戻す",351,4,181,34,ResetBanks,14);
        Box(p,"Master plate",0,54,532,61,Board);
        PatchFader(p,Mixer,"Master","マスター",65,()=>show.Get(13),v=>Set(13,v),0,100,Mint,false);
        for(int i=0;i<FixtureFamilies.Length;i++)
        {
            int index=i;
            PatchFader(p,Mixer,"Family "+i,FixtureFamilies[i],131+i*47,()=>show.GetSpectrum(index),v=>ApplySpectrum(index,v),0,100,FamilyInk[i],false);
        }
        PatchFader(p,Mixer,"Avatar","アバター受光",407,()=>show.GetSpectrum(21),v=>ApplySpectrum(21,v),0,100,Amber,false);
        Box(p,"Exchange rule",0,457,532,1,Edge);
        Label(p,"ウォッシュとブラインダー",0,463,350,30,18,Ink,true);
        ModeRow(p,15,ExchangeNames,499,v=>ApplySpectrum(15,v));
        var palette=ButtonAt(p,"",0,553,262,56,()=>GoPage(PaletteDesk));
        var timing=ButtonAt(p,"",270,553,262,56,()=>GoPage(EnvelopeDesk));
        Label(palette.transform,"曲の配色  ›",12,3,239,23,13,Quiet,true);
        Label(timing.transform,"レーザー開閉  ›",12,3,239,23,13,Quiet,true);
        var mood=Label(palette.transform,"",12,24,239,30,17,Ink,true);
        var mode=Label(timing.transform,"",12,24,239,30,17,Ink,true);
        refresh.Add(()=>{if(page==Mixer){mood.text=ArmoniaMix.MoodName(show.GetSpectrum(6));mode.text=EnvelopeModes[show.GetSpectrum(7)];}});
    }

    void PalettePage(RectTransform p)
    {
        Label(p,"曲の配色",0,0,315,42,27,Ink,true);
        var follow=Choice(p,"キューの配色",350,4,182,35,()=>show.GetSpectrum(6)==0,()=>ApplySpectrum(6,0),15);
        follow.name="Mood 0";
        for(int i=1;i<=8;i++)
        {
            int mood=i;
            var b=ButtonAt(p,"",((i-1)%2)*270,63+((i-1)/2)*83,262,76,()=>ApplySpectrum(6,mood));
            b.name="Mood "+i;
            var title=Label(b.transform,ArmoniaMix.MoodName(mood),12,4,238,32,17,Ink,true);
            var swatches=new Image[3];
            for(int k=0;k<3;k++)
                swatches[k]=Box(b.transform,"Role "+k,12+(k==0?0:k==1?114:191),45,k==0?110:k==1?73:47,17,
                    ArmoniaMix.Gel(mood,100,k,Color.white));
            refresh.Add(()=>{
                if(page!=PaletteDesk)return;
                bool chosen=show.GetSpectrum(6)==mood;
                title.color=chosen?Mint:Ink;b.image.color=chosen?Selected:Pad;
                for(int role=0;role<3;role++)
                    swatches[role].color=ArmoniaMix.Gel(mood,show.GetSpectrum(16),role,Color.white);
            });
        }
        Box(p,"Palette rule",0,407,532,1,Edge);
        PatchFader(p,PaletteDesk,"Saturation","彩度",426,()=>show.GetSpectrum(16),v=>ApplySpectrum(16,v),0,100,Mint,false);
        Label(p,"配色の役割",0,491,266,29,17,Ink,true);
        string[] roles={"主色","副色","アクセント"};
        for(int i=0;i<3;i++)
        {
            int role=i;
            var swatch=Box(p,roles[i]+"サンプル",i*180,535,172,16,Quiet);
            Label(p,roles[i],i*180,557,172,28,14,Quiet);
            refresh.Add(()=>{
                if(page!=PaletteDesk)return;
                int baseGel=show.Get(16);
                var fallback=PrismColors.Gel(baseGel,show.colorScheme,role,3,Gels[Mathf.Clamp(baseGel,0,Gels.Length-1)]);
                swatch.color=ArmoniaMix.Gel(show.GetSpectrum(6),show.GetSpectrum(16),role,fallback);
            });
        }
    }

    void EnvelopePage(RectTransform p)
    {
        Label(p,"レーザー開閉",0,0,310,40,26,Ink,true);
        var read=Label(p,"",307,3,225,32,15,Mint,true,TextAnchor.MiddleRight);
        ModeRow(p,7,EnvelopeModes,52,v=>ApplySpectrum(7,v));
        var trace=Box(p,"開度モニター",0,108,532,81,Film).rectTransform;
        var graph=Rect(trace,"Aperture curve",9,7,514,65).gameObject.AddComponent<ArmoniaEnvelopeGraph>();graph.raycastTarget=false;
        refresh.Add(()=>{
            if(page!=EnvelopeDesk)return;
            int mode=show.GetSpectrum(7);
            int open=show.GetSpectrum(9),dwell=show.GetSpectrum(10),close=show.GetSpectrum(11),rest=show.GetSpectrum(12);
            read.text=mode==1?"周期 "+BeatValue(open+dwell+close+rest)+" 拍":mode==2?"固定 "+show.GetSpectrum(8)+"%":"キューの形状に追従";
            graph.Display(mode,show.GetSpectrum(8),open,dwell,close,rest,show.Beat,show.Get(21),show.Get(22));
        });
        string[] names={"開く","開いて保持","閉じる","閉じて待つ"};
        for(int i=0;i<4;i++)
        {
            int index=9+i;
            PatchFader(p,EnvelopeDesk,"Phase "+i,names[i],199+40*i,()=>show.GetSpectrum(index),
                v=>{show.SetSpectrum(7,1);ApplySpectrum(index,v);},Show.SpectrumMin[index],64,Mint,true);
        }
        PatchFader(p,EnvelopeDesk,"Held","固定開度",366,()=>show.GetSpectrum(8),v=>{show.SetSpectrum(7,2);ApplySpectrum(8,v);},0,100,Amber,false);
        Box(p,"Noise rule",0,418,532,1,Edge);
        Label(p,"光膜のノイズ",0,429,270,29,18,Ink,true);
        ModeRow(p,13,NoiseNames,468,v=>{
            if(v!=0 && show.GetSpectrum(14)==0)show.SetSpectrum(14,45);
            ApplySpectrum(13,v);
        });
        PatchFader(p,EnvelopeDesk,"Grain","ノイズ量",523,()=>show.GetSpectrum(14),v=>ApplySpectrum(14,v),0,100,FamilyInk[2],false);
        ButtonAt(p,"レーザーの最小幅・最大幅・本数を調整  ›",0,578,532,36,()=>GoPage(2),14);
    }

    static string BeatValue(int ticks)
    {return (ticks*.25f).ToString("0.##",CultureInfo.InvariantCulture);}

    void ModeRow(RectTransform p,int channel,string[] labels,float y,Action<int> choose)
    {
        float w=(532-(labels.Length-1)*6f)/labels.Length;
        for(int i=0;i<labels.Length;i++)
        {
            int value=i;
            var button=Choice(p,labels[i],(w+6f)*i,y,w,37,()=>show.GetSpectrum(channel)==value,()=>choose(value),15);
            button.name="Patch choice "+channel+" "+i;
        }
    }

    void PatchFader(RectTransform p,int tab,string id,string title,float y,Func<int> get,Action<int> set,
        int low,int high,Color tint,bool beats)
    {
        var row=Rect(p,id,0,y,532,38);
        Box(row,"Bank colour",1,9,3,20,tint);
        Label(row,title,11,0,122,37,16,Ink,true);
        var rail=Rect(row,id+" fader",136,0,261,38);
        var hit=rail.gameObject.AddComponent<Image>();hit.color=Color.clear;
        var slider=rail.gameObject.AddComponent<Slider>();
        slider.navigation=new Navigation{mode=Navigation.Mode.None};slider.minValue=low;slider.maxValue=high;slider.wholeNumbers=true;
        var track=Box(rail,"Track",5,17,251,4,Edge).rectTransform;
        var fill=Box(track,"Fill",0,0,251,4,tint).rectTransform;
        fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;fill.offsetMin=fill.offsetMax=Vector2.zero;
        var travel=Rect(rail,"Travel",5,9,251,19);
        var handle=Box(travel,"Fader cap",0,0,11,19,Ink).rectTransform;
        handle.pivot=new Vector2(.5f,.5f);handle.anchorMin=Vector2.zero;handle.anchorMax=Vector2.up;
        handle.sizeDelta=new Vector2(11,0);handle.anchoredPosition=Vector2.zero;
        slider.fillRect=fill;slider.handleRect=handle;slider.targetGraphic=handle.GetComponent<Image>();
        slider.onValueChanged.AddListener(value=>set(Mathf.RoundToInt(value)));
        var entry=Field(row,id+" value",404,1,82,35,"",false);
        entry.contentType=beats?InputField.ContentType.DecimalNumber:InputField.ContentType.IntegerNumber;
        entry.characterLimit=beats?5:3;entry.textComponent.alignment=TextAnchor.MiddleCenter;entry.textComponent.font=bold;
        entry.onEndEdit.AddListener(s=>{
            float n;
            if(float.TryParse(s.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out n) && !float.IsNaN(n))
                set(Mathf.RoundToInt(Mathf.Clamp(beats?n*4f:n,low,high)));
            entry.SetTextWithoutNotify(beats?BeatValue(get()):get().ToString());
        });
        Label(row,beats?"拍":"%",494,0,38,37,15,Quiet,true);
        refresh.Add(()=>{
            if(page!=tab)return;
            int val=get();slider.SetValueWithoutNotify(val);
            if(!entry.isFocused)entry.SetTextWithoutNotify(beats?BeatValue(val):val.ToString());
        });
    }
}

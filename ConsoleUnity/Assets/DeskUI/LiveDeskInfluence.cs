using System;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    static readonly string[] ResponseNames={"ムービングの振れ幅","レーザーの開き","レーザーの光膜","光輪のにじみ"};
    static readonly string[] ResponseNotes={"床をなぞる距離と左右の旋回","平面を保って開閉する振幅","光線の間をつなぐ膜の濃さ","灯体の周囲に広がる光"};
    static readonly string[] ResponseLooks={"標準","やわらか","輪郭くっきり"};
    static readonly int[,] ResponseGrades={{100,100,100,100},{48,58,82,70},{90,100,18,28}};
    readonly int[] previousResponse=new int[4];
    readonly int[] editedResponse=new int[4];
    int selectedResponse;
    int undoStage,undoCue;
    bool canUndoResponse;

    int ResponseLook()
    {
        for(int look=0;look<ResponseLooks.Length;look++)
        {
            bool same=true;
            for(int ch=0;ch<4;ch++)
                if(show.GetInfluence(ch)!=ResponseGrades[look,ch])same=false;
            if(same)return look;
        }
        return -1;
    }

    void RememberResponse()
    {
        for(int ch=0;ch<4;ch++)previousResponse[ch]=show.GetInfluence(ch);
        var state=show.ReadCueStatus();
        undoStage=state.Stage;undoCue=state.Current;canUndoResponse=true;
    }

    void RememberResult()
    {
        for(int ch=0;ch<4;ch++)editedResponse[ch]=show.GetInfluence(ch);
    }

    void ReadResponseStatus()
    {
        selectedResponse=ResponseLook();
        if(!canUndoResponse)return;
        if(undoStage!=cueState.Stage || undoCue!=cueState.Current)canUndoResponse=false;
        for(int ch=0;canUndoResponse && ch<4;ch++)
            if(editedResponse[ch]!=show.GetInfluence(ch))canUndoResponse=false;
    }

    void SetResponse(int ch,int value,bool remember=true,bool repaint=true)
    {
        value=Mathf.Clamp(value,0,100);
        if(show.GetInfluence(ch)==value)return;
        if(link.MonitorOnly)link.UseLocalPreview();
        if(remember)RememberResponse();
        show.SetInfluence(ch,value);
        RememberResult();
        if(repaint)Refresh();
    }

    void ApplyResponseLook(int look)
    {
        if(ResponseLook()==look)return;
        if(link.MonitorOnly)link.UseLocalPreview();
        lock(show.Gate)
        {
            RememberResponse();
            for(int ch=0;ch<4;ch++)show.SetInfluence(ch,ResponseGrades[look,ch]);
            RememberResult();
        }
        Refresh();
    }

    void RestoreResponse()
    {
        if(!canUndoResponse)return;
        if(link.MonitorOnly)link.UseLocalPreview();
        lock(show.Gate)for(int ch=0;ch<4;ch++)show.SetInfluence(ch,previousResponse[ch]);
        canUndoResponse=false;
        Refresh();
    }

    void ResponseChoices(Transform parent,float y)
    {
        for(int i=0;i<ResponseLooks.Length;i++)
        {
            int look=i;
            var key=Choice(parent,ResponseLooks[look],i*179,y,174,40,()=>selectedResponse==look,()=>ApplyResponseLook(look),16);
            key.name="Response profile "+i;
        }
    }

    void EasyMix(RectTransform p)
    {
        Label(p,"演出の効き方",0,0,260,31,19,Ink,true);
        var current=Label(p,"",255,2,143,26,14,Quiet,false,TextAnchor.MiddleRight);
        refresh.Add(()=>{if(page==0 && !pro)current.text=selectedResponse<0?"個別調整中":ResponseLooks[selectedResponse]+" を適用中";});
        ButtonAt(p,"個別に調整 ›",408,0,124,31,()=>{page=10;Refresh();},14);
        ResponseChoices(p,42);
        Label(p,"照明色",0,105,230,27,16,Ink,true);
        string[] colors={"ゴールド","ローズ","アイス","紫","シアン","白"};
        for(int i=0;i<colors.Length;i++)
        {
            int gel=i;
            var pad=Choice(p,colors[i],i*89.5f,141,84,39,()=>show.Get(16)==gel,()=>Set(16,gel),14);
            Box(pad.transform,"Gel",8,32,68,3,Gels[gel]);
        }
        Box(p,"Easy level divider",0,205,532,1,Edge);
        Fader(p,13,"明るさ",225);
        Fader(p,14,"ムービング幅",274);
        Heading(p,"フォグ",332);
        Heading(p,"ミラーボール",332,274);
        Row(p,20,new[]{"切","薄","濃"},0,365,258,40);
        Row(p,18,new[]{"切","低速","高速"},274,365,258,40);
    }

    void InfluencePage(RectTransform p)
    {
        Label(p,"演出の効き方",0,0,305,39,25,Ink,true);
        var profile=Label(p,"",307,2,225,32,16,Mint,true,TextAnchor.MiddleRight);
        refresh.Add(()=>{
            if(page!=10)return;
            profile.text=selectedResponse<0?"個別調整中":ResponseLooks[selectedResponse]+" を適用中";
        });
        Label(p,"現在のキューに掛ける割合です。100% で元の演出量になります。",0,42,532,32,15,Quiet);
        ResponseChoices(p,86);
        for(int ch=0;ch<4;ch++)ResponseStrip(p,ch,151+ch*89);
        Box(p,"Response footer divider",0,510,532,1,Edge);
        var undo=ButtonAt(p,"直前の調整に戻す",0,527,258,43,RestoreResponse,15);
        refresh.Add(()=>undo.interactable=canUndoResponse && undoStage==cueState.Stage && undoCue==cueState.Current);
        ButtonAt(p,"プリセットに保存 ›",272,527,260,43,()=>{page=9;Refresh();},15);
        Label(p,"値を直接入力するか、− と ＋ で 1% ずつ調整できます。",0,580,532,32,15,Quiet);
    }

    void ResponseStrip(RectTransform p,int channel,float y)
    {
        var row=Rect(p,"Response strip "+channel,0,y,532,85);
        Box(row,"Rule",0,0,532,1,Edge);
        var glyph=Rect(row,"出力の目安",0,13,52,51).gameObject.AddComponent<PrismResponseGlyph>();
        glyph.channel=channel;glyph.raycastTarget=false;glyph.color=Mint;
        Label(row,ResponseNames[channel],66,7,278,29,17,Ink,true);
        Label(row,ResponseNotes[channel],67,35,289,25,13,Quiet);
        var entry=Field(row,"Response value "+channel,407,8,54,36,"",false);
        entry.characterLimit=3;entry.contentType=InputField.ContentType.IntegerNumber;
        entry.textComponent.font=bold;entry.textComponent.alignment=TextAnchor.MiddleCenter;
        entry.textComponent.fontSize=19;
        entry.onEndEdit.AddListener(raw=>{
            int percent;
            if(int.TryParse(raw,out percent))SetResponse(channel,percent);
            entry.SetTextWithoutNotify(show.GetInfluence(channel).ToString());
        });
        Label(row,"%",465,8,23,36,16,Quiet,true);
        var dec=ButtonAt(row,"−",367,7,38,37,()=>SetResponse(channel,show.GetInfluence(channel)-1),19);
        var inc=ButtonAt(row,"＋",494,7,38,37,()=>SetResponse(channel,show.GetInfluence(channel)+1),18);
        dec.name="Response less "+channel;inc.name="Response more "+channel;

        // The hit region spans the whole travel, including the minimum and maximum.
        var rail=Rect(row,"Response fader "+channel,66,57,466,25);
        var hit=rail.gameObject.AddComponent<Image>();hit.color=Color.clear;
        var slider=rail.gameObject.AddComponent<PrismResponseSlider>();
        slider.minValue=0;slider.maxValue=100;slider.wholeNumbers=true;
        slider.navigation=new Navigation{mode=Navigation.Mode.None};
        var track=Box(rail,"Track",5,11,456,4,Edge).rectTransform;
        var fill=Box(track,"Fill",0,0,456,4,Mint).rectTransform;
        fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;fill.offsetMin=fill.offsetMax=Vector2.zero;
        slider.fillRect=fill;
        var travel=Rect(rail,"Travel",5,6,456,15);
        var handle=Box(travel,"Knob",0,0,9,15,Ink).rectTransform;
        handle.anchorMin=Vector2.zero;handle.anchorMax=new Vector2(0,1);handle.pivot=new Vector2(.5f,.5f);
        handle.sizeDelta=new Vector2(9,0);handle.anchoredPosition=Vector2.zero;
        slider.handleRect=handle;slider.targetGraphic=handle.GetComponent<Image>();
        slider.firstChange=RememberResponse;
        slider.onValueChanged.AddListener(value=>{slider.RememberChange();SetResponse(channel,(int)value,!slider.Dragging);});
        refresh.Add(()=>{
            if(page!=10)return;
            int percent=show.GetInfluence(channel);
            slider.SetValueWithoutNotify(percent);
            if(!entry.isFocused)entry.SetTextWithoutNotify(percent.ToString());
            dec.interactable=percent>0;inc.interactable=percent<100;
            glyph.SetLevel(percent);
        });
    }
}

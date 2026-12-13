using System;
using System.IO;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    InputField lookPath;
    Text lookResult;
    string overwritePath;
    int selectedSong=1;
    int pendingSlotAction, pendingSlotBank, pendingSlot;

    int StagedBank => cueState.Pending>=12?(cueState.Pending-12)/3:link.looks.Bank;
    int StagedPart => cueState.Pending>=12?(cueState.Pending-12)%3:link.looks.Slot;

    void StageLookRow(RectTransform panel,int y)
    {
        Heading(panel,"曲の場面",y);
        for(int i=0;i<3;i++)
        {
            int bank=i;
            Choice(panel,StageLookLibrary.Venues[i],126+i*136,y,130,30,
                ()=>StagedBank==bank,()=>RecallStagePart(bank,StagedPart),14);
            int slot=i;
            var pad=ButtonAt(panel,"",i*180,y+35,172,47,()=>RecallStagePart(StagedBank,slot));
            var caption=Label(pad.transform,"",0,0,172,42,16,Ink,true,TextAnchor.MiddleCenter);
            var gel=Box(pad.transform,"ゲル",8,40,156,2,Quiet);
            refresh.Add(()=>{
                var grade=link.looks.Get(StagedBank,slot);
                pad.interactable=grade!=null;
                bool queued=cueState.Pending>=12 && StagedPart==slot;
                caption.text=StageLookLibrary.Titles[StagedBank][slot]+(queued?"　待機":"");
                gel.color=grade==null?Quiet:Gels[grade.settings["palette"]];
                pad.image.color=queued?Standby:(StagedBank==link.looks.Bank && currentStageLook==slot)?Selected:Pad;
            });
        }
    }

    void RecallStagePart(int bank,int part)
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        if(!link.looks.Select(show,bank,part))return;
        pendingSlotAction=0;
        if(lookResult)lookResult.text=StageLookLibrary.Venues[bank]+"／"+StageLookLibrary.Titles[bank][part]+
            (show.ReadCueStatus().Pending>=12?"　キュー待機":"　選択中");
        Refresh();
    }

    void SetSavedSlot(bool restore)
    {
        int action=restore?2:1;
        if((link.looks.Modified || restore) &&
            (pendingSlotAction!=action || pendingSlotBank!=link.looks.Bank || pendingSlot!=link.looks.Slot))
        {
            pendingSlotAction=action;pendingSlotBank=link.looks.Bank;pendingSlot=link.looks.Slot;
            lookResult.text=link.looks.CurrentName+"　もう一度押すと"+(restore?"初期値に戻します":"この場面に上書きします");
            return;
        }
        try
        {
            if(restore)link.looks.Restore(show);else link.looks.Save(show);
            lookResult.text=link.looks.CurrentName+(restore?"を初期値に戻しました":"を保存しました");
        }
        catch(Exception error){lookResult.text="会場設定を保存できません　"+error.Message;}
        pendingSlotAction=0;Refresh();
    }

    void PresetPage(RectTransform panel)
    {
        StageLookRow(panel,0);
        Label(panel,"曲別セット",0,92,240,29,17,Ink,true);
        ButtonAt(panel,"呼び出す",350,88,182,34,LoadSongSet,15);
        for(int i=1;i<=8;i++)
        {
            int song=i;
            var pad=Choice(panel,ArmoniaMix.MoodName(i),((i-1)%4)*134,128+((i-1)/4)*40,129,35,
                ()=>selectedSong==song,()=>{selectedSong=song;Refresh();},13);
            pad.name="Song set "+i;
            Box(pad.transform,"主色",9,30,111,2,ArmoniaMix.Gel(song,100,0,Color.white));
        }
        Box(panel,"Preset separator",0,222,532,1,Edge);
        Heading(panel,"別会場で使うファイル",247);
        lookPath=Field(panel,"プリセットファイル",0,284,532,41,"ファイルのパス（空欄なら選択画面）",false);
        lookPath.onValueChanged.AddListener(_=>overwritePath=null);
        ButtonAt(panel,"ファイルを読込",0,343,258,49,()=>PresetFile(false),16);
        ButtonAt(panel,"現在の照明を保存",274,343,258,49,()=>PresetFile(true),16);
        var slotTitle=Label(panel,"",0,402,532,30,15,Ink,true);
        refresh.Add(()=>slotTitle.text="会場別の保存先　"+link.looks.CurrentName+(link.looks.Modified?"　登録済み":""));
        ButtonAt(panel,"この場面に登録",0,440,258,44,()=>SetSavedSlot(false),16);
        var restore=ButtonAt(panel,"この場面を初期値に戻す",274,440,258,44,()=>SetSavedSlot(true),15);
        refresh.Add(()=>restore.interactable=link.looks.Modified);
        lookResult=Label(panel,".prismlook.json を別の卓にコピーして再利用できます",0,492,532,62,15,Quiet);
        lookResult.horizontalOverflow=HorizontalWrapMode.Wrap;
        ButtonAt(panel,"シアン単色・固定開閉",0,568,258,44,()=>{
            if(link.MonitorOnly)link.UseLocalPreview();
            show.RecallStageLook(LookFile.Factory());lookResult.text="シアン単色の固定開閉を呼び出しました";Refresh();
        },15);
        ButtonAt(panel,"EASYに戻る",274,568,258,44,()=>GoPage(0),15);
    }

    void LoadSongSet()
    {
        try
        {
            string title=ArmoniaMix.MoodName(selectedSong);
            string file=selectedSong.ToString("00")+" "+title+".prismlook.json";
            var look=LookFile.Read(Path.Combine(Application.streamingAssetsPath,"Presets","Songs",file));
            if(link.MonitorOnly)link.UseLocalPreview();
            link.looks.LoadShowFile(show,look);link.SetVenueView(link.looks.Bank);pendingSlotAction=0;
            lookResult.text="曲別セットを呼び出しました　"+title;
            Refresh();
        }
        catch(Exception e){lookResult.text="曲別セットを開けません　"+e.Message;}
    }

    void PresetFile(bool save)
    {
        try
        {
            string path=lookPath.text.Trim().Trim('"');
            bool dialog=string.IsNullOrWhiteSpace(path);
            if(dialog)path=NativePicker.Preset(save);
            if(string.IsNullOrEmpty(path))return;
            path=Path.GetFullPath(path);
            if(save && !path.EndsWith(".prismlook.json",StringComparison.OrdinalIgnoreCase))
                path+=".prismlook.json";
            if(save)
            {
                if(!dialog && File.Exists(path) && overwritePath!=path)
                {overwritePath=path;lookResult.text="同名のファイルがあります。上書きするにはもう一度「現在の照明を保存」を押してください";return;}
                link.looks.Snapshot(show).Write(path,dialog || overwritePath==path);
                lookResult.text="保存しました　"+Path.GetFileName(path);
            }
            else
            {
                var next=LookFile.Read(path);
                if(link.MonitorOnly)link.UseLocalPreview();
                link.looks.LoadShowFile(show,next);
                link.SetVenueView(link.looks.Bank);
                pendingSlotAction=0;
                lookResult.text="読み込みました　"+Path.GetFileName(path);
            }
            overwritePath=null;lookPath.SetTextWithoutNotify(path);Refresh();
        }
        catch(Exception problem)
        {
            overwritePath=null;
            lookResult.text=(save?"保存できませんでした　":"読み込めませんでした　")+problem.Message;
        }
    }
}

using System;
using PrismLive.Control;
using UnityEngine;

public sealed partial class LiveDeskUI
{
    void PerformerPage(RectTransform p)
    {
        var patch=show.performers;
        Heading(p,"演者用スポット",0);
        Choice(p,"切",316,-4,99,38,()=>!patch.Enabled,()=>PatchEdit(()=>patch.Enable(false)));
        Choice(p,"点灯",421,-4,111,38,()=>patch.Enabled,()=>PatchEdit(()=>patch.Enable(true)));
        Heading(p,"出演人数",66);
        for(int i=0;i<PerformerPatch.Counts.Length;i++)
        {
            int n=i;
            Choice(p,PerformerPatch.Counts[n]+"人",n*134,101,128,59,
                ()=>patch.Enabled && patch.Formation==n,()=>PatchEdit(()=>patch.SetFormation(n)),21);
        }
        Heading(p,"照射位置",195);
        Choice(p,"立ち位置を固定",0,229,263,45,()=>patch.Enabled && !patch.Tracking,
            ()=>PatchEdit(()=>patch.SetTracking(false)),17);
        Choice(p,"演者を追尾",269,229,263,45,()=>patch.Enabled && patch.Tracking,
            ()=>PatchEdit(()=>patch.SetTracking(true)),17);
        Heading(p,"照らす演者　客席から左 → 右",310);
        Choice(p,"全員",327,304,205,40,()=>patch.Enabled && patch.Solo==0,
            ()=>PatchEdit(()=>patch.SetSolo(0)),17);
        for(int i=1;i<=5;i++)
        {
            int n=i;
            var b=Choice(p,n+"番",(n-1)*108,362,100,56,()=>patch.Enabled && patch.Solo==n,
                ()=>PatchEdit(()=>patch.SetSolo(n)),20);
            refresh.Add(()=>b.interactable=n<=PerformerPatch.Counts[patch.Formation]);
        }
        Label(p,"演者追尾はVRChat会場内のプレイヤーを対象にします。卓の模型には基準の立ち位置を表示します。",0,436,532,61,15,Quiet);
        Box(p,"Receiver rule",0,515,532,1,Edge);
        var readout=Label(p,"",0,539,532,55,16,Ink,true);
        refresh.Add(()=>readout.text=!link.Signal?"受信待ち":link.ReceivedPerformers==0?
            "受信　演者スポット切":"受信　"+link.ReceivedPerformers+"人　"+(link.ReceivedSolo==0?"全員":link.ReceivedSolo+"番")+
            "　"+(link.ReceivedTracking?"演者追尾":"固定"));
    }
    void PatchEdit(Action edit)
    {
        if(link.MonitorOnly) link.UseLocalPreview();
        lock(show.Gate) edit();
        Refresh();
    }
}

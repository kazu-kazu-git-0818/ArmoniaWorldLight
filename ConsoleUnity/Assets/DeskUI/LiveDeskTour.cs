using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    void TourTransport()
    {
        var start=ButtonAt(root,"本番スタート",540,84,139,34,()=>StartTour(true),16);
        var startText=start.GetComponentInChildren<Text>();
        start.image.color=Pad;startText.color=Ink;
        Choice(root,"進行表",685,84,78,34,()=>page==8,()=>{page=8;Refresh();},15);
        var manual=ButtonAt(root,"手動へ",769,84,93,34,()=>{show.TakeOverTour();Refresh();},15);
        refresh.Add(()=>
        {
            var state=show.ReadTour();
            startText.text=state.Playing||state.Finished?"頭から再演":link.Active?"自動進行を開始":"配信＋自動進行";
            manual.interactable=state.Playing;
        });
    }

    void StartTour(bool send)
    {
        if(link.MonitorOnly)link.UseLocalPreview();
        lock(show.Gate)
        {
            if(send && !link.Active)
            {
                ToggleOutput();
                if(!link.Active)return;
            }
            show.StartTour();
        }
        Refresh();
    }

    void TourPage(RectTransform p)
    {
        Label(p,"本番進行表",0,0,250,39,25,Ink,true);
        var count=Label(p,"",240,4,292,30,16,Mint,true,TextAnchor.MiddleRight);
        var heading=Label(p,"",0,59,532,39,18,Ink,true);
        for(int i=0;i<Show.TourPads.Length;i++)
        {
            int row=i;
            int bar=1+Show.TourBeats[i]/4;
            int end=(i+1<Show.TourBeats.Length?Show.TourBeats[i+1]:Show.TourEnd)/4;
            var stripe=Box(p,"進行 "+bar,0,117+i*55,532,50,Board);
            Label(stripe.transform,bar.ToString("00")+" – "+end.ToString("00")+" 小節",14,0,136,50,16,Quiet,true);
            Label(stripe.transform,Show.Pads[Show.TourPads[i]],156,0,241,50,20,Ink,true);
            var state=Label(stripe.transform,"",397,0,121,50,14,Mint,true,TextAnchor.MiddleRight);
            refresh.Add(()=>
            {
                if(page!=8)return;
                var pos=show.ReadTour();bool active=pos.Playing&&pos.Row==row;
                stripe.color=active?Selected:Board;
                state.text=active?"進行中":pos.Playing&&row==pos.Row+1?"次のキュー":"";
            });
        }
        ButtonAt(p,"卓内でリハーサル",0,470,258,44,()=>StartTour(false));
        ButtonAt(p,"EASYに戻る",268,470,264,44,()=>{pro=false;page=0;Refresh();});
        Label(p,"「配信＋自動進行」で送出とキュー送りを開始します。卓内リハーサルは配信前の確認に使えます。手動キューや暗転で自動送りを解除できます。",0,532,532,76,16,Quiet);
        refresh.Add(()=>
        {
            if(page!=8)return;
            var pos=show.ReadTour();
            float duration=60f*Show.TourEnd/show.Get(6);
            count.text=string.Format("16小節　{0} BPM　{1:0.#}秒",show.Get(6),duration);
            heading.text=pos.Playing?"自動進行　"+pos.Bar+" / 16小節":pos.Finished?"終演　フィナーレを保持中":"手動操作　開始待ち";
        });
    }

    string TourProgress()
    {
        var pos=show.ReadTour();
        if(!pos.Playing)return pos.Finished?"16小節終了　フィナーレを保持中":"待機なし";
        int next=pos.Row+1;
        return "自動　"+pos.Bar+"/16小節　"+(next<Show.TourPads.Length
            ?"次 "+(1+Show.TourBeats[next]/4)+"小節　"+Show.Pads[Show.TourPads[next]]
            :"フィナーレ");
    }
}

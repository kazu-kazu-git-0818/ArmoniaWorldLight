using PrismLive.Control;
using UnityEngine;

public sealed partial class LiveDeskUI
{
    static readonly string[] ArenaTargets={"奥床で交差","左の床","右の床","両袖水平","客席上アーチ","演者後方の床"};
    void ArenaPage(RectTransform p)
    {
        Heading(p,"ビームの本数",0);
        var count=Label(p,"",235,0,297,31,17,Mint,true,TextAnchor.MiddleRight);
        string[] densities={"キューに追従","16灯","36灯","64灯"};
        for(int i=0;i<densities.Length;i++)
        {
            int n=i;
            Choice(p,densities[i],i*134,44,128,49,()=>show.ArenaDensity==n,
                ()=>{if(link.MonitorOnly)link.UseLocalPreview();show.SetArenaDensity(n);Refresh();},16);
        }
        Heading(p,"ビームの構図",119);
        string[] purpose={"曲のキューで変化","扇を大きく開く","左右から交差","波を舞台床に送る","客席上に光の列を通す","両翼に光の輪を描く"};
        for(int i=0;i<6;i++)
        {
            int n=i;
            var card=ButtonAt(p,"",(i%2)*269,155+(i/2)*91,263,80,()=>
            {if(link.MonitorOnly)link.UseLocalPreview();show.SetArenaLook(n);Refresh();});
            var diagram=Rect(card.transform,"構図",10,11,71,58).gameObject.AddComponent<ArenaDiagram>();
            diagram.kind=n;diagram.color=Mint;diagram.raycastTarget=false;
            Label(card.transform,ArenaPatch.Looks[n],92,7,167,35,17,Ink,true);
            Label(card.transform,purpose[n],92,42,167,29,14,Quiet);
            SelectColor(card,()=>show.ArenaLook==n);
        }
        var target=Label(p,"",0,448,532,34,16,Ink,true);
        Label(p,"拡張ステージの上限は64灯。前後トラスの32灯も同じ操作で追従します。スポットとレーザーは別系統です。",0,493,532,60,15,Quiet);
        Box(p,"受信",0,562,532,1,Edge);
        var received=Label(p,"",0,572,532,38,15,Ink,true);
        refresh.Add(()=>
        {
            if(page!=7)return;
            int extra=ArenaPatch.Extra(show.ArenaDensity,show.Get(10));
            int upper=PrismRearScore.Count(show.ArenaDensity,show.Get(10));
            count.text="主灯 "+(8+extra)+" ＋ トラス "+upper+" ＝ 最大 "+(8+extra+upper)+"灯";
            target.text="レーザーの着地点　"+ArenaTargets[Mathf.Clamp(show.Get(11),0,5)];
            received.text=!link.Signal?"配信の受信待ち":link.ReceivedVersion<4?"受信 PL"+link.ReceivedVersion+"　基本8灯":
                "受信 PL"+link.ReceivedVersion+"　"+(8+ArenaPatch.Extra(link.ReceivedDensity,link.ReceivedCue)+PrismRearScore.Count(link.ReceivedDensity,link.ReceivedCue))+"灯　"+ArenaPatch.Looks[link.ReceivedArenaLook];
        });
    }
}

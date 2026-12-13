using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    static string MotionCaption(LookFile look)
    {
        if(look==null)return "プリセットなし";
        return MotionTitle(look.settings["cue"],look.settings["orbit"]);
    }

    static int TurnLength(int cue,int orbit,int period)
    {
        period=Mathf.Clamp(period,0,3);
        return PrismShowMotion.IsSection(cue,orbit)?PrismShowMotion.SectionBeats(cue,period):BeatsPerTurn[period];
    }

    static string MotionTitle(int cue,int orbit)
    {
        if(cue==1 && orbit==2)return "太い光で床をなぞる";
        if(cue==4 && orbit==4)return "左右旋回 → 全面へ";
        if(orbit==0)return "固定照射";
        return Turns[Mathf.Clamp(orbit,0,Turns.Length-1)];
    }

    void PerformanceSections(RectTransform parent)
    {
        for(int i=0;i<StageLookLibrary.Venues.Length;i++)
        {
            int room=i;
            var key=Choice(parent,StageLookLibrary.Venues[i],i*180,0,172,33,
                ()=>StagedBank==room,()=>RecallStagePart(room,StagedPart),15);
            key.name="Song venue "+room;
        }
        for(int i=0;i<3;i++)
        {
            int part=i;
            var button=ButtonAt(parent,"",i*180,42,172,110,()=>RecallStagePart(StagedBank,part));
            button.name="Song section "+part;
            var stripe=Box(button.transform,"Gel",0,0,4,110,Quiet);
            var state=Label(button.transform,"",12,6,148,21,12,Quiet,true);
            var title=Label(button.transform,"",12,32,156,35,20,Ink,true);
            var motion=Label(button.transform,"",12,72,154,28,13,Quiet);
            refresh.Add(()=>
            {
                int bank=StagedBank,id=3*bank+part;
                var grade=link.looks.Get(bank,part);
                bool pending=cueState.Pending==12+id;
                bool live=cueState.Stage==id;
                button.interactable=grade!=null;
                title.text=StageLookLibrary.Titles[bank][part];
                motion.text=MotionCaption(grade);
                stripe.color=grade==null?Quiet:Gels[Mathf.Clamp(grade.settings["palette"],0,Gels.Length-1)];
                state.text=pending?"待機  →  あと "+Mathf.Max(1,Mathf.CeilToInt((float)cueState.RemainingBeats))+" 拍":
                    live?(currentStageLook==part?"●  本番中":"●  本番中・調整"):grade!=null && grade.settings["orbit"]>0?
                    TurnLength(grade.settings["cue"],grade.settings["orbit"],grade.settings["orbitPeriod"])+" 拍 / 周":"";
                state.color=pending?Amber:live?Mint:Quiet;
                motion.color=pending||live?Ink:Quiet;
                button.image.color=pending?Standby:live?Selected:Pad;
            });
        }
    }
}
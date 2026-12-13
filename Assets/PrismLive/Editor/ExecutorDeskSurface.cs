using System.IO;
using System.Linq;
using UdonSharpEditor;
using UnityEngine;
using UnityEngine.UI;

public static class ExecutorDeskSurface
{
    static readonly Color Base=new Color32(17,25,33,255), Frame=new Color32(35,48,58,255),
        Key=new Color32(58,74,86,255), Brass=new Color32(127,82,42,255), Jade=new Color32(23,106,90,255);

    public static bool Install(ConductorPanel p)
    {
        if(p.executorDeck)return Expand(p);
        var u=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        var desk=(RectTransform)p.fixtureDesk.transform;
        var strip=(RectTransform)desk.Find("Executor");
        p.executorReadout.rectTransform.sizeDelta=new Vector2(464,32);
        Image B(RectTransform parent,string id,string txt,int x,int y,int w,int h,Color color,int fs=17)
            =>ConductorSurface.Button(parent,u,id,txt,x,y,w,h,color,fs);
        B(strip,"_ExecutorOpen","パッド卓  ›",638,3,170,31,Jade,16);
        var face=ConductorSurface.Area(desk,"Executor banks",0,0,1224,584,Base);
        face.GetComponent<Image>().raycastTarget=true;p.executorDeck=face.gameObject;
        ConductorSurface.Label(face,"パッド卓",16,5,170,52,30);
        p.executorDeckStatus=ConductorSurface.Label(face,"",184,9,575,44,19);
        B(face,"_ExecutorAssign","ASSIGN  割当",780,8,191,44,Brass);
        B(face,"_ExecutorClose","灯体卓へ戻る",981,8,224,44,Key);
        var pads=ConductorSurface.Area(face,"Playback",14,64,1196,265,Frame);
        p.executorBanks=new[]{B(pads,"_ExecutorBankA","BANK   A",10,7,152,41,Jade,19),
            B(pads,"_ExecutorBankB","BANK   B",170,7,152,41,Key,19)};
        p.executorHint=ConductorSurface.Label(pads,"キーを押して実行",342,7,840,41,18);
        p.executorPads=new Image[8];p.executorPadNames=new Text[8];
        for(int i=0;i<8;i++)
        {
            int x=10+i%4*296,y=58+i/4*99;
            Image pad=B(pads,"_ExecutorPad"+(i+1),"…",x,y,287,89,Key,19);
            p.executorPads[i]=pad;p.executorPadNames[i]=pad.GetComponentInChildren<Text>();
            p.executorPadNames[i].horizontalOverflow=HorizontalWrapMode.Wrap;
        }
        var help=ConductorSurface.Area(face,"Playback legend",14,339,1196,229,Frame);
        ConductorSurface.Label(help,"演奏時の操作",18,12,355,50,24);
        ConductorSurface.Label(help,"CUE   記録した軌道・灯体・フェードを呼出     /     HOLD・RESUME   ムービングの軌道を停止・再開",18,68,1160,43,19);
        ConductorSurface.Label(help,"FIXTURE   1 灯を選択     /     LOCATE   選択灯の基準角     /     TAKE   下書きを出力",18,117,1160,41,19);
        ConductorSurface.Label(help,"割当は自分用に保存されます。会場のキュー記録は灯体卓の RECORD を使います。",18,168,1160,42,18);
        var assign=ConductorSurface.Area(face,"Assign a key",14,339,1196,229,Frame);
        assign.GetComponent<Image>().raycastTarget=true;p.executorAssignArea=assign.gameObject;
        ConductorSurface.Label(assign,"② 機能を選択",12,3,165,42,18);
        p.executorFamilies=new[]{B(assign,"_ExecutorCueList","CUE",177,4,106,39,Key),
            B(assign,"_ExecutorFixtureList","灯体番号",290,4,131,39,Key),B(assign,"_ExecutorFunctionList","卓機能・空",428,4,143,39,Key)};
        p.executorPrevious=B(assign,"_ExecutorPrev","‹",859,4,96,39,Key,25).GetComponent<Button>();
        p.executorPageNumber=ConductorSurface.Label(assign,"1 / 1",960,4,104,39,18,true);
        p.executorFollowing=B(assign,"_ExecutorFollowing","›",1069,4,115,39,Key,25).GetComponent<Button>();
        p.executorChoices=new Image[8];p.executorChoiceNames=new Text[8];
        for(int i=0;i<8;i++)
        {
            var key=B(assign,"_ExecutorChoice"+(i+1),"…",12+i%4*296,55+i/4*51,284,44,Key);
            p.executorChoices[i]=key;p.executorChoiceNames[i]=key.GetComponentInChildren<Text>();
        }
        ConductorSurface.Label(assign,"割当中はパッドを押しても再生しません。",12,165,598,46,17);
        B(assign,"_ExecutorCancel","キャンセル",648,166,206,47,Key);
        p.executorSave=B(assign,"_ExecutorSave","③ 割当を確定",864,166,320,47,Jade,19).GetComponent<Button>();
        assign.gameObject.SetActive(false);face.gameObject.SetActive(false);
        Expand(p);return true;
    }

    static bool Expand(ConductorPanel p)
    {
        if(p.executorFamilies!=null && p.executorFamilies.Length==7)return false;
        var u=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        var area=(RectTransform)p.executorAssignArea.transform;
        string[] ids={"_ExecutorCueList","_ExecutorFixtureList","_ExecutorFunctionList","_ExecutorLookList",
            "_ExecutorPaletteList","_ExecutorGoboList","_ExecutorWashList"};
        string[] names={"CUE","灯体","卓機能","ルック","配色","ゴボ","ウォッシュ"};
        var buttons=new Image[7];
        for(int i=0;i<buttons.Length;i++)
        {
            int x=171+i*97;
            if(i<3)
            {
                buttons[i]=p.executorFamilies[i];ConductorSurface.MoveButton(buttons[i],names[i],x,4,91,39,16);
            }
            else buttons[i]=ConductorSurface.Button(area,u,ids[i],names[i],x,4,91,39,Key,16);
        }
        p.executorFamilies=buttons;
        var note=area.Find("割当中はパッドを押しても再生しません。");
        if(note)note.gameObject.SetActive(false);
        ConductorSurface.Button(area,u,"_ExecutorExample","本番パッド例",12,166,225,47,Key,17);
        ConductorSurface.Button(area,u,"_ExecutorVenue","会場設定に戻す",246,166,225,47,Key,17);
        return true;
    }

    public static void Verify(ConductorPanel p,string path)
    {
        bool Has<T>(T[] values,int length) where T:Object =>
            values!=null && values.Length==length && values.All(o=>o);
        if(!p.executorDeck || !p.executorAssignArea || !p.executorDeckStatus || !p.executorHint || !p.executorSave ||
           !p.executorFollowing || !p.executorPrevious || !p.executorPageNumber ||
           !Has(p.executorPads,8) || !Has(p.executorPadNames,8) || !Has(p.executorChoices,8) ||
           !Has(p.executorChoiceNames,8) || !Has(p.executorBanks,2) || !Has(p.executorFamilies,7) ||
           !p.executorAssignArea.transform.Find("_ExecutorExample") || !p.executorAssignArea.transform.Find("_ExecutorVenue") ||
           p.executorDeck.activeSelf || !p.fixtureDesk.transform.Find("Executor/_ExecutorOpen"))
            throw new InvalidDataException("Incomplete playback pads "+path);
    }
}

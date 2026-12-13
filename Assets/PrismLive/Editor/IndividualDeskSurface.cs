using System.IO;
using UdonSharpEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;

public static class IndividualDeskSurface
{
    static readonly Color Shell=new Color32(17,25,34,255), Plate=new Color32(28,40,51,255),
        Key=new Color32(52,69,84,255), Teal=new Color32(19,99,87,255), Copper=new Color32(126,78,43,255);
    public static bool Install(ConductorPanel p)
    {
        if(p.individualPage){bool columns=InstallColumns(p);return EnsembleDeskSurface.Install(p) || columns;}
        var u=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        var home=(RectTransform)p.livePage.transform.Find("Programmer");
        void Fit(string id,string name,int x,int w){ConductorSurface.MoveButton(home.Find(id).GetComponent<Image>(),name,x,1,w,34,15);}
        Fit("_OpenOptics","光学",105,56);Fit("_ShowLooks","プリセット",165,82);Fit("_OpenPro","精密軌道",251,79);
        Fit("_OpenFixtureDesk","グループ卓",334,88);Fit("_MotionHold","動きを停止",550,126);
        ConductorSurface.Button(home,u,"_IndividualOpen","個灯仕込み",426,1,120,34,Teal);
        var desk=(RectTransform)p.fixtureDesk.transform;
        p.modeReadout.rectTransform.sizeDelta=new Vector2(148,48);
        ConductorSurface.Button(desk,u,"_IndividualOpen","個灯仕込み",344,5,121,38,Teal);
        // Background entry must stay behind both full-screen sheets.
        desk.Find("_IndividualOpen").SetSiblingIndex(2);
        var face=ConductorSurface.Area(desk,"Individual fixtures",0,0,1224,584,Shell);
        p.individualPage=face.gameObject;face.GetComponent<Image>().raycastTarget=true;
        Image B(RectTransform area,string id,string name,int x,int y,int w,int h,Color colour,int fs=17)
            =>ConductorSurface.Button(area,u,id,name,x,y,w,h,colour,fs);
        ConductorSurface.Label(face,"個灯仕込み",16,2,170,49,26);
        p.individualState=ConductorSurface.Label(face,"BLIND",190,3,300,47,18);
        B(face,"_IndividualArm","BLIND / LIVE",490,7,147,37,Copper);
        p.individualTake=B(face,"_IndividualTake","TAKE   反映",646,7,146,37,Teal).GetComponent<Button>();
        B(face,"_IndividualPads","実行パッド",801,7,165,37,Key);
        B(face,"_IndividualBack","グループ卓へ",975,7,232,37,Key);
        var sheet=ConductorSurface.Area(face,"Fixture sheet",12,52,519,409,Plate);
        ConductorSurface.Label(sheet,"灯体      PAN      TILT        R/G/B        INT",15,2,493,34,17);
        p.individualCells=new Text[8];p.individualKeys=new Image[8];
        for(int i=0;i<8;i++){
            var row=B(sheet,"_IndividualRow"+i,"·",10,38+i*40,499,36,Key,18);
            p.individualKeys[i]=row;p.individualCells[i]=row.GetComponentInChildren<Text>();
        }
        B(sheet,"_IndividualPrev","‹   前の8灯",10,365,244,35,Key);
        B(sheet,"_IndividualNext","次の8灯   ›",261,365,248,35,Key);
        var enc=ConductorSurface.Area(face,"Encoders",539,52,673,409,Plate);
        p.individualFocus=ConductorSurface.Label(enc,"FIXTURE",13,2,423,37,22);
        B(enc,"_IndividualZero","0 %",463,5,89,32,Key);B(enc,"_IndividualFull","100 %",559,5,101,32,Key);
        string[] names={"PAN","TILT","RED","GREEN","BLUE","DIMMER","CUE FADE"};
        p.individualFaders=new Slider[7];p.individualValues=new Text[7];
        for(int i=0;i<7;i++){
            int y=42+i*37;
            B(enc,"_IndividualCell"+i,names[i],12,y,115,32,Key,15);
            var f=PrismPanelBuilder.Place(enc,"Encoder "+i,137,y,425,32);
            var hit=f.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,.045f);
            PrismPanelBuilder.Box(f,"Rail",9,14,407,5,Shell).raycastTarget=false;
            var slider=f.gameObject.AddComponent<Slider>();slider.wholeNumbers=true;
            slider.maxValue=i<2?180:i<5?255:100;slider.navigation=new Navigation{mode=Navigation.Mode.None};
            var zone=PrismPanelBuilder.Place(f,"Travel",9,3,407,26);
            var cap=new GameObject("Cap",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            cap.rectTransform.SetParent(zone,false);cap.rectTransform.sizeDelta=new Vector2(13,0);
            cap.color=new Color32(134,217,198,255);cap.raycastTarget=false;slider.handleRect=cap.rectTransform;slider.targetGraphic=cap;
            UnityEventTools.AddStringPersistentListener(slider.onValueChanged,u.SendCustomEvent,"_IndividualFader"+i);
            p.individualFaders[i]=slider;p.individualValues[i]=ConductorSurface.Label(enc,"·",566,y,95,32,17,true);
        }
        B(enc,"_IndividualMinus","−1",12,307,73,36,Key);B(enc,"_IndividualPlus","+1",92,307,73,36,Key);
        B(enc,"_IndividualMark","現在値を指定",172,307,155,36,Teal);
        B(enc,"_IndividualInherit","選択属性を継承へ",334,307,325,36,Key);
        string[] ev={"Red","Amber","Mint","Blue","White"}, labels={"赤","琥珀","ミント","青","白"};
        Color[] colours={new Color32(158,44,56,255),Copper,Teal,new Color32(49,77,158,255),new Color32(91,100,111,255)};
        for(int i=0;i<5;i++)B(enc,"_Individual"+ev[i],labels[i],12+i*131,354,124,39,colours[i]);
        var cues=ConductorSurface.Area(face,"Cue memory",12,469,1200,103,Plate);
        p.individualCue=ConductorSurface.Label(cues,"CUE",12,1,1170,35,18);
        p.individualSlots=new Image[8];
        for(int i=0;i<8;i++)p.individualSlots[i]=B(cues,"_IndividualSlot"+i,(i+1).ToString(),12+i*75,41,68,50,Key,20);
        p.individualRecord=B(cues,"_IndividualStore","RECORD   記録",626,41,266,50,Copper,19).GetComponent<Button>();
        p.individualGo=B(cues,"_IndividualGo","GO   呼び出し",901,41,285,50,Teal,20).GetComponent<Button>();
        face.gameObject.SetActive(false);InstallColumns(p);EnsembleDeskSurface.Install(p);return true;
    }
    static bool InstallColumns(ConductorPanel p)
    {
        if(p.individualColumns!=null && p.individualColumns.Length==32 && p.individualColumns[31])return false;
        var grid=(RectTransform)p.individualPage.transform.Find("Fixture sheet");
        var heading=grid.GetChild(0).GetComponent<Text>();
        int[] left={8,75,160,241,415},width={57,75,75,164,75};
        string[] names={"灯体","PAN","TILT","R / G / B","INT"};
        void Position(Text t,int leftEdge,int y,int span,int height){
            t.rectTransform.anchoredPosition=new Vector2(leftEdge,-y);t.rectTransform.sizeDelta=new Vector2(span,height);t.alignment=TextAnchor.MiddleCenter;
        }
        Position(heading,left[0]+10,2,width[0],34);heading.text=names[0];
        for(int c=1;c<5;c++)ConductorSurface.Label(grid,names[c],left[c]+10,2,width[c],34,16,true);
        p.individualColumns=new Text[32];p.individualChips=new Image[8];
        for(int i=0;i<8;i++){
            var key=p.individualKeys[i].rectTransform;
            Position(p.individualCells[i],left[0],0,width[0],36);
            for(int c=1;c<5;c++)
                p.individualColumns[i*4+c-1]=ConductorSurface.Label(key,"·",left[c],0,width[c],36,18,true);
            p.individualChips[i]=PrismPanelBuilder.Box(key,"Colour sample",241,11,12,14,Teal);
            p.individualChips[i].raycastTarget=false;p.individualChips[i].enabled=false;
        }
        return true;
    }
    public static void Verify(ConductorPanel p,string path)
    {
        if(!p.individualPage || p.individualPage.activeSelf || p.individualFaders.Length!=7 ||
            p.individualCells.Length!=8 || p.individualColumns.Length!=32 || !p.individualColumns[31] || p.individualSlots.Length!=8 || !p.individualTake || !p.individualGo)
            throw new InvalidDataException("Individual fixture sheet incomplete in "+path);
        EnsembleDeskSurface.Verify(p,path);
    }
}

using System.IO;
using UdonSharpEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;

public static class FixtureDeskSurface
{
    static readonly Color Base=new Color32(16,23,31,255), Plate=new Color32(29,40,50,255), Key=new Color32(48,63,74,255),
        Green=new Color32(22,104,87,255), Gold=new Color32(126,78,41,255), Track=new Color32(11,19,24,255);

    public static bool Install(GameObject root)
    {
        var p=root.GetComponentInChildren<ConductorPanel>(true);
        if(!p)return false;
        if(p.fixtureDesk)
        {
            bool changed=!p.releaseButton || !p.fixtureHoldButton;
            if(changed)AddRelease(p);
            changed=ExecutorDeskSurface.Install(p) || changed;
            changed=IndividualDeskSurface.Install(p) || changed;
            if(changed)ConductorSurface.Copy(p);
            return changed;
        }
        var u=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        var live=(RectTransform)p.livePage.transform;
        var home=(RectTransform)live.Find("Programmer");
        void Home(string id,string label,int x,int width){ConductorSurface.MoveButton(home.Find(id).GetComponent<Image>(),label,x,1,width,34,15);}
        Home("_OpenOptics","光学",107,79);Home("_ShowLooks","プリセット",191,101);
        Home("_OpenPro","精密モーション",297,130);Home("_MotionHold","動きを停止",551,125);
        ConductorSurface.Button(home,u,"_OpenFixtureDesk","灯体操作卓",432,1,114,34,Green,16);
        var detail=(RectTransform)p.programPage.transform;
        ConductorSurface.Button(detail,u,"_OpenFixtureDesk","灯体卓",910,6,94,38,Green,16);
        var desk=ConductorSurface.Area(live,"Fixture console",8,3,1224,584,Base);
        p.fixtureDesk=desk.gameObject;desk.GetComponent<Image>().raycastTarget=true;
        Image B(RectTransform parent,string id,string title,int x,int y,int width,int height,Color color,int size=16)
            =>ConductorSurface.Button(parent,u,id,title,x,y,width,height,color,size);
        ConductorSurface.Label(desk,"灯体操作卓",16,0,180,48,26);
        p.modeReadout=ConductorSurface.Label(desk,"BLIND",197,0,276,48,18);
        p.liveArmKey=B(desk,"_FixtureArm","BLIND → LIVE",470,5,157,38,Gold);
        p.takeButton=B(desk,"_FixtureTake","TAKE   反映",634,5,142,38,Green).GetComponent<Button>();
        B(desk,"_FixtureRead","出力読込",783,5,110,38,Key);
        B(desk,"_FixtureDetails","波形・位相",900,5,130,38,Key);
        B(desk,"_FixtureExit","ライブ卓へ",1037,5,170,38,Key);
        var bank=ConductorSurface.Area(desk,"Fixture selection",12,51,574,396,Plate);
        ConductorSurface.Label(bank,"FIXTURE",12,0,103,36,18);
        p.fixtureReadout=ConductorSurface.Label(bank,"",122,0,438,36,16);
        p.operationKeys=new Image[3];
        string[] mode={"置換","追加 ＋","除外 −"}; string[] commands={"_FixtureReplace","_FixtureAdd","_FixtureRemove"};
        for(int i=0;i<3;i++)p.operationKeys[i]=B(bank,commands[i],mode[i],12+93*i,41,89,36,Key);
        p.thruKey=B(bank,"_FixtureThru","THRU",292,41,84,36,Gold);
        B(bank,"_FixtureAll","全灯",380,41,84,36,Key);B(bank,"_FixtureClear","クリア",468,41,91,36,Key);
        p.fixtureKeys=new Image[34];
        int[] first={1,7,19},last={6,18,34},startY={84,154,258};
        string[] bars={"A   メイン","B   補助","C   後方トラス"};
        for(int group=0;group<3;group++)
        {
            ConductorSurface.Label(bank,bars[group],12,startY[group],365,23,15);
            for(int id=first[group];id<=last[group];id++)
            {
                int slot=id-first[group];
                p.fixtureKeys[id-1]=B(bank,"_Fixture"+id,id.ToString("00"),12+slot%8*69,startY[group]+24+slot/8*35,64,32,Key);
            }
        }
        B(bank,"_FixtureGroup","グループ選択に戻す",12,362,239,29,Key,15);
        B(bank,"_FixtureLocate","LOCATE   基準照準",264,362,295,29,Green,15);
        var axes=ConductorSurface.Area(desk,"Position and fade",595,51,617,396,Plate);
        ConductorSurface.Label(axes,"POSITION  /  TIME",12,0,330,38,18);
        p.axisKeys=new Image[6];p.axisValues=new Text[6];p.axisFaders=new Slider[6];
        string[] names={"PAN 中心","TILT 中心","PAN 振幅","TILT 振幅","適用量","FADE"};
        for(int i=0;i<6;i++)
        {
            int x=9+i*100;
            p.axisKeys[i]=B(axes,"_DeskAxis"+i,names[i],x,41,95,32,Key,15);
            var rect=PrismPanelBuilder.Place(axes,"Fader "+i,x+8,82,79,178);
            var touch=rect.gameObject.AddComponent<Image>();touch.color=new Color(0,0,0,.035f);
            PrismPanelBuilder.Box(rect,"Rail",37,8,6,163,Track).raycastTarget=false;
            for(int tick=0;tick<=4;tick++)
                PrismPanelBuilder.Box(rect,"Tick "+tick,19,9+40*tick,12,2,Key).raycastTarget=false;
            var slider=rect.gameObject.AddComponent<Slider>();
            var travel=PrismPanelBuilder.Place(rect,"Travel",9,9,61,160);
            var cap=new GameObject("Cap",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            cap.rectTransform.SetParent(travel,false);cap.rectTransform.sizeDelta=new Vector2(0,14);
            cap.color=i==5?new Color32(244,179,102,255):new Color32(133,221,202,255);
            cap.raycastTarget=false;slider.handleRect=cap.rectTransform;
            slider.direction=Slider.Direction.BottomToTop;slider.wholeNumbers=true;slider.minValue=0;
            slider.maxValue=i<2?180:i<4?90:100;slider.targetGraphic=cap;
            slider.navigation=new Navigation{mode=Navigation.Mode.None};
            UnityEventTools.AddStringPersistentListener(slider.onValueChanged,u.SendCustomEvent,"_DeskFader"+i);
            p.axisFaders[i]=slider;
            p.axisValues[i]=ConductorSurface.Label(axes,"—",x,264,95,34,20,true);
        }
        p.editorReadout=ConductorSurface.Label(axes,"",14,306,580,34,16);
        B(axes,"_FixtureMinus","−",12,349,126,40,Key,22);
        p.fineKey=B(axes,"_FixtureFine","FINE   微調整",145,349,227,40,Key,17);
        B(axes,"_FixturePlus","＋",380,349,212,40,Key,22);
        var exec=ConductorSurface.Area(desk,"Executor",12,455,1200,117,Plate);
        ConductorSurface.Label(exec,"EXECUTOR",12,0,150,32,18);
        p.executorReadout=ConductorSurface.Label(exec,"",165,0,1000,32,16);
        p.executorNames=new Text[8];p.executorKeys=new Image[8];
        for(int i=0;i<8;i++)
        {
            var button=B(exec,"_Executor"+i,(i+1).ToString(),12+i*85,40,79,58,Key,21);
            p.executorKeys[i]=button;p.executorNames[i]=button.GetComponentInChildren<Text>();
        }
        p.storeButton=B(exec,"_FixtureStore","RECORD",705,40,137,58,Gold).GetComponent<Button>();
        p.goButton=B(exec,"_FixtureGo","GO",849,40,143,58,Green,21).GetComponent<Button>();
        p.nextButton=B(exec,"_FixtureNext","GO NEXT  ›",999,40,188,58,Green,20).GetComponent<Button>();
        AddRelease(p);ExecutorDeskSurface.Install(p);IndividualDeskSurface.Install(p);
        desk.gameObject.SetActive(false);ConductorSurface.Copy(p);return true;
    }
    static void AddRelease(ConductorPanel p)
    {
        var row=(RectTransform)p.fixtureDesk.transform.Find("Executor");
        p.executorReadout.rectTransform.sizeDelta=new Vector2(640,32);
        if(!p.fixtureHoldButton)p.fixtureHoldButton=ConductorSurface.Button(row,UdonSharpEditorUtility.GetBackingUdonBehaviour(p.desk),"_MotionHold","HOLD  軌道停止",818,3,173,31,Key,15).GetComponent<Button>();
        if(p.releaseButton)return;
        p.releaseButton=ConductorSurface.Button(row,UdonSharpEditorUtility.GetBackingUdonBehaviour(p),"_FixtureRelease","RELEASE   解除",998,3,189,31,Key,15).GetComponent<Button>();
    }
    public static void Verify(ConductorPanel p,string path)
    {
        if(!p.fixtureDesk || p.fixtureKeys.Length!=34 || p.axisFaders.Length!=6 || p.executorKeys.Length!=8 ||
           !p.nextButton || !p.releaseButton || !p.fixtureHoldButton || !p.livePage.transform.Find("Programmer/_OpenFixtureDesk") || p.fixtureDesk.activeSelf)
            throw new InvalidDataException("Incomplete fixture console: "+path);
        ExecutorDeskSurface.Verify(p,path);IndividualDeskSurface.Verify(p,path);
    }
}

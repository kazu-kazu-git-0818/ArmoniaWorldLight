using System;
using System.IO;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

public static class EnsembleDeskSurface
{
    static readonly Color Plate=new Color32(28,40,51,255), Key=new Color32(52,69,84,255),
        Accent=new Color32(125,221,197,255), Teal=new Color32(19,99,87,255);

    public static bool Install(ConductorPanel p)
    {
        if(p.groupEncoders)return InstallPages(p);
        var face=(RectTransform)p.individualPage.transform;
        var u=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        var list=(RectTransform)face.Find("Fixture sheet");var enc=(RectTransform)face.Find("Encoders");
        void Lower(RectTransform rt){rt.anchoredPosition=new Vector2(rt.anchoredPosition.x,-99);rt.localScale=new Vector3(1f,.885f,1f);}
        Lower(list);Lower(enc);
        p.singleEncoders=enc.gameObject;p.encoderNames=new Text[7];
        for(int i=0;i<7;i++)p.encoderNames[i]=enc.Find("_IndividualCell"+i).GetComponentInChildren<Text>(true);
        var headers=list.GetComponentsInChildren<Text>(true).Where(t=>t.transform.parent==list).ToArray();
        p.ensembleHeadings=new[]{headers.Single(t=>t.text=="PAN"),headers.Single(t=>t.text=="TILT")};
        p.familyHint=ConductorSurface.Label(enc,"",14,49,640,49,17);
        p.familyHint.gameObject.SetActive(false);
        Image B(RectTransform target,string action,string title,int x,int y,int w,int h,Color colour,int size=17)
            =>ConductorSurface.Button(target,u,action,title,x,y,w,h,colour,size);
        var tabs=ConductorSurface.Area(face,"Fixture families",12,50,1200,43,Plate);
        string[] events={"_EnsembleMover","_EnsembleWash","_EnsembleBar","_EnsembleLaser"};
        string[] types={"ムービング","ウォッシュ","LEDバー","レーザー"};
        p.familyKeys=new Image[4];
        for(int i=0;i<4;i++)p.familyKeys[i]=B(tabs,events[i],types[i],5+141*i,3,136,36,Key);
        p.groupModeName=B(tabs,"_EnsembleGroup","グループノブへ",579,3,258,36,Teal).GetComponentInChildren<Text>();
        p.memberName=B(tabs,"_EnsembleMember","M01   グループ内",848,3,345,36,Key).GetComponentInChildren<Text>();
        var group=ConductorSurface.Area(face,"Family encoders",539,99,673,362,Plate);
        p.groupEncoders=group.gameObject;
        p.groupScope=ConductorSurface.Label(group,"",13,1,645,42,23);
        p.groupKnobs=new Slider[3];p.groupValues=new Text[3];p.knobNames=new Text[3];p.knobNeedles=new RectTransform[3];
        var sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        string[] names={"色相シフト","グループ光量","軌道の振幅"};
        for(int i=0;i<3;i++){
            int x=9+220*i;
            p.knobNames[i]=ConductorSurface.Label(group,names[i],x,42,212,33,18,true);
            var dial=PrismPanelBuilder.Place(group,"Knob "+i,x+43,79,126,126);
            var hit=dial.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,.02f);
            var circle=PrismPanelBuilder.Box(dial,"Encoder wheel",14,14,98,98,new Color32(63,85,97,255));
            circle.sprite=sprite;circle.raycastTarget=false;
            var centre=PrismPanelBuilder.Place(dial,"Angle",63,63,0,0);
            var marker=PrismPanelBuilder.Box(centre,"Index",-3,-44,6,25,Accent);
            marker.raycastTarget=false;p.knobNeedles[i]=centre;
            for(int j=0;j<=12;j++){
                var tick=PrismPanelBuilder.Place(dial,"Scale",63,63,0,0);
                tick.localRotation=Quaternion.Euler(0,0,135-j*22.5f);
                PrismPanelBuilder.Box(tick,"Tick",-1,-60,2,j%3==0?9:5,j%3==0?Accent:Key).raycastTarget=false;
            }
            var slider=dial.gameObject.AddComponent<Slider>();slider.direction=Slider.Direction.BottomToTop;
            slider.wholeNumbers=true;slider.minValue=0;slider.maxValue=i==0?240:200;
            var track=PrismPanelBuilder.Place(dial,"Travel",0,4,126,118);
            var handle=new GameObject("Position",typeof(RectTransform)).GetComponent<RectTransform>();handle.SetParent(track,false);
            handle.sizeDelta=Vector2.zero;slider.handleRect=handle;slider.targetGraphic=hit;
            slider.navigation=new Navigation{mode=Navigation.Mode.None};
            UnityEventTools.AddStringPersistentListener(slider.onValueChanged,u.SendCustomEvent,"_GroupKnob"+i);
            p.groupKnobs[i]=slider;
            p.groupValues[i]=ConductorSurface.Label(group,"",x,202,211,35,22,true);
            B(group,"_GroupMinus"+i,"−",x,242,54,38,Key,22);
            B(group,"_GroupReset"+i,"基準値",x+60,242,92,38,Key,16);
            B(group,"_GroupPlus"+i,"＋",x+158,242,54,38,Key,22);
        }
        ConductorSurface.Label(group,"上下ドラッグで調整",13,303,195,40,15);
        B(group,"_EnsembleIncludeAll","全灯をグループ内へ",215,305,217,41,Teal,16);
        B(group,"_EnsembleExcludeAll","全灯をグループ外へ",441,305,219,41,Key,16);
        group.gameObject.SetActive(false);InstallPages(p);
        return true;
    }
    static bool InstallPages(ConductorPanel p)
    {
        if(p.ensembleRange)return false;
        var grid=(RectTransform)p.individualPage.transform.Find("Fixture sheet");
        var u=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        p.ensemblePrev=grid.Find("_IndividualPrev").GetComponent<Button>();p.ensembleNext=grid.Find("_IndividualNext").GetComponent<Button>();
        ConductorSurface.MoveButton(p.ensemblePrev.GetComponent<Image>(),"‹",10,365,40,35,22);
        ConductorSurface.MoveButton(p.ensembleNext.GetComponent<Image>(),"›",469,365,40,35,22);
        p.ensembleRange=ConductorSurface.Label(grid,"",12,365,496,35,16,true);
        p.ensemblePages=new Image[9];
        for(int i=0;i<9;i++)p.ensemblePages[i]=ConductorSurface.Button(grid,u,"_EnsemblePage"+i,(i*8+1).ToString("00"),55+i*46,365,41,35,Key,16);
        return true;
    }
    public static void Verify(ConductorPanel p,string path)
    {
        if(!p.groupEncoders || p.groupEncoders.activeSelf || p.familyKeys.Length!=4 || p.groupKnobs.Length!=3 ||
            p.ensemblePages.Length!=9 || !p.ensembleRange || !p.knobNeedles[2] || !p.ensembleHeadings[1] || p.groupKnobs.Any(k=>k.onValueChanged.GetPersistentEventCount()!=1))
            throw new InvalidDataException("Incomplete multi-family fixture sheet in "+path);
    }
}

using System;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

public static class ConductorSurface
{
    static readonly Color Face=new Color32(16,24,31,255),Plate=new Color32(29,40,49,255),Key=new Color32(44,59,69,255),
        Ink=new Color32(234,242,243,255),Mute=new Color32(171,195,199,255),Green=new Color32(28,107,98,255),Amber=new Color32(150,81,35,255);
    static readonly Color[] Gels={new Color32(246,246,244,255),new Color32(255,59,77,255),new Color32(255,141,49,255),
        new Color32(255,220,66,255),new Color32(126,242,79,255),new Color32(24,209,144,255),new Color32(44,218,246,255),
        new Color32(67,139,255,255),new Color32(99,86,243,255),new Color32(177,107,255,255),new Color32(247,72,184,255),new Color32(255,173,168,255)};
    static Font Font => AssetDatabase.LoadAssetAtPath<Font>("Assets/PrismLive/Fonts/NotoSansJP-Bold.otf");
    internal static RectTransform Area(RectTransform p,string n,int x,int y,int w,int h,Color c)
        =>PrismPanelBuilder.Box(p,n,x,y,w,h,c).rectTransform;
    internal static Text Label(RectTransform p,string s,int x,int y,int w,int h,int size,bool center=false)
    {
        var t=PrismPanelBuilder.Place(p,s,x,y,w,h).gameObject.AddComponent<Text>();
        t.text=s;t.font=Font;t.fontSize=size;t.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;t.color=Ink;
        t.supportRichText=false;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Overflow;
        t.verticalOverflow=VerticalWrapMode.Truncate;return t;
    }
    internal static Image Button(RectTransform p,UdonBehaviour u,string ev,string s,int x,int y,int w,int h,Color c,int fs=16)
    {
        var box=PrismPanelBuilder.Box(p,ev,x,y,w,h,c);box.raycastTarget=true;
        var b=box.gameObject.AddComponent<Button>();b.targetGraphic=box;b.navigation=new Navigation{mode=Navigation.Mode.None};
        if(s.Length>0)Label(box.rectTransform,s,0,0,w,h,fs,true);
        UnityEventTools.AddStringPersistentListener(b.onClick,u.SendCustomEvent,ev);return box;
    }
    static Image[] Buttons(RectTransform face,UdonBehaviour u,string action,string[] names,int x,int y,int width,int h,int per,int size=16)
    {
        var keys=new Image[names.Length];
        for(int i=0;i<keys.Length;i++) keys[i]=Button(face,u,"_"+action+i,names[i],x+(i%per)*width,y+(i/per)*(h+4),width-4,h,Key,size);
        return keys;
    }
    static void Fader(ConductorPanel panel,UdonBehaviour u,int index,string name,RectTransform box,int x,int y,int width,int max,bool optical=false)
    {
        Label(box,name,x,y,94,36,18);var rect=PrismPanelBuilder.Place(box,"Slider "+name,x+100,y,width-167,36);
        var touch=rect.gameObject.AddComponent<Image>();touch.color=new Color(0,0,0,.001f);touch.raycastTarget=true;
        var track=PrismPanelBuilder.Box(rect,"Track",6,15,width-179,6,Mute);
        var slider=rect.gameObject.AddComponent<Slider>();slider.wholeNumbers=true;slider.minValue=0;slider.maxValue=max;
        var handleZone=PrismPanelBuilder.Place(rect,"Travel",7,2,width-181,32);
        var thumb=new GameObject("Thumb",typeof(RectTransform),typeof(Image)).GetComponent<Image>();thumb.color=new Color32(108,222,196,255);
        thumb.raycastTarget=false;thumb.rectTransform.SetParent(handleZone,false);thumb.rectTransform.sizeDelta=new Vector2(12,0);slider.handleRect=thumb.rectTransform;
        slider.targetGraphic=thumb;slider.navigation=new Navigation{mode=Navigation.Mode.None};
        UnityEventTools.AddStringPersistentListener(slider.onValueChanged,u.SendCustomEvent,(optical?"_Optical":"_Fader")+index);
        var value=Label(box,"—",x+width-64,y,62,36,18,true);
        if(optical){panel.opticalFaders[index]=slider;panel.opticalValues[index]=value;}
        else {panel.faders[index]=slider;panel.values[index]=value;}
    }
    internal static void Copy(UdonSharp.UdonSharpBehaviour proxy)
    {
        UdonSharpEditorUtility.CopyProxyToUdon(proxy); EditorUtility.SetDirty(proxy);
        var target=UdonSharpEditorUtility.GetBackingUdonBehaviour(proxy);EditorUtility.SetDirty(target);
        if(PrefabUtility.IsPartOfPrefabInstance(proxy)){PrefabUtility.RecordPrefabInstancePropertyModifications(target);PrefabUtility.RecordPrefabInstancePropertyModifications(proxy);}
    }
    public static bool FinishOpticalDetails(GameObject root)
    {
        var p=root.GetComponentInChildren<ConductorPanel>(true);
        if(!p || !p.opticsPanel || (p.apertureModeKeys!=null && p.apertureModeKeys.Length==3))return false;
        var optics=(RectTransform)p.opticsPanel.transform;
        var panel=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        foreach(var item in optics.GetComponentsInChildren<Text>(true)){
            if(item.text=="エッジ")item.text="芯の太さ";
            if(item.text=="コア")item.text="芯の強さ";
        }
        p.apertureModeKeys=Buttons(optics,panel,"Envelope",new[]{"キュー","自動開閉","開度固定"},174,77,139,40,3,17);
        Copy(p);return true;
    }
    public static bool InstallOpticalDetails(GameObject root)
    {
        var p=root.GetComponentInChildren<ConductorPanel>(true);
        if(!p || p.opticsPanel)return false;
        var panel=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        var live=(RectTransform)p.livePage.transform;
        var program=(RectTransform)live.Find("Programmer");
        Button(program,panel,"_OpenOptics","光学詳細",107,1,137,34,Key,17);
        var optics=Area(live,"Optical details",8,3,1224,584,Face);
        p.opticsPanel=optics.gameObject;
        Label(optics,"光学詳細",16,6,600,52,27);
        Button(optics,panel,"_CloseOptics","照明卓に戻る",968,10,233,46,Key,19);
        Label(optics,"平面レーザー",22,77,470,42,22);
        Label(optics,"ゴボ・配色・受光",621,77,500,42,22);
        p.opticalFaders=new Slider[11];p.opticalValues=new Text[11];
        string[] labels={"開く時間","開き保持","閉じる時間","閉じ保持","固定開度","ノイズ量","ゴボ濃度","芯の太さ","芯の強さ","彩度","アバター"};
        for(int i=0;i<11;i++){
            Fader(p,panel,i,labels[i],optics,i<6?22:621,148+(i<6?i:i-6)*66,575,i<4?64:100,true);
            if(i==0||i==2)p.opticalFaders[i].minValue=1;
        }
        optics.gameObject.SetActive(false);Copy(p);return true;
    }
    public static bool InstallPalettes(GameObject root)
    {
        var p=root.GetComponentInChildren<ConductorPanel>(true);
        if(!p)return false;
        if(p.palettePanel)
        {
            bool changed=false;
            for(int id=0;id<ShowPalettes.Count;id++)
            {
                if(ShowPalettes.Mode(id)!=3)continue;
                var card=p.palettePatternKeys[id].rectTransform;
                if(card.Find("色 "+PaletteCardInk.SampleCount(id)))continue;
                PaintPaletteBand(card,id);
                var caption=card.GetComponentsInChildren<Text>(true).Single(t=>t.text!=ShowPalettes.Name(id));
                caption.text=PaletteCardInk.Caption(id);
                EditorUtility.SetDirty(caption);
                if(PrefabUtility.IsPartOfPrefabInstance(caption))PrefabUtility.RecordPrefabInstancePropertyModifications(caption);
                changed=true;
            }
            return changed;
        }
        var receiver=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        var live=(RectTransform)p.livePage.transform;
        var program=(RectTransform)live.Find("Programmer");
        program.Find("配色").gameObject.SetActive(false);
        Button(program,receiver,"_OpenPalettes","配色集 24",12,249,130,39,Green,19);
        for(int i=0;i<p.countKeys.Length;i++)
        {
            var key=p.countKeys[i].rectTransform;
            key.anchoredPosition=new Vector2(151+i*65,-251);
            key.sizeDelta=new Vector2(61,34);
            key.GetComponentInChildren<Text>().rectTransform.sizeDelta=key.sizeDelta;
        }
        for(int i=0;i<12;i++)((RectTransform)program.Find("_Swatch"+i)).anchoredPosition=new Vector2(12+i*56,-296);
        foreach(var key in p.modeKeys){
            var rect=key.rectTransform;
            rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-339);
        }
        p.paletteStatus=Label(program,"現在の配色　キュー配色",12,376,665,27,15);

        var page=Area(live,"Colour palette library",8,3,1224,584,Face);
        p.palettePanel=page.gameObject;
        // The full background catches hand rays in the gutters so the live desk
        // underneath cannot receive a click while the library is open.
        page.GetComponent<Image>().raycastTarget=true;
        Label(page,"配色パターン",15,7,270,49,27);
        p.palettePageStatus=Label(page,"会場卓",310,7,633,49,19);
        Button(page,receiver,"_ClosePalettes","照明卓に戻る",970,7,236,47,Key,20);
        p.palettePatternKeys=new Image[ShowPalettes.Count];
        for(int g=0;g<ShowPalettes.GroupCount;g++)
        {
            int y=65+g*86;
            Label(page,ShowPalettes.GroupName(g),13,y,153,77,19);
            for(int n=0;n<ShowPalettes.PerGroup;n++)
            {
                int id=g*ShowPalettes.PerGroup+n;
                var key=Button(page,receiver,"_Palette"+id,"",167+n*262,y,253,78,Key);
                p.palettePatternKeys[id]=key;
                var card=key.rectTransform;
                PaintPaletteBand(card,id);
                Label(card,ShowPalettes.Name(id),9,20,237,32,21);
                var mode=Label(card,PaletteCardInk.Caption(id),9,51,237,23,15);
                mode.color=Mute;
            }
        }
        page.gameObject.SetActive(false);
        Copy(p);
        return true;
    }
    static void PaintPaletteBand(RectTransform card,int id)
    {
        int count=PaletteCardInk.SampleCount(id);
        for(int i=0;i<count;i++)
        {
            int x=8+i*237/count,edge=8+(i+1)*237/count;
            string name="色 "+(i+1);
            var existing=(RectTransform)card.Find(name);
            Color ink=PaletteCardInk.Sample(id,i);
            if(!existing){Area(card,name,x,7,edge-x,12,ink);continue;}
            existing.anchoredPosition=new Vector2(x,-7);
            existing.sizeDelta=new Vector2(edge-x,12);
            var image=existing.GetComponent<Image>();image.color=ink;
            if(PrefabUtility.IsPartOfPrefabInstance(existing)){
                PrefabUtility.RecordPrefabInstancePropertyModifications(existing);
                PrefabUtility.RecordPrefabInstancePropertyModifications(image);
            }
        }
    }
    public static bool InstallWashDesk(GameObject root)
    {
        var panel = root.GetComponentInChildren<ConductorPanel>(true);
        if (!panel || (panel.floorPeriodKeys != null && panel.floorPeriodKeys.Length == 2 &&
            panel.washKeys != null && panel.washKeys.Length == 6)) return false;

        var program = (RectTransform)panel.livePage.transform.Find("Programmer");
        var keys = UdonSharpEditorUtility.GetBackingUdonBehaviour(panel);
        var desk = UdonSharpEditorUtility.GetBackingUdonBehaviour(panel.desk);
        var names = new[]{"キュー", "奇数・偶数", "左右交互", "左 → 右", "中央 → 外", "拍で点滅"};
        var wash = new Image[names.Length];
        Label(program,"ウォッシュ",12,498,99,39,17);
        for (int i = 0; i < wash.Length; i++)
        {
            int x = 113 + i * 96;
            if (i < panel.washKeys.Length)
            {
                wash[i] = panel.washKeys[i];
                MoveButton(wash[i], names[i], x, 500, 92, 36, 15);
            }
            else wash[i] = Button(program,keys,"_Wash"+i,names[i],x,500,92,36,Key,15);
        }
        panel.washKeys=wash;
        Label(program,"歌・床軌道",350,157,94,39,16);
        panel.floorPeriodKeys = new Button[2];
        panel.floorPeriodLabels = new Text[2];
        for(int i=0;i<2;i++)
        {
            var key=Button(program,desk,i==0?"_Floor32":"_Floor64",
                i==0?"32拍 / 15秒":"64拍 / 30秒",448+118*i,159,114,34,Key,15);
            panel.floorPeriodKeys[i]=key.GetComponent<Button>();
            panel.floorPeriodLabels[i]=key.GetComponentInChildren<Text>();
        }
        MoveButton(program.Find("_Cast3").GetComponent<Image>(),"3人スポット",12,544,134,34,16);
        MoveButton(program.Find("_Cast5").GetComponent<Image>(),"5人スポット",153,544,134,34,16);
        panel.venueInputKey=program.Find("_InputLocal").GetComponent<Image>();
        panel.videoInputKey=program.Find("_InputVideo").GetComponent<Image>();
        MoveButton(panel.venueInputKey,"現在の光で会場操作",302,544,212,34,16);
        MoveButton(panel.videoInputKey,"配信で操作",521,544,159,34,16);

        panel.source.fontSize=14;
        // Local controls receive input only while the venue is writing the live state.
        // Navigation, target selection and changing the input source remain reachable.
        string[] navigation={"_InputLocal","_InputVideo","_OpenPalettes","_ShowLooks","_OpenOptics",
            "_ClosePalettes","_CloseLooks","_CloseOptics","_Floor32","_Floor64"};
        var writes=panel.livePage.GetComponentsInChildren<Selectable>(true)
            .Where(s=>!navigation.Contains(s.name) && !s.name.StartsWith("_Group") && !s.name.StartsWith("_Slot")).ToList();
        foreach(var n in new[]{"_LookIntro","_LookVerse","_LookChorus","_Blackout","_Restore"})
            writes.Add(panel.transform.Find(n).GetComponent<Button>());
        panel.liveWriteControls=writes.ToArray();
        Copy(panel);
        return true;
    }
    internal static void MoveButton(Image key,string title,int x,int y,int width,int height,int fontSize)
    {
        var rect=key.rectTransform;
        rect.anchoredPosition=new Vector2(x,-y);
        rect.sizeDelta=new Vector2(width,height);
        var text=key.GetComponentInChildren<Text>(true);
        text.text=title;
        text.fontSize=fontSize;
        text.rectTransform.sizeDelta=rect.sizeDelta;
        foreach(var obj in new UnityEngine.Object[]{rect,text,text.rectTransform})
        {
            EditorUtility.SetDirty(obj);
            if(PrefabUtility.IsPartOfPrefabInstance(obj))PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
        }
    }
    public static bool InstallFocus(GameObject root)
    {
        var p=root.GetComponentInChildren<ConductorPanel>(true);
        if(!p || p.libraryPanel) return false;
        var panel=UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        var desk=UdonSharpEditorUtility.GetBackingUdonBehaviour(p.desk);
        var live=(RectTransform)p.livePage.transform;
        var program=(RectTransform)live.Find("Programmer");
        p.motionKeys[3].GetComponentInChildren<Text>(true).text="点灯　左 → 右";
        Button(program,panel,"_ShowLooks","プリセット　30",253,1,201,34,Green,18);
        p.holdKey=Button(program,desk,"_MotionHold","動きを停止",462,1,212,34,Key,18);
        p.holdLabel=p.holdKey.GetComponentInChildren<Text>();
        var library=Area(live,"Preset library",8,3,1224,584,Face);
        p.libraryPanel=library.gameObject;
        Label(library,"曲のプリセット",16,7,470,52,27);
        Button(library,panel,"_CloseLooks","照明卓に戻る",968,10,233,46,Key,19);
        string[] groups={"歌・バラード","ポップ","ロック","ダンス","フィナーレ"};
        Color[] inks={new Color32(70,85,116,255), new Color32(124,72,97,255),
            new Color32(58,84,115,255),new Color32(56,99,103,255),new Color32(108,85,57,255)};
        for(int g=0;g<5;g++)
        {
            int x=12+g*242;
            Label(library,groups[g],x,77,230,44,21,true);
            for(int row=0;row<6;row++){
                int id=g*6+row;
                Button(library,panel,"_Focus"+id,FocusLooks.Name(id),x,130+row*72,234,62,inks[g],20);
            }
        }
        library.gameObject.SetActive(false);
        Copy(p); return true;
    }
    public static bool Polish(GameObject root)
    {
        var p=root.GetComponentInChildren<ConductorPanel>(true);
        if(p.noiseReadouts!=null && p.noiseReadouts.Length==7)return false;
        var shell=(RectTransform)p.transform;
        p.pageKeys=new[]{"_Live","_URL","_Banks","_FX"}.Select(n=>shell.Find(n).GetComponent<Image>()).ToArray();
        var left=(RectTransform)shell.Find("Live/Families");
        left.Find("光量　ノイズ　軸幅").gameObject.SetActive(false);
        string[] titles={"光量","ノイズ","軸幅"};
        for(int j=0;j<3;j++)Label(left,titles[j],142+j*59,4,58,32,15,true);
        p.noiseReadouts=new Text[7];p.widthReadouts=new Text[7];
        for(int row=0;row<7;row++)
        {
            int i=(row+6)%7,y=39+row*44;
            var number=p.rows[i];number.rectTransform.anchoredPosition=new Vector2(142,-y);number.rectTransform.sizeDelta=new Vector2(58,39);
            number.alignment=TextAnchor.MiddleCenter;number.text="100%";
            p.noiseReadouts[i]=Label(left,"0%",201,y,58,39,17,true);
            p.widthReadouts[i]=Label(left,"50%",260,y,58,39,17,true);
        }
        var r=(RectTransform)shell.Find("Live/Programmer");
        r.Find("レーザー本数").GetComponent<Text>().fontSize=15;
        var d=UdonSharpEditorUtility.GetBackingUdonBehaviour(p.desk);
        Label(r,"Bloom",390,406,80,39,17);
        Button(r,d,"_Bloom0","切",463,408,57,34,Key);
        Button(r,d,"_Bloom2","中",526,408,57,34,Key);
        Button(r,d,"_Bloom4","強",589,408,80,34,Key);
        Copy(p);return true;
    }
    public static void Install(GameObject root)
    {
        var desk=root.GetComponentInChildren<PrismDesk>(true);
        var list=root.GetComponentsInChildren<Canvas>(true);
        var board=(RectTransform)list.Single(c=>c.name=="Lighting Console").transform;
        // A nested kit inherits the console from its rig.
        if(board.Find("Conductor"))return;
        var oldCast=(RectTransform)list.Single(c=>c.name=="Cast and effects console").transform;
        var video=(RectTransform)list.Single(c=>c.name=="Video Link Console").transform;
        var panelRoot=Area(board,"Conductor",0,0,1240,655,Face);
        var panel=panelRoot.gameObject.AddUdonSharpComponent<ConductorPanel>();
        panel.desk=desk;panel.swatches=Gels;panel.idle=Key;panel.chosen=Green;panel.running=new Color32(42,122,91,255);panel.hot=Amber;
        panel.oldConsole=(RectTransform)board.Find("Surface");panel.oldCast=(RectTransform)oldCast.Find("Surface");panel.oldVideo=(RectTransform)video.Find("Surface");
        panel.oldConsole.gameObject.SetActive(false);oldCast.gameObject.SetActive(false);video.gameObject.SetActive(false);
        foreach(var obj in new[]{panel.oldConsole.gameObject,oldCast.gameObject,video.gameObject})
            if(PrefabUtility.IsPartOfPrefabInstance(obj))PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
        var u=UdonSharpEditorUtility.GetBackingUdonBehaviour(panel);var d=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
        Label(panelRoot,"Armonia",16,4,140,48,29);
        panel.source=Label(panelRoot,"会場卓",155,5,167,45,16);panel.source.color=Mute;
        Button(panelRoot,d,"_LookIntro","イントロ",325,8,84,40,Key);
        Button(panelRoot,d,"_LookVerse","歌",413,8,65,40,Key);
        Button(panelRoot,d,"_LookChorus","サビ",482,8,65,40,Key);
        Button(panelRoot,d,"_Blackout","暗転",557,8,69,40,Amber);Button(panelRoot,d,"_Restore","復帰",630,8,65,40,Key);
        Button(panelRoot,u,"_Live","照明卓",715,8,96,40,Green);
        Button(panelRoot,u,"_URL","配信・URL",815,8,126,40,Key);
        Button(panelRoot,u,"_Banks","キュー詳細",945,8,136,40,Key);Button(panelRoot,u,"_FX","演出詳細",1085,8,138,40,Key);
        var live=Area(panelRoot,"Live",0,56,1240,599,Face);panel.livePage=live.gameObject;
        var url=Area(panelRoot,"URL page",0,56,1240,599,Face);panel.urlPage=url.gameObject;
        Label(url,"配信・映像入力",32,12,520,40,25);
        panel.urlHost=PrismPanelBuilder.Place(url,"Transport",32,67,1050,500);
        var details=Area(panelRoot,"Advanced page",0,56,1240,599,Face);panel.detailPage=details.gameObject;
        panel.mainHost=PrismPanelBuilder.Place(details,"Cue settings",50,15,1130,580);
        panel.castHost=PrismPanelBuilder.Place(details,"Effects",350,16,600,580);
        url.gameObject.SetActive(false);details.gameObject.SetActive(false);
        var left=Area(live,"Families",12,5,503,584,Plate);
        Label(left,"灯種",12,4,118,32,19);Label(left,"光量　ノイズ　軸幅",145,4,203,32,15);
        Label(left,"電源",327,4,71,32,15,true);Label(left,"高速点滅",400,4,97,32,15,true);
        string[] names={"ムービング","ウォッシュ","レーザー","LEDバー","ブラインダー","演者スポット","全体"};
        panel.powerLabels=new Text[7];panel.flashLabels=new Text[7];panel.rows=new Text[7];panel.selectKeys=new Image[7];panel.powerKeys=new Image[7];panel.flashKeys=new Image[7];
        for(int row=0;row<7;row++)
        {
            int i=(row+6)%7,y=39+row*44;
            panel.selectKeys[i]=Button(left,u,"_Group"+i,names[i],8,y,129,39,Key);
            panel.rows[i]=Label(left,"100      0     50",145,y,177,39,17);
            panel.powerKeys[i]=Button(left,u,"_Power"+i,"ON",328,y,69,39,Green);
            panel.flashKeys[i]=Button(left,u,"_Strobe"+i,"STROBE",401,y,94,39,Key,14);
            panel.powerLabels[i]=panel.powerKeys[i].GetComponentInChildren<Text>();panel.flashLabels[i]=panel.flashKeys[i].GetComponentInChildren<Text>();
        }
        panel.selectedName=Label(left,"全体の調整",12,351,480,36,22);
        panel.faders=new Slider[6];panel.values=new Text[6];
        Fader(panel,u,0,"光量",left,14,393,475,100);Fader(panel,u,1,"ノイズ",left,14,440,475,100);
        Fader(panel,u,2,"軸幅",left,14,487,475,100);
        Label(left,"アバター受光",14,535,162,37,17);
        Button(left,d,"_AvatarLightLess","−",186,535,72,37,Key,22);Button(left,d,"_AvatarLightMore","＋",264,535,72,37,Key,22);
        panel.avatar=Label(left,"100%",346,535,128,37,18,true);
        var right=Area(live,"Programmer",524,5,704,584,Plate);
        Label(right,"動き",12,2,85,34,20);
        panel.motionKeys=Buttons(right,u,"Motion",new[]{"キュー","左右スイング","上下スイング","左右ウェーブ","上下ウェーブ","手前奥ウェーブ","オービット","スポット"},10,37,171,34,4,16);
        Fader(panel,u,4,"水平角",right,12,115,335,180);Fader(panel,u,5,"垂直角",right,353,115,335,180);
        Fader(panel,u,3,"レーザー本数",right,12,158,340,32);
        panel.washKeys=Buttons(right,u,"Wash",new[]{"曲に従う","交互","左右交代"},353,159,112,34,3);
        Label(right,"床のゴボ",12,203,122,32,18);
        panel.goboKeys=Buttons(right,u,"Gobo",new[]{"開放","リング","スリット","ブレイク","花弁"},130,202,112,34,5);
        Label(right,"配色",12,251,71,32,20);
        panel.countKeys=Buttons(right,u,"Count",new[]{"キュー","1色","2色","3色"},92,251,78,34,4);
        panel.paletteKeys=Buttons(right,u,"Slot",new[]{"A","B","C"},435,251,82,34,3);
        var swatches=Buttons(right,u,"Swatch",Enumerable.Repeat("",12).ToArray(),12,302,56,34,12);
        for(int i=0;i<12;i++)swatches[i].color=Gels[i];
        panel.modeKeys=Buttons(right,u,"Mode",new[]{"固定","ウェーブ","ブレス","レインボー"},12,352,169,36,4);
        Label(right,"テンポ",12,405,85,41,21);panel.tempo=Label(right,"128 BPM  →  128",100,405,275,41,22);
        Button(right,u,"_TempoMinus10","−10",12,455,76,40,Key);Button(right,d,"_BpmDown","−1",94,455,69,40,Key);
        Button(right,d,"_BpmUp","＋1",169,455,69,40,Key);Button(right,u,"_TempoPlus10","＋10",244,455,75,40,Key);
        Button(right,d,"_Tap","TAP",330,455,111,40,Key);Button(right,d,"_SetBpm","SET・頭から",448,455,228,40,Green,20);
        Button(right,d,"_Cast3","3人スポット",12,526,167,40,Key);
        Button(right,d,"_Cast5","5人スポット",184,526,167,40,Key);
        Button(right,d,"_InputLocal","会場卓を使う",366,526,153,40,Key);Button(right,d,"_InputVideo","配信に戻す",524,526,152,40,Key);
        Copy(panel);PrismBundle.BindCompiledPrograms(root);
    }
}

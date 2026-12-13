using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;

public static class PrismCastPanel
{
    public static void Build(Transform root,PrismDesk desk)
    {
        var go=new GameObject("Cast and effects console",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster),typeof(VRCUiShape));
        var panel=(RectTransform)go.transform;
        panel.SetParent(root,false);
        panel.localPosition=new Vector3(-1.96f,1.10f,-6.98f);
        panel.localRotation=Quaternion.Euler(23,-18,0);
        panel.localScale=Vector3.one*.00185f;
        panel.sizeDelta=new Vector2(790,905);
        go.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
        var trigger=go.GetComponent<BoxCollider>();
        if(!trigger) trigger=go.AddComponent<BoxCollider>();
        trigger.isTrigger=true; trigger.size=new Vector3(790,905,1);trigger.center=Vector3.forward*.5f;
        PrismPanelDepth.Fit(panel);
        var face=PrismPanelBuilder.Box(panel,"Surface",0,0,790,905,new Color(.048f,.07f,.095f)).rectTransform;
        var font=AssetDatabase.LoadAssetAtPath<Font>("Assets/PrismLive/Fonts/NotoSansJP-Bold.otf");
        var udon=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
        Text Label(string title,float x,float y,float width,float height,int size) {
            var t=PrismPanelBuilder.Place(face,title,x,y,width,height).gameObject.AddComponent<Text>();
            t.font=font;t.text=title;t.fontSize=size;t.color=new Color(.86f,.92f,.96f);t.raycastTarget=false;
            t.alignment=TextAnchor.MiddleLeft;return t;
        }
        Image Key(string title,string action,float x,float y,float width) {
            var image=PrismPanelBuilder.Box(face,"Key"+action,x,y,width,47,new Color(.105f,.15f,.20f));
            var text=Label(title,x,y,width,47,20);
            text.rectTransform.SetParent(image.transform,false);
            text.rectTransform.anchoredPosition=Vector2.zero;
            text.alignment=TextAnchor.MiddleCenter;
            image.raycastTarget=true;
            var btn=image.gameObject.AddComponent<Button>();btn.targetGraphic=image;
            btn.navigation=new Navigation{mode=Navigation.Mode.None};
            UnityEventTools.AddStringPersistentListener(btn.onClick,udon.SendCustomEvent,action);
            return image;
        }
        var surface=face;
        desk.castTab=Key("ステージ演出","_CastTab",20,15,178);
        desk.ribbonTab=Key("バー・配色","_RibbonTab",207,15,178);
        Key("会場卓を使う","_InputLocal",400,15,170);Key("配信に戻す","_InputVideo",580,15,188);
        face=PrismPanelBuilder.Place(surface,"演者・ビーム",0,0,790,905);
        desk.castSurface=face.gameObject;
        desk.castStatus=Label("立ち位置",20,77,377,40,22);
        desk.spotKey=Key("スポット 入切","_SpotToggle",400,74,170);
        desk.followKey=Key("立ち位置／追尾","_SpotTrack",580,74,188);
        desk.castKeys=new Image[4];int[] sizes={1,2,3,5};
        for(int i=0;i<4;i++) desk.castKeys[i]=Key(sizes[i]+"人","_Cast"+sizes[i],20+i*190,131,176);
        desk.memberKeys=new Image[6];
        for(int i=0;i<6;i++) desk.memberKeys[i]=Key(i==0?"全員":i+"番",i==0?"_Everyone":"_Member"+i,20+i*126,190,116);
        Label("特効",20,256,160,34,21);
        string[] labels={"紙吹雪","ミストジェット","星明かり","足元チェイス"};
        desk.fxKeys=new Image[4];
        for(int i=0;i<4;i++) desk.fxKeys[i]=Key(labels[i],"_Fx"+i,20+i*190,298,176);
        desk.opticsStatus=Label("ビーム",20,362,748,44,18);
        Key("形 ◀","_ShapeBack",20,416,171); Key("形 ▶","_ShapeNext",201,416,171);
        Key("膜 −","_FilmLess",400,416,171); Key("膜 ＋","_FilmMore",586,416,181);
        Key("最小幅 −","_LowLess",20,474,171); Key("最小幅 ＋","_LowMore",201,474,171);
        Key("最大幅 −","_HighLess",400,474,171); Key("最大幅 ＋","_HighMore",586,474,181);
        Key("ムーバーの旋回","_OrbitNext",20,535,352); Key("一周の拍数","_PeriodNext",400,535,367);
        Label("ビーム灯数",20,647,146,42,19);
        desk.arenaDensityKeys=new Image[4]; string[] caps={"キュー連動","8灯","20灯","32灯"};
        for(int i=0;i<4;i++) desk.arenaDensityKeys[i]=Key(caps[i],"_ArenaDensity"+i,167+i*151,646,143);
        Label("ビームの隊形",20,700,700,36,19);
        desk.arenaPatternKeys=new Image[6]; string[] banks={"自動","扇","交差","波","天井回廊","クラウン"};
        for(int i=0;i<6;i++) desk.arenaPatternKeys[i]=Key(banks[i],"_ArenaPattern"+i,20+i*126,737,117);
        desk.orbitStatus=Label("旋回",20,593,748,43,20);
        face=PrismPanelBuilder.Place(surface,"バー・配色・レーザー",0,0,790,905);
        desk.ribbonSurface=face.gameObject;
        Label("LEDバー",20,86,715,45,29);
        Label("舞台前の横列と、両袖の縦列を操作",20,137,745,40,22);
        desk.barKeys=new Image[4];
        string[] modes={"常灯","ストロボ","左 → 右","下 → 上"};
        for(int i=0;i<modes.Length;i++)desk.barKeys[i]=Key(modes[i],"_Bar"+i,20+i*190,200,177);
        desk.flashKey=Key("白フラッシュ（単発）","_FlashOnce",20,264,367);
        Label("1回押すと、点灯中のパターンに戻ります",400,264,375,47,17);
        Label("光のにじみ",20,340,740,40,23);
        desk.bloomKeys=new Image[5];
        for(int i=0;i<5;i++)desk.bloomKeys[i]=Key(i*25+"%","_Bloom"+i,20+i*152,391,142);
        Label("灯体の配色",20,468,740,40,23);
        desk.schemeKeys=new Image[4];
        string[] schemes={"キューの色","単色","類似3色","虹色"};
        for(int i=0;i<4;i++)desk.schemeKeys[i]=Key(schemes[i],"_Color"+i,20+i*190,519,177);
        Label("平面レーザー",20,602,740,44,26);
        Key("2本＋光の膜","_TwinVeil",20,660,367);
        Label("中央卓で本数と照射先を選択",400,660,370,47,19);
        Key("固定開閉を呼び出す","_EaseHold",20,731,286);
        Key("周期を変更","_EasePeriod",322,731,173);
        desk.easeStatus=Label("呼び出して固定開閉",509,731,262,47,16);
        face.gameObject.SetActive(false);
        face=surface;
        desk.stageLookKeys=new[] {
            Key("イントロ・薄明","_LookIntro",20,795,240),
            Key("歌・群青","_LookVerse",274,795,240),
            Key("サビ・琥珀","_LookChorus",528,795,240)
        };
        Key("本番開始／頭から","_TourStart",20,849,242);
        Key("手動引継ぎ","_TourTakeover",271,849,170);
        desk.tourStatus=Label("会場卓　手動",458,849,318,47,18);
        PrismInfluencePanel.Bind(desk);
    }
}

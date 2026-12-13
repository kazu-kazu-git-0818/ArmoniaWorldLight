using UnityEditor;
using UnityEngine;
using VRC.Udon;

internal static class PaletteCardInk
{
    public static int SampleCount(int id)
    {
        return ShowPalettes.Mode(id)==3?25:ShowPalettes.ColorCount(id);
    }

    public static Color Sample(int id,int strip)
    {
        bool rainbow=ShowPalettes.Mode(id)==3;
        int rgb=ShowPalettes.RGB(id,rainbow?0:strip);
        Color ink=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        if(!rainbow)return ink;
        Color.RGBToHSV(ink,out float hue,out float saturation,out float value);
        return Color.HSVToRGB(Mathf.Repeat(hue+strip/24f,1f),Mathf.Max(.66f,saturation),value);
    }

    public static string Caption(int id)
    {
        int mode=ShowPalettes.Mode(id);
        if(mode==3)return "A色起点・虹一周";
        return ShowPalettes.ColorCount(id)+"色　"+(mode==0?"固定":mode==1?"ウェーブ":"ブレス");
    }
}

internal sealed class ArmoniaEditorMixer
{
    static readonly string[] Families={"ムービング","ウォッシュ","レーザー","LED バー","ブラインダー","演者スポット","全体"};
    static readonly string[] Motion={"キュー","左右スイング","上下スイング","点灯　左 → 右","上下ウェーブ","手前奥ウェーブ","オービット","スポット"};
    static readonly string[] ColorMode={"固定","ウェーブ","ブレス","虹"};
    static readonly string[] PaletteSize={"キュー","1 色","2 色","3 色"};
    static readonly string[] Moods={"キュー","琥珀のバラード","夕映え","深夜のジャズ","青い余韻","ミントポップ","キャンディポップ","ネオンロック","月光"};
    static readonly string[] Envelopes={"キュー","開いて保持して閉じる","開度を固定"};
    static readonly string[] Grains={"なし","霧","筋","波紋","乱流"};
    static readonly string[] Washes={"キュー","奇数・偶数","左右交互","左 → 右","中央 → 外","拍で点滅"};
    static readonly string[] Exchange={"通常","4拍ずつ","2拍ずつ","1拍ずつ","左右交互・2拍"};
    static readonly string[] Times={"開く","開き保持","閉じる","閉じ保持"};
    static readonly string[] Gobos={"開放","リング","ブラインド","木漏れ日","花びら"};
    static readonly int[] DefaultMix={100,100,100,100,100,100,0,1,60,12,0,12,0,0,0,0,100,0,70,35,55,100};
    readonly int[] defaults=ConductorChannels.Defaults();
    Vector2 scroll, paletteScroll;
    bool advanced, focusLibrary, paletteLibrary, programPage, motionDirty;
    readonly int[] motionDraft=ProgrammerChannels.Defaults();
    static readonly string[] Groups={"全灯","客席から左","客席から右","奇数","偶数","内側","外側"};
    static readonly string[] Orders={"左 → 右","右 → 左","中央 → 外","外 → 中央"};
    static readonly string[] Waves={"固定","サイン","三角","イーズ","のこぎり","逆のこぎり"};
    static readonly string[] Periods={"½拍","1拍","2拍","4拍","8拍","16拍","32拍","64拍"};
    Vector2 motionScroll;
    UdonBehaviour motionDesk;
    float nextSend;

    internal void Draw(UdonBehaviour desk,bool ready,bool receiving,float width,float height,PrismDesk preview)
    {
        int[] mix=ready ? desk.GetProgramVariable("outMix") as int[] : preview ? preview.mixSettings : DefaultMix;
        int[] c=ready ? desk.GetProgramVariable("outConductor") as int[] : preview ? preview.conductor : defaults;
        if(mix==null || c==null || mix.Length<22 || c.Length<32)return;
        int master=ready ? (int)desk.GetProgramVariable("outLevel") : preview ? preview.level : 50;
        int activeBpm=ready ? (int)desk.GetProgramVariable("outBpm") : preview ? preview.bpm : 128;
        int staged=ready ? (int)desk.GetProgramVariable("draftBpm") : activeBpm;
        bool wide=width>=780;
        programPage=EditorGUILayout.Foldout(programPage,"精密モーション",true);
        if(programPage)
        {
            DrawMotion(desk,ready,receiving,height,preview);
            return;
        }
        if(DrawPaletteLibrary(desk,c,ready,receiving,width,height))return;
        using(new EditorGUI.DisabledScope(!ready || receiving))
        {
            using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("進行  "+activeBpm+" BPM",EditorStyles.boldLabel,GUILayout.Width(106));
                GUILayout.Label("次",GUILayout.Width(20));
                int next=Mathf.Clamp(EditorGUILayout.DelayedIntField(staged,GUILayout.Width(42)),40,240);
                if(next!=staged)desk.SetProgramVariable("draftBpm",next);
                if(GUILayout.Button("TAP",EditorStyles.toolbarButton,GUILayout.Width(42)))desk.SendCustomEvent("_Tap");
                if(GUILayout.Button("SET  ·  頭拍",EditorStyles.toolbarButton,GUILayout.Width(74)))desk.SendCustomEvent("_SetBpm");
                GUILayout.FlexibleSpace();
                bool dark=ready && (bool)desk.GetProgramVariable("outBlackout");
                if(GUILayout.Button(dark?"暗転を解除":"暗転",EditorStyles.toolbarButton,GUILayout.Width(75)))
                    desk.SendCustomEvent(dark?"_Restore":"_Blackout");
            }
            focusLibrary=EditorGUILayout.Foldout(focusLibrary,"プリセット　30",true);
            if(focusLibrary)
            {
                for(int g=0;g<5;g++)
                using(new EditorGUILayout.HorizontalScope())
                {
                    for(int j=0;j<6;j++)
                    {
                        int id=g*6+j;
                        if(GUILayout.Button(FocusLooks.Name(id),EditorStyles.miniButton))
                        {
                            desk.SetProgramVariable("requestFocusLook",id);desk.SendCustomEvent("_RecallFocusLook");
                        }
                    }
                }
            }
            scroll=EditorGUILayout.BeginScrollView(scroll,GUILayout.Height(Mathf.Clamp(height*.52f,128,560)));
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("灯種",EditorStyles.miniBoldLabel,GUILayout.Width(88));
                    GUILayout.Label("ON",EditorStyles.miniBoldLabel,GUILayout.Width(28));
                    GUILayout.Label("高速",EditorStyles.miniBoldLabel,GUILayout.Width(34));
                    foreach(var label in new[]{"光量  %","ノイズ  %","軸幅  %"})GUILayout.Label(label,EditorStyles.miniBoldLabel,GUILayout.ExpandWidth(true));
                }
                for(int order=0;order<7;order++)
                {
                    int family=(order+6)%7, bit=1<<family;
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(Families[family],family==6?EditorStyles.boldLabel:EditorStyles.label,GUILayout.Width(88));
                        Key(desk,c,0,bit,28);
                        Key(desk,c,1,bit,34);
                        int before=family==6?master:mix[family];
                        int value=Fader(before,0,100,wide);
                        if(value!=before)Mix(desk,family==6?-1:family,value);
                        for(int group=0;group<2;group++)
                        {
                            int ch=(group==0?2:9)+family;
                            value=Fader(c[ch],0,100,wide);
                            if(value!=c[ch])Control(desk,ch,value);
                        }
                    }
                }
            }
            if(wide)EditorGUILayout.BeginHorizontal();
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("ムービングと照準",EditorStyles.boldLabel);
                    if(GUILayout.Button((c[0]&128)!=0?"動きを再開":"動きを停止",EditorStyles.miniButton))desk.SendCustomEvent("_MotionHold");
                }
                int mode=GUILayout.SelectionGrid(c[17],Motion,4,EditorStyles.miniButton);
                if(mode!=c[17])Control(desk,17,mode);
                Adjust("左右角度",18,c,desk,-90,90,-90);
                Adjust("上下角度",19,c,desk,-90,90,-90);
                GUILayout.Label("床のゴボ",EditorStyles.miniBoldLabel);
                mode=GUILayout.Toolbar(mix[17],Gobos,EditorStyles.miniButton);
                if(mode!=mix[17])Mix(desk,17,mode);
                if(GUILayout.Button("投影画像を確認",EditorStyles.miniButton))ArmoniaProjectionPhoto.Open(mix,desk);
            }
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("配色とウォッシュ",EditorStyles.boldLabel);
                ControlStrip(desk,20,c,PaletteSize);
                using(new EditorGUILayout.HorizontalScope())
                {
                    for(int i=0;i<3;i++)
                    {
                        int ch=22+i*3;
                        Color color=new Color(c[ch]/255f,c[ch+1]/255f,c[ch+2]/255f);
                        using(new EditorGUI.DisabledScope(i>=c[20]))
                        {
                            Color chosen=EditorGUILayout.ColorField(GUIContent.none,color,false,false,false);
                            if(chosen!=color)
                            {
                                desk.SetProgramVariable("requestColorSlot",i);desk.SetProgramVariable("requestColor",chosen);
                                desk.SendCustomEvent("_SetConductorColor");
                            }
                        }
                    }
                }
                ControlStrip(desk,21,c,ColorMode);
                ControlStrip(desk,31,c,Washes);
                Choice("キューの配色",6,mix,desk,Moods);
            }
            if(wide)EditorGUILayout.EndHorizontal();
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("平面レーザー",EditorStyles.boldLabel,GUILayout.Width(86));
                    int count=Fader(c[16],0,32,true);
                    if(count!=c[16])Control(desk,16,count);
                    GUILayout.Label(c[16]==0?"キュー":"本",GUILayout.Width(38));
                }
                Choice("開閉",7,mix,desk,Envelopes);
                if(mix[7]==2)MixFader("固定開度  %",8,mix,desk);
                if(mix[7]==1)
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        for(int i=0;i<4;i++)
                        {
                            GUILayout.Label(Times[i],EditorStyles.miniLabel,GUILayout.Width(43));
                            int ch=9+i;
                            float beats=EditorGUILayout.DelayedFloatField(mix[ch]*.25f,GUILayout.MinWidth(20));
                            int value=Mathf.Clamp(Mathf.RoundToInt(beats*4),i==0||i==2?1:0,64);
                            if(value!=mix[ch])Mix(desk,ch,value);
                        }
                        GUILayout.Label("拍",GUILayout.Width(18));
                    }
                }
            }
            MixFader("アバターの受光量  %",21,mix,desk);
            advanced=EditorGUILayout.Foldout(advanced,"膜の質感・投影の芯・交互点灯",true);
            if(advanced)
            {
                Choice("ノイズの粒",13,mix,desk,Grains);MixFader("膜ノイズの量  %",14,mix,desk);
                MixFader("彩度  %",16,mix,desk);MixFader("ゴボ濃度  %",18,mix,desk);
                MixFader("芯の太さ  %",19,mix,desk);MixFader("芯の強さ  %",20,mix,desk);
                Choice("ウォッシュ／ブラインダー",15,mix,desk,Exchange);
            }
            EditorGUILayout.EndScrollView();
        }
    }

    bool DrawPaletteLibrary(UdonBehaviour desk,int[] c,bool ready,bool receiving,float width,float height)
    {
        int selected=ShowPalettes.Match(c);
        string current=selected>=0?ShowPalettes.Name(selected):c[20]==0?"キュー配色":"カスタム";
        bool show=paletteLibrary;
        using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if(GUILayout.Button(show?"照明卓に戻る":"配色集　24",EditorStyles.toolbarButton,GUILayout.Width(93)))
            {
                paletteLibrary=!show;
                if(paletteLibrary)paletteScroll=Vector2.zero;
            }
            GUILayout.Space(5);
            GUILayout.Label(receiving?"配信受信中　"+current:"現在の配色　"+current,EditorStyles.miniBoldLabel);
            GUILayout.FlexibleSpace();
            for(int j=0;j<c[20];j++)
            {
                int start=22+j*3;
                var chip=GUILayoutUtility.GetRect(16,12,GUILayout.Width(16));
                if(Event.current.type==EventType.Repaint)
                    EditorGUI.DrawRect(chip,new Color32((byte)c[start],(byte)c[start+1],(byte)c[start+2],255));
            }
        }
        if(!show)return false;
        int columns=width>=650?4:2;
        paletteScroll=EditorGUILayout.BeginScrollView(paletteScroll,GUILayout.Height(Mathf.Clamp(height*.54f,145,490)));
        for(int group=0;group<ShowPalettes.GroupCount;group++)
        {
            GUILayout.Label(ShowPalettes.GroupName(group),EditorStyles.miniBoldLabel);
            for(int row=0;row<ShowPalettes.PerGroup/columns;row++)
            using(new EditorGUILayout.HorizontalScope())
            {
                for(int j=0;j<columns;j++)
                {
                    int id=group*ShowPalettes.PerGroup+row*columns+j;
                    string name=ShowPalettes.Name(id);
                    int count=PaletteCardInk.SampleCount(id);
                    string meaning=PaletteCardInk.Caption(id);
                    Rect card=GUILayoutUtility.GetRect(48,34,GUILayout.ExpandWidth(true));
                    using(new EditorGUI.DisabledScope(!ready || receiving))
                    {
                        if(GUI.Button(card,new GUIContent((id==selected?"● ":"")+name+(ShowPalettes.Mode(id)==3?" ・ A色起点":""),meaning),EditorStyles.miniButton))
                        {
                            desk.SetProgramVariable("requestPalette",id);
                            desk.SendCustomEvent("_RecallPalette");
                            paletteLibrary=false;
                        }
                    }
                    if(Event.current.type!=EventType.Repaint)continue;
                    float sw=(card.width-8)/count;
                    for(int k=0;k<count;k++)
                    {
                        float x=Mathf.Round(card.x+4+k*sw);
                        float right=Mathf.Round(card.x+4+(k+1)*sw);
                        EditorGUI.DrawRect(new Rect(x,card.yMax-7,right-x,4),PaletteCardInk.Sample(id,k));
                    }
                }
            }
        }
        EditorGUILayout.EndScrollView();
        return true;
    }

    internal static bool MotionLocked(UdonBehaviour desk)
    {
        return desk.GetProgramVariable("externalMode") is bool external && external &&
               ((desk.GetProgramVariable("videoLive") is bool live && live) ||
                (desk.GetProgramVariable("videoHold") is bool hold && hold));
    }

    // Both actions go through the same owner checks and serialization as the in-world console.
    internal static bool SendMotion(UdonBehaviour desk,int[] draft,bool release)
    {
        if(!EditorApplication.isPlaying || !desk || MotionLocked(desk))return false;
        if(release)
        {
            desk.SetProgramVariable("requestProgramChannel",0);
            desk.SetProgramVariable("requestProgramValue",0);
            desk.SendCustomEvent("_SetProgram");
        }
        else
        {
            if(draft==null || draft.Length!=ProgrammerChannels.Count)return false;
            desk.SetProgramVariable("requestProgram",(int[])draft.Clone());
            desk.SendCustomEvent("_ApplyProgram");
        }
        var output=desk.GetProgramVariable("outProgram") as int[];
        if(output==null || output.Length!=ProgrammerChannels.Count)return false;
        if(release)return output[0]==0;
        for(int i=0;i<output.Length;i++)if(output[i]!=draft[i])return false;
        return true;
    }

    internal static bool SendDeskMotion(UdonBehaviour desk,int[] values,int[] selection)
    {
        if(!EditorApplication.isPlaying || !desk || MotionLocked(desk) || values==null ||
           values.Length!=16 || !ProgrammerChannels.ValidPatch(selection))return false;
        desk.SetProgramVariable("requestProgram",(int[])values.Clone());
        desk.SetProgramVariable("requestPatch",(int[])selection.Clone());
        desk.SendCustomEvent("_ApplyMotionCue");
        int[] a=desk.GetProgramVariable("outProgram") as int[], b=desk.GetProgramVariable("outPatch") as int[];
        return a!=null && b!=null && System.Linq.Enumerable.SequenceEqual(a,values) && System.Linq.Enumerable.SequenceEqual(b,selection);
    }
    readonly int[] deskPatch=ProgrammerChannels.PatchDefaults();
    bool deskLive, selectRange;
    int action, firstId=-1;
    double nextLive;
    void DrawAddressBank()
    {
        bool byNumber=deskPatch[5]!=0;
        using(new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("FIXTURE",EditorStyles.boldLabel,GUILayout.Width(64));
            int method=GUILayout.Toolbar(byNumber?1:0,new[]{"グループ","番号で指定"});
            deskPatch[5]=method;
            if(GUILayout.Button("全灯")){motionDraft[1]=0;for(int i=0;i<5;i++)deskPatch[i]=i==4?3:255;deskPatch[5]=1;}
            if(GUILayout.Button("クリア")){for(int i=0;i<5;i++)deskPatch[i]=0;deskPatch[5]=1;}
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            action=GUILayout.Toolbar(action,new[]{"置換","追加","除外"});
            using(new EditorGUI.DisabledScope(firstId<0))selectRange=GUILayout.Toggle(selectRange,"THRU",EditorStyles.miniButton);
        }
        for(int row=0;row<5;row++)
        {
            int from=row==0?1:row==1?7:row==2?15:row==3?19:27;
            int to=row==0?6:row==1?14:row==2?18:row==3?26:34;
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(row==0?"A":row==1?"B":row==3?"C":"",GUILayout.Width(22));
                for(int id=from;id<=to;id++)
                {
                    bool selected=deskPatch[5]!=0 && (deskPatch[(id-1)/8]&(1<<((id-1)%8)))!=0;
                    var prev=GUI.backgroundColor;
                    if(selected)GUI.backgroundColor=new Color(.42f,.89f,.70f);
                    if(GUILayout.Button(id.ToString("00"),EditorStyles.miniButton,GUILayout.MinWidth(28)))
                    {
                        int lo=selectRange && firstId>0?Mathf.Min(firstId,id):id;
                        int hi=selectRange && firstId>0?Mathf.Max(firstId,id):id;
                        if(action==0 || (deskPatch[5]==0 && action==1))System.Array.Clear(deskPatch,0,5);
                        if(action==2 && deskPatch[5]==0)for(int n=0;n<5;n++)deskPatch[n]=n==4?3:255;
                        for(int n=lo-1;n<hi;n++){if(action==2)deskPatch[n/8]&=~(1<<(n%8));else deskPatch[n/8]|=1<<(n%8);}
                        deskPatch[5]=1;firstId=id;selectRange=false;
                    }
                    GUI.backgroundColor=prev;
                }
                if(to-from<7)GUILayout.FlexibleSpace();
            }
        }
        int ds=deskPatch[6];deskPatch[6]=Mathf.RoundToInt(EditorGUILayout.Slider("FADE  秒",ds*.1f,0,10)*10f);
    }

    void DrawMotion(UdonBehaviour desk,bool ready,bool receiving,float height,PrismDesk preview)
    {
        var output=ready ? desk.GetProgramVariable("outProgram") as int[] : preview ? preview.program : null;
        bool connected=ready && output!=null && output.Length==ProgrammerChannels.Count;
        bool locked=connected && (receiving || MotionLocked(desk));
        if(motionDesk!=desk){motionDesk=desk;motionDirty=false;deskLive=false;}
        var patch=ready?desk.GetProgramVariable("outPatch") as int[]:null;
        if(locked || !connected)deskLive=false;
        if(!motionDirty && patch!=null && patch.Length==7)System.Array.Copy(patch,deskPatch,7);
        if(!motionDirty && output!=null && output.Length==motionDraft.Length)System.Array.Copy(output,motionDraft,motionDraft.Length);
        using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if(GUILayout.Button("個灯仕込み",EditorStyles.toolbarButton,GUILayout.Width(76)))IndividualCueWindow.Open();
            if(GUILayout.Button("灯体図 / 割当",EditorStyles.toolbarButton,GUILayout.Width(86)))ExecutorVenueWindow.Open();
            string state=!connected?"配置プレビュー":locked?"配信卓": "会場卓";
            GUILayout.Label(state+(connected?"　出力 "+output[0]+"%":""),EditorStyles.miniBoldLabel);
            GUILayout.FlexibleSpace();
            if(motionDirty)GUILayout.Label("未適用",EditorStyles.miniLabel);
            using(new EditorGUI.DisabledScope(!connected || locked))deskLive=GUILayout.Toggle(deskLive,deskLive?"LIVE":"BLIND",EditorStyles.toolbarButton,GUILayout.Width(58));
            using(new EditorGUI.DisabledScope(!connected))
                if(GUILayout.Button("出力を読む",EditorStyles.toolbarButton))
                {
                    System.Array.Copy(output,motionDraft,motionDraft.Length);
                    if(patch!=null)System.Array.Copy(patch,deskPatch,7);
                    motionDirty=false;
                }
            using(new EditorGUI.DisabledScope(!connected || locked || !motionDirty))
                if(GUILayout.Button("適用",EditorStyles.toolbarButton) && SendDeskMotion(desk,motionDraft,deskPatch))motionDirty=false;
            using(new EditorGUI.DisabledScope(!connected || locked || output[0]==0))
                if(GUILayout.Button("解除",EditorStyles.toolbarButton) && SendMotion(desk,null,true))motionDirty=false;
        }
        motionScroll=EditorGUILayout.BeginScrollView(motionScroll,GUILayout.Height(Mathf.Clamp(height*.45f,112,325)));
        using(new EditorGUI.DisabledScope(!connected || locked))
        {
            EditorGUI.BeginChangeCheck();
            DrawAddressBank();
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("適用量  %",GUILayout.Width(80));
                motionDraft[0]=EditorGUILayout.IntSlider(motionDraft[0],0,100);
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("灯体 / 選択順",GUILayout.Width(80));
                motionDraft[1]=EditorGUILayout.Popup(motionDraft[1],Groups);
                motionDraft[2]=EditorGUILayout.Popup(motionDraft[2],Orders);
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("ブロック",GUILayout.Width(80));
                motionDraft[3]=EditorGUILayout.IntSlider(motionDraft[3],1,8);
                GUILayout.Label("ウイング",GUILayout.Width(50));
                motionDraft[4]=EditorGUILayout.IntSlider(motionDraft[4],1,4);
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(84);
                GUILayout.Label("Pan  ·  水平",EditorStyles.miniBoldLabel);
                GUILayout.Label("Tilt  ·  垂直",EditorStyles.miniBoldLabel);
            }
            Pair("波形",5,Waves);
            Pair("中心  °",7,null,-90);
            Pair("振幅  °",9,null);
            Pair("周期",11,Periods);
            Pair("位相  °",13,null);
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("灯体間位相  °",GUILayout.Width(80));
                motionDraft[15]=PhaseSlider(motionDraft[15]);
            }
            if(EditorGUI.EndChangeCheck())motionDirty=true;
            if(deskLive && motionDirty && EditorApplication.timeSinceStartup>=nextLive)
            {
                nextLive=EditorApplication.timeSinceStartup+.08d;
                if(SendDeskMotion(desk,motionDraft,deskPatch))motionDirty=false;
            }
        }
        EditorGUILayout.EndScrollView();
    }
    static int PhaseSlider(int raw)
    {
        int degrees=Mathf.RoundToInt(raw*360f/255f);
        int next=EditorGUILayout.IntSlider(degrees,0,360);
        return next==degrees?raw:Mathf.RoundToInt(next*255f/360f);
    }
    void Pair(string label,int channel,string[] choices,int offset=0)
    {
        using(new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(label,GUILayout.Width(80));
            for(int i=channel;i<channel+2;i++)
                motionDraft[i]=choices!=null ? EditorGUILayout.Popup(motionDraft[i],choices) :
                    channel==13 ? PhaseSlider(motionDraft[i]) :
                    EditorGUILayout.IntSlider(motionDraft[i]+offset,ProgrammerChannels.Minimum(i)+offset,ProgrammerChannels.Maximum(i)+offset)-offset;
        }
    }

    static void ControlStrip(UdonBehaviour desk,int ch,int[] c,string[] labels)
    {
        int v=GUILayout.Toolbar(c[ch],labels,EditorStyles.miniButton);
        if(v!=c[ch])Control(desk,ch,v);
    }
    static void Key(UdonBehaviour desk,int[] c,int channel,int bit,float size)
    {
        bool before=(c[channel]&bit)!=0;
        if(GUILayout.Toggle(before,before?"●":"○",EditorStyles.miniButton,GUILayout.Width(size))!=before)
            Control(desk,channel,c[channel]^bit);
    }
    int Fader(int current,int min,int max,bool track)
    {
        using(new EditorGUILayout.HorizontalScope(GUILayout.ExpandWidth(true)))
        {
            int v=track?Mathf.RoundToInt(GUILayout.HorizontalSlider(current,min,max,GUILayout.MinWidth(26))):current;
            int exact=Mathf.Clamp(track?EditorGUILayout.DelayedIntField(v,GUILayout.Width(34)):EditorGUILayout.DelayedIntField(v,GUILayout.MinWidth(32)),min,max);
            if(exact!=current && GUIUtility.hotControl!=0 && Event.current.type!=EventType.MouseUp)
            {
                if(Time.realtimeSinceStartup<nextSend)return current;
                nextSend=Time.realtimeSinceStartup+.06f;
            }
            return exact;
        }
    }
    void Adjust(string title,int ch,int[] c,UdonBehaviour desk,int min,int max,int offset=0)
    {
        using(new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(title,GUILayout.Width(84));
            int actual=c[ch]+offset;
            int v=Fader(actual,min,max,true);
            if(v!=actual)Control(desk,ch,v-offset);
        }
    }
    void MixFader(string title,int ch,int[] mix,UdonBehaviour desk)
    {
        using(new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(title,GUILayout.Width(154));
            int v=Fader(mix[ch],0,100,true);
            if(v!=mix[ch])Mix(desk,ch,v);
        }
    }
    static void Choice(string title,int ch,int[] mix,UdonBehaviour desk,string[] options)
    {
        using(new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(title,GUILayout.Width(title.Length>8?145:84));
            int v=EditorGUILayout.Popup(mix[ch],options);
            if(v!=mix[ch])Mix(desk,ch,v);
        }
    }
    static void Control(UdonBehaviour desk,int channel,int value)
    {
        desk.SetProgramVariable("requestConductorChannel",channel);
        desk.SetProgramVariable("requestConductorValue",value);
        desk.SendCustomEvent("_SetConductor");
    }
    static void Mix(UdonBehaviour desk,int channel,int value)
    {
        desk.SetProgramVariable("requestMixValue",value);
        if(channel<0)desk.SendCustomEvent("_SetMasterLevel");
        else {desk.SetProgramVariable("requestMixChannel",channel);desk.SendCustomEvent("_SetMix");}
    }
}

internal sealed class ArmoniaProjectionPhoto : EditorWindow
{
    Texture2D still;
    string caption;
    internal static void Open(int[] mix,UdonBehaviour desk)
    {
        var window=GetWindow<ArmoniaProjectionPhoto>(true,"床の投影画像",true);
        var mat=new Material(Shader.Find("PrismLive/Armonia Projection"));
        var rt=RenderTexture.GetTemporary(512,512,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var previous=RenderTexture.active;
        try
        {
            mat.SetVector("_Gobo",ArmoniaMix.Projection(mix));
            var keys=desk.GetProgramVariable("rig") as UdonBehaviour;
            var pools=keys ? keys.GetProgramVariable("goboPools") as MeshRenderer[] : null;
            Color gel=ArmoniaMix.Gel(mix[6],mix[16],0,new Color(1f,.81f,.59f));
            if(pools!=null)
            {
                var block=new MaterialPropertyBlock();
                foreach(var pool in pools)if(pool && pool.enabled)
                {
                    pool.GetPropertyBlock(block);
                    if(block.HasColor("_Ink")){gel=block.GetColor("_Ink");break;}
                }
            }
            mat.SetColor("_Ink",gel);
            mat.SetFloat("_Level",(bool)desk.GetProgramVariable("outBlackout") ? 0 : mix[0]*(int)desk.GetProgramVariable("outLevel")*.0001f);
            RenderTexture.active=rt;GL.Clear(true,true,new Color(.025f,.03f,.04f));
            Graphics.Blit(Texture2D.whiteTexture,rt,mat);
            if(window.still)DestroyImmediate(window.still);
            window.still=new Texture2D(512,512,TextureFormat.RGB24,false);
            window.still.ReadPixels(new Rect(0,0,512,512),0,0);window.still.Apply();
            window.caption=ArmoniaMix.GoboName(mix[17])+"    濃さ "+mix[18]+"%    芯の太さ "+mix[19]+"%    芯の強さ "+mix[20]+"%";
            window.minSize=new Vector2(390,340);window.Show();
        }
        finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);DestroyImmediate(mat);}
    }
    void OnGUI()
    {
        if(!still)return;
        GUILayout.Label(caption,EditorStyles.boldLabel);
        var area=GUILayoutUtility.GetRect(40,40,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
        GUI.DrawTexture(area,still,ScaleMode.ScaleToFit,false);
    }
    void OnDisable(){if(still)DestroyImmediate(still);}
}


using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using VRC.Udon;

public sealed class IndividualCueWindow : EditorWindow
{
    [MenuItem("ArmoniaWorldLight/個灯キュー卓")]
    public static void Open(){var w=GetWindow<IndividualCueWindow>("個灯キュー卓");w.minSize=new Vector2(480,446);}
    UdonBehaviour panel,desk;
    Vector2 scroll;
    readonly string[] fields={"Pan  °","Tilt  °","Red","Green","Blue","Dimmer  %","Cue fade  × 0.1 s"};
    int Int(string key)=>(int)panel.GetProgramVariable(key);
    void Event(string name){panel.SendCustomEvent(name);Repaint();}
    void OnInspectorUpdate(){if(EditorApplication.isPlaying)Repaint();}
    void OnGUI()
    {
        if(!EditorApplication.isPlaying){EditorGUILayout.HelpBox("会場シーンを Play すると、会場パネルと同じ個灯の下書きを編集できます。",MessageType.Info);return;}
        if(!panel || !desk){
            var face=Object.FindObjectOfType<ConductorPanel>();if(!face)return;
            panel=UdonSharpEditorUtility.GetBackingUdonBehaviour(face);desk=UdonSharpEditorUtility.GetBackingUdonBehaviour(face.desk);
        }
        if(!(panel.GetProgramVariable("individualReady") is bool ready) || !ready){
            if(GUILayout.Button("個灯卓に接続",GUILayout.Height(32)))Event("_IndividualOpen");return;
        }
        if(!(panel.GetProgramVariable("individualDraft") is byte[] rows) || rows.Length!=238)return;
        if(!(panel.GetProgramVariable("ensembleDraft") is byte[] extra) || extra.Length!=443)return;
        int family=Int("individualFamily"),selected=Int("individualNumber");
        int count=EnsembleChannels.Count(family),row=family==0?(selected-1)*7:EnsembleChannels.Offset(family,selected-1);
        bool locked=ArmoniaEditorMixer.MotionLocked(desk);
        using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)){
            GUILayout.Label(locked?"配信モニター":(bool)panel.GetProgramVariable("individualLive")?"LIVE":"BLIND",EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            using(new EditorGUI.DisabledScope(locked)){
                if(GUILayout.Button("BLIND / LIVE",EditorStyles.toolbarButton))Event("_IndividualArm");
                if(GUILayout.Button("TAKE",EditorStyles.toolbarButton))Event("_IndividualTake");
            }
        }
        scroll=EditorGUILayout.BeginScrollView(scroll);
        using(new EditorGUILayout.HorizontalScope()){
            string[] labels={"ムービング","ウォッシュ","LEDバー","レーザー"};
            for(int i=0;i<4;i++)if(GUILayout.Toggle(i==family,labels[i],EditorStyles.miniButton) && family!=i){
                GUI.FocusControl(null);SelectFamily(i);GUIUtility.ExitGUI();
            }
        }
        for(int group=0;group<(count+7)/8;group++)using(new EditorGUILayout.HorizontalScope()){
            for(int i=group*8;i<Mathf.Min(count,group*8+8);i++){
                var old=GUI.backgroundColor;GUI.backgroundColor=i+1==selected?new Color(.24f,.85f,.71f):(family==0?rows[i*7]:extra[EnsembleChannels.Offset(family,i)])!=0?new Color(.85f,.66f,.37f):old;
                if(GUILayout.Button((i+1).ToString("00"),GUILayout.ExpandWidth(true))){GUI.FocusControl(null);panel.SetProgramVariable("requestFixtureNumber",i+1);Event("_SelectIndividualNumber");}
                GUI.backgroundColor=old;
            }
            if(group*8+8>count)GUILayout.FlexibleSpace();
        }
        EditorGUILayout.Space();GUILayout.Label("FIXTURE  "+selected,EditorStyles.boldLabel);
        using(new EditorGUI.DisabledScope(locked)){
            using(new EditorGUILayout.HorizontalScope()){
                bool included=EnsembleChannels.Included(extra,family,selected-1);
                if(GUILayout.Toggle(included,"この灯体をグループに含める")!=included)Event("_EnsembleMember");
                if(GUILayout.Button((bool)panel.GetProgramVariable("groupMode")?"個灯の属性へ":"グループノブへ"))Event("_EnsembleGroup");
            }
            if((bool)panel.GetProgramVariable("groupMode")){
                int at=EnsembleChannels.Group(family);
                string[] knobs={"色相シフト  ×1.5°","グループ光量  %",new[]{"軌道の振幅  %","照射幅  %","発光線幅  %","扇の開度  %"}[family]};
                for(int i=0;i<3;i++)using(new EditorGUILayout.HorizontalScope()){
                    int normal=i==0?120:100,offset=i==0?120:0;
                    int v=(extra[at]&(1<<i))!=0?extra[at+1+i]:normal;
                    EditorGUI.BeginChangeCheck();int next=EditorGUILayout.IntSlider(knobs[i],v-offset,-offset,i==0?120:200)+offset;
                    bool changed=EditorGUI.EndChangeCheck();
                    if(GUILayout.Button("基準値",GUILayout.Width(53))){next=normal;changed=true;}
                    if(changed)WriteGroup(i,next);
                }
            }else for(int i=0;i<7;i++){
                if(family!=0 && (i==1 || i==0 && family!=3))continue;
                int bit=family==0?(i==0?1:i==1?2:i==5?8:4):i==0?4:i==5?2:1;
                int max=family==3 && i==0?100:i<2?180:i<5?255:100,offset=family==0 && i<2?90:0;
                bool marked=i==6 || ((family==0?rows[row]:extra[row])&bit)!=0;
                int value=i==6?Int("individualFade"):marked?(family==0?rows[row+i+1]:extra[row+(i==0?5:i==5?4:i-1)]):i<2?(family==3?50:90):i<5?255:100;
                using(new EditorGUILayout.HorizontalScope()){
                    GUILayout.Label(family==3 && i==0?"開度  %":fields[i],GUILayout.Width(114));
                    EditorGUI.BeginChangeCheck();
                    int edited=EditorGUILayout.IntSlider(value-offset,-offset,max-offset);
                    if(EditorGUI.EndChangeCheck())SendValue(i,edited+offset);
                    if(i!=6){
                        if(GUILayout.Button(marked?"解除":"指定",GUILayout.Width(48))){
                            if(marked){Event("_IndividualCell"+i);Event("_IndividualInherit");}else SendValue(i,value);
                        }
                    }else GUILayout.Space(52);
                }
            }
            EditorGUILayout.Space();using(new EditorGUILayout.HorizontalScope()){
                for(int i=0;i<8;i++){if(GUILayout.Toggle(Int("proSlot")==i,(i+1).ToString(),EditorStyles.miniButton) && Int("proSlot")!=i)Event("_IndividualSlot"+i);}
            }
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Button("RECORD",GUILayout.Height(30)))Event("_IndividualStore");
                if(GUILayout.Button("GO",GUILayout.Height(30)))Event("_IndividualGo");
            }
            GUILayout.Label(panel.GetProgramVariable("individualNote") as string,EditorStyles.miniLabel);
        }
        EditorGUILayout.EndScrollView();
    }
    internal bool ConnectedTo(UdonBehaviour d)=>panel && desk==d;
    internal void SelectFamily(int f){panel.SetProgramVariable("requestFamily",f);Event("_SelectEnsembleFamily");}
    internal void WriteGroup(int i,int v){panel.SetProgramVariable("requestGroupControl",i);panel.SetProgramVariable("requestValue",v);Event("_EnsembleWriteGroup");}
    internal void SendValue(int field,int value){panel.SetProgramVariable("requestCell",field);panel.SetProgramVariable("requestValue",value);Event("_IndividualEncoder");}
}

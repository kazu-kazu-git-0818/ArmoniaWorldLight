using System;
using System.IO;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class ExecutorVenueWindow : EditorWindow
{
    static readonly string[] Operations={"空き","Cue 1 · GO","Cue 2 · GO","Cue 3 · GO","Cue 4 · GO","Cue 5 · GO","Cue 6 · GO","Cue 7 · GO","Cue 8 · GO","GO NEXT","HOLD","RESUME","TAKE","RELEASE","LOCATE"};
    static readonly string[] Filter={"すべて","VRSL  01–06","補助  07–18","天吊り  19–34"};
    static readonly Color[] Ink={new Color(.30f,.81f,.72f),new Color(.98f,.70f,.37f),new Color(.55f,.68f,.98f)};
    ConductorPanel panel;
    ExecutorRigPlot plot;
    int key, filter, action;
    static readonly string[] Gobos={"開放","リング","ブラインド","木漏れ日","花びら"};
    static readonly string[] Washes={"キュー","奇数・偶数","左右交互","左 → 右","中央 → 外","拍で点滅"};
    static readonly int[] Codes=Enumerable.Range(0,15).Concat(Enumerable.Range(101,34))
        .Concat(Enumerable.Range(201,30)).Concat(Enumerable.Range(241,24))
        .Concat(Enumerable.Range(301,5)).Concat(Enumerable.Range(311,6)).ToArray();
    static readonly string[] Catalog=Codes.Select(i=>(i==0?"":i>=311?"ウォッシュ/":i>=301?"ゴボ/":i>=241?"配色/":
        i>=201?"演出/":i>=101?"灯体/":i>=9?"操作/":"キュー/")+Caption(i)).ToArray();
    string label="", note="", file="";
    Vector2 scroll;
    bool initialized;
    [MenuItem("ArmoniaWorldLight/灯体仕込み・キー割り当て")]
    public static void Open()
    {
        var window=GetWindow<ExecutorVenueWindow>("灯体仕込み");
        window.minSize=new Vector2(490,440);
        window.Show();
    }
    void OnEnable(){Undo.undoRedoPerformed+=Reload;}
    void OnDisable(){Undo.undoRedoPerformed-=Reload;}
    void OnHierarchyChange(){plot=null;}
    void Reload(){plot=null;ReadKey();Repaint();}
    static string KeyName(int i)=> (i<8?"A":"B")+(i%8+1);
    internal static string Caption(int a)=>a>=311&&a<=316?Washes[a-311]:a>=301&&a<=305?Gobos[a-301]:a>=241&&a<=264?ShowPalettes.Name(a-241):a>=201&&a<=230?FocusLooks.Name(a-201):a>=101&&a<=134?"FIX "+(a-100).ToString("00"):a>=0&&a<Operations.Length?Operations[a]:"未設定";
    static int Family(int id)=>id<=6?0:id<=18?1:2;
    void ReadKey()
    {
        if(!panel || panel.executorDefaults==null || panel.executorDefaults.Length!=16)return;
        action=panel.executorDefaults[key];
        label=panel.executorLabels!=null && panel.executorLabels.Length==16?panel.executorLabels[key]??"":"";
    }
    void SetPanel(ConductorPanel next)
    {
        panel=next;plot=null;key=0;ReadKey();note="";
    }
    void OnGUI()
    {
        if(!initialized)
        {
            initialized=true;
            file=Path.GetFullPath("Presets/ExecutorLayouts/主卓.awlexec.json");
            var stage=PrefabStageUtility.GetCurrentPrefabStage();
            var scene=stage!=null?stage.scene:UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.IsValid() && scene.isLoaded)
            {
                var desks=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ConductorPanel>(true)).ToArray();
                if(desks.Length==1)SetPanel(desks[0]);
            }
        }
        var next=(ConductorPanel)EditorGUILayout.ObjectField("対象の会場卓",panel,typeof(ConductorPanel),true);
        if(next!=panel)SetPanel(next);
        if(!panel){EditorGUILayout.HelpBox("シーンまたはPrefabモードで仕込む会場卓を指定してください。",MessageType.Info);return;}
        if(EditorUtility.IsPersistent(panel)){EditorGUILayout.HelpBox("Prefabモードで開いた卓を指定してください。",MessageType.Info);return;}
        if(panel.executorDefaults==null || panel.executorDefaults.Length!=16){EditorGUILayout.HelpBox("割り当てに対応した会場卓を指定してください。",MessageType.Warning);return;}
        using(new EditorGUI.DisabledScope(Application.isPlaying))
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            for(int bank=0;bank<2;bank++)
            {
                int columns=position.width<700?4:8;
                for(int row=0;row<8/columns;row++)
                using(new EditorGUILayout.HorizontalScope())
                {
                    for(int col=0;col<columns;col++)
                    {
                        int i=bank*8+row*columns+col;
                        string name=panel.executorLabels!=null && panel.executorLabels.Length==16?panel.executorLabels[i]:"";
                        string actual=Caption(panel.executorDefaults[i]);
                        var old=GUI.backgroundColor;if(i==key)GUI.backgroundColor=Ink[0];
                        var title=new GUIContent(KeyName(i)+"\n"+(string.IsNullOrEmpty(name)?actual:name),actual);
                        if(GUILayout.Button(title,GUILayout.Height(37))){key=i;ReadKey();note="";}
                        GUI.backgroundColor=old;
                    }
                }
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(KeyName(key),EditorStyles.boldLabel,GUILayout.Width(36));
                int choice=Mathf.Max(0,Array.IndexOf(Codes,action));
                int selected=EditorGUILayout.Popup(choice,Catalog,GUILayout.Width(160));
                if(selected!=choice)action=Codes[selected];
                label=EditorGUILayout.TextField(label,GUILayout.MinWidth(60));
                if(GUILayout.Button("キーへ割当",GUILayout.Width(90)))CommitKey();
            }
            if(plot==null)plot=ExecutorRigPlot.Read(panel);
            GUILayout.Space(6);
            GUILayout.Label("灯体配置　客席から見て左 → 右",EditorStyles.boldLabel);
            filter=GUILayout.Toolbar(filter,Filter);
            var area=GUILayoutUtility.GetRect(200,Mathf.Clamp(position.height*.33f,155,300),GUILayout.ExpandWidth(true));
            PaintPlot(area);
            if(action>=101 && action<=134 && plot.present[action-100])
            {
                int id=action-100;
                using(new EditorGUILayout.HorizontalScope())
                {
                    var p=plot.points[id];
                    GUILayout.Label($"FIX {id:00}   X {p.x:F2}   Y {p.y:F2}   Z {p.z:F2} m");
                    if(GUILayout.Button("シーンで位置を確認",GUILayout.Width(145)) && SceneView.lastActiveSceneView)
                        SceneView.lastActiveSceneView.Frame(new Bounds(plot.world[id],Vector3.one*1.45f),false);
                }
            }
            GUILayout.Label("Windows卓との割り当てファイル",EditorStyles.boldLabel);
            file=EditorGUILayout.TextField("ファイル",file);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("選択…"))
                {
                    string selected=EditorUtility.OpenFilePanel("割り当てを選ぶ",Path.GetFullPath("Presets/ExecutorLayouts"),"json");
                    if(!string.IsNullOrEmpty(selected))file=selected;
                }
                if(GUILayout.Button("16キーを読み込む"))TryFile(true);
                if(GUILayout.Button("名前を付けて保存…"))
                {
                    string path=EditorUtility.SaveFilePanel("卓の割り当てを書き出す",Path.GetDirectoryName(Path.GetFullPath("Presets/ExecutorLayouts/desk")),"会場卓.awlexec","json");
                    if(!string.IsNullOrEmpty(path)){file=path;TryFile(false);}
                }
            }
            if(!string.IsNullOrEmpty(note))EditorGUILayout.HelpBox(note,MessageType.None);
            EditorGUILayout.EndScrollView();
        }
        if(Application.isPlaying)EditorGUILayout.HelpBox("再生中は会場の灯体卓で操作できます。仕込み用の初期配置は編集モードで保存します。",MessageType.Info);
    }
    void PaintPlot(Rect view)
    {
        EditorGUI.DrawRect(view,new Color(.075f,.10f,.13f));
        var ids=Enumerable.Range(1,34).Where(n=>plot.present[n]).ToArray();
        if(ids.Length==0)return;
        float xmin=ids.Min(i=>plot.points[i].x),xmax=ids.Max(i=>plot.points[i].x);
        float zmin=ids.Min(i=>plot.points[i].z),zmax=ids.Max(i=>plot.points[i].z);
        for(int i=1;i<=4;i++)EditorGUI.DrawRect(new Rect(view.x,view.y+i*view.height/5,view.width,1),new Color(.14f,.19f,.23f));
        foreach(int id in ids)
        {
            int rig=Family(id);
            if(filter>0 && rig!=filter-1)continue;
            var p=plot.points[id];
            float x=Mathf.Lerp(view.x+18,view.xMax-18,Mathf.InverseLerp(xmin,xmax,p.x));
            float y=Mathf.Lerp(view.yMax-18,view.y+18,Mathf.InverseLerp(zmin,zmax,p.z));
            var dot=new Rect(x-14,y-9,28,18);
            var old=GUI.backgroundColor;
            GUI.backgroundColor=action==100+id?Color.white:Ink[rig];
            if(GUI.Button(dot,id.ToString("00"),EditorStyles.miniButton)){action=100+id;note="";}
            GUI.backgroundColor=old;
        }
    }
    void CommitKey()
    {
        try
        {
            var data=ExecutorLayoutFile.FromPanel(panel);
            data.actions[key]=action;data.labels[key]=label;
            Apply(panel,data);
            note=KeyName(key)+" に "+Caption(action)+" を割り当てました。";
        }
        catch(Exception e){note=e.Message;}
    }
    void TryFile(bool import)
    {
        try
        {
            if(import){Apply(panel,ExecutorLayoutFile.Read(file));ReadKey();note="会場卓の初期配置を読み込みました。";}
            else {ExecutorLayoutFile.FromPanel(panel).Write(file);note="16キーを書き出しました。";}
        }
        catch(Exception e){note=e.Message;}
    }
    static void StoreOverride<T>(VRC.Udon.UdonBehaviour backing,string name,T value)
    {
        var table=backing.publicVariables;
        if(table.TrySetVariableValue(name,value))return;
        table.RemoveVariable(name);
        if(!table.TryAddVariable(new VRC.Udon.Common.UdonVariable<T>(name,value)))
            throw new InvalidDataException("Udon にキー割り当てを保存できませんでした。 "+name);
    }
    internal static void Apply(ConductorPanel target,ExecutorLayoutFile data)
    {
        data.Validate();
        if(Application.isPlaying || !target || EditorUtility.IsPersistent(target))throw new InvalidOperationException("シーンまたはPrefabモードの会場卓を指定してください。");
        var backing=UdonSharpEditorUtility.GetBackingUdonBehaviour(target);
        if(!backing)throw new InvalidOperationException("会場卓のUdonプログラムを確認してください。");
        Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[]{target,backing},"照明卓のキー割り当て");
        target.executorDefaults=(int[])data.actions.Clone();
        target.executorLabels=(string[])data.labels.Clone();
        UdonSharpEditorUtility.CopyProxyToUdon(target);
        // Nested stage prefabs can omit arrays from the backing Udon table
        // while the proxy still displays the new values in the Inspector.
        StoreOverride(backing,"executorDefaults",(int[])data.actions.Clone());
        StoreOverride(backing,"executorLabels",(string[])data.labels.Clone());
        ((ISerializationCallbackReceiver)backing).OnBeforeSerialize();
        EditorUtility.SetDirty(target);
        EditorUtility.SetDirty(backing);
        if(PrefabUtility.IsPartOfPrefabInstance(target))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            PrefabUtility.RecordPrefabInstancePropertyModifications(backing);
        }
        EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
    }
}
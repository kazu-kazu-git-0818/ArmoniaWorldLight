using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDKBase;
using VRC.SDK3.Components;
using VRC.Udon;

// Shares the venue's own rear camera and sends the same cue events as the audience desk.
public class PrismAudienceRehearsal : EditorWindow
{
    readonly PrismRehearsalMix responseMix = new PrismRehearsalMix();
    readonly ArmoniaEditorMixer liveMixer = new ArmoniaEditorMixer();
    [SerializeField] bool urlPage;
    UdonBehaviour video;
    PrismDesk previewDesk;
    string streamUrl = "";
    [SerializeField] bool showStageControls;
    GameObject stageRoot;
    const string CapturedStage = "PrismAtelier.Rehearsal.CapturedStage";
    Camera stageCamera;
    UdonBehaviour desk;
    Scene venue;
    double nextFrame;

    [MenuItem("ArmoniaWorldLight/客席後方リハーサル")]
    public static void Open()
    {
        GetWindow<PrismAudienceRehearsal>("客席後方リハーサル", true, typeof(SceneView)).minSize = new Vector2(510, 325);
    }

    static readonly string[] Venues = { "ExpoHall", "WideHall", "ClubLivehouse" };
    static readonly string[] CastSizes = { "3人", "5人" };

    public static void OpenFromLauncher()
    {
        var args = System.Environment.GetCommandLineArgs();
        int index = System.Array.IndexOf(args, "-prism-venue");
        if (index >= 0 && index + 1 < args.Length && System.Array.IndexOf(Venues, args[index + 1]) >= 0)
            OpenVenue(args[index + 1]);
        Open();
    }

    static void OpenVenue(string id)
    {
        string path = "Assets/PrismLive/Scenes/" + id + ".unity";
        if (SceneManager.GetActiveScene().path != path && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(path);
    }

    void OnEnable() { EditorApplication.update += Tick; }
    void OnDisable() { EditorApplication.update -= Tick; }

    void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now < nextFrame) return;
        nextFrame = now + (EditorApplication.isPlaying ? 1.0 / 24 : 0.25);
        Repaint();
    }

    void FindRig()
    {
        var active = SceneManager.GetActiveScene();
        if (active == venue && stageRoot && stageCamera && (!EditorApplication.isPlaying || desk)) return;
        venue = active;
        stageRoot = null;
        stageCamera = null;
        desk = null; video = null; previewDesk = null;
        if (!venue.IsValid() || !venue.isLoaded) return;
        foreach (var root in venue.GetRootGameObjects())
        {
            if (!stageRoot && !EditorApplication.isPlaying)
            {
                previewDesk=root.GetComponentInChildren<PrismDesk>(true);
                if(previewDesk)stageRoot=root;
            }
            if (EditorApplication.isPlaying && !video)
                foreach(var behaviour in root.GetComponentsInChildren<UdonBehaviour>(true))
                    if(behaviour.programSource && behaviour.programSource.name=="PrismVideoInput"){video=behaviour;break;}
            if (!stageCamera)
                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                    if (camera.name == "Rear programme camera" && camera.targetTexture) { stageCamera = camera; break; }
            if (!desk && EditorApplication.isPlaying)
            {
                // ClientSim can remove proxy components after loading the world.
                foreach (var behaviour in root.GetComponentsInChildren<UdonBehaviour>(true))
                {
                    if (behaviour.programSource && behaviour.programSource.name == "PrismDesk")
                    { desk = behaviour; break; }
                }
                if (!desk)
                {
                    var proxy = root.GetComponentInChildren<PrismDesk>(true);
                    if (proxy) desk = UdonSharpEditorUtility.GetBackingUdonBehaviour(proxy);
                }
            }
            if (desk) stageRoot = desk.transform.root.gameObject;
            if (stageRoot && stageCamera && (!EditorApplication.isPlaying || desk)) break;
        }
    }

    void OnGUI()
    {
        FindRig();
        var playing = EditorApplication.isPlaying;
        bool ready = playing && desk && Utilities.IsValid(Networking.LocalPlayer);
        object current = ready ? desk.GetProgramVariable("outCue") : null;
        bool external = ready && desk.GetProgramVariable("externalMode") is bool externalMode && externalMode;
        bool receiving = external && desk.GetProgramVariable("videoLive") is bool videoLive && videoLive;
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (!playing && AssetDatabase.IsValidFolder("Assets/PrismLive/Scenes") && GUILayout.Button("会場を選ぶ", EditorStyles.toolbarDropDown))
            {
                var menu = new GenericMenu();
                foreach (var id in Venues)
                {
                    string sceneId = id;
                    menu.AddItem(new GUIContent(sceneId), venue.name == sceneId, () => OpenVenue(sceneId));
                }
                menu.ShowAsContext();
            }
            GUILayout.Label(venue.name + "  /  客席後方", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Toggle(!urlPage,"照明卓",EditorStyles.toolbarButton)) urlPage=false;
            if (GUILayout.Toggle(urlPage,"映像・URL",EditorStyles.toolbarButton)) urlPage=true;
            if (GUILayout.Button("灯体を見る", EditorStyles.toolbarButton)) PrismFixtureViewer.Open();
            if (external && GUILayout.Button("会場卓を使う", EditorStyles.toolbarButton)) desk.SendCustomEvent("_InputLocal");
            if (GUILayout.Button(playing ? "再生を停止" : "会場を再生", EditorStyles.toolbarButton))
                EditorApplication.isPlaying = !playing;
        }
        var area = GUILayoutUtility.GetRect(32, 32, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(area, new Color(.035f, .042f, .050f));
            if (stageCamera)
            {
                if (!stageCamera.enabled) stageCamera.Render();
                GUI.DrawTexture(area, stageCamera.targetTexture, ScaleMode.ScaleToFit, false);
            }
        }
        if (!stageCamera)
            EditorGUILayout.HelpBox(stageRoot ? "舞台の様子は Scene ビューまたは Game ビューで確認できます。" : "会場プレハブをシーンに配置すると照明卓を使えます。", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            var status = GUILayoutUtility.GetRect(102, 32, GUILayout.Width(102));
            if (Event.current.type == EventType.Repaint)
            {
                var tint = ready ? (receiving ? new Color(.38f,.68f,1f) : new Color(.40f,.87f,.72f)) : Color.gray;
                EditorGUI.DrawRect(new Rect(status.x + 2, status.y + 8, 3, 16), tint);
                var label = ready ? (receiving ? "配信卓" : external ? "会場卓・配信待ち" : "会場卓") : playing ? "会場を準備中" : "配置プレビュー";
                GUI.Label(new Rect(status.x + 10, status.y + 7, status.width - 10, 18), label, EditorStyles.miniBoldLabel);
            }
            using (new EditorGUI.DisabledScope(!ready || receiving))
            {
                Cue("イントロ", "_LookIntro", current, 0);
                Cue("歌  ·  床をなぞる", "_LookVerse", current, 1);
                Cue("サビ  ·  両袖から開く", "_LookChorus", current, 4);
            }
        }
        if(urlPage) { DrawVideo(ready,external); return; }
        liveMixer.Draw(desk,ready,receiving,position.width,position.height,previewDesk);
        showStageControls = EditorGUILayout.Foldout(showStageControls, "影響度・出演人数・プリセット保存", true);
        if (showStageControls)
        {
            responseMix.Draw(desk,ready,receiving,venue.name);
            DrawStageControls(ready, receiving);
        }
    }

    void DrawStageControls(bool ready, bool receiving)
    {
        using (new EditorGUI.DisabledScope(!ready || receiving))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("出演人数",GUILayout.Width(70));
                int formation = ready && desk.GetProgramVariable("outSpotFlags") is int flags ? ((flags >> 1) & 3) : -1;
                int selected = formation >= 2 ? formation - 2 : -1;
                int next = GUILayout.Toolbar(selected, CastSizes, EditorStyles.miniButton, GUILayout.Width(69));
                if (next >= 0 && next != selected) desk.SendCustomEvent(next == 0 ? "_Cast3" : "_Cast5");
            }
        }
        bool playing = EditorApplication.isPlaying;
        using (new EditorGUI.DisabledScope(playing ? !ready : !stageRoot || SessionState.GetString(CapturedStage,"") != venue.path))
        {
            if (GUILayout.Button(playing ? "現在の演出を記録" : "記録した演出と配置を新規プレハブに保存"))
            {
                try
                {
                    if (playing)
                    {
                        PrismLive.Rehearsal.Editor.PrismSaveVenueLook.Capture(desk.transform.root.gameObject);
                        SessionState.SetString(CapturedStage, venue.path);
                        ShowNotification(new GUIContent("記録しました。再生停止後、ここから保存できます。"));
                    }
                    else
                    {
                        string target = EditorUtility.SaveFilePanelInProject("演出と配置を保存", venue.name+" Custom","prefab","Assets内の新しい名前を選んでください。");
                        if (target.Length > 0)
                        {
                            var asset = PrismLive.Rehearsal.Editor.PrismSaveVenueLook.SaveCaptured(stageRoot,target);
                            EditorGUIUtility.PingObject(asset);
                        }
                    }
                }
                catch (System.Exception e) { ShowNotification(new GUIContent(e.Message)); }
            }
        }
    }

    void DrawVideo(bool ready,bool external)
    {
        using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            GUILayout.Label("配信と会場卓",EditorStyles.boldLabel);
            using(new EditorGUI.DisabledScope(!ready))
            {
                int source=GUILayout.Toolbar(external?1:0,new[]{"会場卓","配信信号"},EditorStyles.miniButton);
                if((source==1)!=external)desk.SendCustomEvent(source==1?"_InputVideo":"_InputLocal");
            }
            using(new EditorGUI.DisabledScope(!ready || !video))
            {
                streamUrl=EditorGUILayout.TextField("iwaSync3  URL",streamUrl);
                using(new EditorGUILayout.HorizontalScope())
                {
                    using(new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(streamUrl)))
                    {
                        if(GUILayout.Button("ライブを受信"))StartVideo("_Stream");
                        if(GUILayout.Button("動画を再生"))StartVideo("_File");
                    }
                    if(GUILayout.Button("停止"))video.SendCustomEvent("_Stop");
                }
                if(video && video.GetProgramVariable("transportStatus") is UnityEngine.UI.Text status)
                    GUILayout.Label(status.text,EditorStyles.wordWrappedLabel);
            }
        }
    }

    void StartVideo(string action)
    {
        var field=video.GetProgramVariable("urlField") as VRCUrlInputField;
        if(!field)return;
        field.SetUrl(new VRCUrl(streamUrl.Trim()));
        video.SendCustomEvent(action);
    }

    void Cue(string label, string command, object current, int cue)
    {
        bool selected = current is int active && active == cue;
        var rect = GUILayoutUtility.GetRect(new GUIContent(label), GUI.skin.button, GUILayout.ExpandWidth(true), GUILayout.Height(32));
        if (GUI.Toggle(rect, selected, label, GUI.skin.button) != selected && desk) desk.SendCustomEvent(command);
        if (selected && Event.current.type == EventType.Repaint)
        {
            var tint = cue == 4 ? new Color(1f,.48f,.77f) : cue == 1 ? new Color(.32f,.83f,.78f) : new Color(1f,.69f,.36f);
            EditorGUI.DrawRect(new Rect(rect.x + 1, rect.yMax - 3, rect.width - 2, 2), tint);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using UdonSharpEditor;
using UdonSharp.Compiler;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;

public static class ShowDeskPad
{
    const string Name = "ArmoniaWorldLight • Quick GO";
    const int Width = 960, Height = 568;
    static readonly Color Ink = new Color32(11, 15, 22, 255);
    static readonly Color Key = new Color32(36, 49, 66, 255);
    static readonly Color Empty = new Color32(25, 34, 46, 255);
    static readonly Color Selected = new Color32(17, 84, 96, 255);
    static readonly Color Cyan = new Color32(86, 221, 235, 255);
    static readonly Color Lime = new Color32(187, 243, 107, 255);
    static readonly Color Amber = new Color32(255, 185, 89, 255);
    static readonly Color Rose = new Color32(255, 103, 123, 255);

    [MenuItem("ArmoniaWorldLight/かんたん卓を設置")]
    public static void Add()
    {
        var scene = SceneManager.GetActiveScene();
        var pad = Install(scene);
        Selection.activeGameObject = pad;
        EditorSceneManager.MarkSceneDirty(scene);
    }

    static GameObject Install(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var existing = roots.FirstOrDefault(root => root.name == Name);
        if (existing) return existing;
        var panels = roots.SelectMany(root => root.GetComponentsInChildren<ConductorPanel>(true)).ToArray();
        if (panels.Length != 1) throw new InvalidOperationException("会場シーンに主卓を1台置いてください。");
        var panel = panels[0];
        var control = UdonSharpEditorUtility.GetBackingUdonBehaviour(panel);
        var desk = UdonSharpEditorUtility.GetBackingUdonBehaviour(panel.desk);
        var main = panel.livePage.GetComponentInParent<Canvas>(true).rootCanvas;
        var anchor = (RectTransform)main.transform;
        var board = new GameObject(Name, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(VRCUiShape));
        Undo.RegisterCreatedObjectUndo(board, Name);
        var rect = (RectTransform)board.transform;
        board.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        board.layer = main.gameObject.layer;
        rect.sizeDelta = new Vector2(Width, Height);
        rect.localScale = Vector3.one * .00135f;
        var offset = anchor.rect.width * anchor.lossyScale.x * .5f + Width * rect.localScale.x * .5f + .1f;
        rect.SetPositionAndRotation(anchor.position + anchor.right * offset + Vector3.up * .13f,
                                    Quaternion.AngleAxis(20, Vector3.up) * anchor.rotation);
        var hit = board.GetComponent<BoxCollider>();
        if (!hit) hit = board.AddComponent<BoxCollider>();
        hit.isTrigger = true;
        hit.size = new Vector3(Width, Height, 1);
        hit.center = Vector3.forward * .5f;
        // Absorb additive stage light behind the display, leaving the UI trigger unobstructed.
        PrismPanelDepth.Fit(rect);
        var back = rect.Find(PrismPanelDepth.Backing);
        back.localPosition = new Vector3(0, 0, 33);
        back.localScale = new Vector3(Width + 36, Height + 36, 56);
        var graphite = back.GetComponent<MeshRenderer>().sharedMaterial;
        var upright = Quaternion.Euler(0, rect.eulerAngles.y, 0);
        var centre = rect.position + upright * Vector3.forward * .076f;
        void Stand(string name, Vector3 local, Vector3 scale)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(piece.GetComponent<Collider>());
            piece.name = name;
            piece.transform.SetPositionAndRotation(centre + upright*local, upright);
            piece.transform.localScale = scale;
            piece.transform.SetParent(rect, true);
            piece.GetComponent<MeshRenderer>().sharedMaterial = graphite;
        }
        foreach (float x in new[]{ -.43f, .43f })
        {
            Stand("Pedestal", new Vector3(x,-.575f,0), new Vector3(.08f,1.08f,.087f));
            Stand("Foot", new Vector3(x,-1.118f,-.031f), new Vector3(.17f,.064f,.33f));
        }
        Stand("Brace", new Vector3(0,-.465f,0), new Vector3(.86f,.08f,.068f));
        var face = ConductorSurface.Area(rect, "Live", 0, 0, Width, Height, Ink);
        var state = board.AddUdonSharpComponent<QuickGoReadout>();
        state.desk = panel.desk;
        state.key = Key;
        state.accent = Cyan;
        state.selected = Selected;
        state.standby = Amber;
        state.empty = Empty;
        state.warning = Rose;
        ConductorSurface.Area(face, "Edge", 0, 0, Width, 4, Cyan);
        ConductorSurface.Label(face, "QUICK GO", 24, 9, 188, 61, 28);
        state.status = ConductorSurface.Label(face, "会場操作", 212, 9, 337, 61, 21);
        state.sources = new[]{
            ConductorSurface.Button(face, desk, "_InputLocal", "会場で操作", 550, 15, 188, 54, Selected, 22),
            ConductorSurface.Button(face, desk, "_InputVideo", "配信に戻す", 748, 15, 188, 54, Key, 22)
        };
        state.looks = new Image[3];
        string[] lookNames = { "イントロ", "歌", "サビ" };
        string[] lookActions = { "_LookIntro", "_LookVerse", "_LookChorus" };
        for (int i=0; i<3; i++)
            state.looks[i] = ConductorSurface.Button(face, desk, lookActions[i], lookNames[i], 24+i*308, 84, 296, 83, Key, 29);
        ConductorSurface.Label(face, "主卓のキュー", 24, 175, 400, 48, 21).color = Cyan;
        state.cues = new Image[8];
        state.labels = new Text[8];
        for (int i=0; i<8; i++)
        {
            var key = ConductorSurface.Button(face, control, "_Executor" + i, "",
                                              24 + i%4*231, 224 + i/4*100, 219, 89, Key);
            state.cues[i] = key;
            ConductorSurface.Label(key.rectTransform, "CUE  0" + (i+1), 0, 4, 219, 47, 27, true);
            state.labels[i] = ConductorSurface.Label(key.rectTransform, "空き", 0, 47, 219, 36, 19, true);
            UnityEventTools.AddStringPersistentListener(key.GetComponent<Button>().onClick, control.SendCustomEvent, "_FixtureGo");
        }
        state.next = ConductorSurface.Button(face, control, "_FixtureNext", "GO NEXT", 24, 440, 219, 102, Lime, 28);
        state.next.GetComponentInChildren<Text>().color = Ink;
        state.motion = ConductorSurface.Button(face, desk, "_MotionHold", "動きを停止", 255, 440, 219, 102, Key, 24);
        state.holdLabel = state.motion.GetComponentInChildren<Text>();
        state.blackout = ConductorSurface.Button(face, desk, "_Blackout", "暗転", 486, 440, 219, 102, new Color32(97, 25, 36, 255), 28);
        ConductorSurface.Button(face, desk, "_Restore", "復帰", 717, 440, 219, 102, Key, 28);
        ConductorSurface.Copy(state);
        return board;
    }

    public static void InstallAndVerify()
    {
        UdonSharpProgramAssetAutoGenerator.EnsurePrograms();
        UdonSharpCompilerV1.CompileSync();
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("QA/Encore/Venue");
        using (var report = new StreamWriter("QA/Encore/Venue/QuickGo.txt"))
        for (int i = 0; i < 3; i++)
        {
            string path = PrismVenueWorlds.ScenePath(i);
            var scene = EditorSceneManager.OpenScene(path);
            var previous = scene.GetRootGameObjects().SingleOrDefault(root => root.name == Name);
            if (previous) UnityEngine.Object.DestroyImmediate(previous);
            Install(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(path);
            var reopened = EditorSceneManager.OpenScene(path);
            var pad = reopened.GetRootGameObjects().Single(root => root.name == Name);
            var buttons = pad.GetComponentsInChildren<Button>();
            if (buttons.Length != 17 || !pad.GetComponent<VRCUiShape>() || !pad.GetComponent<BoxCollider>())
                throw new InvalidDataException(path);
            foreach (var button in buttons)
            {
                var calls = new SerializedObject(button).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
                if (calls.arraySize != (button.name.StartsWith("_Executor") ? 2 : 1)) throw new InvalidDataException(button.name);
                for (int j = 0; j < calls.arraySize; j++)
                {
                    var call = calls.GetArrayElementAtIndex(j);
                    var target = call.FindPropertyRelative("m_Target").objectReferenceValue as UdonBehaviour;
                    string action = call.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue;
                    if (!target || action != (j == 0 ? button.name : "_FixtureGo") ||
                        call.FindPropertyRelative("m_MethodName").stringValue != "SendCustomEvent")
                        throw new InvalidDataException(button.name);
                }
            }
            report.WriteLine("PASS " + path + " | 17 buttons, 25 persistent Udon calls, VRCUiShape, trigger. Position " + pad.transform.position);
        }
        AssetDatabase.ExportPackage(new[]{"Assets/PrismLive/Editor/ShowDeskPad.cs",
            "Assets/PrismLive/Runtime/QuickGoReadout.cs", "Assets/PrismLive/Runtime/QuickGoReadout.asset"},
            "Build/ArmoniaWorldLight-QuickGO.unitypackage", ExportPackageOptions.Default);
    }
}

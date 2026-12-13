using System;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;

public static class PrismVenueWorldsTransit
{
    public static readonly string[] MountNames = {
        "Guest directory mount", "House return mount", "FOH return mount", "Stage return mount", "Rear return mount"
    };

    static readonly Color Background = new Color32(16, 27, 37, 255);
    static readonly Color Key = new Color32(43, 61, 73, 255);
    static readonly Color Ink = new Color32(247, 248, 242, 255);
    static readonly Color[] Accents = {
        new Color32(118, 232, 220, 255), new Color32(116, 202, 254, 255), new Color32(255, 183, 130, 255)
    };
    static readonly string[] Actions = {"_Audience", "_LightingDesk", "_StageWing", "_RearView"};
    static readonly string[] Labels = {"客席へ移動", "照明卓へ移動", "舞台袖へ移動", "後方立見へ移動"};

    public static void Install(int venue, Transform stage, Transform[] stops)
    {
        if (stops == null || stops.Length != 5 || stops.Any(t => !t))
            throw new InvalidOperationException("Venue requires five arrival anchors.");
        var roots = stage.gameObject.scene.GetRootGameObjects();
        var markers = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var controller = new GameObject("Local venue transport");
        var transit = controller.AddUdonSharpComponent<PrismVenueTransit>();
        transit.audience = stops[1];
        transit.lightingDesk = stops[2];
        transit.stageWing = stops[3];
        transit.foyer = stops[4];
        transit.rear = markers.Single(t => t.name == "Rear audience view");
        var receiver = UdonSharpEditorUtility.GetBackingUdonBehaviour(transit);
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/PrismLive/Fonts/NotoSansJP-Bold.otf");
        if (!font) throw new InvalidOperationException("Missing venue font.");
        var accent = Accents[venue];
        for (int i = 0; i < MountNames.Length; ++i)
        {
            var mount = markers.Single(t => t.name == MountNames[i]);
            if (i == 0)
            {
                var face = Face(mount, "Venue directory", 540, 394, accent);
                Caption(face, font, "見たい場所へ移動", 24, 8, 488, 46, 27);
                for (int k = 0; k < Actions.Length; ++k)
                    Button(face, font, receiver, Actions[k], Labels[k], 20, 60 + k * 82, 500, 72, accent);
            }
            else if (i == 4)
            {
                var face = Face(mount, "Rear return and rehearsal", 640, 98, accent);
                Button(face, font, receiver, "_Foyer", "入口に戻る", 14, 12, 287, 74, accent);
                var toggle = Button(face, font, receiver, "_RearPanel", "演出卓を開く", 311, 12, 315, 74, accent);
                transit.rearToggleLabel = toggle.GetComponentInChildren<Text>();
                var keys = Face(mount, "Rear rehearsal cues", 640, 266, accent);
                var wing = keys.parent;
                wing.localPosition = Vector3.up * .374f;
                Caption(keys, font, "会場共用の演出を切替", 22, 4, 570, 42, 24);
                var cues = new[] { "_LookIntro", "_LookVerse", "_LookChorus" };
                var labels = new[] { "イントロ", "歌", "サビ" };
                var cueTarget = UdonSharpEditorUtility.GetBackingUdonBehaviour(stage.GetComponentInChildren<PrismDesk>(true));
                for (int k = 0; k < cues.Length; k++)
                    Button(keys, font, cueTarget, cues[k], labels[k], 16, 48 + 71 * k, 608, 64, accent);
                transit.rearPanel = wing.gameObject;
                transit.rearPanel.SetActive(false);
            }
            else
            {
                var face = Face(mount, "Foyer return", 390, 98, accent);
                Button(face, font, receiver, "_Foyer", "入口に戻る", 16, 12, 360, 74, accent);
            }
        }
        UdonSharpEditorUtility.CopyProxyToUdon(transit);
        PrismBundle.BindCompiledPrograms(controller);
    }

    static RectTransform Face(Transform mount, string name, int width, int height, Color accent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(VRCUiShape));
        var rect = (RectTransform)go.transform;
        rect.SetParent(mount, false);
        rect.localScale = Vector3.one * .002f;
        rect.sizeDelta = new Vector2(width, height);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var collider = go.GetComponent<BoxCollider>();
        if (!collider) collider = go.AddComponent<BoxCollider>();
        collider.isTrigger = true;
        collider.size = new Vector3(width, height, 1);
        collider.center = new Vector3(0, 0, .5f);
        PrismPanelDepth.Fit(rect);
        var face = PrismPanelBuilder.Box(rect, "Face", 0, 0, width, height, Background).rectTransform;
        PrismPanelBuilder.Box(face, "Edge", 0, 0, 6, height, accent);
        return face;
    }

    static UnityEngine.UI.Button Button(RectTransform parent, Font font, UdonBehaviour receiver, string action,
        string caption, int x, int y, int width, int height, Color accent)
    {
        var image = PrismPanelBuilder.Box(parent, action, x, y, width, height, Key);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = accent;
        colors.pressedColor = new Color(.64f, .78f, .82f);
        button.colors = colors;
        UnityEventTools.AddStringPersistentListener(button.onClick, receiver.SendCustomEvent, action);
        Caption(image.rectTransform, font, caption, 18, 0, width - 76, height, 29);
        var arrow = Caption(image.rectTransform, font, "›", width - 58, 0, 36, height, 42);
        arrow.color = accent;
        return button;
    }

    static Text Caption(RectTransform parent, Font font, string caption, int x, int y, int width, int height, int size)
    {
        var text = PrismPanelBuilder.Place(parent, caption, x, y, width, height).gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleLeft;
        text.text = caption;
        text.color = Ink;
        text.raycastTarget = false;
        return text;
    }
}

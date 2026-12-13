using System;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;

public static class PrismPanelBuilder
{
    private const float FaceWidth = 1240f;
    private const float FaceHeight = 655f;
    private const float MetresPerPixel = .00172f;
    private const string FontPath = "Assets/PrismLive/Fonts/NotoSansJP-Bold.otf";
    private const string BodyPath = "Assets/PrismLive/Materials/ConsoleGraphite.mat";

    private static readonly Color Face = Rgb(16, 21, 27);
    private static readonly Color Key = Rgb(27, 36, 46);
    private static readonly Color Ink = Rgb(245, 248, 250);
    private static readonly Color Muted = Rgb(172, 188, 196);
    private static readonly Color Rule = Rgb(55, 67, 77);
    private static readonly Color Mint = Rgb(139, 238, 207);
    private static readonly Color[] Palette = {
        Rgb(255, 194, 109), Rgb(255, 125, 159), Rgb(153, 199, 255),
        Rgb(192, 158, 255), Rgb(104, 230, 231), Rgb(245, 246, 237)
    };

    public static void Build(Transform parent, PrismDesk desk)
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        var receiver = UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
        if (!font || !receiver)
            throw new InvalidOperationException("The desk requires its Japanese font and a backing UdonBehaviour.");

        var station = new GameObject("FOH • Prism Live").transform;
        station.SetParent(parent, false);
        station.localPosition = new Vector3(0f, 0f, -7.2f);
        var facePosition = new Vector3(0f, 1.02f, 0f);
        var faceRotation = Quaternion.Euler(28f, 0f, 0f);
        BuildHousing(station, facePosition, faceRotation);

        var board = new GameObject("Lighting Console", typeof(RectTransform), typeof(Canvas),
            typeof(GraphicRaycaster), typeof(VRCUiShape));
        board.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)board.transform;
        rect.SetParent(station, false);
        rect.localPosition = facePosition;
        rect.localRotation = faceRotation;
        rect.localScale = Vector3.one * MetresPerPixel;
        rect.sizeDelta = new Vector2(FaceWidth, FaceHeight);
        var collider = board.GetComponent<BoxCollider>();
        if (!collider) collider = board.AddComponent<BoxCollider>();
        collider.isTrigger = true;
        collider.center = new Vector3(0f, 0f, .5f);
        collider.size = new Vector3(FaceWidth, FaceHeight, 1f);

        var surface = Box(rect, "Surface", 0, 0, FaceWidth, FaceHeight, Face);
        var ui = new FaceBuilder(surface.rectTransform, font, receiver);
        ui.Build(desk);
        UdonSharpEditorUtility.CopyProxyToUdon(desk);
        EditorUtility.SetDirty(desk);
        EditorUtility.SetDirty(receiver);
    }

    private sealed class FaceBuilder
    {
        private readonly RectTransform face;
        private readonly Font font;
        private readonly UdonBehaviour receiver;

        public FaceBuilder(RectTransform face, Font font, UdonBehaviour receiver)
        {
            this.face = face;
            this.font = font;
            this.receiver = receiver;
        }

        public void Build(PrismDesk desk)
        {
            Box(face, "Brand mark", 28, 23, 5, 43, Mint);
            Label(face, "Prism Live", "ArmoniaWorldLight", 47, 11, 234, 58, 23, Ink);
            Label(face, "Console title", "照明卓", 282, 18, 106, 47, 22, Muted);

            var well = Box(face, "Live status", 421, 17, 480, 53, Rgb(10, 16, 20)).rectTransform;
            Label(well, "Live", "LIVE", 17, 0, 64, 53, 16, Mint);
            desk.statusText = Label(well, "Status", "点灯中　オープニング", 84, 0, 389, 53, 22, Ink);
            desk.statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            desk.statusText.verticalOverflow = VerticalWrapMode.Truncate;
            desk.statusText.resizeTextForBestFit = true;
            desk.statusText.resizeTextMinSize = 15;
            desk.statusText.resizeTextMaxSize = 22;
            desk.blackoutKey = MakeKey(face, "_Blackout", "暗転", 928, 17, 132, 53, 23);
            Box(desk.blackoutKey.rectTransform, "Blackout edge", 0, 0, 4, 53, Rgb(252, 121, 120));
            var restore = MakeKey(face, "_Restore", "復帰", 1070, 17, 142, 53, 23);
            Box(restore.rectTransform, "Restore edge", 0, 0, 4, 53, Mint);

            Box(face, "Header rule", 28, 82, 1184, 1.5f, Rule);
            Label(face, "Cues title", "ワンタッチ演出", 28, 86, 390, 35, 19, Muted);
            MakeCues(desk);
            Box(face, "Cue rule", 28, 213, 1184, 1.5f, Rule);
            Box(face, "Trim divider", 852, 231, 1.5f, 323, Rule);

            desk.targetKeys = OptionRow("狙い", "_Target", 236,
                new[] { "中央", "左", "右", "ワイド", "客席上", "演者追尾" });
            desk.motionKeys = OptionRow("動き", "_Motion", 301,
                new[] { "固定", "スイープ", "交差", "扇形", "チェイス" });
            desk.paletteKeys = OptionRow("色", "_Palette", 366,
                new[] { "金", "ローズ", "アイス", "紫", "シアン", "白" }, true);
            desk.laserKeys = OptionRow("レーザー", "_Laser", 431,
                new[] { "消灯", "2本", "4本", "8本", "16本" });
            desk.ballKeys = OptionRow("ミラーボール", "_Ball", 496,
                new[] { "消灯", "ゆっくり", "速い" });

            desk.levelText = Stepper("明るさ", "_Level", 233);
            desk.widthText = Stepper("ムービング幅", "_Width", 345);
            desk.speedText = Stepper("動く速さ", "_Speed", 457);

            Box(face, "Atmosphere rule", 28, 564, 1184, 1.5f, Rule);
            desk.noiseKeys = OptionRow("幅ノイズ", "_Noise", 579,
                new[] { "滑らか", "ゆらぎ", "荒い" }, labelX: 28, left: 158, right: 621);
            desk.fogKeys = OptionRow("フォグ", "_Fog", 579,
                new[] { "切", "薄", "濃" }, labelX: 664, left: 782, right: 1212);
        }

        private void MakeCues(PrismDesk desk)
        {
            string[] names = { "オープニング", "Aメロ", "バラード", "ビルド", "サビ", "フィナーレ" };
            int[] rays = { 2, 3, 3, 4, 5, 6 };
            Color[] tints = { Palette[0], Palette[4], Palette[2], Palette[3], Palette[1], Palette[0] };
            desk.cueKeys = new Image[names.Length];
            const float width = 189f;
            for (int i = 0; i < names.Length; i++)
            {
                float x = 28 + i * 199;
                var key = MakeKey(face, "_Cue" + i, null, x, 124, width, 74, 20);
                var pad = key.rectTransform;
                Box(pad, "Cue accent", 0, 0, width, 3f, tints[i]);
                Label(pad, "Cue number", (i + 1).ToString("00"), 12, 5, 44, 27, 15, tints[i]);
                Label(pad, "Cue name", names[i], 12, 31, width - 17, 39, 20, Ink);
                for (int j = 0; j < rays[i]; j++)
                {
                    float fraction = (float)j / (rays[i] - 1);
                    float angle = Mathf.Lerp(-47f, 47f, fraction);
                    var ray = Box(pad, "Beam", width - 39, 7, 1.8f, 21f, tints[i]).rectTransform;
                    ray.pivot = new Vector2(.5f, 0f);
                    ray.anchoredPosition = new Vector2(width - 33, -30);
                    ray.localRotation = Quaternion.Euler(0, 0, angle);
                }
                desk.cueKeys[i] = key;
            }
        }

        private Image[] OptionRow(string title, string prefix, float y, string[] labels, bool swatches = false,
            float labelX = 28f, float left = 158f, float right = 829f)
        {
            Label(face, prefix + " title", title, labelX, y, 119, 52, 19, Muted);
            const float gap = 8f;
            float width = (right - left - (labels.Length - 1) * gap) / labels.Length;
            var images = new Image[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                var key = MakeKey(face, prefix + i, labels[i], left + i * (width + gap), y, width, 52, 19);
                if (swatches) Box(key.rectTransform, "Gel", 8, 45, width - 16, 3, Palette[i]);
                images[i] = key;
            }
            return images;
        }

        private Text Stepper(string title, string prefix, float y)
        {
            Label(face, prefix + " title", title, 879, y, 206, 32, 20, Muted);
            var value = Label(face, prefix + " value", "—", 1075, y, 136, 32, 24, Ink, TextAnchor.MiddleRight);
            MakeKey(face, prefix + "Down", "−", 879, y + 40, 161, 50, 27);
            MakeKey(face, prefix + "Up", "＋", 1049, y + 40, 163, 50, 27);
            return value;
        }

        private Image MakeKey(RectTransform parent, string action, string caption, float x, float y,
            float width, float height, int typeSize)
        {
            var image = Box(parent, "Key" + action, x, y, width, height, Key);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = new Color(.84f, .86f, .87f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(.60f, .82f, .76f);
            colors.selectedColor = colors.normalColor;
            colors.fadeDuration = .07f;
            button.colors = colors;
            UnityEventTools.AddStringPersistentListener(button.onClick, receiver.SendCustomEvent, action);
            if (caption != null)
                Label(image.rectTransform, "Label", caption, 0, 0, width, height, typeSize, Ink, TextAnchor.MiddleCenter);
            return image;
        }

        private Text Label(RectTransform parent, string name, string value, float x, float y, float width,
            float height, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var rect = Place(parent, name, x, y, width, height);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.text = value;
            label.alignment = align;
            label.raycastTarget = false;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }
    }

    private static void BuildHousing(Transform station, Vector3 facePosition, Quaternion faceRotation)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(BodyPath);
        if (!material)
        {
            if (!AssetDatabase.IsValidFolder("Assets/PrismLive/Materials"))
                AssetDatabase.CreateFolder("Assets/PrismLive", "Materials");
            material = new Material(Shader.Find("Standard")) { name = "Console Graphite", color = Rgb(46, 52, 59) };
            material.SetFloat("_Metallic", .46f);
            material.SetFloat("_Glossiness", .37f);
            AssetDatabase.CreateAsset(material, BodyPath);
        }
        var width = FaceWidth * MetresPerPixel;
        var height = FaceHeight * MetresPerPixel;
        var bodyPosition = facePosition + faceRotation * new Vector3(0f, 0f, .049f);
        Block(station, "Chassis", bodyPosition, faceRotation, new Vector3(width + .052f, height + .052f, .083f), material);
        foreach (float x in new[] { -.78f, .78f })
        {
            Block(station, "Pedestal", new Vector3(x, .52f, .076f), Quaternion.identity,
                new Vector3(.085f, 1.0f, .104f), material);
            Block(station, "Foot", new Vector3(x, .032f, .045f), Quaternion.identity,
                new Vector3(.185f, .064f, .39f), material);
        }
        Block(station, "Tie beam", new Vector3(0f, .67f, .076f), Quaternion.identity,
            new Vector3(1.56f, .08f, .09f), material);
    }

    private static void Block(Transform parent, string name, Vector3 position, Quaternion rotation,
        Vector3 size, Material material)
    {
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = position;
        block.transform.localRotation = rotation;
        block.transform.localScale = size;
        block.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    internal static Image Box(RectTransform parent, string name, float x, float y, float width, float height, Color color)
    {
        var rect = Place(parent, name, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static RectTransform Place(RectTransform parent, string name, float x, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }

    private static Color Rgb(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }
}

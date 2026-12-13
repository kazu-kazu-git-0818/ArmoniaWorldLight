using UnityEditor;
using UnityEngine;

public sealed class PrismFixtureViewer : EditorWindow
{
    static readonly string[] Optics = { "ウォッシュ", "プロファイル" };
    static readonly int[] FixtureIndices = { 6, 0 };
    const string Stage = "Assets/PrismLive/VenueKits/WideStages/ExpoHall.prefab";

    PreviewRenderUtility preview;
    PrismArenaRig equipment;
    Material lensTestMaterial;
    Material sourceMaterial;
    Mesh measuredMesh;
    Bounds housingBounds;
    bool lampTest;
    int selected;
    float yaw = 29f, pitch = 12f, zoom = 1f;

    [MenuItem("ArmoniaWorldLight/灯体を360°で見る")]
    public static void Open()
    {
        var window = GetWindow<PrismFixtureViewer>("灯体の外観");
        window.minSize = new Vector2(350, 250);
        window.Show();
    }

    void OnDisable()
    {
        if (preview != null) preview.Cleanup();
        preview = null;
        if (lensTestMaterial) DestroyImmediate(lensTestMaterial);
        sourceMaterial = null;
    }

    void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            selected = GUILayout.Toolbar(selected, Optics, EditorStyles.toolbarButton);
            GUILayout.FlexibleSpace();
            lampTest = GUILayout.Toggle(lampTest, "点灯確認", EditorStyles.toolbarButton);
            if (GUILayout.Button("初期視点", EditorStyles.toolbarButton))
            {
                yaw = 29f; pitch = 12f; zoom = 1f;
            }
        }

        if (!equipment)
        {
            var stage = AssetDatabase.LoadAssetAtPath<GameObject>(Stage);
            if (stage) equipment = stage.GetComponentInChildren<PrismArenaRig>(true);
        }
        int slot = FixtureIndices[selected];
        if (!equipment || equipment.hardware == null || equipment.hardware.Length <= slot || !equipment.hardware[slot])
        {
            EditorGUILayout.HelpBox("展示ホールの灯体を読み込んでいます。", MessageType.Info);
            return;
        }
        var renderer = equipment.hardware[slot];
        var filter = renderer.GetComponent<MeshFilter>();
        if (!filter || !filter.sharedMesh) return;
        var mesh = filter.sharedMesh;
        var rect = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        int control = GUIUtility.GetControlID(FocusType.Passive, rect);
        var input = Event.current;
        if (input.type == EventType.MouseDown && rect.Contains(input.mousePosition) && input.button == 0)
        {
            GUIUtility.hotControl = control; input.Use();
        }
        if (input.type == EventType.MouseDrag && GUIUtility.hotControl == control)
        {
            yaw -= input.delta.x * .6f; pitch = Mathf.Clamp(pitch + input.delta.y * .5f, -85f, 85f);
            input.Use(); Repaint();
        }
        if (input.type == EventType.MouseUp && GUIUtility.hotControl == control)
        {
            GUIUtility.hotControl = 0; input.Use();
        }
        if (input.type == EventType.ScrollWheel && rect.Contains(input.mousePosition))
        {
            zoom = Mathf.Clamp(zoom * Mathf.Exp(.065f * input.delta.y), .63f, 2.2f); input.Use(); Repaint();
        }
        EditorGUIUtility.AddCursorRect(rect, MouseCursor.Pan);
        if (Event.current.type == EventType.Repaint && rect.width > 8 && rect.height > 8)
            DrawFixture(rect, mesh, renderer);
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button("前面", EditorStyles.toolbarButton)) { yaw = 0; pitch = 4; }
            if (GUILayout.Button("側面", EditorStyles.toolbarButton)) { yaw = 89; pitch = 9; }
            if (GUILayout.Button("背面", EditorStyles.toolbarButton)) { yaw = 160; pitch = 16; }
            if (position.width > 530) GUILayout.Label("ドラッグで回転　ホイールで拡大", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("メッシュを選択", EditorStyles.toolbarButton)) Selection.activeObject = mesh;
        }
    }

    void DrawFixture(Rect rect, Mesh mesh, MeshRenderer renderer)
    {
        if (preview == null)
        {
            preview = new PreviewRenderUtility();
            preview.camera.fieldOfView = 32f;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.072f, .085f, .105f);
            preview.ambientColor = new Color(.38f, .40f, .44f);
            preview.lights[0].intensity = 1.45f;
            preview.lights[0].transform.rotation = Quaternion.Euler(42, -45, 0);
            preview.lights[1].intensity = 1.1f;
            preview.lights[1].transform.rotation = Quaternion.Euler(25, 145, 0);
        }
        preview.BeginPreview(rect, GUIStyle.none);
        if (measuredMesh != mesh)
        {
            // The stage meshes have enlarged culling bounds for pan/tilt. Frame the neutral shell itself.
            var vertices = mesh.vertices;
            housingBounds = vertices.Length > 0 ? new Bounds(vertices[0], Vector3.zero) : mesh.bounds;
            foreach (var vertex in vertices) housingBounds.Encapsulate(vertex);
            measuredMesh = mesh;
        }
        var centre = housingBounds.center;
        float radius = Mathf.Max(.05f, housingBounds.extents.magnitude);
        var eye = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
        var cameraRotation = Quaternion.LookRotation(-eye, Vector3.up);
        var right = cameraRotation * Vector3.right;
        var up = cameraRotation * Vector3.up;
        float verticalSlope = Mathf.Tan(.5f * preview.camera.fieldOfView * Mathf.Deg2Rad);
        float horizontalSlope = verticalSlope * rect.width / rect.height;
        float fit = .05f;
        for (int corner = 0; corner < 8; corner++)
        {
            var signs = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
            var offset = Vector3.Scale(housingBounds.extents, signs);
            float projected = Mathf.Max(Mathf.Abs(Vector3.Dot(offset, right)) / horizontalSlope,
                                        Mathf.Abs(Vector3.Dot(offset, up)) / verticalSlope);
            fit = Mathf.Max(fit, Vector3.Dot(offset, eye) + projected);
        }
        float distance = fit * 1.10f * zoom;
        preview.camera.transform.position = centre + eye * distance;
        preview.camera.transform.LookAt(centre);
        preview.camera.nearClipPlane = Mathf.Max(.005f, distance - radius * 1.3f);
        preview.camera.farClipPlane = distance + radius * 2f;
        var materials = renderer.sharedMaterials;
        for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
        {
            var material = materials[i];
            if (!material) continue;
            if (lampTest && material.HasProperty("_Level") && material.HasProperty("_Ink"))
            {
                if (sourceMaterial != material || !lensTestMaterial)
                {
                    if (lensTestMaterial) DestroyImmediate(lensTestMaterial);
                    lensTestMaterial = new Material(material) { hideFlags = HideFlags.HideAndDontSave };
                    lensTestMaterial.SetFloat("_Level", .65f);
                    lensTestMaterial.SetColor("_Ink", new Color(.60f,.87f,1f));
                    sourceMaterial = material;
                }
                material = lensTestMaterial;
            }
            preview.DrawMesh(mesh, Matrix4x4.identity, material, i);
        }
        preview.camera.Render();
        GUI.DrawTexture(rect, preview.EndPreview(), ScaleMode.StretchToFill, false);
    }
}

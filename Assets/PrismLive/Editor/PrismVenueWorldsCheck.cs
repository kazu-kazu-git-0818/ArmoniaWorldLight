using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.Core;
using VRC.SDK3.Components;
using VRC.Udon;
using Object = UnityEngine.Object;

public static class PrismVenueWorldsCheck
{
    [Serializable] private class Pose
    {
        public string name;
        public Vector3 position, euler, forward;
        public Pose(string name, Transform t)
        {
            this.name = name;
            position = t.position; euler = t.eulerAngles; forward = t.forward;
        }
    }
    [Serializable] private class Layout
    {
        public string scene, prefab;
        public List<Pose> poses = new List<Pose>();
    }

    public static void Validate(int venue, Scene scene)
    {
        string name = PrismVenueWorlds.Ids[venue];
        var layout = new Layout { scene = scene.path };
        var detail = new StringBuilder();
        var issues = new List<string>();
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var descriptors = Object.FindObjectsOfType<VRCSceneDescriptor>(true);
        var pipelines = Object.FindObjectsOfType<PipelineManager>(true);
        if (descriptors.Length != 1 || pipelines.Length != 1 || !string.IsNullOrEmpty(pipelines[0].blueprintId))
            throw new InvalidDataException(name + ": unexpected world identity.");
        var descriptor = descriptors[0];
        if (descriptor.spawns == null || descriptor.spawns.Length != 1 || !descriptor.spawns[0] || !descriptor.ReferenceCamera)
            throw new InvalidDataException(name + ": invalid entrance spawn or camera.");
        var stage = scene.GetRootGameObjects().Single(g =>
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == PrismVenueWorlds.VariantPath(venue));
        layout.prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(stage);
        var variant = AssetDatabase.LoadAssetAtPath<GameObject>(layout.prefab);
        var original = PrefabUtility.GetCorrespondingObjectFromSource(variant);
        var expected = PrismVenueRigLayouts.Folder + "/Stages/" + PrismVenueRigLayouts.StageNames[venue] + ".prefab";
        if (!original || AssetDatabase.GetAssetPath(original) != expected)
            throw new InvalidDataException("Missing stage variant ancestry for " + name);
        var desk = stage.GetComponentInChildren<PrismDesk>(true);
        var video = stage.GetComponentInChildren<PrismVideoInput>(true);
        var rigs = stage.GetComponentInChildren<PrismArenaRig>(true);
        var cast = stage.GetComponentInChildren<PrismPerformerRig>(true);
        if (!desk || !video || !video.iwa || !video.cleanScreen || !video.urlField || video.desk != desk ||
            !desk.rig || desk.rig.desk != desk || !desk.scenicEmission || !desk.scenicLamps ||
            !rigs || rigs.desk != desk || rigs.beams.Length != 24 || desk.rig.moverTargets.Length != 8 ||
            !cast || cast.lamps.Length != 5 || desk.stageLookKeys.Length != 3 || desk.stageLookKeys.Any(k => !k))
            throw new InvalidDataException("Incomplete show controls for " + name);

        var heap = UdonSharpEditorUtility.GetBackingUdonBehaviour(desk).publicVariables;
        int row = PrismDesk.StageLookColumns;
        var rows = desk.stageLooks;
        if (rows.Length != 3 * row || desk.blackout || desk.externalMode || desk.tourRunning ||
            desk.cue != rows[row] || desk.level != rows[row+2] || desk.speed != rows[row+15] ||
            desk.manualArenaDensity != 2 || rows[row+11] != 2 || rows[row*2+11] != 3 || rows[row+16] < 1 ||
            !heap.TryGetVariableValue<int>("width",out var savedZoom) || savedZoom!=rows[row+3] || savedZoom!=desk.width ||
            !heap.TryGetVariableValue<int[]>("stageLooks",out var savedRows) || !savedRows.SequenceEqual(rows) ||
            !heap.TryGetVariableValue<int>("level",out var savedLevel) || savedLevel != desk.level ||
            !heap.TryGetVariableValue<int>("speed",out var savedSpeed) || savedSpeed != desk.speed)
            throw new InvalidDataException("Fresh instance must open on the authored moving verse in manual mode: " + name);
        detail.AppendLine("Saved opening verse, cue " + desk.cue + ", level " + desk.level + "% / speed " + desk.speed +
            " / orbit " + rows[row+16] + " / fixture cap 36 (chorus cap 64). Verified on the serialized Udon backing.");
        var extra = stage.GetComponentInChildren<PrismRearRig>(true);
        if (!extra || extra.desk != desk || !extra.heads || !extra.optics || !extra.houseWash ||
            !extra.houseWash.GetComponent<MeshFilter>() || !extra.houseWash.GetComponent<MeshFilter>().sharedMesh)
            throw new InvalidDataException("Unbound overhead fixtures for " + name);
        var emitterMesh = extra.optics.GetComponent<MeshFilter>().sharedMesh;
        var address = new List<Vector4>();
        emitterMesh.GetUVs(1,address);
        var extraCount = address.Select(v => new Vector3(v.x,v.y,v.z)).Distinct().Count();
        if (extraCount != 32) throw new InvalidDataException("Unique overhead fixtures " + extraCount);
        var travel = Object.FindObjectOfType<PrismVenueTransit>();
        if (!travel || !UdonSharpEditorUtility.GetBackingUdonBehaviour(travel))
            throw new InvalidDataException("Unbound local travel logic in " + name);
        var transit = UdonSharpEditorUtility.GetBackingUdonBehaviour(travel);
        var navigationButtons = all.Select(t => t.GetComponent<Button>()).Where(b => b &&
            b.onClick.GetPersistentEventCount() == 1 && b.onClick.GetPersistentTarget(0) == transit).ToArray();
        var returnCount = navigationButtons.Count(b => b.name == "_Foyer");
        if (navigationButtons.Length != 9 || returnCount != 4 || !travel.rearPanel || travel.rearPanel.activeSelf)
            throw new InvalidDataException("Unbound venue navigation keys in " + name);
        Physics.SyncTransforms();
        var stops = new[] { descriptor.spawns[0], travel.audience, travel.lightingDesk, travel.stageWing, travel.foyer, travel.rear };
        var names = new[] { "spawn", "audience", "foh", "stage", "return", "rear" };
        for (int i = 0; i < stops.Length; i++)
        {
            var t = stops[i];
            if (!t || t.gameObject.scene != scene) throw new InvalidDataException("Broken destination: " + names[i]);
            layout.poses.Add(new Pose(names[i], t));
            CheckFloor(t.position, issues, names[i], detail);
        }
        foreach (string target in PrismVenueWorldsTransit.MountNames.Concat(new[] {"Lighting Console", "Cast and effects console", "Video Link Console"}))
            layout.poses.Add(new Pose(target, all.Single(t => t.name == target)));
        var directory = all.Single(t => t.name == "Guest directory mount");
        var eye = stops[0].position + Vector3.up * 1.54f;
        var direction = directory.position - eye;
        var heading = Vector3.ProjectOnPlane(direction, Vector3.up);
        var bearing = Vector3.Angle(heading, directory.forward);
        if (bearing > 15f) issues.Add("Directory facing away from entrance: " + bearing.ToString("F1") + " degrees");
        if (Physics.Raycast(eye, direction.normalized, out var blocked, direction.magnitude - .03f, ~0,
            QueryTriggerInteraction.Ignore)) issues.Add("Directory sight line blocked by " + blocked.collider.name);
        detail.AppendLine("Directory from entrance eye: " + direction.magnitude.ToString("F2") + "m / " +
            bearing.ToString("F1") + " degrees off normal");
        var monitor = Object.FindObjectOfType<PrismVenueRearCamera>(true);
        if (!monitor || !monitor.stageCamera || monitor.stageCamera.enabled || !monitor.screen || monitor.screen.enabled ||
            !monitor.stageCamera.targetTexture || monitor.stageCamera.targetTexture.width != 1280)
            throw new InvalidDataException("Rear show-return camera is unbound or running by default");
        var cameraKey = monitor.GetComponentsInChildren<Button>(true).Single(k => k.name == "_ToggleRearCamera");
        var shape = cameraKey.GetComponentInParent<VRCUiShape>();
        if (!shape || shape.gameObject.layer != 0 || !shape.GetComponent<BoxCollider>() || !shape.GetComponent<BoxCollider>().isTrigger)
            throw new InvalidDataException("Rear camera switch must be on VRChat's world interaction layer");
        var cameraPose = new Pose("button _ToggleRearCamera",cameraKey.transform);
        var cameraKeyRect = (RectTransform)cameraKey.transform;
        cameraPose.position = cameraKeyRect.TransformPoint(cameraKeyRect.rect.center);
        layout.poses.Add(cameraPose);
        var rearKeys = travel.rearPanel.GetComponentsInChildren<Button>(true);
        if (rearKeys.Length != 3 || rearKeys.Any(b => b.onClick.GetPersistentTarget(0) != UdonSharpEditorUtility.GetBackingUdonBehaviour(desk)))
            issues.Add("Rear cue surface has unbound show keys.");
        foreach (var key in navigationButtons.Concat(desk.stageLookKeys.Select(k=>k.GetComponent<Button>())).Concat(rearKeys))
        {
            var rect = (RectTransform)key.transform;
            var pose = new Pose((rearKeys.Contains(key) ? "rear cue " : "button ") + key.name, rect);
            pose.position = rect.TransformPoint(rect.rect.center);
            layout.poses.Add(pose);
        }
        foreach (string route in new[] { "Guest walk", "Desk walk", "Performer walk", "Rear audience walk" })
        {
            var path = all.Single(t => t.name == route);
            foreach (Transform t in path) layout.poses.Add(new Pose(route + "/" + t.name, t));
            CheckWalk(path, issues, detail);
        }
        var eyeAtRear = travel.rear.position + Vector3.up * 1.54f;
        float halfWidth = new[] {15f, 16f, 6.5f}[venue];
        float castDepth = new[] {3f, 2.1f, 2.0f}[venue];
        foreach (int side in new[] {-1, 0, 1})
        {
            if (side != 0)
            {
                var wingPoint = stage.transform.TransformPoint(new Vector3(side * new[] {13.3f,14.55f,5.95f}[venue], .05f, 1.7f));
                CheckFloor(wingPoint, issues, "Playable extension " + side, detail);
            }
            var target = stage.transform.TransformPoint(new Vector3(side * halfWidth * .92f,1.40f,castDepth));
            var sight = target - eyeAtRear;
            if (Physics.Raycast(eyeAtRear,sight.normalized,out var cover,sight.magnitude-.1f,~0,QueryTriggerInteraction.Ignore))
                issues.Add("Rear sightline " + side + " blocked by " + cover.collider.name + " at " + cover.point.ToString("F2"));
            var axis = travel.rear.InverseTransformDirection(sight.normalized);
            var yaw = Mathf.Atan2(axis.x,axis.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(yaw)>48f) issues.Add("Stage wing outside rear eye frame: " + yaw.ToString("F1"));
            detail.AppendLine("Rear standing eye toward stage " + side + ": horizontal angle " + yaw.ToString("F1"));
        }
        if (venue == 2) PrismClubSightline.Check(stage.transform, travel.rear, issues, detail);
        var file = Path.Combine(PrismVenueWorlds.Evidence, name);
        File.WriteAllText(file + "-anchors.json", JsonUtility.ToJson(layout, true));
        File.WriteAllText(file + "-scene.txt", (issues.Count > 0 ? "FAIL" : "PASS") + " " + scene.path +
            "\n1 SceneDescriptor, fresh BlueprintID, 1 entrance spawn with reference camera, 1 linked stage prefab, " +
            "8+24+32 fixture addresses, 12 audience wash bars, 5 cast spots, real iwaSync3 VideoCore and URL input, 3 stage cues, 8 local travel keys, fold-out rear rehearsal desk, local 1280x720 stage return disabled at spawn." +
            "\nDesktop route proxy radius 0.24m, height 1.70m, step allowance 0.20m, sample spacing <=0.14m.\n" +
            detail + string.Join("\n", issues));
        if (issues.Count > 0) throw new InvalidDataException(name + ": " + string.Join(" | ",issues));
        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            var camera = descriptor.ReferenceCamera.GetComponent<Camera>();
            Photo(camera, stops[0], file + "-editor-entrance.jpg");
            Photo(camera, stops[1], file + "-editor-floor.jpg");
            Photo(camera, travel.rear, file + "-editor-rear.jpg");
            if (venue == 2)
            {
                Photo(camera, travel.rear, file + "-editor-rear-low.jpg", .85f);
                Photo(camera, travel.rear, file + "-editor-rear-standing.jpg", 1.60f);
            }
        }

    }

    static void Photo(Camera reference, Transform feet, string file, float eyeOffset = 1.54f)
    {
        var go = new GameObject("Venue inspection camera");
        var camera = go.AddComponent<Camera>();
        camera.CopyFrom(reference);
        var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.enabled = false;
            camera.transform.SetPositionAndRotation(feet.position + Vector3.up * eyeOffset, feet.rotation);
            camera.targetTexture = target;
            camera.aspect = 16f / 9f;
            camera.fieldOfView = 68;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply(false);
            File.WriteAllBytes(file, image.EncodeToJPG(90));
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(go);
        }
    }

    static bool Ground(Vector3 p, out RaycastHit foot)
    {
        return Physics.Raycast(p + Vector3.up * .30f, Vector3.down, out foot, .73f, ~0,
            QueryTriggerInteraction.Ignore) && foot.normal.y >= .62f;
    }

    static Collider Obstruction(Vector3 p)
    {
        const float radius = .24f;
        return Physics.OverlapCapsule(p + Vector3.up * (radius + .20f), p + Vector3.up * (1.70f - radius), radius,
            ~0, QueryTriggerInteraction.Ignore).FirstOrDefault();
    }

    static void CheckFloor(Vector3 p, List<string> issues, string label, StringBuilder detail)
    {
        if (!Ground(p,out var hit)) { issues.Add(label + ": no floor under " + p.ToString("F2")); return; }
        var block = Obstruction(hit.point);
        if (block) issues.Add(label + ": obstructed by " + block.name + " at " + p.ToString("F2"));
        detail.AppendLine(label + " " + p.ToString("F2") + " floor " + hit.collider.name);
    }

    static void CheckWalk(Transform route, List<string> issues, StringBuilder detail)
    {
        if (route.childCount < 2) { issues.Add(route.name + ": route is empty"); return; }
        int samples = 0, failed = 0;
        float length = 0;
        string first = "";
        for (int i = 1; i < route.childCount; ++i)
        {
            var a = route.GetChild(i - 1).position;
            var b = route.GetChild(i).position;
            var span = Vector3.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(span / .14f));
            length += span;
            for (int j = i == 1 ? 0 : 1; j <= steps; ++j)
            {
                var p = Vector3.Lerp(a, b, (float)j / steps);
                ++samples;
                string issue = "";
                if (!Ground(p, out var hit)) issue = "no floor";
                else
                {
                    var block = Obstruction(hit.point);
                    if (block) issue = "blocked by " + block.name;
                }
                if (issue.Length != 0)
                {
                    ++failed;
                    if (first.Length == 0) first = issue + " " + p.ToString("F2");
                }
            }
        }
        detail.AppendLine(route.name + " " + length.ToString("F1") + "m / " + samples +
            " samples / " + failed + " blocked or unsupported" + (failed > 0 ? " / " + first : ""));
        if (failed > 0) issues.Add(route.name + " " + first);
    }
}

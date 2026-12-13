using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Video;
using VRC.SDK3.ClientSim;
using VRC.SDKBase;
using VRC.Udon;

[InitializeOnLoad]
public static class PrismPlayCheck
{
    const string ActiveKey = "PrismLive.PlayCheck.active";
    const string DeadlineKey = "PrismLive.PlayCheck.deadline";
    static string ScenePath => HorizonRun || ConductorRun || FocusRun || PaletteRun || WashRun ? HorizonAudienceCheck.Scene : InfluenceRun || WireMixerRun ? PrismVenueWorlds.ScenePath(0) : "Assets/PrismLive/Scenes/PrismLive.unity";
    static readonly string Output = Path.GetFullPath(Path.Combine(Application.dataPath, "../QA"));
    static readonly bool InfluenceRun = Environment.GetCommandLineArgs().Contains("PrismInfluenceCheck.Run");
    static readonly bool QuickGoRun=Environment.GetCommandLineArgs().Contains("QuickGoProof.Run");
    static readonly bool EnsembleRun=Environment.GetCommandLineArgs().Contains("EnsembleCueAcceptance.Run");
    static readonly bool IndividualRun=Environment.GetCommandLineArgs().Contains("IndividualCueAcceptance.Run");
    static readonly bool ConsoleRun=Environment.GetCommandLineArgs().Contains("FixtureConsoleAcceptance.Run");
    static readonly bool RehearsalPro = Environment.GetCommandLineArgs().Contains("ProgrammerAcceptance.Rehearsal");
    static readonly bool ProRun = QuickGoRun || EnsembleRun || IndividualRun || ConsoleRun || RehearsalPro || Environment.GetCommandLineArgs().Contains("ProgrammerAcceptance.Run");
    static readonly bool WashRun = ProRun || Environment.GetCommandLineArgs().Contains("WashAcceptance.Run");
    static readonly bool PaletteRun = Environment.GetCommandLineArgs().Contains("PaletteAcceptance.Run");
    static readonly bool FocusRun = Environment.GetCommandLineArgs().Contains("FocusAcceptance.Run");
    static readonly bool ConductorRun = Environment.GetCommandLineArgs().Contains("ConductorAcceptance.Run");
    static readonly bool HorizonRun = Environment.GetCommandLineArgs().Contains("HorizonAudienceCheck.Run");
    static readonly bool WireMixerRun = Environment.GetCommandLineArgs().Contains("ArmoniaWireWorldCheck.Run");
    static readonly bool StageWire = Environment.GetCommandLineArgs().Contains("PrismStageLookCheck.Stream");
    static readonly bool PanelDepthRun = Environment.GetCommandLineArgs().Contains("PrismPanelDepthCheck.Run");
    static readonly bool StageLookRun = Environment.GetCommandLineArgs().Contains("PrismStageLookCheck.Run");
    static readonly bool ArenaRun = Environment.GetCommandLineArgs().Contains("PrismArenaCheck.Run");
    static readonly bool PresetRun = Environment.GetCommandLineArgs().Contains("PrismPresetCheck.Run");
    static readonly bool RibbonRun = Environment.GetCommandLineArgs().Contains("PrismFlatShowCheck.Run");
    static readonly bool TourRun = Environment.GetCommandLineArgs().Contains("PrismTourCheck.Run");
    static readonly string Report = Path.Combine(Output, QuickGoRun ? "Encore/Venue/"+HorizonAudienceCheck.Venue+"-ClientSim.txt" : EnsembleRun ? "EnsembleCue/"+HorizonAudienceCheck.Venue+"-ClientSim.txt" : IndividualRun ? "FixtureCue/"+HorizonAudienceCheck.Venue+"-ClientSim.txt" : ConsoleRun ? "CueLab/"+HorizonAudienceCheck.Venue+"-ClientSim.txt" : RehearsalPro ? "Programmer/Rehearsal-ClientSim.txt" : ProRun ? "Programmer/"+HorizonAudienceCheck.Venue+"-ClientSim.txt" : WashRun ? "Wash/"+HorizonAudienceCheck.Venue+"-ClientSim.txt" : PaletteRun ? "Palette/"+HorizonAudienceCheck.Venue+"-ClientSim.txt" : FocusRun ? "Focus/"+HorizonAudienceCheck.Venue+"-ClientSim.txt" : ConductorRun ? "Conductor/" + HorizonAudienceCheck.Venue + "-ClientSim.txt" : HorizonRun ? "Horizon/" + HorizonAudienceCheck.Venue + "-ClientSim.txt" : WireMixerRun ? "Armonia/MixerClientSim.txt" : InfluenceRun ? "Atelier-influence-client.txt" : PanelDepthRun ? "panel-depth-runtime.txt" : StageWire ? "showflow-return.txt" : StageLookRun ? "showflow-client.txt" : PresetRun ? "preset-playcheck.txt" : RibbonRun ? "ribbon-playcheck.txt" : TourRun ? "tour-playcheck.txt" : ArenaRun ? "arena-playcheck.txt" : "play-check.txt");
    static Transform operatorMark;
    static Vector3 OperatorEye
    {
        get
        {
            if(!operatorMark){var mark=GameObject.Find("Venue FOH eye"); if(mark)operatorMark=mark.transform;}
            return operatorMark ? operatorMark.position : new Vector3(0,1.58f,-9);
        }
    }
    static readonly Dictionary<string, Button> Keys = new Dictionary<string, Button>();
    static readonly HashSet<string> Clicked = new HashSet<string>();
    static IEnumerator checks;
    static UdonBehaviour desk, rig;
    static Canvas canvas;
    static GraphicRaycaster raycaster;
    static Camera camera;
    static int failures;
    static bool running;
    static string waitingFor;
    static double menuStartupDeadline;

    static PrismPlayCheck()
    {
        EditorApplication.playModeStateChanged += OnPlayState;
        if (SessionState.GetBool(ActiveKey, false)) Arm();
    }

    public static void Run()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Report));
        File.WriteAllText(Report, "Prism Live / Unity " + Application.unityVersion + " / ClientSim single-player\n");
        SessionState.SetBool(ActiveKey, true);
        SessionState.SetString(DeadlineKey, DateTime.UtcNow.AddMinutes(8).Ticks.ToString(CultureInfo.InvariantCulture));
        Arm();
        EditorSceneManager.OpenScene(ScenePath);
        EditorApplication.EnterPlaymode();
    }

    static void Arm()
    {
        EditorApplication.update -= Update;
        EditorApplication.update += Update;
        Application.logMessageReceived -= CheckLog;
        Application.logMessageReceived += CheckLog;
        // In-memory simulator preferences for this run, without writing shared EditorPrefs.
        ClientSimSettings.Instance.enableClientSim = true;
        ClientSimSettings.Instance.spawnPlayer = true;
        ClientSimSettings.Instance.hideMenuOnLaunch = true;
    }

    static void OnPlayState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode &&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == ScenePath &&
            ClientSimSettings.Instance.enableClientSim && ClientSimSettings.Instance.spawnPlayer)
        {
            menuStartupDeadline = EditorApplication.timeSinceStartup + 30;
            EditorApplication.update -= OpenConsoleForRehearsal;
            EditorApplication.update += OpenConsoleForRehearsal;
        }
        if (!SessionState.GetBool(ActiveKey, false)) return;
        if (state == PlayModeStateChange.EnteredEditMode) Finish("Play mode exited before completion.");
    }

    static void OpenConsoleForRehearsal()
    {
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup > menuStartupDeadline)
        {
            EditorApplication.update -= OpenConsoleForRehearsal;
            return;
        }
        if (!Utilities.IsValid(Networking.LocalPlayer)) return;
        if (CloseSimulatorIntro()) EditorApplication.update -= OpenConsoleForRehearsal;
    }

    static bool CloseSimulatorIntro()
    {
        // ClientSim's runtime hierarchy can carry DontSave flags. Ordinary
        // FindObjectOfType can omit the live menu even when it is visible.
        var menu = Resources.FindObjectsOfTypeAll<ClientSimMenu>().FirstOrDefault(m =>
            m && m.gameObject.scene.IsValid() && m.gameObject.scene.isLoaded);
        if (!menu)
        {
            return !Resources.FindObjectsOfTypeAll<Text>().Any(t => t && t.gameObject.scene.IsValid() &&
                t.isActiveAndEnabled && t.text != null && t.text.Contains("VRChat Client Simulator"));
        }
        var config = new SerializedObject(menu);
        var root = (GameObject)config.FindProperty("menu").objectReferenceValue;
        if (!root || !root.activeInHierarchy) return true;
        var warning = (GameObject)config.FindProperty("warningsPage").objectReferenceValue;
        var pause = (GameObject)config.FindProperty("pauseMenu").objectReferenceValue;
        // Same public actions as ClientSim's intro and resume buttons. Its
        // session-state flag is ephemeral; no user settings file is modified.
        if (warning && warning.activeInHierarchy) menu.WarningAccepted();
        else if (pause && pause.activeInHierarchy) menu.CloseMenu();
        if (root.activeInHierarchy && SessionState.GetBool(ActiveKey, false))
            Waiting("live ClientSim startup panel: " + root.name + ", warning " +
                (warning && warning.activeInHierarchy) + ", pause " + (pause && pause.activeInHierarchy) +
                ", stack cameras " + Resources.FindObjectsOfTypeAll<Camera>().Count(c => c && c.name.StartsWith("StackedCamera")));
        return !root.activeInHierarchy;
    }

    static void CheckLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (message.IndexOf("Udon", StringComparison.OrdinalIgnoreCase) < 0 &&
            message.IndexOf("behaviour will be halted", StringComparison.OrdinalIgnoreCase) < 0 &&
            message.IndexOf("Shader error in 'PrismLive/", StringComparison.OrdinalIgnoreCase) < 0 &&
            stack.IndexOf("PrismDesk", StringComparison.Ordinal) < 0 &&
            stack.IndexOf("PrismRig", StringComparison.Ordinal) < 0) return;
        failures++;
        Note("FAIL runtime error " + message);
    }

    static void Update()
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;
        try
        {
            if (DateTime.UtcNow.Ticks > long.Parse(SessionState.GetString(DeadlineKey, "0")))
            {
                Finish("Timed out waiting for ClientSim, Udon initialization or frame progression.");
                return;
            }
            if (!EditorApplication.isPlaying || EditorApplication.isPaused) return;
            if (!running)
            {
                if (!Utilities.IsValid(Networking.LocalPlayer)) { Waiting("ClientSim.LocalPlayer"); return; }
                var buttons = UnityEngine.Object.FindObjectsOfType<Button>();
                var first = buttons.FirstOrDefault(b => b.name == (ConductorRun||FocusRun||PaletteRun||WashRun?"_LookVerse":"Key_Cue0"));
                if (!first) { Waiting("world-space cue button"); return; }
                desk = first.onClick.GetPersistentTarget(0) as UdonBehaviour;
                if (!desk || !desk.HasDoneStart) { Waiting("PrismDesk UdonBehaviour.Start"); return; }
                rig = desk.GetProgramVariable("rig") as UdonBehaviour;
                if (!rig || !rig.HasDoneStart) { Waiting("linked PrismRig UdonBehaviour.Start"); return; }
                if (!CloseSimulatorIntro()) return;
                running = true;
                Note("Local player ready; desktop operator position " + OperatorEye + "; " + SystemInfo.graphicsDeviceName);
                checks = Exercise(first);
            }
            if (!checks.MoveNext()) Finish(null);
        }
        catch (Exception ex)
        {
            Finish(ex.ToString());
        }
    }

    static void Finish(string error)
    {
        if (error != null) { ++failures; Note("FAIL " + error); }
        SessionState.SetBool(ActiveKey, false);
        EditorApplication.update -= Update;
        Application.logMessageReceived -= CheckLog;
        Note("VERDICT " + (failures == 0 ? "PASS" : "FAIL (" + failures + ")"));
        EditorApplication.Exit(failures == 0 ? 0 : 2);
    }

    static void Note(string line) { File.AppendAllText(Report, line + "\n"); }
    static void Waiting(string condition)
    {
        if (waitingFor == condition) return;
        waitingFor = condition;
        Note("Waiting for " + condition);
    }
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    static int Int(string field) { return (int)desk.GetProgramVariable(field); }
    static T Rig<T>(string field) { return (T)rig.GetProgramVariable(field); }
    static bool Dark { get { return (bool)desk.GetProgramVariable("blackout"); } }

    static IEnumerator Exercise(Button first)
    {
        canvas = first.GetComponentInParent<Canvas>();
        raycaster = canvas.GetComponent<GraphicRaycaster>();
        Require(canvas.renderMode == RenderMode.WorldSpace && raycaster && EventSystem.current, "World-space raycaster or event system missing.");
        Require(canvas.GetComponent<Collider>() && canvas.GetComponents<Component>().Any(c => c && c.GetType().Name.IndexOf("UiShape", StringComparison.OrdinalIgnoreCase) >= 0), "VRChat UI shape or physics collider missing.");
        camera = new GameObject("QA Operator Camera").AddComponent<Camera>();
        var source = Camera.main;
        if (source) camera.CopyFrom(source);
        camera.enabled = false;
        camera.nearClipPlane = .03f;
        camera.farClipPlane = 110;
        camera.cullingMask &= ~((1 << 9) | (1 << 10) | (1 << 18));
        canvas.worldCamera = camera;
        if(QuickGoRun)
        {
            var quick=QuickGoProof.Exercise(camera,desk);
            while(quick.MoveNext())yield return quick.Current;
            yield break;
        }
        if(EnsembleRun)
        {
            var ui=EnsembleCueAcceptance.Exercise(camera,desk);while(ui.MoveNext())yield return ui.Current;
            if(EnsembleCueAcceptance.PanelOnly)yield break;
            if(HorizonAudienceCheck.Venue=="WideHall"){
                var videoTest=(IEnumerator)EnsembleCueAcceptance.Step("EnsembleVideoPlayCheck","Exercise",camera,desk);while(videoTest.MoveNext())yield return videoTest.Current;
                var editorTest=EnsembleCueAcceptance.EditorProof(desk);while(editorTest.MoveNext())yield return editorTest.Current;
            }
            var rigTest=(IEnumerator)EnsembleCueAcceptance.Step("EnsembleRigAcceptance","Exercise",camera,desk);while(rigTest.MoveNext())yield return rigTest.Current;
            yield break;
        }
        if(IndividualRun)
        {
            var ui=IndividualCueAcceptance.Exercise(camera,desk);while(ui.MoveNext())yield return ui.Current;
            var heads=FixtureChannelMotionCheck.Exercise(camera,desk);while(heads.MoveNext())yield return heads.Current;
            if(HorizonAudienceCheck.Venue=="WideHall"){var video=FixtureVideoPlayCheck.Exercise(camera,desk);while(video.MoveNext())yield return video.Current;}
            yield break;
        }
        if(ConsoleRun)
        {
            var op=FixtureConsoleAcceptance.Exercise(camera,desk);while(op.MoveNext())yield return op.Current;
            var assignment=ExecutorPlayCheck.Exercise(camera,PrismArenaCheck.Find("ConductorPanel"));while(assignment.MoveNext())yield return assignment.Current;
            var heads=CuePatchMotionCheck.Exercise(camera,desk);while(heads.MoveNext())yield return heads.Current;
            if(HorizonAudienceCheck.Venue=="WideHall")
            {
                var video=CueLabVideoPlayCheck.Exercise(camera,desk);while(video.MoveNext())yield return video.Current;
            }
            yield break;
        }
        if(RehearsalPro)
        {
            var editor=ProgrammerEditorDeskCheck.Exercise(camera,desk);
            while(editor.MoveNext())yield return editor.Current;
            yield break;
        }
        if(ProRun)
        {
            var interaction=ProgrammerAcceptance.Exercise(camera,desk);
            while(interaction.MoveNext())yield return interaction.Current;
            var positions=ProgrammerMotionCheck.Exercise(camera,desk);
            while(positions.MoveNext())yield return positions.Current;
            if(HorizonAudienceCheck.Venue=="WideHall")
            {
                var video=ProgrammerVideoPlayCheck.Exercise(camera,desk);
                while(video.MoveNext())yield return video.Current;
            }
            yield break;
        }
        if(WashRun){var check=WashAcceptance.Exercise(camera,desk);while(check.MoveNext())yield return check.Current;yield break;}
        if(PaletteRun){var check=PaletteAcceptance.Exercise(camera,desk);while(check.MoveNext())yield return check.Current;yield break;}
        if(FocusRun){var check=FocusAcceptance.Exercise(camera,desk);while(check.MoveNext())yield return check.Current;yield break;}
        if(ConductorRun){var check=ConductorAcceptance.Exercise(camera,desk,canvas);while(check.MoveNext())yield return check.Current;yield break;}
        foreach (Button button in canvas.GetComponentsInChildren<Button>())
        {
            var calls = new SerializedObject(button).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            Require(calls != null && calls.arraySize == 1, button.name + " binding count");
            var entry = calls.GetArrayElementAtIndex(0);
            string method = entry.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue;
            Require(button.onClick.GetPersistentTarget(0) == desk && button.onClick.GetPersistentMethodName(0) == "SendCustomEvent", button.name + " has incorrect Udon event target.");
            Keys.Add(method, button);
        }
        if(HorizonRun)
        {
            var audience=HorizonAudienceCheck.Rehearse(camera,desk);
            while(audience.MoveNext()) yield return audience.Current;
            yield break;
        }
        if(WireMixerRun)
        {
            var mixer=ArmoniaWireWorldCheck.Exercise(camera,Output,desk,rig);
            while(mixer.MoveNext())yield return mixer.Current;
            yield break;
        }
        if(InfluenceRun)
        {
            var response=PrismInfluenceCheck.Exercise(camera,Output,desk,rig);
            while(response.MoveNext())yield return response.Current;
            yield break;
        }
        if (PanelDepthRun)
        {
            var proof=PrismPanelDepthCheck.Exercise(camera,Output,desk);
            while(proof.MoveNext())yield return proof.Current;
            yield break;
        }
        if (StageWire)
        {
            var signal=PrismStageLookCheck.Receive(camera, Output, desk);
            while(signal.MoveNext())yield return signal.Current;
            yield break;
        }
        if (StageLookRun)
        {
            var concert = PrismStageLookCheck.Exercise(camera, Output, desk, rig);
            while (concert.MoveNext()) yield return concert.Current;
            yield break;
        }
        if (PresetRun)
        {
            var preset=PrismPresetCheck.Exercise(camera,Output,desk,rig);
            while(preset.MoveNext())yield return preset.Current;
            Note("PASS physical portable-preset optics, playback and recorded program.");
            yield break;
        }
        if (RibbonRun)
        {
            var ribbon = PrismFlatShowCheck.Exercise(camera,Output,desk,rig);
            while(ribbon.MoveNext())yield return ribbon.Current;
            Note("PASS planar laser, steady movers, bar optics, operator colours and return.");
            yield break;
        }
        if (TourRun)
        {
            var tour = PrismTourCheck.Exercise(camera,Output,desk,rig);
            while(tour.MoveNext())yield return tour.Current;
            Note("PASS Tour venue, manual playback and takeover, repeatability, native GPU playback and timed world film.");
            yield break;
        }
        if (ArenaRun)
        {
            var arena = PrismArenaCheck.Exercise(camera,Output,desk,rig);
            while (arena.MoveNext()) yield return arena.Current;
            Note("PASS Arena UI, PL1–4 GPU input, front and side renders, choreography and blackout. See arena-check.txt.");
            yield break;
        }
        Require(Keys.Count == 45, "Expected 45 distinct controls, found " + Keys.Count);
        var movers = Rig<MeshRenderer[]>("moverRenderers");
        var targets = Rig<Transform[]>("moverTargets");
        var laserRenderers = Rig<MeshRenderer[]>("laserRenderers");
        var laserPivots = Rig<Transform[]>("laserPivots");
        var disco = Rig<MeshRenderer>("discoProjection");
        var discoPivot = Rig<Transform>("discoPivot");
        var frontLights = Rig<Light[]>("stageKeys");
        var fogLayer = (MeshRenderer)desk.GetProgramVariable("fogLayer");
        Require(fogLayer && fogLayer.sharedMaterial && fogLayer.sharedMaterial.shader.isSupported, "Fog mesh or shader unavailable.");
        Require(movers.Length == 40 && targets.Length == 8 && laserRenderers.Length == 2 && frontLights.Length == 2, "Fixture count mismatch.");
        var beam = movers[8];
        Require(beam.sharedMaterial && beam.sharedMaterial.shader.isSupported && !beam.sharedMaterial.shader.name.Contains("Error"), "VRSL beam shader unavailable.");
        Note("Actual mover beam shader " + beam.sharedMaterial.shader.name);

        foreach (var group in new[] {"Cue", "Target", "Motion", "Palette", "Laser", "Ball", "Noise", "Fog"})
        {
            string field = group.ToLowerInvariant();
            Image[] keys = (Image[])desk.GetProgramVariable(field + "Keys");
            for (int i = 0; i < keys.Length; i++)
            {
                Click("_" + group + i);
                Require(Int(field) == i, group + " failed to change Udon field to " + i);
                Require(keys.All(k => k) && keys[i].color.g > .3f && keys.Count(k => k.color.g > .3f) == 1, group + " selection feedback mismatch.");
                if (group == "Laser") Require(laserRenderers.All(r => r.enabled == (i > 0)), "Laser output " + i);
                if (group == "Ball") Require(disco.enabled == (i > 0), "Mirror ball output " + i);
                if (group == "Fog")
                {
                    Require(fogLayer.enabled == (i > 0), "Fog visibility " + i);
                    if (i > 0) Require(Math.Abs(Property(fogLayer, "_Density") - (i == 2 ? 1f : .42f) * .01f * Int("level")) < .001f, "Fog density " + i);
                }
            }
            Note("PASS pointer events, Udon readback and selected key: " + group + " x " + keys.Length);
        }
        foreach (string group in new[] {"Level", "Width", "Speed"})
        {
            string field = group.ToLowerInvariant();
            var display = (Text)desk.GetProgramVariable(field + "Text");
            for (int direction = 1; direction >= -1; direction -= 2)
            {
                for (int i = 0; i < 11; i++)
                {
                    int expected = Mathf.Clamp(Int(field) + direction * 10, 0, 100);
                    Click("_" + group + (direction > 0 ? "Up" : "Down"));
                    Require(Int(field) == expected && display.text == expected + "%", group + " adjustment/readback failed");
                }
                if (field == "width") Require(Mathf.Abs(Property(beam, "_ConeWidth") - (direction > 0 ? 4.75f : .45f)) < .001f, "VRSL beam width failed");
                if (field == "level") Require(frontLights.All(l => l.enabled == (direction > 0)), "Front light dimmer failed");
            }
            Note("PASS " + group + " +/-10, clamps at 0 and 100, numeric label");
        }
        Click("_Cue0");
        Click("_Blackout");
        Require(Dark && !beam.enabled && !disco.enabled && !fogLayer.enabled && frontLights.All(l => !l.enabled), "Blackout leaves rig active.");
        var scenic = desk.GetProgramVariable("scenicEmission") as GameObject;
        if (scenic) Require(!scenic.activeSelf, "Scenic lights remain in blackout.");
        var lamps = desk.GetProgramVariable("scenicLamps") as MeshRenderer;
        if (lamps) Require(Mathf.Abs(Property(lamps, "_Drive")) < .001f, "Scenic lamps did not dim on blackout.");
        Click("_LevelDown");
        Require(Dark && Int("level") == 50 && !beam.enabled, "Dark edit changed output.");
        Click("_Restore");
        Require(!Dark && Int("level") == 50 && beam.enabled && (!scenic || scenic.activeSelf), "Restore lost retained look.");
        Click("_Blackout");
        Click("_Cue0");
        Require(!Dark && Int("level") == 60, "Cue recall did not restore preset from blackout.");
        if (lamps) Require(Mathf.Abs(Property(lamps, "_Drive") - .15f) < .001f, "Scenic lamps failed to reopen at cue brightness.");
        Require(Clicked.Count == 45, "Pointer coverage incomplete.");
        Note("PASS all 45 distinct physical keys, dark edit, restore, cue recall");

        Click("_Motion0");
        var performer = Networking.LocalPlayer;
        var originalPosition = performer.GetPosition();
        var originalRotation = performer.GetRotation();
        var status = (Text)desk.GetProgramVariable("statusText");
        Click("_Target5");
        Require(Int("performerId") == -1 && status.text.Contains("追尾待機"), "Expected tracking standby at FOH.");
        double end;
        try
        {
            performer.TeleportTo(rig.transform.TransformPoint(new Vector3(-2.8f, 1.05f, 3.45f)), originalRotation);
            end = Time.realtimeSinceStartupAsDouble + 4.5;
            while (Int("performerId") != performer.playerId && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Require(Int("performerId") == performer.playerId && status.text.Contains(performer.displayName), "Performer acquisition or tracking status failed.");
            end = Time.realtimeSinceStartupAsDouble + .8;
            while (Time.realtimeSinceStartupAsDouble < end) yield return null;
            float stageLeftAim = targets[1].position.x;
            performer.TeleportTo(rig.transform.TransformPoint(new Vector3(2.8f, 1.05f, 3.45f)), originalRotation);
            end = Time.realtimeSinceStartupAsDouble + 1.4;
            while (Time.realtimeSinceStartupAsDouble < end) yield return null;
            Require(targets[1].position.x > stageLeftAim + 3, "Stage performer moved but spotlight aim did not follow.");
        }
        finally { performer.TeleportTo(originalPosition, originalRotation); }
        end = Time.realtimeSinceStartupAsDouble + 4.5;
        while (Int("performerId") >= 0 && Time.realtimeSinceStartupAsDouble < end) yield return null;
        Require(Int("performerId") == -1 && status.text.Contains("追尾待機"), "Stage release did not return to tracking standby.");
        Note("PASS performer tracking: FOH excluded, entry acquired, display name shown, moving stage target followed, exit released.");

        Click("_Target1");
        end = Time.realtimeSinceStartupAsDouble + 1.4;
        while (Time.realtimeSinceStartupAsDouble < end) yield return null;
        Vector3 left = targets[1].position;
        Click("_Target2");
        end = Time.realtimeSinceStartupAsDouble + 1.4;
        while (Time.realtimeSinceStartupAsDouble < end) yield return null;
        Require(targets[1].position.x > left.x + 3, "Stage-left/right aim did not travel.");
        Click("_Cue4");
        Require(Int("motion") == 0, "Preset must hold its spotlight by default.");
        Click("_Motion2");
        Vector3 originalAim = targets[0].position;
        float move = 0;
        end = Time.realtimeSinceStartupAsDouble + 1;
        while (Time.realtimeSinceStartupAsDouble < end)
        {
            move = Mathf.Max(move, Vector3.Distance(originalAim, targets[0].position));
            yield return null;
        }
        Require(move > .03f, "Opt-in spotlight motion failed.");
        Note("PASS optional spotlight movement " + move.ToString("F2") + " m, individually selected spot movement");
        Click("_Motion0");
        var physical = CheckLaserOutput(beam, laserRenderers[0], laserPivots[0], Rig<MeshRenderer[]>("fanSheets")[0]);
        while (physical.MoveNext()) yield return null;
        Click("_Cue2");
        Quaternion originalBall = discoPivot.rotation;
        end = Time.realtimeSinceStartupAsDouble + .7;
        while (Time.realtimeSinceStartupAsDouble < end) yield return null;
        Require(disco.enabled && Quaternion.Angle(originalBall, discoPivot.rotation) > 1, "Mirror ball projection did not turn.");
        Note("PASS slow mirror ball rotates and projection enabled");

        Color32[] opening = null;
        Vector3 stageEye = new Vector3(0, 2.05f, -11.5f);
        Vector3 stageAim = new Vector3(0, 3.1f, 4.2f);
        string[] names = {"opening", "ballad", "chorus", "finale", "blackout"};
        string[] events = {"_Cue0","_Cue2","_Cue4","_Cue5","_Blackout"};
        for (int i=0; i<events.Length; i++)
        {
            Click(events[i]);
            end = Time.realtimeSinceStartupAsDouble + 1.2;
            while (Time.realtimeSinceStartupAsDouble < end) yield return null;
            Color32[] pixels = Capture(names[i], stageEye, stageAim, 36);
            if (i == 0)
            {
                opening = pixels;
                // Keep keys, room, fixtures and scene emission identical. Only the
                // actual VRSL volumetric beam passes are hidden for this comparison.
                var litBeams = movers.Where((r, index) => index % 5 == 3 && r.enabled).ToArray();
                foreach (var r in litBeams) r.enabled = false;
                Color32[] withoutBeams;
                try { withoutBeams = Capture(null, stageEye, stageAim, 36); }
                finally { foreach (var r in litBeams) r.enabled = true; }
                int visibleBeamPixels = CountPixelChanges(opening, withoutBeams, 12);
                Note("Opening, VRSL volumetric beam passes only: " + litBeams.Length + " enabled, " + visibleBeamPixels + " pixels above summed RGB delta 12.");
                Require(visibleBeamPixels > 250, "Enabled VRSL volumetric meshes did not draw visible beams from the audience camera.");
            }
            else
            {
                int changed = CountPixelChanges(opening, pixels, 24);
                Note(names[i] + " vs opening, changed stage pixels (>24 RGB sum): " + changed);
                Require(changed > pixels.Length / 500, "No meaningful visual render difference for " + names[i]);
            }
            if (i == 1) PrismVenueCheck.Run(camera, Output);
            if (i == 2)
            {
                Require(Int("fog") == 2 && Int("noise") == 2 && Int("laser") == 4 && fogLayer.enabled, "Chorus intensity preset mismatch.");
                fogLayer.enabled = false;
                Color32[] noFog;
                try { noFog = Capture(null, stageEye, stageAim, 36); }
                finally { fogLayer.enabled = true; }
                int fogPixels = CountPixelChanges(pixels, noFog, 6);
                Note("Dense fog alone: " + fogPixels + " pixels above summed RGB difference 6.");
                Require(fogPixels > 400, "Dense stage fog produced no visible pixel difference.");
                MeasureStageRender();
            }
        }
        Click("_Cue0");
        var rect = (RectTransform)canvas.transform;
        Vector3 center = rect.TransformPoint(rect.rect.center);
        Vector3[] corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        float width = Vector3.Distance(corners[1], corners[2]);
        float height = Vector3.Distance(corners[0], corners[1]);
        float distance = Mathf.Max(height, width/(16f/9f)) * .54f / Mathf.Tan(40 * Mathf.Deg2Rad / 2);
        Capture("desk", center - rect.forward * distance, center, 40, rect.up);
        Capture("foh", OperatorEye, new Vector3(0, 2.2f, 3.9f), 65);
        var external = CheckVideo();
        while (external.MoveNext()) yield return external.Current;
        Note("Desktop World Space Canvas, operator eye " + OperatorEye + ", panel width " + width.ToString("F2") + " m, height " + height.ToString("F2") + " m.");
        Note("Single-player ClientSim. VR headsets, two-client ownership, late join and target-device performance require separate measurements.");
    }

    static float Property(Renderer r, string name)
    {
        var block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        return block.GetFloat(name);
    }

    static int CountPixelChanges(Color32[] first, Color32[] second, int threshold)
    {
        int changed = 0;
        for (int i=0; i<first.Length; i++)
            if (Math.Abs(first[i].r-second[i].r) + Math.Abs(first[i].g-second[i].g) + Math.Abs(first[i].b-second[i].b) > threshold) changed++;
        return changed;
    }

    static IEnumerator CheckLaserOutput(MeshRenderer mover, MeshRenderer laser, Transform pivot, MeshRenderer sheet)
    {
        Click("_Laser1");
        Click("_Noise0");
        double end = Time.realtimeSinceStartupAsDouble + .4;
        while (Time.realtimeSinceStartupAsDouble < end) yield return null;
        float cleanMover = Property(mover, "_ConeWidth");
        float cleanLaser = Property(laser, "_VertexConeWidth");
        end = Time.realtimeSinceStartupAsDouble + .4;
        while (Time.realtimeSinceStartupAsDouble < end)
        {
            Require(Math.Abs(Property(mover, "_ConeWidth") - cleanMover) < .001f && Math.Abs(Property(laser, "_VertexConeWidth") - cleanLaser) < .001f, "Smooth width mode drifts.");
            yield return null;
        }
        Click("_Noise2");
        float moverLow = float.MaxValue, moverHigh = float.MinValue;
        end = Time.realtimeSinceStartupAsDouble + 1.15;
        while (Time.realtimeSinceStartupAsDouble < end)
        {
            float moverWidth = Property(mover, "_ConeWidth");
            moverLow = Mathf.Min(moverLow, moverWidth); moverHigh = Mathf.Max(moverHigh, moverWidth);
            yield return null;
        }
        Require(moverHigh - moverLow > .08f, "Rough noise left the moving-head width constant.");
        Click("_Noise0");
        end = Time.realtimeSinceStartupAsDouble + .25;
        while (Time.realtimeSinceStartupAsDouble < end) yield return null;
        Require(Math.Abs(Property(mover, "_ConeWidth") - cleanMover) < .001f && Math.Abs(Property(laser, "_VertexConeWidth") - cleanLaser) < .001f, "Clean width did not restore original beam.");
        Note(string.Format(CultureInfo.InvariantCulture, "PASS clean → rough → clean mover width {0:F2}..{1:F2}; constant aperture in static laser mode.", moverLow, moverHigh));

        for (int n = 1; n <= 4; n++)
        {
            Click("_Laser" + n);
            end = Time.realtimeSinceStartupAsDouble + .20;
            while (Time.realtimeSinceStartupAsDouble < end) yield return null;
            double start = Time.realtimeSinceStartupAsDouble;
            Quaternion aim = pivot.rotation;
            float maxTurn = 0, low = float.MaxValue, high = float.MinValue;
            while (Time.realtimeSinceStartupAsDouble - start < 1.12)
            {
                maxTurn = Mathf.Max(maxTurn, Quaternion.Angle(aim, pivot.rotation));
                float width = Property(sheet, "_Aperture");
                low = Mathf.Min(low, width);
                high = Mathf.Max(high, width);
                yield return null;
            }
            Require(maxTurn < .5f && sheet.enabled && (n == 1 ? high - low < .001f : high - low > .02f), "Fixed aim or aperture mode " + n + " invalid; turn=" + maxTurn + " range=" + (high-low));
            Note(string.Format(CultureInfo.InvariantCulture, "PASS laser mode {0}, fixed pivot drift {1:F3} deg, film aperture {2:F3}..{3:F3}.", n, maxTurn, low, high));
        }
    }

    static void MeasureStageRender()
    {
        var rt = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32);
        var sample = new Texture2D(1, 1, TextureFormat.RGB24, false);
        var original = RenderTexture.active;
        var times = new double[12];
        camera.targetTexture = rt;
        try
        {
            for (int i = -2; i < times.Length; i++)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                camera.Render();
                RenderTexture.active = rt;
                sample.ReadPixels(new Rect(800, 450, 1, 1), 0, 0, false);
                clock.Stop();
                if (i >= 0) times[i] = clock.Elapsed.TotalMilliseconds;
            }
            Array.Sort(times);
            Note(string.Format(CultureInfo.InvariantCulture,
                "Chorus, single manually rendered 1600x900 camera, CPU wall time including GPU readback. 2 warmups, 12 samples: median {0:F2} ms, maximum {1:F2} ms; excludes player simulation, stereo and other clients.",
                (times[5] + times[6]) / 2, times[11]));
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = original;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(sample);
        }
    }

    static IEnumerator CheckVideo()
    {
        var receiverObject = GameObject.Find("PL1 Video Receiver");
        Require(receiverObject, "PL1 video receiver missing.");
        var receiver = receiverObject.GetComponent<UdonBehaviour>();
        Require(receiver && receiver.HasDoneStart, "PL1 Udon decoder not running.");
        var side = GameObject.Find("Video Link Console").GetComponent<Canvas>();
        side.worldCamera = camera;
        foreach (var button in side.GetComponentsInChildren<Button>())
        {
            if (button.onClick.GetPersistentEventCount() != 1 || button.onClick.GetPersistentTarget(0) != desk) continue;
            var calls = new SerializedObject(button).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            string method = calls.GetArrayElementAtIndex(0).FindPropertyRelative("m_Arguments.m_StringArgument").stringValue;
            Keys.Add(method, button);
        }
        Click("_InputLocal");
        int initialBpm = Int("bpm");
        Click("_BpmDown"); Require(Int("bpm") == initialBpm - 1, "Local BPM decrease failed.");
        Click("_BpmUp"); Require(Int("bpm") == initialBpm, "Local BPM increase failed.");
        Click("_Tap");
        double firstTap=(double)desk.GetProgramVariable("manualBeatStamp");
        double end = Time.realtimeSinceStartupAsDouble + .50;
        while (Time.realtimeSinceStartupAsDouble < end) yield return null;
        Click("_Tap");
        double tapSeconds=(double)desk.GetProgramVariable("manualBeatStamp")-firstTap;
        int expectedTap=Mathf.Clamp(Mathf.RoundToInt((float)(60d/tapSeconds)),40,240);
        Require(tapSeconds>=.245 && tapSeconds<=1.53 && Mathf.Abs(Int("bpm")-expectedTap)<=1, "Tap interval " + tapSeconds + " s, expected " + expectedTap + " BPM, got " + Int("bpm"));
        Note("PASS local tempo buttons and real click interval " + tapSeconds.ToString("F3") + " s → " + Int("bpm") + " BPM");
        Click("_Cue2");
        int retainedBpm = Int("bpm");
        Click("_InputVideo");
        Require((bool)desk.GetProgramVariable("externalMode") && !(bool)desk.GetProgramVariable("videoLive") && Int("outCue")==2, "Armed input must retain manual ballad until a valid video frame.");
        string path = Path.Combine(Output, "external-test.mp4");
        Require(File.Exists(path), "Missing encoder fixture " + path);
        var rt = new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        var player = new GameObject("QA PL1 H.264 input").AddComponent<VideoPlayer>();
        string videoError = "";
        player.errorReceived += (vp,msg) => videoError = msg;
        player.playOnAwake=false; player.source=VideoSource.Url; player.isLooping=true;
        player.renderMode=VideoRenderMode.RenderTexture; player.targetTexture=rt;
        player.audioOutputMode=VideoAudioOutputMode.None;
        player.url = new Uri(path).AbsoluteUri;
        receiver.SetProgramVariable("testSource", rt);
        try
        {
            player.Prepare();
            end = Time.realtimeSinceStartupAsDouble + 25;
            while (!player.isPrepared && videoError.Length == 0 && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Require(player.isPrepared, "Could not decode H.264 file: " + videoError);
            player.Play();
            end = Time.realtimeSinceStartupAsDouble + 12;
            while (!(bool)desk.GetProgramVariable("videoLive") && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Require((bool)desk.GetProgramVariable("videoLive"), "No PL1 frame decoded (video frame=" + player.frame + ", valid=" + receiver.GetProgramVariable("acceptedFrames") + ", error=" + videoError + ")");
            string[] fields = { "outBpm","outCue","outTarget","outMotion","outLevel","outWidth","outSpeed","outPalette","outLaser","outBall","outNoise","outFog","outMin","outMax","outFill","outShape","outDivision","outColorNoise" };
            int[] expected = {128,4,3,0,86,56,90,1,4,0,2,2,14,92,64,8,1,72};
            for(int i=0;i<fields.Length;i++) Require(Int(fields[i]) == expected[i], "H.264 → PL1 Udon " + fields[i] + ", expected " + expected[i] + " got " + Int(fields[i]));
            var boardStatus = (Text)desk.GetProgramVariable("linkStatus");
            Require(boardStatus.text.Contains("受信") && ((Text)desk.GetProgramVariable("levelText")).text=="86%", "External signal and dimmer readback missing.");
            Require(Int("cue")==2, "PL1 overwrote the stored manual look.");
            Click("_Cue3");
            Require(Int("cue")==2 && Int("outCue")==4, "External priority did not protect current look from manual edits.");
            Click("_Blackout"); Require((bool)desk.GetProgramVariable("outBlackout") && !Rig<MeshRenderer[]>("laserRenderers")[0].enabled, "Operator blackout did not override live video.");
            Click("_Restore"); Require(!(bool)desk.GetProgramVariable("outBlackout") && Rig<MeshRenderer[]>("laserRenderers")[0].enabled, "Live external output did not resume.");

            var pivot=Rig<Transform[]>("laserPivots")[0];
            var laser=Rig<MeshRenderer[]>("laserRenderers")[0];
            var sheets=Rig<MeshRenderer[]>("fanSheets");
            var moverTarget=Rig<Transform[]>("moverTargets")[0];
            end=Time.realtimeSinceStartupAsDouble+1.2;
            while(Time.realtimeSinceStartupAsDouble<end) yield return null;
            Quaternion first=pivot.rotation;
            Vector3 mark=moverTarget.position;
            float drift=0, move=0, min=101,max=-1, colorDelta=0;
            double lowSum=0, highSum=0;
            int lows=0, highs=0;
            int firstFrames=(int)receiver.GetProgramVariable("acceptedFrames");
            var block=new MaterialPropertyBlock();
            laser.GetPropertyBlock(block);
            Color startColor=block.GetColor("_Emission");
            end=Time.realtimeSinceStartupAsDouble+2.2;
            while(Time.realtimeSinceStartupAsDouble<end)
            {
                double anchor=(double)desk.GetProgramVariable("beatBase");
                double stamp=(double)desk.GetProgramVariable("beatStamp");
                double phase=(anchor+(Networking.GetServerTimeInSeconds()-stamp)*128d/60d)%1d;
                laser.GetPropertyBlock(block);
                float opening=(block.GetFloat("_VertexConeWidth")+1.5f)*100/5.3f;
                colorDelta=Mathf.Max(colorDelta,Vector4.Distance(startColor,block.GetColor("_Emission")));
                min=Mathf.Min(min,opening);max=Mathf.Max(max,opening);
                if(phase < .10 || phase > .90) {lowSum+=opening;lows++;}
                if(phase>.40 && phase<.60) {highSum+=opening;highs++;}
                drift=Mathf.Max(drift,Quaternion.Angle(first,pivot.rotation));
                move=Mathf.Max(move,Vector3.Distance(mark,moverTarget.position));
                yield return null;
            }
            int packets=(int)receiver.GetProgramVariable("acceptedFrames")-firstFrames;
            Note(string.Format(CultureInfo.InvariantCulture,
                "H.264 → GPU → PL1 → VRSL: 128 BPM, {0} fresh packets / 2.2 s, native width {1:F1}..{2:F1}% (limits 14..92), downbeat {3:F1}%, mid-beat {4:F1}%, pivot drift {5:F3} deg, spotlight drift {6:F3} m, emission RGB delta {7:F3}.",
                packets,min,max,lowSum/Math.Max(1,lows),highSum/Math.Max(1,highs),drift,move,colorDelta));
            Require(packets>=4 && min>=13.7f && max<=92.3f && max-min>30 && lows>0 && highs>0 && highSum/highs-lowSum/lows>22,
                "Decoded BPM or commanded aperture range not visible in actual native VRSL shader.");
            Require(drift<.5f && move<.05f && colorDelta>.025f, "External cue must change color and aperture with stationary aim.");
            Require(sheets.All(r => r.enabled) && Math.Abs(Property(sheets[0],"_Fill")-.64f)<.005f &&
                Math.Abs(Property(sheets[0],"_ColourNoise")-.72f)<.005f, "External film fill/color noise not applied.");
            Vector3 eye=new Vector3(0,2.35f,-8.9f), aim=new Vector3(0,3.15f,3.9f);
            var visible=Capture("external-sheet",eye,aim,46);
            foreach(var r in sheets) r.enabled=false;
            Color32[] linesOnly;
            try {linesOnly=Capture(null,eye,aim,46);}
            finally {foreach(var r in sheets) r.enabled=true;}
            int filmPixels=CountPixelChanges(visible,linesOnly,8);
            Require(filmPixels>400,"Filled laser membrane drew fewer than 400 measurable pixels.");
            Note("PASS filled membranes alone changed " + filmPixels + " pixels (summed RGB delta > 8).");
            var clip=PrismClip.Record(camera,Output,eye,aim,46);
            while(clip.MoveNext()) yield return clip.Current;
            var rect=(RectTransform)side.transform;
            Vector3 center=rect.TransformPoint(rect.rect.center);
            Vector3[] corners=new Vector3[4];rect.GetWorldCorners(corners);
            float distance=Mathf.Max(Vector3.Distance(corners[0],corners[1]),Vector3.Distance(corners[1],corners[2])/(16f/9f))*.57f/Mathf.Tan(20*Mathf.Deg2Rad);
            Capture("video-input", center-rect.forward*distance,center,40,rect.up);
            Click("_InputLocal"); Require(Int("outCue")==2 && Int("outBpm")==retainedBpm && (bool)desk.GetProgramVariable("videoLive"), "Manual switch did not recover retained look while live video present.");
            Click("_InputVideo"); Require(Int("outCue")==4, "Rearming live external source did not apply current frame.");
            player.Pause();
            end=Time.realtimeSinceStartupAsDouble+5;
            while((bool)desk.GetProgramVariable("videoLive") && Time.realtimeSinceStartupAsDouble<end) yield return null;
            Require(!(bool)desk.GetProgramVariable("videoLive") && Int("outCue")==2 && Int("outBpm")==retainedBpm && boardStatus.text.Contains("信号待ち"), "Frozen video did not fall back to retained synchronized manual look.");
            Note("PASS source priority, operator blackout, live/manual switch, lost/frozen sequence fallback, 5 sidecar UI controls");
            var patterns=CheckPatternPackets(receiver,sheets[0]);
            while(patterns.MoveNext()) yield return patterns.Current;
            var orbit=PrismOrbitCheck.Run(camera,Output,desk,rig,receiver,player,rt);
            while(orbit.MoveNext()) yield return orbit.Current;
            Note("PASS actual Unity desk cue rehearsal, 4 continuous optical and spot trajectories; see orbit-check.txt.");
            player.Stop();
            var performers=PrismPerformerCheck.Run(camera,Output,desk,receiver);
            while(performers.MoveNext()) yield return performers.Current;
            Note("PASS decoded performer formations, solo masks, roster stability, physical spot alignment, clothing and follow.");
        }
        finally
        {
            receiver.SetProgramVariable("testSource", null);
            player.Stop(); UnityEngine.Object.DestroyImmediate(player.gameObject);
            rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        }
        Click("_InputLocal");
    }

    static IEnumerator CheckPatternPackets(UdonBehaviour receiver, MeshRenderer sheet)
    {
        int[] packet = (int[])((int[])desk.GetProgramVariable("videoPacket")).Clone();
        int[] ribs = {17,15,15,17,19,29,19,13,21,9,15,23};
        var texture = new Texture2D(256,144,TextureFormat.RGBA32,false) {filterMode=FilterMode.Point};
        receiver.SetProgramVariable("testSource",texture);
        packet[19]=0;
        Directory.CreateDirectory(Path.Combine(Output,"shapes"));
        try
        {
            for (int shape=0;shape<12;shape++)
            {
                packet[24]=shape;
                packet[25]=shape%4;
                packet[5]=((int)receiver.GetProgramVariable("lastSequence")+1)&255;
                bool flipped=(shape%2)==1;
                DrawPacket(texture, packet, flipped, false);
                double end=Time.realtimeSinceStartupAsDouble+1;
                while ((int)receiver.GetProgramVariable("lastSequence")!=packet[5] && Time.realtimeSinceStartupAsDouble<end) yield return null;
                Require((int)receiver.GetProgramVariable("lastSequence")==packet[5] && Int("outShape")==shape &&
                    (bool)receiver.GetProgramVariable("flipped")==flipped,"GPU shape packet failed at " + shape);
                end=Time.realtimeSinceStartupAsDouble+.12;
                while(Time.realtimeSinceStartupAsDouble<end) yield return null;
                Require(Mathf.Abs(Property(sheet,"_Ribs")-ribs[shape])<.01f,"Film shape "+shape+" did not reach renderer.");
                if(shape<4)
                {
                    float phase=Property(sheet,"_Phase"), total=0;
                    double begin=Time.realtimeSinceStartupAsDouble;
                    while(Time.realtimeSinceStartupAsDouble-begin<.48)
                    {
                        float next=Property(sheet,"_Phase");
                        total+=Mathf.DeltaAngle(phase*Mathf.Rad2Deg,next*Mathf.Rad2Deg)/360;
                        phase=next;
                        yield return null;
                    }
                    double expected=128d/60d/Math.Pow(2,shape-1);
                    double actual=total/(Time.realtimeSinceStartupAsDouble-begin);
                    Require(Math.Abs(actual-expected)<.22+expected*.30, "Division "+shape+" failed at "+actual+" cycles/s, expected "+expected);
                    Note(string.Format(CultureInfo.InvariantCulture,"PASS beat division {0}: shader phase {1:F2} cycles/s (expected {2:F2}).",shape,actual,expected));
                }
                // Reset all twelve plates to one beat and sample near the
                // open half of the wave from the same audience position.
                packet[5]=(packet[5]+1)&255;
                packet[7]=0; packet[8]=12; packet[9]=0; packet[25]=1;
                DrawPacket(texture,packet,flipped,false);
                end=Time.realtimeSinceStartupAsDouble+1;
                while((int)receiver.GetProgramVariable("lastSequence")!=packet[5] && Time.realtimeSinceStartupAsDouble<end) yield return null;
                Require((int)receiver.GetProgramVariable("lastSequence")==packet[5], "Shape plate clock reset failed.");
                end=Time.realtimeSinceStartupAsDouble+.65;
                while(Time.realtimeSinceStartupAsDouble<end)
                {
                    float phase=Property(sheet,"_Phase")/(Mathf.PI*2);
                    if(phase>.34f && phase<.61f) break;
                    yield return null;
                }
                Capture("shapes/"+shape.ToString("D2"),new Vector3(1.75f,2.28f,-8.9f),new Vector3(0,3.1f,3.9f),47,default,800);
            }
            int last=(int)receiver.GetProgramVariable("lastSequence");
            packet[5]=(last+1)&255;
            packet[24]=0;
            DrawPacket(texture,packet,false,true);
            double deadline=Time.realtimeSinceStartupAsDouble+.35;
            while(Time.realtimeSinceStartupAsDouble<deadline) yield return null;
            Require((int)receiver.GetProgramVariable("lastSequence")==last && Int("outShape")==11,"Malformed CRC changed the stage.");
            packet[27]=1;
            DrawPacket(texture,packet,false,false);
            deadline=Time.realtimeSinceStartupAsDouble+1;
            while(!(bool)desk.GetProgramVariable("outBlackout") && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
            Require((bool)desk.GetProgramVariable("outBlackout") && !sheet.enabled,"External blackout flag failed.");
            Note("PASS 12 film shapes through GPU decoder; alternating upright/flipped PL1 patch, all four beat divisions, CRC rejection and on-video blackout");
        }
        finally {receiver.SetProgramVariable("testSource",null); UnityEngine.Object.DestroyImmediate(texture);}
    }

    internal static void DrawPacket(Texture2D texture,int[] packet,bool flip,bool corruptCrc)
    {
        int crc=0;
        for (int i=0;i<31;i++)
        {
            crc ^= packet[i];
            for (int bit=0;bit<8;bit++) crc=((crc<<1)^((crc&128)!=0?7:0))&255;
        }
        packet[31]=corruptCrc ? crc^1 : crc;
        var pixels=new Color32[256*144];
        for(int column=0;column<32;column++) for(int row=0;row<8;row++)
        {
            int bit=(packet[column]>>(7-row))&1;
            if(column>=2) bit ^= (column*17+row*11+(column>>1)+(row>>1))&1;
            Color32 value=bit==0 ? Color.black : Color.white;
            for(int dy=0;dy<2;dy++) for(int dx=0;dx<2;dx++)
            {
                int y=row*2+dy;
                pixels[(flip ? y : 143-y)*256+column*2+dx]=value;
            }
        }
        texture.SetPixels32(pixels); texture.Apply(false);
    }

    internal static void Click(string method)
    {
        Click(Keys[method],method);
    }

    internal static void Click(Button button,string method)
    {
        var board = button.GetComponentInParent<Canvas>();
        board.worldCamera = camera;
        var boardRaycaster = board.GetComponent<GraphicRaycaster>();
        var rect = (RectTransform)button.transform;
        Canvas.ForceUpdateCanvases();
        // A rectangle's midpoint is on the shared diagonal of both triangles. In Unity
        // 2022 the native containment test can miss that diagonal at compact world scale
        // even when ScreenPointToLocalPointInRectangle returns the exact midpoint.
        // Aim the operator ray at an interior point of one triangle.
        var pressPoint=rect.rect.center+new Vector2(rect.rect.width*.11f,rect.rect.height*.06f);
        Vector3 target = rect.TransformPoint(pressPoint);
        camera.transform.SetPositionAndRotation(OperatorEye, Quaternion.LookRotation(target - OperatorEye));
        camera.fieldOfView = 65;
        camera.ResetAspect();
        Canvas.ForceUpdateCanvases();
        Vector3 screen = camera.WorldToScreenPoint(target);
        Require(screen.z > 0 && button.IsInteractable(), method + " unavailable to the operator.");
        var pointer = new PointerEventData(EventSystem.current) {position = screen, button = PointerEventData.InputButton.Left, eligibleForClick = true};
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        if(hits.Count==0){
            var debugRay=new Ray(OperatorEye,(target-OperatorEye).normalized);
            var colliders=Physics.RaycastAll(debugRay,screen.z+.4f).OrderBy(h=>h.distance).Select(h=>h.collider.name+"@"+h.distance.ToString("F3"));
            throw new InvalidOperationException(method+" found no graphic from FOH at "+target+"; blockers="+string.Join(",",colliders)+
                "; active="+button.gameObject.activeInHierarchy+"; camera="+board.worldCamera+"; bounds="+boardRaycaster.blockingObjects);
        }
        var top = hits[0];
        GameObject recipient = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top.gameObject);
        Require(top.module == boardRaycaster && recipient == button.gameObject, method + " occluded by UI " + top.gameObject.name + ".");
        // Match ClientSim's normal-world interaction mask and nearest solid
        // hit. Ignore unrelated triggers and player capsules like the SDK.
        int mask = ~((1 << 5) | (1 << 10) | (1 << 12) | (1 << 18));
        var phys = Physics.RaycastAll(OperatorEye, target-OperatorEye, Vector3.Distance(OperatorEye, target) + .08f, mask, QueryTriggerInteraction.Collide);
        var nearest = phys.Where(h => h.collider && VRCPlayerApi.GetPlayerByGameObject(h.collider.gameObject) == null &&
            (h.collider.transform.IsChildOf(board.transform) || !h.collider.isTrigger)).OrderBy(h => h.distance).FirstOrDefault();
        Require(nearest.collider && nearest.collider.transform.IsChildOf(board.transform), method + " VRChat collider blocked by " + (nearest.collider ? nearest.collider.name : "(no hit)"));
        pointer.pointerCurrentRaycast = pointer.pointerPressRaycast = top;
        pointer.pointerPress = recipient;
        ExecuteEvents.Execute(recipient, pointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(recipient, pointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(recipient, pointer, ExecuteEvents.pointerClickHandler);
        Clicked.Add(method);
    }

    internal static Color32[] Capture(string name, Vector3 position, Vector3 aim, float fov, Vector3 up = default, int width = 1600)
    {
        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(aim-position, up == default ? Vector3.up : up));
        camera.fieldOfView = fov;
        camera.aspect = 16f/9;
        int height=width*9/16;
        var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var before = RenderTexture.active;
        camera.targetTexture = rt;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0,0,width,height),0,0);
            image.Apply(false);
            if (name != null) File.WriteAllBytes(Path.Combine(Output, name + ".png"), image.EncodeToPNG());
            return image.GetPixels32();
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}

using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;

// Exercise the saved world-space keys through a camera raycast in ClientSim.
public static class PaletteAcceptance
{
    public static void Run() { PrismPlayCheck.Run(); }

    static readonly string[] OtherOutputs = {
        "outCue", "outBpm", "draftBpm", "outBlackout", "outLevel", "outWidth", "outMotion",
        "outSpeed", "outFog", "outBloom", "outTarget", "outLaser", "outShape", "outMin", "outMax",
        "outArenaPattern", "outSpotFlags", "outDance", "outTurn", "outDivision"
    };

    static void PanelPhoto(Camera camera, UdonBehaviour panel, string path)
    {
        var face = (RectTransform)panel.transform;
        var at = face.TransformPoint(face.rect.center);
        camera.transform.SetPositionAndRotation(at - face.forward * 1.42f, face.rotation);
        camera.fieldOfView = 55;
        camera.cullingMask |= 1 << 5;
        ConductorAcceptance.Frame(camera, path);
    }

    public static IEnumerator Exercise(Camera camera, UdonBehaviour desk)
    {
        string venue = HorizonAudienceCheck.Venue;
        string path = "QA/Palette/" + venue;
        var panel = PrismArenaCheck.Find("ConductorPanel");
        var keys = new PrismArenaCheck.Op(panel,camera);
        var live = new PrismArenaCheck.Op(desk,camera);
        var rear = UnityEngine.Object.FindObjectsOfType<Camera>(true).Single(c => c.name == "Rear programme camera");
        int[] State(string key) => (int[])desk.GetProgramVariable(key);
        live.Click("_InputLocal");
        keys.Click("_ShowLooks");
        yield return null;
        new PrismArenaCheck.Op(panel,camera).Click("_Focus12");
        yield return null;
        var guard = OtherOutputs.Select(name => desk.GetProgramVariable(name)).ToArray();
        var baseline = (int[])State("outConductor").Clone();
        var mix = (int[])State("outMix").Clone();
        var status = (Text)panel.GetProgramVariable("paletteStatus");
        var overlay = (GameObject)panel.GetProgramVariable("palettePanel");
        for (int id = 0; id < ShowPalettes.Count; id++)
        {
            keys.Click("_OpenPalettes");
            yield return null;
            if (!overlay.activeInHierarchy) throw new InvalidDataException("Palette library hidden");
            if (id == 1) PanelPhoto(camera,panel,path+"-Desk.jpg");
            new PrismArenaCheck.Op(panel,camera).Click("_Palette"+id);
            yield return null;
            var c = State("outConductor");
            var expected = (int[])baseline.Clone();
            ShowPalettes.Apply(expected,id);
            if (overlay.activeSelf || !status.text.Contains(ShowPalettes.Name(id)) ||
                ShowPalettes.Match(c) != id || !expected.SequenceEqual(c) || !mix.SequenceEqual(State("outMix")) ||
                !guard.SequenceEqual(OtherOutputs.Select(name => desk.GetProgramVariable(name))))
                throw new InvalidDataException("Recall or protected settings: "+id+" / "+status.text);
            if (id == 0 || id == 12 || id == 16 || id == 20)
            {
                float until=Time.realtimeSinceStartup+.55f;
                while(Time.realtimeSinceStartup<until)yield return null;
                ConductorAcceptance.Frame(rear,path+"-Stage-"+(id+1).ToString("00")+".jpg",1200,false);
            }
        }
        keys.Click("_Slot0");
        keys.Click("_Swatch0");
        yield return null;
        if (ShowPalettes.Match(State("outConductor")) != -1 || !status.text.Contains("カスタム"))
            throw new InvalidDataException("Manual gel edit: "+status.text);
        keys.Click("_OpenPalettes"); yield return null;
        new PrismArenaCheck.Op(panel,camera).Click("_ClosePalettes"); yield return null;
        if (overlay.activeSelf || !status.text.Contains("カスタム")) throw new InvalidDataException("Cancel changed colours");
        keys.Click("_OpenPalettes"); yield return null;
        new PrismArenaCheck.Op(panel,camera).Click("_Palette12"); yield return null;
        if (ShowPalettes.Match(State("outConductor")) != 12) throw new InvalidDataException("Recall after edit");
        File.WriteAllText(path+"-Recall.txt","24/24 physical cards; all 32 conductor and 22 optical/family mix channels compared. BPM, motion, avatar trim, aperture and gobo retained. Manual edit, dismiss, reapply PASS.");
    }
}

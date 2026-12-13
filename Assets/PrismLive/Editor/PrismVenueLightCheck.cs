using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VRCLightVolumes;

public static class PrismVenueLightCheck
{
    // Runs on the graphics device; independent of video codec playback.
    [MenuItem("ArmoniaWorldLight/Venues/Check program light sampling")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var report = new StringBuilder();
        try
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("A graphics device is needed to test pixel sampling.");
            foreach (string id in PrismVenueWorlds.Ids)
            {
                EditorSceneManager.OpenScene("Assets/PrismLive/Scenes/" + id + ".unity");
                var driver = UnityEngine.Object.FindObjectOfType<PrismVenueScreenLight>();
                var manager = UnityEngine.Object.FindObjectOfType<LightVolumeManager>();
                if (!driver || !driver.input || !driver.average || !manager || manager.PointLightVolumeInstances.Length != 2)
                    throw new InvalidDataException(id + " incomplete area lights");
                var plane = driver.input.cleanScreen.transform;
                foreach (var area in new[]{driver.left, driver.right})
                    if (!area || area.LightVolumeManager != manager || area.LightType != 2 ||
                        Vector3.Dot(area.transform.forward, -plane.forward) < .995f || area.Intensity != 0)
                        throw new InvalidDataException(id + " screen light setup");
                var receivers = UnityEngine.Object.FindObjectsOfType<MeshRenderer>()
                    .Where(r => r.sharedMaterial && r.sharedMaterial.shader.name == ArmoniaScreenInstall.ShaderName).Count();
                if (receivers < 4) throw new InvalidDataException(id + " stage/floor receiver materials missing");
                report.AppendLine(id + " receivers " + receivers + ", two audience-facing areas " +
                    driver.left.Width.ToString("F2") + " x " + driver.left.Height.ToString("F2") + " m per side");
                CheckFrame(driver.average, Color.red, Color.blue, report);
                CheckFrame(driver.average, Color.black, Color.black, report);
                ArmoniaScreenEnergyCheck.Check(driver,manager,report);
            }
            Directory.CreateDirectory("QA/Worlds");
            File.WriteAllText("QA/Worlds/VideoLight.txt", "PASS " + SystemInfo.graphicsDeviceName + "\n" + report);
            Directory.CreateDirectory("QA/Armonia");
            File.WriteAllText("QA/Armonia/ScreenSpillEnergy.txt","PASS "+SystemInfo.graphicsDeviceName+"\n"+report);
        }
        finally
        {
            if (setup.Length > 0 && setup.All(x => !string.IsNullOrEmpty(x.path)))
                EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
    }

    static void CheckFrame(Material sampler, Color left, Color right, StringBuilder report)
    {
        var source = new Texture2D(128, 72, TextureFormat.RGBA32, false, true);
        var target = RenderTexture.GetTemporary(2, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var readback = new Texture2D(2, 1, TextureFormat.RGBA32, false, true);
        RenderTexture previous = RenderTexture.active;
        try
        {
            var pixels = new Color32[128 * 72];
            for (int y = 0; y < 72; y++)
            for (int x = 0; x < 128; x++)
                pixels[y * 128 + x] = y < 8 || y >= 64 ? Color.green : x < 64 ? left : right;
            source.SetPixels32(pixels);
            source.Apply();
            Graphics.Blit(source, target, sampler);
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, 2, 1), 0, 0);
            readback.Apply();
            Color a = readback.GetPixel(0,0), b = readback.GetPixel(1,0);
            if (((Vector4)(a-left)).magnitude > .04f || ((Vector4)(b-right)).magnitude > .04f)
                throw new InvalidDataException("Unexpected sampled colours: " + a + " / " + b);
            report.AppendLine("  program " + a + " / " + b + " (green edge data excluded)");
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(source);
            UnityEngine.Object.DestroyImmediate(readback);
        }
    }
}

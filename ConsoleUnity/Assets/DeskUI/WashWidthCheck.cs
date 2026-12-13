using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// Exercises the deployed Show -> video packet -> visualizer path. Both zoom captures
// share the same camera, program level, laser aperture and truss phase.
public partial class RearViewCheck
{
    IEnumerator CheckOpticalSeparation(StudioLink link, Camera camera, int venue, string id, StringBuilder report)
    {
        string folder = Path.Combine(Path.GetDirectoryName(output), "Wash");
        Directory.CreateDirectory(folder);
        link.looks.Select(link.show, venue, 2);
        link.show.Put(17, 2);
        link.show.Put(21, 32);
        link.show.Put(22, 32);
        if (!SetFader("PRO", "ムービング幅", 10)) yield break;
        yield return new WaitForSecondsRealtime(1.3f);
        var optical = FindObjectsOfType<MeshRenderer>().Single(r => r.name == "Truss optics");
        var sheet = FindObjectsOfType<MeshRenderer>().First(r => r.name == "Laser membrane" && r.enabled);
        var motion = new MaterialPropertyBlock();
        var fan = new MaterialPropertyBlock();
        sheet.GetPropertyBlock(fan);
        Vector4 laserBefore = fan.GetVector("_HalfSpan");
        optical.GetPropertyBlock(motion);
        float low = motion.GetFloat("_Width");
        float intensity = motion.GetFloat("_Level");
        float phase = motion.GetFloat("_Phase");
        var narrow = IsolatedImage(camera, optical, motion, phase);
        if (!SetFader("PRO", "ムービング幅", 94)) yield break;
        yield return new WaitForSecondsRealtime(.9f);
        optical.GetPropertyBlock(motion);
        float high = motion.GetFloat("_Width");
        float bright = motion.GetFloat("_Level");
        var wide = IsolatedImage(camera, optical, motion, phase);
        sheet.GetPropertyBlock(fan);
        Vector4 laserAfter = fan.GetVector("_HalfSpan");
        int narrowPixels = LitArea(narrow), widePixels = LitArea(wide);
        File.WriteAllBytes(Path.Combine(folder,id + "-narrow.jpg"), narrow.EncodeToJPG(92));
        File.WriteAllBytes(Path.Combine(folder,id + "-wide.jpg"), wide.EncodeToJPG(92));
        Destroy(narrow);
        Destroy(wide);
        if (!SetFader("レーザー・詳細", "開き幅・最大", 84) || !SetFader("レーザー・詳細", "開き幅・最小", 84)) yield break;
        yield return new WaitForSecondsRealtime(.8f);
        sheet.GetPropertyBlock(fan);
        float laserWide = fan.GetVector("_HalfSpan").magnitude;
        optical.GetPropertyBlock(motion);
        float residual = Mathf.Abs(high - motion.GetFloat("_Width"));
        float drift = (laserAfter - laserBefore).magnitude;
        report.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0}: moving zoom {1:F2} -> {2:F2}, constant-phase isolated pair area {3} -> {4} pixels; laser half-span {5:F4} m, drift {6:F5} m. Laser bounds 32 -> 84 percent: half-span {7:F4} m, mover zoom drift {8:F5}, level difference {9:F4}.",
            id,low,high,narrowPixels,widePixels,laserBefore.magnitude,drift,laserWide,residual,Mathf.Abs(bright-intensity)));
        if(low > .15f || high < .9f || drift > .002f || residual > .001f || laserBefore.magnitude < .02f ||
            laserWide <= laserBefore.magnitude + .035f || narrowPixels < 50 || widePixels < narrowPixels*1.10f ||
            Mathf.Abs(bright-intensity) > .01f)
        {
            Fail(report.ToString());
        }
    }

    bool SetFader(string page, string name, int value)
    {
        var button = FindObjectsOfType<Button>().FirstOrDefault(b => b.name == page && b.interactable);
        if (button) button.onClick.Invoke();
        var slider = FindObjectsOfType<Slider>().FirstOrDefault(s => s.name == name + " Fader" && s.interactable);
        if (!button || !slider)
        {
            Fail("Missing operator control " + page + " / " + name);
            return false;
        }
        slider.value = value;
        return true;
    }

    Texture2D IsolatedImage(Camera camera, MeshRenderer optics, MaterialPropertyBlock live, float phase)
    {
        int layer = optics.gameObject.layer, mask = camera.cullingMask;
        Color background = camera.backgroundColor;
        var copy = new MaterialPropertyBlock();
        optics.GetPropertyBlock(copy);
        copy.SetFloat("_Phase", phase);
        // A sparse symmetric pair keeps neighbouring beams from hiding a zoom change.
        copy.SetFloat("_Count", 2f);
        optics.SetPropertyBlock(copy);
        optics.gameObject.layer = 30;
        camera.cullingMask = 1 << 30;
        camera.backgroundColor = Color.black;
        try
        {
            camera.Render();
            return Read(camera.targetTexture);
        }
        finally
        {
            optics.SetPropertyBlock(live);
            optics.gameObject.layer = layer;
            camera.cullingMask = mask;
            camera.backgroundColor = background;
        }
    }

    static int LitArea(Texture2D image)
    {
        int hits = 0;
        foreach (Color32 pixel in image.GetPixels32())
            if (Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b)) > 18) hits++;
        return hits;
    }
}

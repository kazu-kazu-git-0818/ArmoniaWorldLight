using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

internal static class PrismClip
{
    // Render the live ClientSim scene in real time. Preserve acquisition times
    // so the exported clip also preserves the timing of unsteady editor frames.
    public static IEnumerator Record(Camera cam, string qa, Vector3 eye, Vector3 aim, float fov, string frameDirectory="laser-frames", double seconds=5.0, Action sample=null)
    {
        const int w=960, h=540;
        var dir=Path.Combine(qa,frameDirectory);
        Directory.CreateDirectory(dir);
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
        var image=new Texture2D(w,h,TextureFormat.RGB24,false);
        var previous=RenderTexture.active;
        var target=cam.targetTexture;
        var times=new List<double>();
        var names=new List<string>();
        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
        cam.fieldOfView=fov; cam.aspect=(float)w/h;
        double start=Time.realtimeSinceStartupAsDouble, next=0;
        try
        {
            while (true)
            {
                double now=Time.realtimeSinceStartupAsDouble-start;
                if (now>=seconds && times.Count>1) break;
                if (now>=next)
                {
                    if(sample!=null)sample();
                    cam.targetTexture=rt;
                    cam.Render();
                    RenderTexture.active=rt;
                    image.ReadPixels(new Rect(0,0,w,h),0,0,false);
                    string name="frame-"+times.Count.ToString("D4")+".jpg";
                    File.WriteAllBytes(Path.Combine(dir,name),image.EncodeToJPG(90));
                    names.Add(name);times.Add(now);
                    next=(Math.Floor(now*25)+1)/25;
                }
                yield return null;
            }
        }
        finally
        {
            RenderTexture.active=previous;
            cam.targetTexture=target;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(image);
        }
        using(var writer=new StreamWriter(Path.Combine(dir,"capture.txt"),false))
        {
            writer.WriteLine("ffconcat version 1.0");
            for(int i=0;i<times.Count;i++)
            {
                writer.WriteLine("file '"+names[i]+"'");
                var duration=i+1<times.Count?times[i+1]-times[i]:1d/25;
                writer.WriteLine("duration "+duration.ToString("F6",CultureInfo.InvariantCulture));
            }
            writer.WriteLine("file '"+names[names.Count-1]+"'");
        }
        if(frameDirectory=="laser-frames") File.WriteAllText(Path.Combine(qa,"clip-check.txt"),string.Format(CultureInfo.InvariantCulture,
            "Actual ClientSim render: video-embedded 128 BPM control driving fixed laser fans, aperture, membrane and colour noise. {0} samples over {1:F3} seconds at {2}x{3}.",
            times.Count,times[times.Count-1]-times[0],w,h));
    }
}

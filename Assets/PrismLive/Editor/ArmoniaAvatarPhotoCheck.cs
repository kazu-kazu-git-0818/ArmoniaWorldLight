using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using VRC.Udon;
using static PrismArenaCheck;

// Four identical diffuse samples inside a real stage key, seen by one fixed lens.
// The separate Camera and samples only exist for this Editor play-mode measurement.
public static class ArmoniaAvatarPhotoCheck
{
    const int Width=768, Height=240;
    static readonly int[] Layers={0,9,10,18};
    static string F(float x)=>x.ToString("F4",CultureInfo.InvariantCulture);

    public static IEnumerator Run(Camera operatorCam,string folder,UdonBehaviour desk)
    {
        var op=new Op(desk,operatorCam);
        op.Click("_InputLocal");op.Click("_LookVerse");op.Click("_MixTab");
        var settle=Wait(1.2f);while(settle.MoveNext())yield return null;
        op=new Op(desk,operatorCam);
        var sources=Val<Light[]>(desk,"avatarSources");
        var copies=Val<Light[]>(desk,"avatarCopies");
        var fill=Val<Light>(desk,"avatarFill");
        int key=Array.FindIndex(sources,l=>l && l.isActiveAndEnabled && l.type==LightType.Spot && l.intensity>.1f);
        Require(key>=0 && fill && copies.Length==sources.Length,"active saved stage key and matching avatar circuit");
        var spot=sources[key];
        int mask=(1<<9)|(1<<10)|(1<<18);
        Require(fill.cullingMask==mask && (spot.cullingMask & mask)==0 && (spot.cullingMask & 1)==1 &&
            copies.All(l=>l && l.cullingMask==mask),"venue/actor layer isolation");
        var root=new GameObject("Rendered layer samples");
        var camGo=new GameObject("Optical bench camera");
        var cam=camGo.AddComponent<Camera>();
        cam.enabled=false;cam.orthographic=true;cam.orthographicSize=.28f;cam.aspect=(float)Width/Height;
        cam.nearClipPlane=.03f;cam.farClipPlane=1.35f;cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=Color.black;cam.cullingMask=1|mask;cam.renderingPath=RenderingPath.Forward;
        cam.allowHDR=false;cam.allowMSAA=false;cam.useOcclusionCulling=false;
        var target=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        target.Create();cam.targetTexture=target;
        var paint=new Material(Shader.Find("Standard"));
        paint.color=new Color(.36f,.36f,.36f);paint.SetFloat("_Metallic",0);paint.SetFloat("_Glossiness",0);
        paint.SetFloat("_GlossyReflections",0);paint.SetFloat("_SpecularHighlights",0);
        var samples=new Transform[4];
        var pixel=new Texture2D(Width,Height,TextureFormat.RGB24,false);
        var report=new List<string>();
        try
        {
            root.transform.SetPositionAndRotation(spot.transform.position+spot.transform.forward*Mathf.Min(4f,spot.range*.36f),spot.transform.rotation);
            cam.transform.SetPositionAndRotation(root.transform.position-root.transform.forward*.92f,root.transform.rotation);
            for(int i=0;i<samples.Length;i++)
            {
                var sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name=LayerMask.LayerToName(Layers[i]);sphere.layer=Layers[i];
                UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
                sphere.transform.SetParent(root.transform,false);sphere.transform.localPosition=Vector3.right*((i-1.5f)*.42f);
                sphere.transform.localScale=Vector3.one*.30f;
                var r=sphere.GetComponent<Renderer>();r.sharedMaterial=paint;
                r.receiveShadows=false;r.shadowCastingMode=ShadowCastingMode.Off;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                samples[i]=sphere.transform;
            }
            var readings=new float[3][];
            float[] fillOnly=null;
            var levels=new[]{0,50,100};
            for(int step=0;step<levels.Length;step++)
            {
                int current=Val<int[]>(desk,"outMix")[21], level=levels[step];
                while(current!=level)
                {
                    int old=current;
                    op.Click(current>level?"_AvatarLightLess":"_AvatarLightMore");
                    current=Val<int[]>(desk,"outMix")[21];
                    Require(Math.Abs(level-current)<Math.Abs(level-old),"physical avatar gain button");
                }
                settle=Wait(.24f);while(settle.MoveNext())yield return null;
                readings[step]=Measure(cam,target,pixel,samples,Path.Combine(folder,"Avatar"+level+".png"));
                if(step==2)
                {
                    bool[] enabled=copies.Select(l=>l.enabled).ToArray();
                    try
                    {
                        foreach(var light in copies)light.enabled=false;
                        fillOnly=Measure(cam,target,pixel,samples,null);
                    }
                    finally{for(int i=0;i<copies.Length;i++)copies[i].enabled=enabled[i];}
                }
                report.Add(level+"%: "+String.Join(" / ",readings[step].Select(F)));
            }
            report.Add("100% with avatar key copies temporarily disabled, fill retained: "+String.Join(" / ",fillOnly.Select(F)));
            for(int i=1;i<4;i++)
            {
                Require(readings[1][i]-readings[0][i]>.012f && readings[2][i]-readings[1][i]>.009f,
                    "non-monotonic layer "+Layers[i]+": "+String.Join(" / ",readings.Select(v=>F(v[i]))));
                Require(readings[2][i]-fillOnly[i]>.008f,"direct avatar spot contribution on layer "+Layers[i]+": "+F(readings[2][i]-fillOnly[i]));
            }
            float stageDelta=readings.Max(v=>v[0])-readings.Min(v=>v[0]);
            Require(stageDelta<.016f,"fixed stage layer drift "+F(stageDelta));
            report.Insert(0,"PASS  Actual saved "+spot.name+" plus avatar fill, physically clicked FOH trim. Ordered Default / Player / PlayerLocal / MirrorReflection. Mean Rec.709-weighted 8-bit sRGB values normalized to 0..1.");
            report.Add("Static Default surface drift "+F(stageDelta)+". The projection, camera, diffuse material and physical light mount were fixed.");
            File.WriteAllLines(Path.Combine(folder,"AvatarExposure.txt"),report);
        }
        finally
        {
            cam.targetTexture=null;target.Release();
            UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(paint);UnityEngine.Object.DestroyImmediate(pixel);UnityEngine.Object.DestroyImmediate(target);
        }
    }

    static float[] Measure(Camera cam,RenderTexture target,Texture2D pixel,Transform[] samples,string path)
    {
        var previous=RenderTexture.active;
        try
        {
            cam.Render();RenderTexture.active=target;
            pixel.ReadPixels(new Rect(0,0,Width,Height),0,0);pixel.Apply();
        }
        finally {RenderTexture.active=previous;}
        if(path!=null)File.WriteAllBytes(path,pixel.EncodeToPNG());
        var rgb=pixel.GetPixels32();var mean=new float[samples.Length];
        for(int i=0;i<samples.Length;i++)
        {
            var p=cam.WorldToScreenPoint(samples[i].position);int cx=Mathf.RoundToInt(p.x),cy=Mathf.RoundToInt(p.y);
            for(int y=cy-7;y<=cy+7;y++)for(int x=cx-7;x<=cx+7;x++)
            {
                var c=rgb[y*Width+x];mean[i]+=.2126f*c.r+.7152f*c.g+.0722f*c.b;
            }
            mean[i]/=225f*255f;
        }
        return mean;
    }
}

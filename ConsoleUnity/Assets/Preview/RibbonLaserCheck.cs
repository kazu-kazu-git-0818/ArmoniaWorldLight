using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Runs only when invoked explicitly against a packaged Studio player. Measures the
// actual material property blocks and a normal cross-section through the GPU fan.
public sealed class RibbonLaserCheck : MonoBehaviour
{
    string report;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        string[] args=Environment.GetCommandLineArgs();
        int flag=Array.IndexOf(args,"-ribbon-optics-check");
        if(flag<0 || flag+1>=args.Length)return;
        var runner=new GameObject("Laser optical acceptance").AddComponent<RibbonLaserCheck>();
        runner.report=args[flag+1];
    }

    IEnumerator Start()
    {
        LiveStagePreview stage=null;
        for(int i=0;i<180 && !stage;i++)
        {
            yield return null;
            stage=FindObjectOfType<LiveStagePreview>();
        }
        try
        {
            if(!stage)throw new InvalidOperationException("Studio preview absent");
            File.WriteAllText(report,stage.VerifyPlanarScanner(Path.ChangeExtension(report,"png")));
            Application.Quit(0);
        }
        catch(Exception e){File.WriteAllText(report,"FAIL\n"+e);Application.Quit(1);}
    }
}

public partial class LiveStagePreview
{
    internal string VerifyPlanarScanner(string image)
    {
        var log=new List<string>();
        log.Add("Ribbon / packaged Studio GPU scan and receiver geometry");
        log.Add(SystemInfo.graphicsDeviceName+"  "+SystemInfo.graphicsDeviceVersion);
        byte[] recipe={0,255,80,76,5,1,128,0,0,0,4,0,0,100,48,65,1,1,0,0,0,100,100,0,0,32,0,0,0,0,0,0};
        var props=new MaterialPropertyBlock();
        int raySamples=0;
        float maxDistance=0f, maxRoll=0f, smallestBorder=float.MaxValue;
        for(int target=0;target<6;target++)
        for(int amount=1;amount<=4;amount++)
        for(int aperture=0;aperture<=100;aperture+=25)
        {
            recipe[11]=(byte)target; recipe[17]=(byte)amount;
            recipe[21]=recipe[22]=(byte)aperture;
            ShowFrame(recipe);
            for(int i=0;i<2;i++)
            {
                var fan=fanSheets[i];
                fan.GetPropertyBlock(props);
                int rays=Mathf.RoundToInt(props.GetFloat("_Ribs"));
                if(rays!=(1<<amount) || !fan.enabled || laserGuide[i].enabled || laserRenderers[i].enabled)
                    throw new InvalidOperationException("Unexpected extra optical surface or wrong ray count.");
                var pivot=laserPivots[i];
                var origin=pivot.localPosition;
                var end=pivot.localRotation*Vector3.forward*props.GetFloat("_Reach");
                Vector3 span=pivot.localRotation*(Vector3)props.GetVector("_HalfSpan");
                var receiverPos=laserContact[i].transform.localPosition;
                var normal=Vector3.Cross(end,span).normalized;
                maxRoll=Mathf.Max(maxRoll,Vector3.Angle(span,Vector3.right));
                for(int k=0;k<rays;k++)
                {
                    var edge=end+Mathf.Lerp(-1f,1f,k/(float)(rays-1))*span;
                    for(int z=1;z<=12;z++)
                    {
                        maxDistance=Mathf.Max(maxDistance,Mathf.Abs(Vector3.Dot(normal,edge*(z/12f))));
                        raySamples++;
                    }
                    var tip=origin+edge;
                    float surfaceGap,margin;
                    if(target==3)
                    {
                        surfaceGap=Mathf.Abs(tip.z-7.70f);margin=.995f-Mathf.Abs(Mathf.Abs(tip.x)-6.56f);
                    }
                    else if(target==4)
                    {
                        surfaceGap=Mathf.Abs(tip.z+3.31f);margin=4.12f-Mathf.Abs(tip.x);
                    }
                    else
                    {
                        surfaceGap=Mathf.Abs(tip.y-deckHigh.y);
                        margin=Mathf.Min(Mathf.Min(tip.x-deckLow.x,deckHigh.x-tip.x),Mathf.Min(tip.z-deckLow.z,deckHigh.z-tip.z));
                    }
                    if(surfaceGap>.025f || margin<.06f || (origin+end-receiverPos).magnitude>.001f)
                        throw new InvalidOperationException("Ray lost contact with its receiver at target "+target);
                    smallestBorder=Mathf.Min(smallestBorder,margin);
                }
            }
        }
        if(maxRoll>.08f || maxDistance>.0001f)throw new InvalidOperationException("Fan left its plane");
        log.Add(string.Format("{0} samples along actual stage rays; max plane deviation {1:F6} m; max lateral roll {2:F4} degrees; minimum edge clearance {3:F3} m.",raySamples,maxDistance,maxRoll,smallestBorder));

        var cam=new GameObject("Optical profile camera").AddComponent<Camera>();
        const int width=960,height=96;
        var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        rt.Create();cam.targetTexture=rt;cam.enabled=false;cam.orthographic=true;cam.allowHDR=false;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cam.cullingMask=1<<30;
        cam.nearClipPlane=.05f;cam.farClipPlane=50f;
        var shot=new Texture2D(width,height,TextureFormat.RGBA32,false,true);
        var atlas=new Texture2D(width,5*height,TextureFormat.RGB24,false,true);
        var sheet=fanSheets[0];
        sheet.gameObject.layer=30;
        int air=0,film=0;
        for(int row=0;row<5;row++)
        {
            int amount=row<2?1:row;
            recipe[11]=0;recipe[17]=(byte)amount;recipe[21]=recipe[22]=96;
            recipe[23]=(byte)(row==1?100:0);
            ShowFrame(recipe);
            sheet.GetPropertyBlock(props);
            Vector3 ray=sheet.transform.forward*props.GetFloat("_Reach");
            Vector3 half=sheet.transform.TransformVector((Vector3)props.GetVector("_HalfSpan"));
            Vector3 center=sheet.transform.position+ray*.72f;
            Vector3 normal=Vector3.Cross(ray,half).normalized;
            cam.transform.position=center+normal*8f;
            cam.transform.rotation=Quaternion.LookRotation(-normal,Vector3.Cross(-normal,half).normalized);
            cam.orthographicSize=half.magnitude*.72f*1.22f/((float)width/height);
            cam.Render();
            var previous=RenderTexture.active;RenderTexture.active=rt;
            shot.ReadPixels(new Rect(0,0,width,height),0,0);shot.Apply();
            RenderTexture.active=previous;
            var pixels=shot.GetPixels32();atlas.SetPixels32(0,(4-row)*height,width,height,pixels);
            var peak=0;
            for(int x=0;x<width;x++){var c=pixels[(height/2)*width+x];peak=Mathf.Max(peak,Mathf.Max(c.r,Mathf.Max(c.g,c.b)));}
            int groups=0;bool inside=false;
            for(int x=0;x<width;x++)
            {
                var c=pixels[(height/2)*width+x];
                bool bright=Mathf.Max(c.r,Mathf.Max(c.g,c.b))>peak*.63f;
                if(bright&&!inside)groups++;
                inside=bright;
            }
            var mid=pixels[width*height/2+width/2];
            int midValue=Mathf.Max(mid.r,Mathf.Max(mid.g,mid.b));
            if(row==0)air=midValue;
            if(row==1)film=midValue;
            log.Add(string.Format("Optical profile row {0}: requested {1} rays / measured {2} peaks, film {3}%, RGB peak {4}/255, inter-ray midpoint {5}/255.",row+1,1<<amount,groups,recipe[23],peak,midValue));
            if(peak<70 || groups!=(1<<amount))throw new InvalidOperationException(string.Join("\n",log));
        }
        atlas.Apply();File.WriteAllBytes(image,atlas.EncodeToPNG());
        if(air>2 || film<air+6)throw new InvalidOperationException("Two-ray haze blend did not change physically.");
        sheet.gameObject.layer=Layer;cam.targetTexture=null;rt.Release();
        Destroy(rt);Destroy(shot);Destroy(atlas);Destroy(cam.gameObject);
        log.Add("PASS. The image contains the five matching slices, top to bottom. Geometry and optical core counts are independent measurements.");
        return string.Join("\n",log)+"\n";
    }
}

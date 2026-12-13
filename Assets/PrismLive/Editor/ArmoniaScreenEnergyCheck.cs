using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using VRCLightVolumes;

internal static class ArmoniaScreenEnergyCheck
{
    // Photograph the physical stage shader and the installed LV sample shader at exactly the same
    // front-facing point on the venue's two area lights. Only the temporary witness is on layer 26.
    internal static void Check(PrismVenueScreenLight driver,LightVolumeManager manager,StringBuilder report)
    {
        var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
        var cameraObject=new GameObject("Screen spill meter");
        var avatar=new Material(Shader.Find("Light Volume Samples/Light Volume PBR"));
        var stage=new Material(driver.stageReceivers.First(r=>r.name=="Stage deck").sharedMaterial);
        var target=RenderTexture.GetTemporary(64,64,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        var sensor=new Texture2D(64,64,TextureFormat.RGBAHalf,false,true);
        var saved=RenderTexture.active;
        try
        {
            quad.layer=26;cameraObject.layer=26;
            var area=driver.left.transform;
            var mid=(area.position+driver.right.transform.position)*.5f;
            quad.transform.SetPositionAndRotation(mid+area.forward*Mathf.Max(1f,area.lossyScale.y*.75f),area.rotation);
            var cam=cameraObject.AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=.25f;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cam.cullingMask=1<<26;
            cam.transform.SetPositionAndRotation(quad.transform.position-area.forward*.5f,area.rotation);
            cam.nearClipPlane=.02f;cam.farClipPlane=1f;cam.targetTexture=target;cam.allowHDR=true;
            foreach(var sample in new[]{avatar,stage})
            {
                sample.SetColor("_Color",Color.white);sample.SetColor("_EmissionColor",Color.black);
                sample.SetFloat("_Metallic",0);sample.SetFloat("_Glossiness",.15f);
            }
            var witness=quad.GetComponent<MeshRenderer>();
            var scope=new MaterialPropertyBlock();
            float[] floor=new float[3],actor=new float[3];
            int[] gains={0,100,0};
            for(int i=0;i<3;i++)
            {
                var ink=i==0?Color.black:new Color(.84f,.67f,.39f);
                driver._ApplyScreenSpill(ink,ink,gains[i]);
                manager.UpdateVolumes();
                driver.stageReceivers[0].GetPropertyBlock(scope);
                witness.sharedMaterial=stage;witness.SetPropertyBlock(scope);floor[i]=Measure(cam,target,sensor);
                witness.sharedMaterial=avatar;witness.SetPropertyBlock(null);actor[i]=Measure(cam,target,sensor);
            }
            float spill=floor[1]-floor[0],avatarSpill=actor[1]-actor[0];
            report.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "  actual GPU energy / no video, full avatar, zero avatar | stage {0:F5} {1:F5} {2:F5} / LV avatar {3:F5} {4:F5} {5:F5}",
                floor[0],floor[1],floor[2],actor[0],actor[1],actor[2]));
            if(spill<.003f || avatarSpill<.003f || Mathf.Abs(floor[2]-floor[1])>.003f || Mathf.Abs(actor[2]-actor[0])>.003f)
                throw new InvalidDataException("Independent video spill energy failed. "+report);
        }
        finally
        {
            driver._ApplyScreenSpill(Color.black,Color.black,0);manager.UpdateVolumes();
            var cam=cameraObject.GetComponent<Camera>();if(cam)cam.targetTexture=null;
            RenderTexture.active=saved;RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(quad);UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(sensor);UnityEngine.Object.DestroyImmediate(avatar);UnityEngine.Object.DestroyImmediate(stage);
        }
    }

    static float Measure(Camera camera,RenderTexture target,Texture2D sensor)
    {
        camera.Render();RenderTexture.active=target;sensor.ReadPixels(new Rect(0,0,64,64),0,0);sensor.Apply();
        Color c=sensor.GetPixel(32,32);
        return c.r*.2126f+c.g*.7152f+c.b*.0722f;
    }
}

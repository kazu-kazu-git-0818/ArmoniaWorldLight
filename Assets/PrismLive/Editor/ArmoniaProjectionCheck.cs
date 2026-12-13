using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static PrismArenaCheck;

// Shoot through the world material on a real GPU into the same orthographic view at each setting.
public static class ArmoniaProjectionCheck
{
    const int Size=176;
    static Color32[] Shot(Camera view,RenderTexture target,Texture2D read)
    {
        var old=RenderTexture.active;
        try {
            view.Render();RenderTexture.active=target;
            read.ReadPixels(new Rect(0,0,Size,Size),0,0);read.Apply();
            return read.GetPixels32();
        } finally {RenderTexture.active=old;}
    }
    static double Distance(Color32[] a,Color32[] b)
    {
        double d=0;
        for(int i=0;i<a.Length;i++)d+=Math.Abs((int)a[i].r-b[i].r);
        return d/a.Length;
    }
    public static string Run(Material material,string output)
    {
        var plane=GameObject.CreatePrimitive(PrimitiveType.Quad);
        var cameraGO=new GameObject("Isolated optical test camera");
        var target=new RenderTexture(Size,Size,16,RenderTextureFormat.ARGB32);
        var read=new Texture2D(Size,Size,TextureFormat.RGB24,false);
        var atlas=new Texture2D(Size*5,Size,TextureFormat.RGB24,false);
        try {
            var centre=new Vector3(4800,2800,0);
            plane.layer=31;plane.transform.position=centre;
            var renderer=plane.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
            var view=cameraGO.AddComponent<Camera>();view.enabled=false;view.cullingMask=1<<31;
            view.transform.SetPositionAndRotation(centre+Vector3.back,Quaternion.identity);
            view.orthographic=true;view.orthographicSize=.53f;view.aspect=1;view.farClipPlane=3;view.nearClipPlane=.05f;
            view.backgroundColor=Color.black;view.clearFlags=CameraClearFlags.SolidColor;view.allowHDR=false;view.targetTexture=target;
            var block=new MaterialPropertyBlock();block.SetColor("_Ink",new Color(.93f,.67f,.23f));
            block.SetFloat("_Zone",1);block.SetFloat("_Level",.72f);
            Color32[] Image(int wheel,int depth,int radius,int intensity)
            {
                block.SetVector("_Gobo",new Vector4(wheel,depth*.01f,radius*.01f,intensity*.01f));
                renderer.SetPropertyBlock(block);return Shot(view,target,read);
            }
            var samples=new List<Color32[]>();
            double smallest=255;
            for(int i=0;i<5;i++) {
                var frame=Image(i,100,35,55);
                Require(frame.Count(c=>c.r>45)>400,"usable gobo image "+i);
                foreach(var other in samples)smallest=Math.Min(smallest,Distance(frame,other));
                samples.Add(frame);
                atlas.SetPixels32(i*Size,0,Size,Size,frame);
            }
            Require(smallest>5,"distinct projected patterns: "+smallest);
            atlas.Apply();File.WriteAllBytes(Path.Combine(output,"GoboAtlas.png"),atlas.EncodeToPNG());
            var narrow=Image(0,100,6,100);var wide=Image(0,100,95,100);var faint=Image(0,100,95,0);
            Require(Distance(narrow,wide)>3 && Distance(wide,faint)>4,"visible core response");
            var open=Image(4,0,35,55);
            Require(Distance(open,samples[0])<.2,"zero pattern depth restores the open beam");
            return "PASS same projection asset: 5 distinct GPU footprints at full gobo density (minimum pairwise red-channel MAE "+smallest.ToString("F2")+"/255); core width MAE "+Distance(narrow,wide).ToString("F2")+"; intensity MAE "+Distance(wide,faint).ToString("F2")+"; zero gobo density matches open.";
        }
        finally {
            UnityEngine.Object.DestroyImmediate(cameraGO);UnityEngine.Object.DestroyImmediate(plane);
            target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(read);UnityEngine.Object.DestroyImmediate(atlas);
        }
    }
}

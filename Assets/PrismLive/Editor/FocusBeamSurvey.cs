using System;
using System.IO;
using UnityEditor;
using UnityEngine;

internal static class FocusBeamSurvey
{
    // Measure the delivered mesh and material in metres, in a linear render target.
    // At mid-throw the designed diameter is 2.205 m; a pencil beam cannot pass.
    internal static string Run(string output)
    {
        var shaft=new GameObject("Profile at eight metres");
        var view=new GameObject("Transverse photometer");
        var rt=RenderTexture.GetTemporary(600,360,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        var image=new Texture2D(600,360,TextureFormat.RGB24,false,true);
        var old=RenderTexture.active;
        try {
            var origin=new Vector3(4800,2300,0);
            shaft.layer=30;shaft.transform.position=origin;
            shaft.transform.localScale=new Vector3(2.10f,2.10f,8);
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/PrismLive/Art/Arena shaft mesh.asset");
            var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/PrismLive/Art/Arena aerial rays.mat");
            shaft.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=shaft.AddComponent<MeshRenderer>();
            var m=new Material(mat){enableInstancing=false};renderer.sharedMaterial=m;
            var block=new MaterialPropertyBlock();block.SetFloat("_Level",1);block.SetColor("_Ink",Color.white);
            renderer.SetPropertyBlock(block);
            var cam=view.AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=2.75f;
            cam.targetTexture=rt;cam.aspect=600f/360f;cam.backgroundColor=Color.black;cam.clearFlags=CameraClearFlags.SolidColor;
            cam.allowHDR=false;cam.cullingMask=1<<30;cam.nearClipPlane=.03f;cam.farClipPlane=25;
            cam.transform.SetPositionAndRotation(origin+new Vector3(10,0,4),Quaternion.LookRotation(Vector3.left));
            cam.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,600,360),0,0);image.Apply();
            UnityEngine.Object.DestroyImmediate(m);
            File.WriteAllBytes(Path.Combine(output,"Profile-transverse.png"),image.EncodeToPNG());
            var p=image.GetPixels32();float peak=0;
            for(int y=0;y<360;y++)peak=Mathf.Max(peak,p[y*600+300].r);
            int count=0,shoulder=0;
            for(int y=0;y<360;y++){
                if(p[y*600+300].r>=peak*.5f)count++;
                if(p[y*600+300].r>=peak*.10f)shoulder++;
            }
            float half=count*5.5f/360f,tenth=shoulder*5.5f/360f;
            if(peak<12 || half<1.0f || half>2.25f || tenth<=half)throw new IOException("Profile field at four metres: peak "+peak+", FWHM "+half+" m, 10% width "+tenth+" m");
            return "PASS side-on linear render. A 4 m throw through a 28 degree profile measured "+half.ToString("F2")+" m full width at half maximum, "+tenth.ToString("F2")+" m at 10%; centre pixel "+peak+" /255.";
        } finally {
            RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(view);UnityEngine.Object.DestroyImmediate(shaft);
        }
    }
}

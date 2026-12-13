using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// Observe the live rear renderer's material, vertex streams and properties in isolation.
// Its 32 fixture IDs share one draw; filter triangles by the baked patch ID.
public static class FixtureChannelGpuProbe
{
    public static Color Measure(Renderer actual,int slot,string imagePath)
    {
        MaterialPropertyBlock props=new MaterialPropertyBlock();actual.GetPropertyBlock(props);
        Mesh source=actual.GetComponent<MeshFilter>().sharedMesh;
        var attrs=new List<Vector4>();source.GetUVs(1,attrs);
        int[] triangles=source.triangles;
        var indices=new List<int>();
        for(int i=0;i<triangles.Length;i+=3)
        {
            var d=attrs[triangles[i]];
            if(Mathf.RoundToInt(d.z)!=slot || d.w<.5f || d.w>=1.5f)continue;
            indices.Add(triangles[i]);indices.Add(triangles[i+1]);indices.Add(triangles[i+2]);
        }
        if(indices.Count==0)throw new InvalidDataException("No patched rear lens "+slot);
        var mesh=UnityEngine.Object.Instantiate(source);mesh.SetTriangles(indices,0,false);
        var obj=new GameObject("Isolated rear lens");obj.layer=29;
        obj.transform.position=new Vector3(1300,1300,1300);
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=actual.sharedMaterial;renderer.SetPropertyBlock(props);
        Vector3 origin=source.vertices[indices[0]];var d0=attrs[indices[0]];Vector4 plot=props.GetVector("_Plot");
        Vector3 home=new Vector3(d0.x*.36f*plot.x,.018f,.44f*plot.y);
        Vector3 dir=(home-origin).normalized;var camObj=new GameObject("Lens photometer");
        var camera=camObj.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<29;
        camera.nearClipPlane=.02f;camera.farClipPlane=5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
        camera.orthographic=true;camera.orthographicSize=.46f*plot.w;
        camera.transform.position=obj.transform.position+origin+dir*1.2f;camera.transform.LookAt(obj.transform.position+origin);
        const int size=192;var rt=RenderTexture.GetTemporary(size,size,24,RenderTextureFormat.ARGB32);
        var texture=new Texture2D(size,size,TextureFormat.RGB24,false);var previous=RenderTexture.active;
        try
        {
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            texture.ReadPixels(new Rect(0,0,size,size),0,0);texture.Apply();
            if(!string.IsNullOrEmpty(imagePath))File.WriteAllBytes(imagePath,texture.EncodeToPNG());
            long r=0,g=0,b=0;
            foreach(Color32 c in texture.GetPixels32()){r+=c.r;g+=c.g;b+=c.b;}
            return new Color(r/(255f*size*size),g/(255f*size*size),b/(255f*size*size),1);
        }
        finally
        {
            camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(camObj);UnityEngine.Object.DestroyImmediate(obj);UnityEngine.Object.DestroyImmediate(mesh);UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}

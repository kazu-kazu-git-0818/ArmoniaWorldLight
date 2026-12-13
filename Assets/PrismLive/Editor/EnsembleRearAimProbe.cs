using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Exercise the same floorTarget() used by the real head, aerial and landing passes
// on the GPU. Floating-point readback lets the test compare angles independently
// of the proxy target's distance or camera projection.
public static class EnsembleRearAimProbe
{
    public static string Measure(Vector4 plot)
    {
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/PrismLive/Editor/EnsembleRearAimProbe.shader");
        if(!shader || !shader.isSupported)throw new InvalidDataException("GPU rear-angle probe unavailable");
        var m=new Material(shader);var rt=RenderTexture.GetTemporary(2,2,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
        var tex=new Texture2D(2,2,TextureFormat.RGBAFloat,false,true);var active=RenderTexture.active;bool write=GL.sRGBWrite;
        var pg=new Vector4[32];var axes=new Vector4[32];var trims=new Vector4[116];
        try{
            m.SetVector("_Plot",plot);m.SetVectorArray("_FixtureAxes",axes);m.SetVector("_ConductorPose",Vector4.zero);
            Vector3 Axis(float width,float pan,float tilt,bool travel)
            {
                pg[1]=new Vector4(pan,tilt,1,0);m.SetVectorArray("_ProgramFixture",pg);
                trims[18]=new Vector4(0,0,width-1,0);m.SetVectorArray("_EnsembleTrim",trims);
                m.SetVector("_EnsembleProgramCentre",new Vector4(17,8,travel?1:0,0));
                GL.sRGBWrite=false;Graphics.Blit(null,rt,m);RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,2,2),0,0);tex.Apply();
                Color c=tex.GetPixel(0,0);var dir=new Vector3(c.r,c.g,c.b);
                if(Mathf.Abs(dir.magnitude-1)>.002f)throw new InvalidDataException("Invalid rear GPU direction "+dir);
                return dir;
            }
            var neutral=Axis(1,17,8,false);
            var fixedAtZero=Axis(0,17,8,false);var fixedAtDouble=Axis(2,17,8,false);
            float fixedDelta=Vector3.Angle(fixedAtZero,fixedAtDouble);
            var atCentre=Axis(0,41,24,true);float centreError=Vector3.Angle(neutral,atCentre);
            float single=Vector3.Angle(atCentre,Axis(1,41,24,true));
            float doubled=Vector3.Angle(atCentre,Axis(2,41,24,true));
            axes[1]=new Vector4(-14,18,1,1);m.SetVectorArray("_FixtureAxes",axes);
            float manualError=Vector3.Angle(Axis(0,41,24,true),Axis(2,41,24,true));
            string result=FormattableString.Invariant($"GPU rear M19. Fixed PG drift {fixedDelta:F4} deg, centre error {centreError:F4} deg, travel {single:F3} -> {doubled:F3} deg, manual override drift {manualError:F4} deg.");
            if(fixedDelta>.06f || centreError>.06f || single<4 || doubled<1.4f*single || manualError>.06f)throw new InvalidDataException(result);
            return result;
        }finally{GL.sRGBWrite=write;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(m);}
    }
}
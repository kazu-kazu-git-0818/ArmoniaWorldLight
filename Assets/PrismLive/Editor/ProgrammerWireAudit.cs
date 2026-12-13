using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object=UnityEngine.Object;

// Feed pixel frames from the actual native H.264 encoder to the production
// GPU sampler and UdonSharp decoder. The sampler's fragment position is also
// checked with a legacy 104-column render target.
public static class ProgrammerWireAudit
{
    const BindingFlags NonPublic=BindingFlags.NonPublic|BindingFlags.Instance;
    public static void Run()
    {
        string qa=Path.GetFullPath("QA/Programmer/Wire");
        var host=new GameObject("PG1 receiver validation");
        host.SetActive(false);
        var receiver=host.AddComponent<PrismVideoInput>();
        Type type=typeof(PrismVideoInput);
        var pixels=type.GetField("bytes",NonPublic);
        var decode=type.GetMethod("Decode",NonPublic);
        var has=type.GetField("hasProgram",NonPublic);
        var bank=type.GetField("programPacket",NonPublic);
        var image=new Texture2D(640,360,TextureFormat.RGB24,false,true);
        var shader=Shader.Find("PrismLive/PL1 Sample");
        if(!shader || !shader.isSupported)throw new Exception("PL1 GPU shader unavailable");
        var mat=new Material(shader);
        var prev=RenderTexture.active;
        try
        {
            foreach(string id in new[]{"PG1","CD1"})
            {
                byte[] rgb=File.ReadAllBytes(Path.Combine(qa,id+".rgb"));
                byte[] expected=File.ReadAllBytes(Path.Combine(qa,id+".packet"));
                foreach(bool inverted in new[]{false,true})
                {
                    byte[] src=new byte[rgb.Length];
                    for(int y=0;y<360;y++)Buffer.BlockCopy(rgb,y*1920,src,(inverted?y:359-y)*1920,1920);
                    image.LoadRawTextureData(src);image.Apply();
                    foreach(int width in new[]{104,128})
                    {
                        var rt=RenderTexture.GetTemporary(width,1,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                        var sample=new Texture2D(width,1,TextureFormat.RGBA32,false,true);
                        try
                        {
                            Graphics.Blit(image,rt,mat);
                            RenderTexture.active=rt;
                            sample.ReadPixels(new Rect(0,0,width,1),0,0);sample.Apply();
                            Color32[] strip=sample.GetPixels32();
                            pixels.SetValue(receiver,strip);
                            if(!(bool)decode.Invoke(receiver,new object[]{inverted}))throw new Exception(id+" rejected, "+inverted+" "+width);
                            if(!(bool)type.GetField("hasConductor",NonPublic).GetValue(receiver))throw new Exception(id+" lost CD1");
                            if((bool)has.GetValue(receiver)!=(width==128 && id=="PG1"))throw new Exception(id+" false PG1 negotiation");
                            for(int col=0;col<(id=="CD1"?104:width);col++)
                                if((inverted?strip[col].g:strip[col].r)!=expected[col])throw new Exception("GPU byte mismatch "+col);
                            if(id=="PG1" && width==128)
                            {
                                if(!((int[])bank.GetValue(receiver)).SequenceEqual(expected.Skip(104).Select(v=>(int)v)))throw new Exception("PG1 payload mismatch");
                                for(int col=104;col<128;col++)
                                {
                                    var saved=strip[col];
                                    if(inverted)strip[col].g^=1;else strip[col].r^=1;
                                    if((bool)decode.Invoke(receiver,new object[]{inverted}))throw new Exception("GPU accepted damaged PG1 "+col);
                                    strip[col]=saved;
                                }
                            }
                        }
                        finally {RenderTexture.active=prev;Object.DestroyImmediate(sample);RenderTexture.ReleaseTemporary(rt);}
                    }
                }
            }
            File.WriteAllText(Path.Combine(qa,"WireUnity.txt"),"PASS "+Application.unityVersion+" / "+SystemInfo.graphicsDeviceName+
                "\nPG1 and historical CD1 from H.264 passed the production shader and PrismVideoInput in both orientations at both target widths. All encoded columns matched; 48 single-column corruptions rejected.\n");
            Debug.Log("[Programmer] GPU wire verification passed");
        }
        finally {RenderTexture.active=prev;Object.DestroyImmediate(host);Object.DestroyImmediate(image);Object.DestroyImmediate(mat);}
    }
}

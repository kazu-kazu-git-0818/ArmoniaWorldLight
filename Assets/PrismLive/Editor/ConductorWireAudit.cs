using System;
using System.IO;
using System.Collections;
using UnityEngine.Video;
using VRC.Udon;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ConductorWireAudit
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly FieldInfo Bytes = typeof(PrismVideoInput).GetField("bytes",Private);
    static readonly MethodInfo Decode = typeof(PrismVideoInput).GetMethod("Decode",Private);

    public static IEnumerator Live(UdonBehaviour desk,UdonBehaviour receiver)
    {
        string folder=Path.GetFullPath("QA/Conductor");
        int[] expected=File.ReadAllBytes(Path.Combine(folder,"CD1.packet")).Skip(68).Take(32).Select(b=>(int)b).ToArray();
        desk.SendCustomEvent("_InputLocal");
        int[] manual=(int[])((int[])desk.GetProgramVariable("outConductor")).Clone();
        var host=new GameObject("CD1 encoded stream");
        var player=host.AddComponent<VideoPlayer>();
        var rt=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        try
        {
            player.playOnAwake=false;player.isLooping=true;player.source=VideoSource.Url;
            player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=rt;
            player.audioOutputMode=VideoAudioOutputMode.None;
            player.url=Path.Combine(folder,"CD1Return.mp4");
            player.Prepare();
            double deadline=Time.realtimeSinceStartupAsDouble+20;
            while(!player.isPrepared && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(!player.isPrepared)throw new InvalidOperationException("H.264 preparation timeout");
            receiver.SetProgramVariable("testSource",rt);
            desk.SendCustomEvent("_InputVideo");
            player.Play();
            deadline=Time.realtimeSinceStartupAsDouble+16;
            while(Time.realtimeSinceStartupAsDouble<deadline &&
                  (!(bool)desk.GetProgramVariable("videoLive") || !((int[])desk.GetProgramVariable("outConductor")).SequenceEqual(expected)))
                yield return null;
            if(!((int[])desk.GetProgramVariable("outConductor")).SequenceEqual(expected))
                throw new InvalidDataException("Udon video return lost Conductor channels");
            desk.SetProgramVariable("requestConductorChannel",16);desk.SetProgramVariable("requestConductorValue",4);
            desk.SendCustomEvent("_SetConductor");
            if(!((int[])desk.GetProgramVariable("conductor")).SequenceEqual(manual) ||
                !((int[])desk.GetProgramVariable("outConductor")).SequenceEqual(expected))
                throw new InvalidOperationException("Video control authority was not isolated");
            player.Stop();receiver.SetProgramVariable("testSource",null);
            deadline=Time.realtimeSinceStartupAsDouble+6;
            while((bool)desk.GetProgramVariable("videoLive") && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if((bool)desk.GetProgramVariable("videoLive") || !((int[])desk.GetProgramVariable("outConductor")).SequenceEqual(manual))
                throw new InvalidDataException("Signal loss did not restore local Conductor bank");
            File.WriteAllText(Path.Combine(folder,"WireLive.txt"),
                "PASS  Actual H.264 playback through Unity VideoPlayer, VRC GPU readback and Udon desk. All 32 channels matched the Studio packet. Video authority and automatic signal-loss fallback verified.\n");
        }
        finally
        {
            receiver.SetProgramVariable("testSource",null);
            desk.SendCustomEvent("_InputLocal");
            player.Stop();player.targetTexture=null;Object.DestroyImmediate(host);
            rt.Release();Object.DestroyImmediate(rt);
        }
    }

    // Run after Tools/AwWireCheck has recorded the four protocol generations.
    public static void Run()
    {
        string folder = Path.GetFullPath("QA/Conductor");
        var host = new GameObject("Conductor decoder probe");
        host.SetActive(false);
        var receiver = host.AddComponent<PrismVideoInput>();
        var source = new Texture2D(640,360,TextureFormat.RGB24,false,true);
        var output = new RenderTexture(104,1,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        var sample = new Texture2D(104,1,TextureFormat.RGBA32,false,true);
        var shader = Shader.Find("PrismLive/PL1 Sample");
        if (!shader || !shader.isSupported) throw new Exception("PL sampler shader unavailable");
        var material = new Material(shader);
        var previous = RenderTexture.active;
        try
        {
            foreach (string profile in new[]{"CD1","AW2","AW1","PL5"})
            {
                byte[] raw = File.ReadAllBytes(Path.Combine(folder,profile+".rgb"));
                byte[] expected = File.ReadAllBytes(Path.Combine(folder,profile+".packet"));
                for (int top=0;top<2;top++)
                {
                    var image = new byte[raw.Length];
                    for (int y=0;y<360;y++)
                        Buffer.BlockCopy(raw,y*1920,image,(top==0 ? 359-y : y)*1920,1920);
                    source.LoadRawTextureData(image);
                    source.Apply(false);
                    Graphics.Blit(source,output,material);
                    RenderTexture.active=output;
                    sample.ReadPixels(new Rect(0,0,104,1),0,0);
                    sample.Apply(false);
                    var strip = sample.GetPixels32();
                    Bytes.SetValue(receiver,strip);
                    bool forward = (bool)Decode.Invoke(receiver,new object[]{false});
                    bool reverse = !forward && (bool)Decode.Invoke(receiver,new object[]{true});
                    if ((!forward && !reverse) || (top==0)!=forward)
                        throw new Exception(profile+" GPU orientation "+top);
                    bool cd=(bool)typeof(PrismVideoInput).GetField("hasConductor",Private).GetValue(receiver);
                    if (cd!=(profile=="CD1")) throw new Exception(profile+" negotiated wrong protocol");
                    if (cd)
                    {
                        int[] bank=(int[])typeof(PrismVideoInput).GetField("conductorPacket",Private).GetValue(receiver);
                        if (!bank.SequenceEqual(expected.Skip(64).Select(n=>(int)n))) throw new Exception("CD1 body mismatch");
                        for (int at=64;at<104;at++)
                        {
                            Color32 old=strip[at];
                            if(forward) strip[at].r^=1; else strip[at].g^=1;
                            if((bool)Decode.Invoke(receiver,new object[]{reverse})) throw new Exception("Corrupt CD1 accepted at "+at);
                            strip[at]=old;
                        }
                    }
                }
            }
            File.WriteAllText(Path.Combine(folder,"WireUnity.txt"),"PASS "+Application.unityVersion+" / "+SystemInfo.graphicsDeviceName+
                "\nStudio H.264 RGB samples passed through the production GPU shader and Unity receiver for CD1, AW2, AW1, PL5, top and bottom orientations. Matched all 40 CD1 bytes and rejected 80 single-byte mutations.\n");
        }
        finally
        {
            RenderTexture.active=previous;
            Object.DestroyImmediate(host); Object.DestroyImmediate(material);
            Object.DestroyImmediate(source);Object.DestroyImmediate(sample);output.Release();Object.DestroyImmediate(output);
        }
    }
}

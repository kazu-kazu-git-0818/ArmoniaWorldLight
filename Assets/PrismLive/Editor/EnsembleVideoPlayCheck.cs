using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;
using VRC.Udon;
using Object=UnityEngine.Object;

public static class EnsembleVideoPlayCheck
{
    static readonly string Qa=Path.GetFullPath("QA/EnsembleCue/Wire");
    static bool Live(UdonBehaviour desk)=>(bool)desk.GetProgramVariable("videoLive");
    static int[] OnAir(UdonBehaviour desk)=>(int[])desk.GetProgramVariable("outProgram");
    static IEnumerator Until(Func<bool> condition,double seconds,string name)
    {
        double end=Time.realtimeSinceStartupAsDouble+seconds;
        while(!condition() && Time.realtimeSinceStartupAsDouble<end)yield return null;
        if(!condition())throw new InvalidDataException("Programmer video return: "+name);
    }
    public static IEnumerator Exercise(Camera camera,UdonBehaviour desk)
    {
        var link=PrismArenaCheck.Find("PrismVideoInput");
        desk.SendCustomEvent("_InputLocal");
        var host=new GameObject("PG1 actual H.264 playback");
        var player=host.AddComponent<VideoPlayer>();
        var rt=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        try
        {
            player.playOnAwake=false;player.isLooping=true;player.source=VideoSource.Url;
            player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=rt;
            player.audioOutputMode=VideoAudioOutputMode.None;
            int valid=(int)link.GetProgramVariable("acceptedFrames");
            foreach(string name in new[]{"EN1","FR1","CP1","PG1","CD1","EN1"})
            {
                bool extended=name!="CD1";
                var raw=File.ReadAllBytes(Path.Combine(Qa,name+".packet"));
                byte[] expectedEnsemble=name=="EN1"?Enumerable.Range(0,443).Select(i=>raw[i<246?412+i:414+i]).ToArray():new byte[443];
                byte[] expectedRows=(name=="EN1" || name=="FR1")?raw.Skip(153).Take(238).ToArray():new byte[238];
                int[] expectedPatch=(name=="EN1" || name=="FR1" || name=="CP1")?raw.Skip(132).Take(7).Select(v=>(int)v).ToArray():ProgrammerChannels.PatchDefaults();
                int[] expected=extended ? File.ReadAllBytes(Path.Combine(Qa,name+".packet")).Skip(108).Take(16).Select(v=>(int)v).ToArray() : ProgrammerChannels.Defaults();
                player.url=Path.Combine(Qa,name+".mp4");
                player.Prepare();
                var ready=Until(()=>player.isPrepared,20,name+" preparation");
                while(ready.MoveNext())yield return null;
                // Delay connecting the GPU texture until a fresh decoded frame exists.
                player.Play();
                var drawn=Until(()=>player.frame>=1,12,name+" first decoded frame");
                while(drawn.MoveNext())yield return null;
                link.SetProgramVariable("testSource",rt);
                desk.SendCustomEvent("_InputVideo");
                var show=Until(()=>Live(desk) && ((byte[])desk.GetProgramVariable("outEnsembleRows")).SequenceEqual(expectedEnsemble) && ((byte[])desk.GetProgramVariable("outFixtureRows")).SequenceEqual(expectedRows) && OnAir(desk).SequenceEqual(expected) && ((int[])desk.GetProgramVariable("outPatch")).SequenceEqual(expectedPatch) &&
                    (int)link.GetProgramVariable("acceptedFrames")>=valid+3,14,name+" exact 16 on-air values");
                while(show.MoveNext())yield return null;
                valid=(int)link.GetProgramVariable("acceptedFrames");
                // Stop supplying frames. Client-side loss must keep the last complete look and clock.
                link.SetProgramVariable("testSource",null);
                player.Stop();
                var held=Until(()=>!Live(desk),6,name+" idle timeout");
                while(held.MoveNext())yield return null;
                if(!((byte[])desk.GetProgramVariable("outEnsembleRows")).SequenceEqual(expectedEnsemble) || !((byte[])desk.GetProgramVariable("outFixtureRows")).SequenceEqual(expectedRows) || !(bool)desk.GetProgramVariable("videoHold") || !OnAir(desk).SequenceEqual(expected) || !((int[])desk.GetProgramVariable("outPatch")).SequenceEqual(expectedPatch))
                    throw new InvalidDataException(name+" settings lost during signal drop");
            }
            var last=(int[])OnAir(desk).Clone();
            var lastEnsemble=(byte[])((byte[])desk.GetProgramVariable("outEnsembleRows")).Clone();
            var lastRows=(byte[])((byte[])desk.GetProgramVariable("outFixtureRows")).Clone();
            var lastPatch=(int[])((int[])desk.GetProgramVariable("outPatch")).Clone();
            desk.SendCustomEvent("_InputLocal");yield return null;
            if(!lastEnsemble.SequenceEqual((byte[])desk.GetProgramVariable("ensembleRows")) || !lastRows.SequenceEqual((byte[])desk.GetProgramVariable("fixtureRows")) || !lastPatch.SequenceEqual((int[])desk.GetProgramVariable("patch")) || !last.SequenceEqual((int[])desk.GetProgramVariable("program")) || !last.SequenceEqual(OnAir(desk)))
                throw new InvalidDataException("video-to-manual recall changed the motion");
            File.WriteAllText(Path.Combine(Qa,"WireClientSim.txt"),"PASS actual H.264 VideoPlayer, production sampler, VRCAsyncGPUReadback and Udon runtime: EN1 -> FR1 -> CP1 -> PG1 -> CD1 -> EN1. All 443 new wash/bar/laser/group bytes, 238 mover row bytes, group motion and patch matched at every transition. Signal loss held previous rows; local takeover kept the final fixture attributes.\n");
        }
        finally
        {
            link.SetProgramVariable("testSource",null);desk.SendCustomEvent("_InputLocal");
            player.Stop();player.targetTexture=null;Object.DestroyImmediate(host);
            rt.Release();Object.DestroyImmediate(rt);
        }
    }
}

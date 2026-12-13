using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Udon;
using UnityEngine.Video;
using static PrismArenaCheck;

public static class PrismInfluenceCheck
{
    public static void Run(){PrismPlayCheck.Run();}

    [Serializable] class Snapshot { public int[] influence; public Raw settings; }
    [Serializable] class Raw { public int orbitDepth,maximumWidth,membrane,bloom; }

    public static IEnumerator Exercise(Camera camera,string folder,UdonBehaviour desk,UdonBehaviour rig)
    {
        string results=Path.Combine(folder,"Atelier");Directory.CreateDirectory(results);
        var op=new Op(desk,camera);
        op.Click("_InputLocal");op.Click("_LookChorus");op.Click("_InfluenceTab");
        op=new Op(desk,camera);
        string[] names={"Motion","Aperture","Membrane","Halo"};
        var sheet=Val<MeshRenderer[]>(rig,"fanSheets")[0];
        var rear=Find("PrismRearRig");Require(rear,"full venue must contain its rear truss");
        var optics=Val<Renderer>(rear,"optics");
        var axes=Val<Transform[]>(rig,"laserPivots");
        var block=new MaterialPropertyBlock();
        var pause=Wait(.75f);while(pause.MoveNext())yield return null;
        int master=Val<int>(desk,"outLevel"), zoom=Val<int>(desk,"outWidth");
        var initial=axes.Select(a=>a.rotation).ToArray();
        foreach(string channel in names)for(int i=0;i<5;i++)op.Click("_"+channel+"TrimLess");
        int[] raw={Val<int>(desk,"rawDepth"),Val<int>(desk,"rawMax"),Val<int>(desk,"rawFill"),Val<int>(desk,"rawBloom")};
        int minimum=Val<int>(desk,"outMin");
        int[] expected={(raw[0]+1)/2,minimum+(raw[1]-minimum+1)/2,(raw[2]+1)/2,(((raw[3]+1)/2+2)/5)*5};
        var effective=new[]{"outDepth","outMax","outFill","outBloom"}.Select(n=>Val<int>(desk,n)).ToArray();
        Require(effective.SequenceEqual(expected),"half-response outputs "+string.Join("/",effective));
        op.Click("_InfluenceStep");op.Click("_MembraneTrimLess");
        Require(Val<int>(desk,"membraneInfluence")==49,"one-percent touch increment");
        op.Click("_MembraneTrimMore");
        pause=Wait(.6f);while(pause.MoveNext())yield return null;
        sheet.GetPropertyBlock(block);Require(Mathf.Abs(block.GetFloat("_Fill")-expected[2]*.01f)<.012f,"laser renderer did not change");
        optics.GetPropertyBlock(block);Require(Mathf.Abs(block.GetFloat("_Bloom")-expected[3]*.01f)<.012f,"rear truss bloom did not change");
        float orbital=block.GetFloat("_SectionThrow");Require(orbital>0,"rear orbit is idle in chorus");
        Require(master==Val<int>(desk,"outLevel") && zoom==Val<int>(desk,"outWidth") && axes.Select((a,i)=>Quaternion.Angle(a.rotation,initial[i])).Max()<.06f,
            "master, beam zoom or laser axis changed");
        PrismLive.Rehearsal.Editor.PrismSaveVenueLook.Capture(desk.transform.root.gameObject);
        var saved=JsonUtility.FromJson<Snapshot>(SessionState.GetString("Prism.StageLook.Memory.v1",""));
        Require(saved!=null && saved.influence.SequenceEqual(new[]{50,50,50,50}) &&
            new[]{saved.settings.orbitDepth,saved.settings.maximumWidth,saved.settings.membrane,saved.settings.bloom}.SequenceEqual(raw),"prefab capture compounded trims");
        op.Click("_InfluenceStep");
        foreach(string channel in names)for(int i=0;i<5;i++)op.Click("_"+channel+"TrimLess");
        pause=Wait(.5f);while(pause.MoveNext())yield return null;
        optics.GetPropertyBlock(block);Require(block.GetFloat("_SectionThrow")==0f && block.GetFloat("_Bloom")==0f,"rear fixture did not settle at zero");
        Require(Val<int>(desk,"outMax")==minimum && Val<int>(desk,"outFill")==0,"zero does not hold planar laser at minimum");
        op.Click("_InfluenceReset");op.Click("_CastTab");op.Click("_RibbonTab");
        Require(Val<int>(desk,"outDepth")==raw[0] && Val<int>(desk,"outMax")==raw[1] &&
            Val<int>(desk,"outBloom")==raw[3] && Val<int>(desk,"outFill")==raw[2],"reset failed to restore cue");
        // Editor rehearsal writes an absolute percent into the same synchronized desk variables.
        for(int i=0;i<4;i++)Absolute(desk,i,71-i*7);
        Absolute(desk,9,0);Absolute(desk,1,101);
        var local=new[]{"outDepth","outMax","outFill","outBloom"}.Select(n=>Val<int>(desk,n)).ToArray();
        Require(Val<int>(desk,"motionInfluence")==71 && Val<int>(desk,"apertureInfluence")==64,"invalid or direct setter");
        var wire=ReturnFromVideo(camera,results,desk);
        while(wire.MoveNext())yield return wire.Current;
        op.Click("_InputLocal");
        Require(new[]{"outDepth","outMax","outFill","outBloom"}.Select(n=>Val<int>(desk,n)).SequenceEqual(local),"stored fallback changed after streaming");
        File.WriteAllText(Path.Combine(results,"InfluenceWorld.txt"),
            "PASS. Saved world, ClientSim, FOH raycasts on all four response controls, fine/coarse steps, reset and both sibling tabs.\n"+
            "Depth/maximum aperture/membrane/halo, raw "+string.Join("/",raw)+", at 50% "+string.Join("/",effective)+".\n"+
            "Shader response: rear truss orbital travel "+orbital.ToString("F3")+" -> 0, halo "+expected[3]+"% -> 0, laser membrane "+expected[2]+"% -> 0. Master "+master+"%, zoom "+zoom+"%, fixed axes.\n"+
            "Captured Unity prefab snapshot retains the four raw values and 50/50/50/50 trims.\n"+
            "Production GPU receiver decoded Studio H.264; 34/32/4/15; local fallback restored "+string.Join("/",local)+". External operator held control during direct-set attempt.");
    }

    static void Absolute(UdonBehaviour desk,int channel,int percent)
    {
        desk.SetProgramVariable("requestInfluenceChannel",channel);desk.SetProgramVariable("requestInfluencePercent",percent);
        desk.SendCustomEvent("_SetInfluence");
    }

    static IEnumerator ReturnFromVideo(Camera camera,string folder,UdonBehaviour desk)
    {
        var receiver=Find("PrismVideoInput");
        new Op(desk,camera).Click("_InputVideo");
        var host=new GameObject("Lighting mix H264 return");
        var player=host.AddComponent<VideoPlayer>();
        var rt=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        try
        {
            var path=Path.Combine(folder,"InfluenceReturn.mp4");
            Require(File.Exists(path),"production H.264 trim return sample is missing; run Tools/InfluenceCheck");
            player.playOnAwake=false;player.isLooping=true;player.source=VideoSource.Url;player.url=path;
            player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=rt;player.audioOutputMode=VideoAudioOutputMode.None;
            player.Prepare();double end=Time.realtimeSinceStartupAsDouble+20;
            while(!player.isPrepared && Time.realtimeSinceStartupAsDouble<end)yield return null;
            Require(player.isPrepared,"prepare H264 trim return");
            receiver.SetProgramVariable("testSource",rt);player.Play();
            int[] wanted={34,32,4,15};string[] fields={"outDepth","outMax","outFill","outBloom"};
            end=Time.realtimeSinceStartupAsDouble+14;
            while(Time.realtimeSinceStartupAsDouble<end && !(Val<bool>(desk,"videoLive") && fields.Select(n=>Val<int>(desk,n)).SequenceEqual(wanted)))yield return null;
            Require(Val<bool>(desk,"videoLive") && fields.Select(n=>Val<int>(desk,n)).SequenceEqual(wanted),"decoded pre-mixed values were attenuated again");
            Absolute(desk,0,0);
            Require(Val<int>(desk,"motionInfluence")==71 && Val<int>(desk,"outDepth")==34,"local slider stole live video");
            PrismLive.Rehearsal.Editor.PrismSaveVenueLook.Capture(desk.transform.root.gameObject);
            var captured=JsonUtility.FromJson<Snapshot>(SessionState.GetString("Prism.StageLook.Memory.v1",""));
            Require(captured.influence.All(x=>x==100) && captured.settings.orbitDepth==34,"external snapshots must preserve already-mixed output");
        }
        finally
        {
            receiver.SetProgramVariable("testSource",null);player.Stop();player.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(host);rt.Release();UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}

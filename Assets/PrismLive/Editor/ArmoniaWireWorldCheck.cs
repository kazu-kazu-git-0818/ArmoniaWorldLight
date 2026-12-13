using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using VRC.Udon;
using static PrismArenaCheck;

public static class ArmoniaWireWorldCheck
{
    public static void Run(){PrismPlayCheck.Run();}

    static readonly int[] StreamMix={37,64,23,48,82,51,7,2,73,20,16,28,8,4,57,3,68,4,58,42,81,33};
    static readonly int[] OldMix={100,100,100,100,100,100,0,0,60,8,8,12,4,0,0,0,100,0,70,35,55,100};

    public static IEnumerator Exercise(Camera camera,string qa,UdonBehaviour desk,UdonBehaviour rig)
    {
        var optics=ArmoniaMixerCheck.Exercise(camera,qa,desk,rig);
        while(optics.MoveNext())yield return optics.Current;
        var folder=Path.Combine(qa,"Armonia");
        Directory.CreateDirectory(folder);
        var avatar=ArmoniaAvatarPhotoCheck.Run(camera,folder,desk);
        while(avatar.MoveNext())yield return avatar.Current;
        var notes=new List<string>();
        var board=new Op(desk,camera);
        board.Click("_InputLocal");
        board.Click("_LookChorus");
        board.Click("_MixTab");
        yield return null;
        yield return null;
        SetValue(desk,0,100);
        new Op(desk,camera).Click("_MixLevel0Less");
        int[] local=(int[])Val<int[]>(desk,"mixSettings").Clone();
        Require(local[0]==90 && Val<int[]>(desk,"outMix").SequenceEqual(local),"physical local dimmer");
        var surface=Val<GameObject>(desk,"mixSurface");
        Require(surface && surface.activeInHierarchy,"installed mixer visible");
        var rect=(RectTransform)surface.GetComponentInParent<Canvas>().transform;
        var corners=new Vector3[4];rect.GetWorldCorners(corners);
        float distance=Mathf.Max(Vector3.Distance(corners[0],corners[1]),Vector3.Distance(corners[1],corners[2])/(16f/9f))*.54f/Mathf.Tan(20*Mathf.Deg2Rad);
        var center=rect.TransformPoint(rect.rect.center);
        PrismPlayCheck.Capture("Armonia/WorldMixer",center-rect.forward*distance,center,40,rect.up);
        new Op(desk,camera).Click("_InputVideo");
        var receiver=Find("PrismVideoInput");
        Require(receiver && receiver.HasDoneStart,"active iwaSync GPU receiver");
        var host=new GameObject("Armonia video return QA");
        var player=host.AddComponent<VideoPlayer>();
        var rt=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        try
        {
            player.playOnAwake=false;player.isLooping=true;player.source=VideoSource.Url;
            player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=rt;player.audioOutputMode=VideoAudioOutputMode.None;
            var effect=Receive(player,receiver,desk,rt,Path.Combine(folder,"MixerReturn.mp4"),StreamMix);
            while(effect.MoveNext())yield return effect.Current;
            var pause=Wait(1.5f);while(pause.MoveNext())yield return null;
            var sheet=Val<MeshRenderer[]>(rig,"fanSheets")[0];
            var block=new MaterialPropertyBlock();sheet.GetPropertyBlock(block);
            float aperture=block.GetVector("_HalfSpan").magnitude;
            float maximumDrift=0;
            Quaternion start=Val<Transform[]>(rig,"laserPivots")[0].rotation;
            float end=Time.realtimeSinceStartup+1.3f;
            while(Time.realtimeSinceStartup<end)
            {
                sheet.GetPropertyBlock(block);
                maximumDrift=Mathf.Max(maximumDrift,Mathf.Abs(aperture-block.GetVector("_HalfSpan").magnitude));
                yield return null;
            }
            Require(block.GetFloat("_GrainKind")==4 && Mathf.Abs(block.GetFloat("_GrainDepth")-.57f)<.001f,"turbulence not received by laser shader");
            float angle=Quaternion.Angle(start,Val<Transform[]>(rig,"laserPivots")[0].rotation);
            Require(aperture>0 && maximumDrift<.001f && angle<.05f,"held laser width "+aperture+" drift "+maximumDrift+" axis drift "+angle);
            SetValue(desk,0,1);
            Require(Val<int[]>(desk,"mixSettings").SequenceEqual(local) && Val<int[]>(desk,"outMix").SequenceEqual(StreamMix),"remote authority lost");
            notes.Add("H.264 through Unity VideoPlayer, GPU sampler and Udon returned all 22 AW2 mixer channels: "+String.Join("/",StreamMix));
            notes.Add("Actual fan shader: held aperture "+aperture.ToString("F4")+"; maximum drift "+maximumDrift.ToString("F5")+", noise kind 4, mix 0.57. A local setter during video control left stored and on-air levels intact.");
            var pool=Val<MeshRenderer[]>(Find("PrismArenaRig"),"footprints").FirstOrDefault(p=>{
                if(!p.enabled)return false;
                p.GetPropertyBlock(block);
                return (block.GetVector("_Gobo")-new Vector4(4,.58f,.42f,.81f)).sqrMagnitude<.000001f;
            });
            Require(pool,"AW2 petals, depth and core controls did not reach a visible floor shader");
            var fill=Val<Light>(desk,"avatarFill");
            var source=Val<Light[]>(desk,"avatarSources");
            var copies=Val<Light[]>(desk,"avatarCopies");
            Require(fill && fill.enabled && Mathf.Abs(fill.intensity-Val<int>(desk,"outLevel")*.01f*.62f*.33f)<.002f,"AW2 avatar fill did not follow 33%");
            Require(source!=null && copies!=null && source.Length>0 && copies.Length==source.Length,"missing avatar light bindings");
            int activePairs=0;
            for(int i=0;i<source.Length;i++)if(source[i].isActiveAndEnabled && source[i].intensity>.001f)
            {
                Require(copies[i].isActiveAndEnabled && Mathf.Abs(copies[i].intensity-.33f*source[i].intensity)<.005f,
                    "AW2 avatar received level did not follow key "+source[i].name);
                activePairs++;
            }
            Require(activePairs>0,"streamed look has no active paired avatar source");
            notes.Add("The live projected floor material received petals / depth 58% / core radius 42% / power 81%; avatar fill and "+activePairs+" independent key copies used a measured 33% receive level.");

            player.Pause();
            var sweep=ChangeSingleChannel(receiver,desk,sheet);
            while(sweep.MoveNext())yield return sweep.Current;
            notes.Add("A GPU test frame changed only noise depth from 57% to 19%, retaining all base cue fields. The world refreshed its fan material to 0.19.");
            player.Stop();receiver.SetProgramVariable("testSource",null);
            var lost=WaitForFallback(desk,local);while(lost.MoveNext())yield return null;
            int[] first=StreamMix.Take(17).Concat(OldMix.Skip(17)).ToArray();
            var firstRun=Receive(player,receiver,desk,rt,Path.Combine(folder,"AW1Return.mp4"),first);
            while(firstRun.MoveNext())yield return firstRun.Current;
            notes.Add("The archived AW1 H.264 returned all 17 original controls plus five default optics values.");
            player.Stop();receiver.SetProgramVariable("testSource",null);
            lost=WaitForFallback(desk,local);while(lost.MoveNext())yield return null;
            var old=Receive(player,receiver,desk,rt,Path.Combine(qa,"Atelier","InfluenceReturn.mp4"),OldMix);
            while(old.MoveNext())yield return old.Current;
            notes.Add("Genuine archived PL5 recording returned the 22 neutral legacy channels; aperture mode 0.");
            new Op(desk,camera).Click("_InputLocal");
            Require(Val<int[]>(desk,"outMix").SequenceEqual(local),"manual override did not restore");
            notes.Add("Signal timeout restored the original local mixer. A second manual takeover during live legacy video restored the same snapshot.");
            File.WriteAllText(Path.Combine(folder,"MixerWorld.txt"),"PASS  ExpoHall on Windows / Unity 2022.3.22f1 / SDK 3.10.4 / ClientSim / "+SystemInfo.graphicsDeviceName+"\n"+String.Join("\n",notes)+"\n");
        }
        finally
        {
            receiver.SetProgramVariable("testSource",null);player.Stop();player.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(host);rt.Release();UnityEngine.Object.DestroyImmediate(rt);
        }
    }
    static void SetValue(UdonBehaviour desk,int slot,int value)
    {
        desk.SetProgramVariable("requestMixChannel",slot);desk.SetProgramVariable("requestMixValue",value);
        desk.SendCustomEvent("_SetMix");
    }
    static IEnumerator Receive(VideoPlayer player,UdonBehaviour receiver,UdonBehaviour desk,RenderTexture rt,string path,int[] expected)
    {
        Require(File.Exists(path),"missing H.264 return fixture "+path);
        player.url=path;player.Prepare();
        double limit=Time.realtimeSinceStartupAsDouble+25;
        while(!player.isPrepared && Time.realtimeSinceStartupAsDouble<limit)yield return null;
        Require(player.isPrepared,"H.264 preparation "+path);
        receiver.SetProgramVariable("testSource",rt);player.Play();
        limit=Time.realtimeSinceStartupAsDouble+18;
        while(Time.realtimeSinceStartupAsDouble<limit && !(Val<bool>(desk,"videoLive") &&
            Val<int[]>(desk,"outMix").SequenceEqual(expected)))yield return null;
        Require(Val<bool>(desk,"videoLive") && Val<int[]>(desk,"outMix").SequenceEqual(expected),"received "+String.Join("/",Val<int[]>(desk,"outMix"))+" from "+path);
    }
    static IEnumerator WaitForFallback(UdonBehaviour desk,int[] expected)
    {
        double limit=Time.realtimeSinceStartupAsDouble+6;
        while(Val<bool>(desk,"videoLive") && Time.realtimeSinceStartupAsDouble<limit)yield return null;
        Require(!Val<bool>(desk,"videoLive") && Val<int[]>(desk,"outMix").SequenceEqual(expected),"signal loss failed to release all channels");
    }

    static byte Checksum(byte[] src,int start,int end)
    {
        int crc=0;
        for(int i=start;i<end;i++)
        {
            crc^=src[i];
            for(int bit=0;bit<8;bit++)crc=((crc<<1)^((crc&128)!=0?7:0))&255;
        }
        return (byte)crc;
    }
    static IEnumerator ChangeSingleChannel(UdonBehaviour receiver,UdonBehaviour desk,MeshRenderer sheet)
    {
        var frame=new byte[64];
        var current=Val<int[]>(desk,"videoPacket");
        for(int i=0;i<32;i++)frame[i]=(byte)current[i];
        frame[5]=(byte)((Val<int>(receiver,"lastSequence")+1)&255);
        frame[31]=Checksum(frame,0,31);
        frame[32]=65;frame[33]=87;frame[34]=2;frame[35]=frame[5];
        for(int i=0;i<StreamMix.Length;i++)frame[36+i]=(byte)StreamMix[i];
        frame[50]=19;frame[60]=190;frame[61]=168;frame[62]=frame[31];frame[63]=Checksum(frame,32,63);
        var texture=new Texture2D(256,144,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        try
        {
            var pixels=new Color32[256*144];
            for(int row=0;row<8;row++)for(int col=0;col<64;col++)
            {
                int bit=(frame[col]>>(7-row))&1;
                if(col>=2)bit^=(col*17+row*11+(col>>1)+(row>>1))&1;
                Color32 ink=bit==0?new Color32(20,25,40,255):new Color32(190,230,212,255);
                for(int y=0;y<2;y++)for(int x=0;x<2;x++)pixels[(143-2*row-y)*256+2*col+x]=ink;
            }
            texture.SetPixels32(pixels);texture.Apply(false);
            receiver.SetProgramVariable("testSource",texture);
            var material=new MaterialPropertyBlock();
            double limit=Time.realtimeSinceStartupAsDouble+2;
            do
            {
                sheet.GetPropertyBlock(material);
                if(Val<int[]>(desk,"outMix")[14]==19 && Mathf.Abs(material.GetFloat("_GrainDepth")-.19f)<.001f)yield break;
                yield return null;
            } while(Time.realtimeSinceStartupAsDouble<limit);
            throw new InvalidOperationException("A valid change in only the mixer bank was lost");
        }
        finally
        {
            receiver.SetProgramVariable("testSource",null);
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}

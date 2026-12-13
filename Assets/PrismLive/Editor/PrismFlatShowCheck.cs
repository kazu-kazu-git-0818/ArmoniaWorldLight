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

public static class PrismFlatShowCheck
{
    public static void Run() { PrismPlayCheck.Run(); }

    static readonly Vector3 Front = new Vector3(0,2.30f,-6.30f);
    static readonly Vector3 Side = new Vector3(5.55f,2.6f,-5.6f);
    static readonly Vector3 Balcony = new Vector3(2.3f,5.0f,-4.25f);
    static readonly Vector3 Mark = new Vector3(0,2.25f,4.1f);
    static readonly MaterialPropertyBlock Ink = new MaterialPropertyBlock();

    static void Press(Camera camera,UdonBehaviour desk,string key)
    {
        // Tabs change the set of active raycast targets.
        new Op(desk,camera).Click(key);
    }

    internal static IEnumerator Exercise(Camera cam,string qa,UdonBehaviour desk,UdonBehaviour rig)
    {
        var report=new List<string>();
        var arena=Find("PrismArenaRig");
        var effects=Find("PrismStageEffects");
        var input=Find("PrismVideoInput");
        var sheets=Val<MeshRenderer[]>(rig,"fanSheets");
        var spots=Val<MeshRenderer[]>(rig,"laserContact");
        var bars=Val<MeshRenderer>(effects,"pixelBars");
        var heads=Val<MeshRenderer[]>(arena,"hardware");
        var aims=Val<Transform[]>(rig,"laserPivots");
        Require(bars && bars.sharedMaterial.shader.isSupported && sheets.All(s=>s.sharedMaterial.shader.isSupported),"bar and planar optics renderers");
        System.Action<string> click = k=>Press(cam,desk,k);
        click("_InputLocal");click("_Cue4");click("_ArenaDensity3");click("_Target0");click("_Palette2");
        click("_RibbonTab");yield return null;yield return null;click("_Color2");click("_Bar0");click("_Bloom3");click("_TwinVeil");
        var wait=Wait(1f);while(wait.MoveNext())yield return null;
        var values=(float[])Val<float[]>(arena,"gains").Clone();
        var before=aims.Select(a=>a.rotation).ToArray();
        int samples=0;
        float spreadMin=float.MaxValue,spreadMax=0,brightnessError=0,roll=0;
        double end=Time.realtimeSinceStartupAsDouble+4;
        while(Time.realtimeSinceStartupAsDouble<end)
        {
            var gains=Val<float[]>(arena,"gains");
            for (int i=0;i<24;i++) brightnessError=Mathf.Max(brightnessError,Mathf.Abs(gains[i]-values[i]));
            for(int i=0;i<2;i++)
            {
                sheets[i].GetPropertyBlock(Ink);
                float length=Ink.GetFloat("_Reach");
                Vector3 span=Ink.GetVector("_HalfSpan");
                Vector3 across=aims[i].TransformDirection(span);
                Require(length>1 && span.magnitude>.001f && Mathf.Abs(across.y)<.001f && Mathf.Abs(across.z)<.001f,
                        "a flat horizontal contact row");
                Require(sheets[i].enabled && (int)Ink.GetFloat("_Ribs")==2 && Ink.GetFloat("_Fill")>.60f,"two-core veil");
                roll=Mathf.Max(roll,Quaternion.Angle(aims[i].rotation,before[i]));
                spreadMin=Mathf.Min(spreadMin,span.magnitude);spreadMax=Mathf.Max(spreadMax,span.magnitude);
            }
            samples++;yield return null;
        }
        Require(samples>15 && brightnessError<.0001f && roll<.05f && spreadMax-spreadMin>.09f,"steady level, stationary axes and moving aperture");
        report.Add($"Two-core mist, fixed floor target, {samples} editor samples. Max 24-head dimmer drift {brightnessError:F6}; fixed scanner axis drift {roll:F4} degrees. Measured half-span {spreadMin:F3} to {spreadMax:F3} m.");
        PrismPlayCheck.Capture("ribbon-two-core",Side,Mark,56,width:1440);
        for(int mode=1;mode<5;mode++)
        {
            click("_Laser"+mode);
            var settle=Wait(.36f);while(settle.MoveNext())yield return null;
            sheets[0].GetPropertyBlock(Ink);
            Require(Mathf.RoundToInt(Ink.GetFloat("_Ribs"))==(1<<mode),"laser count "+mode);
        }
        for(int scheme=1;scheme<=3;scheme++)
        {
            click("_Color"+scheme);
            wait=Wait(.36f);while(wait.MoveNext())yield return null;
            var gels=new HashSet<Color32>();
            foreach(var lamp in heads) {lamp.GetPropertyBlock(Ink);gels.Add(Ink.GetColor("_Ink"));}
            int expected=scheme==1?1:scheme==2?3:24;
            Require(gels.Count==expected,"distinct emitted head colours "+scheme+" = "+gels.Count);
            bars.GetPropertyBlock(Ink);Require((int)Ink.GetFloat("_Scheme")==scheme,"bar palette wire");
            report.Add($"32-head rig selected palette {scheme}: {gels.Count} different RGB values on the 24 auxiliary heads.");
        }
        click("_Target3");
        wait=Wait(.9f);while(wait.MoveNext())yield return null;
        for(int i=0;i<2;i++)Require(Mathf.Abs(aims[i].forward.y)<.06f,"sideways optical axis");
        PrismPlayCheck.Capture("ribbon-wings",Balcony,Mark,65,width:1440);
        click("_FlashOnce");
        wait=Wait(.07f);while(wait.MoveNext())yield return null;
        bars.GetPropertyBlock(Ink);Require(Ink.GetFloat("_Flash")>.4f,"one-shot at LED output");
        wait=Wait(.7f);while(wait.MoveNext())yield return null;
        bars.GetPropertyBlock(Ink);Require(Ink.GetFloat("_Flash")<.01f,"flash releases");
        for(int mode=0;mode<4;mode++)
        {
            click("_Bar"+mode);yield return null;yield return null;
            bars.GetPropertyBlock(Ink);Require(Mathf.RoundToInt(Ink.GetFloat("_Mode"))==mode,"bar mode "+mode);
        }
        click("_Bloom0");yield return null;yield return null;
        bars.GetPropertyBlock(Ink);Require(Ink.GetFloat("_Bloom")<.001f,"zero halo");
        click("_Bloom4");yield return null;yield return null;
        bars.GetPropertyBlock(Ink);Require(Ink.GetFloat("_Bloom")>.999f,"full halo");
        click("_Blackout");yield return null;yield return null;
        Require(!bars.enabled && !sheets[0].enabled,"blackout applies to all new sources");
        click("_Restore");click("_TwinVeil");click("_Target0");click("_Bar0");click("_Color1");click("_Bloom3");
        wait=Wait(.6f);while(wait.MoveNext())yield return null;
        report.Add("Actual FOH EventSystem presses selected 2/4/8/16 lines, mono/analogous/rainbow, flash and release, four bar effects, bloom off/full and blackout/restore.");
        var board=(RectTransform)new Op(desk,cam).Button("_TwinVeil").GetComponentInParent<Canvas>().transform;
        var corners=new Vector3[4];board.GetWorldCorners(corners);
        var center=board.TransformPoint(board.rect.center);
        float distance=Vector3.Distance(corners[0],corners[1])*.58f/Mathf.Tan(18*Mathf.Deg2Rad);
        PrismPlayCheck.Capture("ribbon-world-desk",center-board.forward*distance,center,36,board.up,width:1080);
        // Make the two rails legible before building to all 32 beams.
        click("_CastTab");yield return null;yield return null;
        click("_Cue2");click("_ArenaDensity0");click("_Palette4");click("_Target0");
        for(int k=0;k<3;k++)click("_LevelUp");
        click("_RibbonTab");yield return null;yield return null;
        click("_TwinVeil");click("_Color1");click("_Bar0");click("_Bloom2");
        wait=Wait(.8f);while(wait.MoveNext())yield return null;
        PrismPlayCheck.Capture("ribbon-two-core",Side,Mark,56,width:1440);
        int chapter=-1;
        double start=Time.realtimeSinceStartupAsDouble;
        var film=PrismClip.Record(cam,qa,Front,Mark,53,"ribbon-frames",16,()=>{
            double t=Time.realtimeSinceStartupAsDouble-start;
            int next=Math.Min(3,(int)(t/4));
            if(next!=chapter) {
                if(next==1){click("_Target3");click("_Laser2");click("_Bar2");click("_Color2");}
                if(next==2){click("_Cue3");click("_Palette3");click("_Target1");click("_Laser3");click("_Bar3");click("_Color3");}
                if(next==3){click("_Cue5");click("_Palette2");click("_Target5");click("_Laser4");click("_Color2");click("_Bar0");}
                chapter=next;
            }
            Vector3 eye=chapter==0||chapter==2?Side:chapter==1?Balcony:Front;
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(Mark-eye));cam.fieldOfView=chapter==0||chapter==2?57:chapter==1?65:59;
        });
        while(film.MoveNext())yield return null;
        File.WriteAllLines(Path.Combine(qa,"ribbon-world.txt"),report);
        string signal=Path.Combine(qa,"ribbon-signal.mp4");
        if(File.Exists(signal)) {
            click("_InputVideo");
            var play=CheckSignal(signal,desk,input,report);
            while(play.MoveNext())yield return null;
        }
        File.WriteAllLines(Path.Combine(qa,"ribbon-world.txt"),report);
    }

    static IEnumerator CheckSignal(string file,UdonBehaviour desk,UdonBehaviour input,List<string> report)
    {
        var host=new GameObject("Ribbon check recording");
        var player=host.AddComponent<VideoPlayer>();
        var rt=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        try
        {
            player.playOnAwake=false;player.source=VideoSource.Url;player.url=file;
            player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=rt;
            player.audioOutputMode=VideoAudioOutputMode.None;player.Prepare();
            double until=Time.realtimeSinceStartupAsDouble+15;
            while(!player.isPrepared && Time.realtimeSinceStartupAsDouble<until)yield return null;
            Require(player.isPrepared,"play real Studio PL5 recording");
            input.SetProgramVariable("testSource",rt);player.Play();
            var modes=new HashSet<int>();var palettes=new HashSet<int>();
            int samples=0;until=Time.realtimeSinceStartupAsDouble+Math.Min(45,player.length+3);
            while(Time.realtimeSinceStartupAsDouble<until){
                if(Val<bool>(desk,"videoLive")){
                    var packet=Val<int[]>(desk,"videoPacket");
                    if(packet!=null && packet[4]==5){samples++;modes.Add(Val<int>(desk,"outBarMode"));palettes.Add(Val<int>(desk,"outColorScheme"));}
                }
                if(samples>6 && !player.isPlaying && player.time>0)break;
                yield return null;
            }
            Require(samples>6 && (modes.Any(x=>x>0)||palettes.Any(x=>x>0)),"PL5 advanced state in real H264 world decoder");
            report.Add($"Actual Windows recording through video sampler/shader and Udon: {samples} editor samples with a valid decoded PL5 frame. Bar modes {string.Join(",",modes)}, colour modes {string.Join(",",palettes)}.");
        }
        finally{input.SetProgramVariable("testSource",null);player.Stop();player.targetTexture=null;UnityEngine.Object.DestroyImmediate(host);rt.Release();UnityEngine.Object.DestroyImmediate(rt);}
    }
}

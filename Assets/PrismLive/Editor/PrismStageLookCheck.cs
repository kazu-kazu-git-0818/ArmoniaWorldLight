using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;
using VRC.SDKBase;
using VRC.Udon;
using static PrismArenaCheck;

public static class PrismStageLookCheck
{
    public static void Run() { PrismPlayCheck.Run(); }

    public static void Stream() { PrismPlayCheck.Run(); }

    internal static IEnumerator Receive(Camera camera,string qa,UdonBehaviour desk)
    {
        string path = Path.Combine(qa,File.Exists(Path.Combine(qa,"showflow-receiver-input.mp4"))?"showflow-receiver-input.mp4":"graded-studio-signal.mp4");
        Require(File.Exists(path),"actual three-look Studio H.264 recording");
        var receiver=Find("PrismVideoInput");
        new Op(desk,camera).Click("_InputVideo");
        var host=new GameObject("QA playback of the live console recording");
        var player=host.AddComponent<VideoPlayer>();
        var rt=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        try
        {
            player.playOnAwake=false;player.source=VideoSource.Url;player.url=path;
            player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=rt;
            player.audioOutputMode=VideoAudioOutputMode.None;player.Prepare();
            double deadline=Time.realtimeSinceStartupAsDouble+20;
            while(!player.isPrepared && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Require(player.isPrepared,"Studio recording prepared");
            receiver.SetProgramVariable("testSource",rt);player.Play();
            int[] levels={34,48,66},colors={3,2,0},upper={40,58,78},divs={3,2,2};
            int[] orbits={1,2,4},depths={54,72,92},bars={0,2,3},speeds={35,52,82};
            var stamps=new[]{new HashSet<int>(),new HashSet<int>(),new HashSet<int>()};
            deadline=Time.realtimeSinceStartupAsDouble+Math.Min(100,player.length+4);
            while(Time.realtimeSinceStartupAsDouble<deadline){
                if(Val<bool>(desk,"videoLive") && Val<int>(desk,"outShape")==12){
                    int k=Array.IndexOf(levels,Val<int>(desk,"outLevel"));
                    if(k>=0 && Val<int>(desk,"outPalette")==colors[k] && Val<int>(desk,"outMax")==upper[k]
                      && Val<int>(desk,"outTarget")==0 && Val<int>(desk,"outDivision")==divs[k] &&
                        Val<int>(desk,"outDance")==orbits[k] && Val<int>(desk,"outDepth")==depths[k] &&
                        Val<int>(desk,"outBarMode")==bars[k] && Val<int>(desk,"outSpeed")==speeds[k]){
                        var packet=Val<int[]>(desk,"videoPacket");
                        stamps[k].Add(packet[7]<<16 | packet[8]<<8 | packet[9]);
                    }
                }
                if(stamps.All(set=>set.Count>=12))break;
                yield return null;
            }
            Require(stamps.All(set=>set.Count>=12),"world receiver decoded all three live desk states: "+string.Join(", ",stamps.Select(set=>set.Count)));
            File.WriteAllText(Path.Combine(qa,"showflow-wire.txt"),"H.264 file recorded by the shipping Windows Studio, played into the production world GPU receiver. Actual per-look distinct beat positions (Intro, Verse, Chorus): "+ string.Join(", ",stamps.Select(set=>set.Count))+". Correct master, palette, floor focus, width, division, shape, moving orbit, depth, bar direction and movement speed on all three. PASS.");
        }
        finally {
            receiver.SetProgramVariable("testSource",null);player.Stop();player.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(host);rt.Release();UnityEngine.Object.DestroyImmediate(rt);
        }
    }

    static readonly string[] keys={"_LookIntro","_LookVerse","_LookChorus"};
    static readonly string[] names={"intro","verse","chorus"};
    static readonly Vector3 front=new Vector3(.32f,2.32f,-14.1f), aim=new Vector3(0,3f,4.2f);

    static float OpticalGain(MeshRenderer surface, MaterialPropertyBlock block)
    {
        surface.GetPropertyBlock(block);
        return surface.enabled ? block.GetFloat("_GlobalIntensity") : 0f;
    }

    public static IEnumerator Exercise(Camera camera, string qa, UdonBehaviour desk, UdonBehaviour rig)
    {
        var arena=Find("PrismArenaRig");
        var performer=Find("PrismPerformerRig");
        var follow=Val<Light[]>(performer,"lamps");
        var targets=Val<Transform[]>(rig,"moverTargets");
        var axes=Val<Transform[]>(rig,"laserPivots");
        var fans=Val<MeshRenderer[]>(rig,"fanSheets");
        var native=Val<MeshRenderer[]>(rig,"moverRenderers");
        var blocks=new MaterialPropertyBlock();
        var report=new List<string>{"Windows Unity ClientSim, saved Expo scene, world-space EventSystem clicks at FOH. Distances measured in metres."};
        var op=new Op(desk,camera);
        op.Click("_InputLocal"); op.Click("_Cast5"); op.Click("_Member4");
        op.Click("_Blackout");
        foreach(string key in keys) op.Click(key);
        var wait=Wait(.15f);while(wait.MoveNext()) yield return null;
        Require(Val<bool>(desk,"outBlackout") && Val<int>(arena,"activeCount")==0 &&
            native.Where((r,i)=>i%5==3).All(r=>!r.enabled) && follow.All(l=>!l.enabled),
            "emergency blackout on native, auxiliary and performer fixtures");
        Require((Val<int>(desk,"outSpotFlags") >> 3 & 7)==4,"solo four retained across changes");
        op.Click("_Restore");op.Click("_Cast3");op.Click("_Everyone");
        var axesStart=axes.Select(p=>p.rotation).ToArray();
        int[] expectedDance={1,2,4}, expectedBar={0,2,3};
        for(int slot=0;slot<3;slot++) {
            op.Click(keys[slot]);
            wait=Wait(.88f);while(wait.MoveNext())yield return null;
            Require(Val<int>(desk,"outDance")==expectedDance[slot] && Val<int>(desk,"outBarMode")==expectedBar[slot] &&
                Val<int>(desk,"outTarget")==0 && Val<int>(desk,"outShape")==12 && follow.Count(l=>l.enabled)==3,
                "correct movement, bar direction, fixed laser focus and three performer spots: "+names[slot]);
            var gains=(float[])Val<float[]>(arena,"gains").Clone();
            var litA=Enumerable.Range(0,24).Where(i=>gains[i]>.01f).ToArray();
            var nativeGain=Enumerable.Range(0,8).Select(i=>OpticalGain(native[i*5+3],blocks)).ToArray();
            var litN=Enumerable.Range(0,8).Where(i=>nativeGain[i]>.001f).ToArray();
            Require(litN.Length==(slot==0?4:8) && litA.Length==(slot==2?24:12),"active fixture count");
            var n0=targets.Select(t=>t.position).ToArray();
            var a0=(Vector3[])Val<Vector3[]>(arena,"targets").Clone();
            var spanN=new float[8];var spanA=new float[24];
            int bp=Val<int>(desk,"outBpm");
            double cycle=(2<<Val<int>(desk,"outTurn"))*60d/bp;
            double duration=Math.Max(cycle,(2<<Val<int>(desk,"outDivision"))*60d/bp);
            double until=Time.realtimeSinceStartupAsDouble+duration+.12;
            float gainError=0f,axisError=0f,low=float.MaxValue,high=0f;
            var boundsLow=Val<Vector3>(arena,"deckMin");var boundsHigh=Val<Vector3>(arena,"deckMax");
            int samples=0; bool captured=false;
            while(Time.realtimeSinceStartupAsDouble<until) {
                var bank=Val<Vector3[]>(arena,"targets");
                var energy=Val<float[]>(arena,"gains");
                foreach(int k in litN) {
                    spanN[k]=Mathf.Max(spanN[k],Vector3.Distance(n0[k],targets[k].position));
                    gainError=Mathf.Max(gainError,Mathf.Abs(nativeGain[k]-OpticalGain(native[k*5+3],blocks)));
                }
                foreach(int k in litA) {
                    spanA[k]=Mathf.Max(spanA[k],Vector3.Distance(a0[k],bank[k]));
                    gainError=Mathf.Max(gainError,Mathf.Abs(gains[k]-energy[k]));
                    Require(bank[k].x>=boundsLow.x && bank[k].x<=boundsHigh.x && bank[k].z>=boundsLow.z && bank[k].z<=boundsHigh.z,"landing outside deck");
                }
                for(int k=0;k<2;k++)axisError=Mathf.Max(axisError,Quaternion.Angle(axesStart[k],axes[k].rotation));
                fans[0].GetPropertyBlock(blocks);float width=2*blocks.GetVector("_HalfSpan").magnitude;
                low=Mathf.Min(low,width);high=Mathf.Max(high,width);samples++;
                if(!captured && until-Time.realtimeSinceStartupAsDouble<duration*.6) {
                    PrismPlayCheck.Capture("showflow-"+names[slot]+"-front",front,aim,48,default,1280);
                    captured=true;
                }
                yield return null;
            }
            float minTravel=litN.Min(i=>spanN[i]);float minAux=litA.Min(i=>spanA[i]);
            Require(minTravel>.65f && minAux>.55f && axisError<.08f && gainError<.001f && high-low>.55f,
                "optics "+names[slot]+" native/aux m "+minTravel+"/"+minAux+" axis "+axisError+" gain "+gainError+" aperture "+(high-low));
            report.Add(string.Format(CultureInfo.InvariantCulture,
              "{0}, {1} samples, {2}+{3} active, all-head minimum observed travel {4:F3} m native / {5:F3} m aux; fixed laser max axis error {6:F4} deg; laser span {7:F3}..{8:F3} m; settled gain deviation {9:F6}.",
              names[slot],samples,litN.Length,litA.Length,minTravel,minAux,axisError,low,high,gainError));
            File.WriteAllLines(Path.Combine(qa,"showflow-world.txt"),report);
        }
        // Interrupt the fade before the first look has landed and compare the immediate pose and colour.
        op.Click(keys[0]);
        wait=Wait(.19f);while(wait.MoveNext())yield return null;
        var prior=targets.Select(t=>t.position).ToArray();
        var gainsBefore=Enumerable.Range(0,8).Select(i=>OpticalGain(native[i*5+3],blocks)).ToArray();
        op.Click(keys[1]);
        float takeJump=Enumerable.Range(0,8).Max(i=>Vector3.Distance(prior[i],targets[i].position));
        float dimJump=Enumerable.Range(0,8).Max(i=>Mathf.Abs(gainsBefore[i]-OpticalGain(native[i*5+3],blocks)));
        Require(takeJump<.035f && dimJump<.025f,"interrupted take jumped "+takeJump+" m / "+dimJump+" gain");
        op.Click("_RibbonTab"); yield return null; yield return null;
        Canvas.ForceUpdateCanvases();op=new Op(desk,camera);
        op.Click("_EaseHold"); wait=Wait(.85f);while(wait.MoveNext())yield return null;
        var frozen=targets.Select(t=>t.position).ToArray();
        wait=Wait(.55f);while(wait.MoveNext())yield return null;
        float holdDrift=Enumerable.Range(0,8).Max(i=>Vector3.Distance(frozen[i],targets[i].position));
        Require(holdDrift<.001f,"original no-motion hold");
        report.Add(string.Format(CultureInfo.InvariantCulture,"Interrupted native fade: worst instantaneous target change {0:F5} m / optical gain {1:F6}. Legacy stationary hold drift {2:F6} m. Blackout, restore, all three looks, five-person solo, three-person full cast physically operated. PASS.",takeJump,dimJump,holdDrift));
        File.WriteAllLines(Path.Combine(qa,"showflow-world.txt"),report);
    }
}

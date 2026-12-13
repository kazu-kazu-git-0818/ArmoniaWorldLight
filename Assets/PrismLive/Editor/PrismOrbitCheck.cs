using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Video;
using VRC.Udon;

internal static class PrismOrbitCheck
{
    public static IEnumerator Run(Camera camera,string qa,UdonBehaviour desk,UdonBehaviour rig,UdonBehaviour receiver,
        VideoPlayer player,RenderTexture texture)
    {
        string path=Path.Combine(qa,"orbit-signal.mp4");
        double waitForRecording=Time.realtimeSinceStartupAsDouble+100;
        while(!File.Exists(path) && Time.realtimeSinceStartupAsDouble<waitForRecording)yield return null;
        if(!File.Exists(path))throw new IOException("Missing actual Studio rehearsal recording: "+path);
        player.Stop();player.isLooping=false;player.url=new Uri(path).AbsoluteUri;
        receiver.SetProgramVariable("testSource",texture);
        player.Prepare();double end=Time.realtimeSinceStartupAsDouble+20;
        while(!player.isPrepared && Time.realtimeSinceStartupAsDouble<end)yield return null;
        if(!player.isPrepared)throw new Exception("Rehearsal MP4 did not prepare.");
        player.Play();end=Time.realtimeSinceStartupAsDouble+8;
        while((!(bool)desk.GetProgramVariable("videoLive") || (int)desk.GetProgramVariable("outDance")!=1) &&
            Time.realtimeSinceStartupAsDouble<end)yield return null;
        if((int)desk.GetProgramVariable("outDance")!=1)throw new Exception("Studio rehearsal opening orbit missing.");
        var pivots=(Transform[])rig.GetProgramVariable("laserPivots");
        var sheets=(MeshRenderer[])rig.GetProgramVariable("fanSheets");
        var targets=(Transform[])rig.GetProgramVariable("moverTargets");
        var frames=new int[5];var seconds=new double[5];var turns=new float[5,2];
        var directionFaults=new int[5];var previousAngle=new float[2];
        var maxAim=new float[5];var xMin=new float[]{999,999,999,999,999};var xMax=new float[]{-999,-999,-999,-999,-999};
        bool aimReferenceReady=false; var retarget=new float[5];
        Vector3 cueEntryDirection=Vector3.forward;
        int last=-1,lastPeriod=-1;double since=0,prev=0;Vector3 sourceAxis=Vector3.forward;
        var duration=Math.Min(24d,Math.Max(1d,player.length-player.time-.13));
        PrismRibbonCheck.Begin(qa,desk,rig);
        var capture=PrismClip.Record(camera,qa,new Vector3(.45f,2.45f,-9.65f),new Vector3(0,3.1f,4.0f),44,
            "orbit-frames",duration,()=>
        {
            PrismRibbonCheck.Sample();
            int mode=(int)desk.GetProgramVariable("outDance"), period=(int)desk.GetProgramVariable("outTurn");
            if(mode<1 || mode>4)return;
            double now=Time.realtimeSinceStartupAsDouble;
            bool changed=last!=mode || lastPeriod!=period;
            if(changed){last=mode;lastPeriod=period;since=now;cueEntryDirection=pivots[0].forward;aimReferenceReady=false;}
            bool stable=!changed && now-since>.35 && now-prev<.4;
            if(stable)
            {
                seconds[mode]+=now-prev;frames[mode]++;
                // The last cue deliberately retargets from wide stage to overhead audience.
                // Measure roll throughout, and check the barrel once its separate aim transition has settled.
                retarget[mode]=Mathf.Max(retarget[mode],Vector3.Angle(cueEntryDirection,pivots[0].forward));
                if(now-since>=1.05){
                    if(!aimReferenceReady){sourceAxis=pivots[0].forward;aimReferenceReady=true;}
                    maxAim[mode]=Mathf.Max(maxAim[mode],Vector3.Angle(sourceAxis,pivots[0].forward));
                }
                var x=targets[0].localPosition.x;xMin[mode]=Mathf.Min(xMin[mode],x);xMax[mode]=Mathf.Max(xMax[mode],x);
            }
            for(int i=0;i<2;i++){
                Vector3 v=sheets[i].transform.localRotation*Vector3.right;
                float angle=Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg;
                if(stable){
                    float step=Mathf.DeltaAngle(previousAngle[i],angle);
                    turns[mode,i]+=step;
                    int sign=(mode==3 || i==0)?1:-1;
                    if(sign*step<-.25f)directionFaults[mode]++;
                }
                previousAngle[i]=angle;
            }
            prev=now;
        });
        while(capture.MoveNext())yield return capture.Current;
        PrismRibbonCheck.End();
        bool passed=true;
        string result="Actual Unity Studio Windows cue buttons → captured H.264 → VRChat Udon → rendered stage. 128 BPM.\n";
        for(int m=1;m<=4;m++)
        {
            float travel=xMax[m]-xMin[m];
            result+=string.Format(CultureInfo.InvariantCulture,"mode {0}: {1} samples, {2:F2} s; left/right {3:F1}°/{4:F1}°; stable-axis deviation {5:F3}°; reverse samples {6}; spot X span {7:F2} m; target change from cue entry {8:F2}°\n",
                m,frames[m],seconds[m],turns[m,0],turns[m,1],maxAim[m],directionFaults[m],travel,retarget[m]);
            if(frames[m]<15 || turns[m,0]<35 || (m==3?turns[m,1]<35:turns[m,1]>-35) || maxAim[m]>.15f || directionFaults[m]>1 || travel<.9f)
                passed=false;
        }
        result+=(passed?"PASS":"FAIL")+" four distinct continuous trajectories with a fixed laser aim";
        File.WriteAllText(Path.Combine(qa,"orbit-check.txt"),result);
        if(!passed)throw new Exception(result);
    }
}

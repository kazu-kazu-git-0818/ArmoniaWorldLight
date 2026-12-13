using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using static PrismArenaCheck;

public static class PrismPresetCheck
{
    public static void Run() { PrismPlayCheck.Run(); }

    internal static IEnumerator Exercise(Camera camera, string qa, UdonBehaviour desk, UdonBehaviour rig)
    {
        var report = new List<string>{"Prism portable open / hold / close — real ClientSim Udon and production renderers."};
        var arena = Find("PrismArenaRig");
        Require(Val<int>(desk,"outShape")==12 && Val<int>(desk,"outMin")==12 &&
            Val<int>(desk,"outMax")==58 && Val<int>(desk,"outDivision")==2 &&
            Val<int>(desk,"outArenaDensity")==2,"portable venue did not boot the verse look");
        report.Add("Booted into the verse look (12–58%, 8 beats), without an external stream. Legacy wide hold recalled for the following measurements.");
        new Op(desk,camera).Click("_InputLocal");
        new Op(desk,camera).Click("_Cue3");
        Require(Val<int>(desk,"outShape")!=12,"an ordinary explicit cue must preserve its original choreography");
        new Op(desk,camera).Click("_RibbonTab");
        yield return null;yield return null;
        new Op(desk,camera).Click("_EaseHold");
        new Op(desk,camera).Click("_Blackout");
        new Op(desk,camera).Click("_EaseHold");
        Require(Val<bool>(desk,"outBlackout"),"recalling a preset must preserve the latched blackout");
        new Op(desk,camera).Click("_Restore");
        var native = Val<Transform[]>(rig,"moverTargets");
        var movers = Val<MeshRenderer[]>(rig,"moverRenderers");
        var pivots = Val<Transform[]>(rig,"laserPivots");
        var sheets = Val<MeshRenderer[]>(rig,"fanSheets");
        var beams = Val<MeshRenderer[]>(arena,"beams");
        var pools = Val<MeshRenderer[]>(arena,"footprints");
        var block = new MaterialPropertyBlock();
        int bpm = Val<int>(desk,"outBpm");
        for (int pass=0; pass<4; pass++)
        {
            int division=(pass+2)%4, period=2<<division;
            Require(Val<int>(desk,"outDivision")==division,"world period button");
            var settle=Wait(.2f);while(settle.MoveNext())yield return null;
            var targets=native.Select(x=>x.position).ToArray();
            var bankTargets=(Vector3[])Val<Vector3[]>(arena,"targets").Clone();
            var axes=pivots.Select(x=>x.rotation).ToArray();
            var gain=(float[])Val<float[]>(arena,"gains").Clone();
            var lamps=new float[8];
            for(int k=0;k<8;k++){movers[k*5+3].GetPropertyBlock(block);lamps[k]=block.GetFloat("_GlobalIntensity");}
            var bankRadius=beams.Select(r=>r.transform.localScale.x).ToArray();
            movers[3].GetPropertyBlock(block);
            float initialZoom=block.GetFloat("_ConeWidth");
            float maxDrift=0f,maxTurn=0f,maxGain=0f,maxZoomDrift=0f,low=1f,high=0f;
            int openPlateau=0,closedPlateau=0,frames=0;
            double start=Time.realtimeSinceStartupAsDouble;
            double duration=(period+.7)*60.0/bpm, lastSample=-10d;
            while(Time.realtimeSinceStartupAsDouble-start<duration)
            {
                // The editor supervisor may tick more often than the player.
                double wall=Time.realtimeSinceStartupAsDouble;
                if(wall-lastSample<.012d){yield return null;continue;}
                lastSample=wall;
                double beat=Val<double>(desk,"beatBase")+(Networking.GetServerTimeInSeconds()-Val<double>(desk,"beatStamp"))*bpm/60d;
                double t=(beat/period)%1d;if(t<0)t+=1d;
                float[] sampledGains=Val<float[]>(arena,"gains");
                var bankAim=Val<Vector3[]>(arena,"targets");
                for (int i=0;i<8;i++)
                {
                    maxDrift=Mathf.Max(maxDrift,Vector3.Distance(targets[i],native[i].position));
                    movers[i*5+3].GetPropertyBlock(block);
                    maxGain=Mathf.Max(maxGain,Mathf.Abs(block.GetFloat("_GlobalIntensity")-lamps[i]));
                }
                movers[3].GetPropertyBlock(block);
                maxZoomDrift=Mathf.Max(maxZoomDrift,Mathf.Abs(block.GetFloat("_ConeWidth")-initialZoom));
                for(int i=0;i<24;i++)
                {
                    maxDrift=Mathf.Max(maxDrift,Vector3.Distance(bankTargets[i],bankAim[i]));
                    maxGain=Mathf.Max(maxGain,Mathf.Abs(sampledGains[i]-gain[i]));
                    maxZoomDrift=Mathf.Max(maxZoomDrift,Mathf.Abs(bankRadius[i]-beams[i].transform.localScale.x));
                    Require(pools[i].transform.localScale.x<=beams[i].transform.localScale.x*2.9f+.001f,"pool exceeds beam footprint");
                }
                float laserWidth=0f;
                for(int i=0;i<2;i++)
                {
                    maxTurn=Mathf.Max(maxTurn,Quaternion.Angle(axes[i],pivots[i].rotation));
                    sheets[i].GetPropertyBlock(block);
                    float width=(block.GetVector("_HalfSpan").magnitude-.052f)/(Val<float>(rig,"floorClearance")-.052f);
                    if(i==0)laserWidth=width;
                    else Require(Mathf.Abs(width-laserWidth)<.003f,"paired scanners share a fixed opening");
                }
                low=Mathf.Min(low,laserWidth);high=Mathf.Max(high,laserWidth);
                double age=.065*bpm/60d/period;
                if(t>.25+age && t<.625 && Mathf.Abs(laserWidth-.78f)<.003f)openPlateau++;
                if(t>.875+age && t<1 && Mathf.Abs(laserWidth-.14f)<.003f)closedPlateau++;
                frames++;yield return null;
            }
            Require(maxDrift<.00015f && maxTurn<.07f && maxGain<.001f,"fixed aim / stable master during opening");
            Require(low<.145f && high>.775f && openPlateau>0 && closedPlateau>0,"width extrema and both plateaus at "+period+" beats");
            Require(maxZoomDrift<.003f,"laser envelope changed an independent mover zoom: "+maxZoomDrift);
            report.Add(string.Format(CultureInfo.InvariantCulture,
                "{0}-beat period, {1} frames. Laser aperture {2:F3}..{3:F3} with {4}/{5} open/closed samples. Maximum mover zoom drift {6:F6}, aim {7:F6} m / {8:F5} degrees, gain drift {9:F6}.",
                period,frames,low,high,openPlateau,closedPlateau,maxZoomDrift,maxDrift,maxTurn,maxGain));
            new Op(desk,camera).Click("_EasePeriod");
        }
        for(int f=0; f<=5; f++)
        {
            new Op(desk,camera).Click("_Target"+f);
            var delay=Wait(.2f);while(delay.MoveNext())yield return null;
            var n=native.Select(x=>x.position).ToArray();
            var a=(Vector3[])Val<Vector3[]>(arena,"targets").Clone();
            var axes=pivots.Select(x=>x.rotation).ToArray();
            delay=Wait(.6f);while(delay.MoveNext())yield return null;
            var b=Val<Vector3[]>(arena,"targets");
            for(int i=0;i<8;i++)Require(Vector3.Distance(n[i],native[i].position)<.00015f,"moving aim during fixed focus "+f);
            for(int i=0;i<24;i++)Require(Vector3.Distance(a[i],b[i])<.00015f,"arena drifting on focus "+f);
            for(int i=0;i<2;i++)Require(Quaternion.Angle(axes[i],pivots[i].rotation)<.07f,"scanner drifting on focus "+f);
        }
        report.Add("All six manually selected target positions held stationary on both scanners and all 32 heads.");
        new Op(desk,camera).Click("_Laser0");
        new Op(desk,camera).Click("_Target0");
        var delay2=Wait(1.5f);while(delay2.MoveNext())yield return null;
        double until=Time.realtimeSinceStartupAsDouble+4;
        float min=6f,max=0f;
        while(Time.realtimeSinceStartupAsDouble<until)
        {
            movers[3].GetPropertyBlock(block);float width=block.GetFloat("_ConeWidth");
            min=Mathf.Min(min,width);max=Mathf.Max(max,width);yield return null;
        }
        Require(!sheets[0].enabled && max-min<.003f,"steady moving zoom with lasers disabled");
        int oldZoom=Val<int>(desk,"outWidth");
        int oldMin=Val<int>(desk,"outMin"),oldMax=Val<int>(desk,"outMax");
        new Op(desk,camera).Click("_WidthUp");
        delay2=Wait(.25f);while(delay2.MoveNext())yield return null;
        movers[3].GetPropertyBlock(block);
        Require(Val<int>(desk,"outWidth")==oldZoom+10 && block.GetFloat("_ConeWidth")>max+.01f &&
            Val<int>(desk,"outMin")==oldMin && Val<int>(desk,"outMax")==oldMax,"independent moving zoom stepper");
        new Op(desk,camera).Click("_WidthDown");
        report.Add("Operated the physical moving zoom stepper. Native cone widened while the saved laser limits stayed fixed.");
        double err=0d, speed=0d;
        for(int div=0;div<4;div++) for(int i=0;i<=4096;i++)
        {
            int duration=2<<div;double phase=i/4096d;
            double expected=phase<=.25?Q(phase*4):phase<=.625?1:phase<=.875?Q((.875-phase)*4):0;
            err=Math.Max(err,Math.Abs(PrismAperture.Envelope(phase*duration,div)-expected));
            err=Math.Max(err,Math.Abs(PrismAperture.Envelope((phase-2)*duration,div)-expected));
            foreach(double corner in new[]{.25,.625,.875,1d})
                if(i==0)speed=Math.Max(speed,Math.Abs(PrismAperture.Envelope((corner-.001)*duration,div)-PrismAperture.Envelope((corner+.001)*duration,div))/.002);
        }
        Require(err<2e-6 && speed<.003,"C2 envelope / negative and wrapped phase");
        report.Add("32,776 envelope/reference comparisons. All four periods reproduce the open, full-width hold, close, and closed hold with zero analytical endpoint speed and acceleration.");
        report.Add("PASS.");
        File.WriteAllLines(Path.Combine(qa,"preset-world-motion.txt"),report);
        new Op(desk,camera).Click("_CastTab");
        yield return null;yield return null;
        var movie=PrismPresetFilm.Record(camera,qa,desk,rig);while(movie.MoveNext())yield return null;
    }

    static double Q(double t) { return t*t*t*(10+t*(-15+t*6)); }
}

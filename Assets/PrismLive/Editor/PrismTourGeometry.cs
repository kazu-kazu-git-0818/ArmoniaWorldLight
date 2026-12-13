using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Udon;
using static PrismArenaCheck;

internal sealed class PrismTourGeometry
{
    readonly UdonBehaviour arena;
    readonly Transform[] movers,pivots;
    readonly MeshRenderer[] rays,marks;
    readonly Vector3[] origins;
    readonly Bounds deck,ceiling;
    readonly Bounds[] wings;
    readonly Vector3[] last=new Vector3[24];
    double next;
    double settleAfter, lastStamp;
    bool initial=true;
    float smallest=float.MaxValue,longest,axisError,largestStep,edgeMargin=float.MaxValue,maximumPlaneError;
    float minOpening=1f,maxOpening,maxAimDegreesPerSecond;
    float maxCutDegrees,maxSettledDegrees;
    readonly List<float> centreSpeeds=new List<float>();
    readonly List<float> settledDegrees=new List<float>();
    int samples,landings,floors,roof,wing;

    internal PrismTourGeometry(UdonBehaviour arena,UdonBehaviour rig,List<string> report)
    {
        this.arena=arena;
        movers=Val<Transform[]>(rig,"moverTargets");
        pivots=Val<Transform[]>(arena,"pivots");rays=Val<MeshRenderer[]>(arena,"beams");
        marks=Val<MeshRenderer[]>(arena,"footprints");origins=Val<Vector3[]>(arena,"origins");
        Require(movers.Length==8 && pivots.Length==24 && origins.Distinct().Count()==24,"real 8+24 fixture positions");
        deck=GameObject.Find("Stage deck").GetComponent<Collider>().bounds;
        ceiling=GameObject.Find("Ceiling").GetComponent<Collider>().bounds;
        wings=UnityEngine.Object.FindObjectsOfType<MeshRenderer>().Where(r=>r.name=="Scenic wing reflector").Select(r=>r.bounds).OrderBy(b=>b.center.x).ToArray();
        Require(wings.Length==2 && Mathf.Abs(deck.size.x-16)<.025f && Mathf.Abs(deck.size.z-8.30f)<.025f &&
            Mathf.Abs(deck.max.y-.8f)<.015f && Mathf.Abs(ceiling.min.y-8.675f)<.025f,"measured physical venue");
        report.Add(PrismTourCheck.F("Physical stage collider width {0:F3} m, depth {1:F3} m, front/rear Z {2:F3}…{3:F3} m, surface Y {4:F3} m. Ceiling underside {5:F3} m. Wing front {6:F3} m; X {7:F3}…{8:F3} mirrored.",deck.size.x,deck.size.z,deck.min.z,deck.max.z,deck.max.y,ceiling.min.y,wings[1].min.z,wings[1].min.x,wings[1].max.x));
    }

    internal void Positions(Vector3[] output)
    {
        var targets=Val<Vector3[]>(arena,"targets");
        for(int i=0;i<24;i++)output[i]=arena.transform.TransformPoint(targets[i]);
        for(int i=0;i<8;i++)output[24+i]=movers[i].position;
    }

    internal void BeginRun()
    {
        initial=true;settleAfter=Time.realtimeSinceStartupAsDouble+.32;
    }

    internal void Probe()
    {
        double now=Time.realtimeSinceStartupAsDouble;
        if(now<next)return;
        next=now+.025;
        if(now<settleAfter)return;
        double stamp=Val<double>(arena,"lastStamp");
        if(!initial && stamp<=lastStamp)return;
        float opening=Val<float>(arena,"phraseOpening");
        double beat=Val<double>(arena,"lastBeat");
        bool firstBeat=false;
        foreach(int chapter in PrismTourCheck.Starts)
            if(beat>=chapter && beat<chapter+1){firstBeat=true;break;}
        minOpening=Mathf.Min(minOpening,opening);maxOpening=Mathf.Max(maxOpening,opening);
        var ends=Val<Vector3[]>(arena,"targets");
        for(int i=0;i<24;i++)
        {
            Vector3 end=arena.transform.TransformPoint(ends[i]);
            if(rays[i].enabled)
            {
                float length=Vector3.Distance(pivots[i].position,end);
                Require(!float.IsNaN(length) && length>.4f && length<35f,"finite physical beam travel "+i);
                smallest=Mathf.Min(smallest,length);longest=Mathf.Max(longest,length);
                axisError=Mathf.Max(axisError,Vector3.Distance(end,rays[i].transform.TransformPoint(Vector3.forward)));
            }
            if(!initial)
            {
                float span=(float)(stamp-lastStamp),move=Vector3.Distance(last[i],end);
                largestStep=Mathf.Max(largestStep,move);
                if(span>.004f && span<.2f && rays[i].enabled)
                {
                    centreSpeeds.Add(move/span);
                    float degrees=Vector3.Angle(last[i]-pivots[i].position,end-pivots[i].position)/span;
                    maxAimDegreesPerSecond=Mathf.Max(maxAimDegreesPerSecond,degrees);
                    if(firstBeat)maxCutDegrees=Mathf.Max(maxCutDegrees,degrees);
                    else {maxSettledDegrees=Mathf.Max(maxSettledDegrees,degrees);settledDegrees.Add(degrees);}
                }
            }
            last[i]=end;
            if(!marks[i].enabled)continue;
            Vector3 contact=marks[i].transform.position;
            Vector3 normal=marks[i].transform.forward;
            Bounds surface;
            float perpendicular,clearance;
            if(Mathf.Abs(normal.y)>.65f)
            {
                bool up=normal.y>0;surface=up?deck:ceiling;
                perpendicular=Mathf.Abs(contact.y-(up?surface.max.y:surface.min.y));
                clearance=Mathf.Min(contact.x-surface.min.x,surface.max.x-contact.x,contact.z-surface.min.z,surface.max.z-contact.z);
                if(up)floors++;else roof++;
            }
            else
            {
                surface=contact.x<0?wings[0]:wings[1];
                perpendicular=Mathf.Abs(surface.min.z-contact.z);
                clearance=Mathf.Min(contact.x-surface.min.x,surface.max.x-contact.x,contact.y-surface.min.y,surface.max.y-contact.y);
                wing++;
            }
            float r=marks[i].GetComponent<MeshFilter>().sharedMesh.bounds.extents.x*Mathf.Abs(marks[i].transform.lossyScale.x);
            maximumPlaneError=Mathf.Max(maximumPlaneError,perpendicular);
            edgeMargin=Mathf.Min(edgeMargin,clearance-r);
            landings++;
        }
        initial=false;lastStamp=stamp;samples++;
    }

    internal void Summarize(List<string> report)
    {
        report.Add(PrismTourCheck.F("Two runs, {0} full-array geometry samples; {1} visible landing checks (deck {2}, ceiling {3}, wings {4}). Surface-normal offset max {5:F3} m, minimum edge margin beyond rendered footprint radius {6:F3} m. Lens-to-hit ray length {7:F2}…{8:F2} m, maximum axis error {9:F3} m; largest adjacent aim displacement {10:F3} m including authored chapter cuts.",samples,landings,floors,roof,wing,maximumPlaneError,edgeMargin,smallest,longest,axisError,largestStep));
        centreSpeeds.Sort();
        settledDegrees.Sort();
        Require(centreSpeeds.Count>200 && maxOpening-minOpening>.7f,"sampled expressiveness/16-beat opening envelope");
        report.Add(PrismTourCheck.F("Across {0} consecutive active head samples, 16-beat opening envelope {1:F3}–{2:F3}, 95th landing speed {3:F2} m/s, maximum aim angular speed {4:F1} degrees/s. Timing uses actual rig update stamps; excludes commanded restarts and samples with >200 ms gaps.",centreSpeeds.Count,minOpening,maxOpening,centreSpeeds[(int)(.95f*centreSpeeds.Count)],maxAimDegreesPerSecond));
        report.Add(PrismTourCheck.F("First beat of each authored chapter: maximum centre-axis speed {0:F1} degrees/s. All remaining beats: 95th {1:F1}, peak {2:F1} degrees/s across {3} active head samples.",maxCutDegrees,settledDegrees[(int)(.95f*settledDegrees.Count)],maxSettledDegrees,settledDegrees.Count));
        Require(samples>100 && floors>0 && roof>0 && wing>0 && maximumPlaneError<.07f && edgeMargin>-.07f && axisError<.1f,"landings must stay on measured physical surfaces");
    }
}

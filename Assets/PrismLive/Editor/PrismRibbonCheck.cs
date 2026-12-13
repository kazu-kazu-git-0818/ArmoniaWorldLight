using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using VRC.Udon;

// Sample from the actual H.264 rehearsal playback while the audience camera
// is capturing. No state is written to the rig, desk, camera or materials.
internal static class PrismRibbonCheck
{
    static UdonBehaviour desk;
    static MeshRenderer[] sheets,native;
    static MeshRenderer mover;
    static Color[] palettes;
    static readonly Quaternion[] alignment=new Quaternion[2];
    static readonly float[] lastAngle=new float[2], lastSpeed=new float[2];
    static readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
    static readonly StringBuilder rows=new StringBuilder();
    static string report;
    static double previousTime;
    static int lastMode,lastPalette,edgeCount,gelEdges,settledPalette;
    static Color lastGel;
    static double paletteChanged;
    static float largestEdge,largestFraction,registration,settledError;
    static bool begun,haveSample,failed;

    public static void Begin(string qa,UdonBehaviour control,UdonBehaviour rig)
    {
        desk=control;
        sheets=(MeshRenderer[])rig.GetProgramVariable("fanSheets");
        native=(MeshRenderer[])rig.GetProgramVariable("laserRenderers");
        mover=((MeshRenderer[])rig.GetProgramVariable("moverRenderers"))[8];
        palettes=(Color[])rig.GetProgramVariable("mainColors");
        report=Path.Combine(qa,"encore-ribbon-check.txt");
        rows.Clear();
        rows.AppendLine("Actual H.264 playback, sampled on audience render frames. Angles in degrees.");
        edgeCount=gelEdges=0;settledPalette=-1;largestEdge=largestFraction=registration=settledError=0;
        begun=true;haveSample=false;failed=false;
    }

    public static void Sample()
    {
        if(!begun)return;
        int mode=(int)desk.GetProgramVariable("outDance");
        if(mode<1 || !sheets[0].enabled || !sheets[1].enabled){haveSample=false;return;}
        double now=Time.realtimeSinceStartupAsDouble;
        float dt=(float)(now-previousTime);
        int palette=(int)desk.GetProgramVariable("outPalette");
        mover.GetPropertyBlock(properties);
        Color current=properties.GetColor("_Emission");
        bool valid=haveSample && dt>.002f && dt<.10f;
        bool edge=valid && lastMode!=mode;
        float residual=0;
        for(int i=0;i<2;i++)
        {
            Quaternion q=sheets[i].transform.localRotation;
            Quaternion nativeFromSheet=Quaternion.Inverse(q)*native[i].transform.localRotation;
            if(!haveSample)alignment[i]=nativeFromSheet;
            else registration=Mathf.Max(registration,Quaternion.Angle(alignment[i],nativeFromSheet));
            Vector3 right=q*Vector3.right;
            float angle=Mathf.Atan2(right.y,right.x)*Mathf.Rad2Deg;
            if(edge)
                residual=Mathf.Max(residual,Mathf.Abs(Mathf.DeltaAngle(lastAngle[i]+lastSpeed[i]*dt,angle)));
            lastSpeed[i]=valid?Mathf.DeltaAngle(lastAngle[i],angle)/dt:0f;
            lastAngle[i]=angle;
        }
        if(edge)
        {
            edgeCount++;
            largestEdge=Mathf.Max(largestEdge,residual);
            // Accommodate a bounded in-frame acceleration and capture jitter.
            // An instantaneous global-phase reset is typically 40–180 degrees.
            if(residual>8+dt*145f)failed=true;
            rows.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "mode {0} -> {1}: dt={2:F3}s, residual from outgoing tangent={3:F2} deg",lastMode,mode,dt,residual));
        }
        if(valid && lastPalette!=palette)
        {
            float span=Vector4.Distance(palettes[lastPalette],palettes[palette]);
            if(span>.05f)
            {
                float fraction=Vector4.Distance(lastGel,current)/span;
                gelEdges++;
                largestFraction=Mathf.Max(largestFraction,fraction);
                if(fraction>.74f)failed=true;
            }
            paletteChanged=now;
            settledPalette=-1;
        }
        if(haveSample && settledPalette!=palette && now-paletteChanged>.9)
        {
            float e=Vector4.Distance(current,palettes[palette]);
            settledError=Mathf.Max(settledError,e);
            settledPalette=palette;
        }
        if(!haveSample)paletteChanged=now;
        previousTime=now;lastMode=mode;lastPalette=palette;lastGel=current;haveSample=true;
    }

    public static void End()
    {
        if(!begun)return;
        begun=false;
        rows.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "Observed {0} mode boundaries and {1} gel boundaries. Maximum roll residual {2:F2} deg, " +
            "native-line/sheet misalignment {3:F3} deg, first-frame colour fraction {4:F3}, settled HDR colour error {5:F4}.",
            edgeCount,gelEdges,largestEdge,registration,largestFraction,settledError));
        bool ok=!failed && edgeCount>=2 && gelEdges>=2 && registration<.2f && settledError<.05f;
        rows.AppendLine(ok?"PASS":"FAIL");
        File.WriteAllText(report,rows.ToString());
        if(!ok)throw new Exception(rows.ToString());
    }
}

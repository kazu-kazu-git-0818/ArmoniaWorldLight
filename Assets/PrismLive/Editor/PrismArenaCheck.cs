using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UdonSharp;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;
using Object = UnityEngine.Object;

public static class PrismArenaCheck
{
    public static void Run() { PrismPlayCheck.Run(); }

    internal static void Require(bool condition,string reason)
    {
        if(!condition)throw new InvalidOperationException("Arena check: "+reason);
    }

    internal static T Val<T>(UdonBehaviour behaviour,string name)
    {
        return (T)behaviour.GetProgramVariable(name);
    }

    internal static IEnumerator Wait(float seconds)
    {
        double end=Time.realtimeSinceStartupAsDouble+seconds;
        while(Time.realtimeSinceStartupAsDouble<end)yield return null;
    }

    internal static UdonBehaviour Find(string program)
    {
        return Object.FindObjectsOfType<UdonBehaviour>().FirstOrDefault(b=>
        {
            var asset=b.programSource as UdonSharpProgramAsset;
            return asset && asset.sourceCsScript && asset.sourceCsScript.name==program;
        });
    }

    internal sealed class Op
    {
        readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>();
        internal Op(UdonBehaviour desk,Camera camera)
        {
            foreach(Canvas canvas in Object.FindObjectsOfType<Canvas>().Where(c=>c.renderMode==RenderMode.WorldSpace))
            {
                canvas.worldCamera=camera;
                foreach(Button b in canvas.GetComponentsInChildren<Button>())
                {
                    if(b.onClick.GetPersistentEventCount()!=1 || b.onClick.GetPersistentTarget(0)!=desk)continue;
                    var prop=new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
                    if(prop==null || prop.arraySize!=1)continue;
                    string key=prop.GetArrayElementAtIndex(0).FindPropertyRelative("m_Arguments.m_StringArgument").stringValue;
                    if(!buttons.ContainsKey(key) || canvas.name=="Cast and effects console")buttons[key]=b;
                }
            }
        }
        internal void Click(string key)
        {
            Require(buttons.ContainsKey(key),"physical key missing: "+key);
            PrismPlayCheck.Click(buttons[key],key);
        }
        internal Button Button(string key) {return buttons[key];}
    }

    public static IEnumerator Exercise(Camera camera,string qa,UdonBehaviour desk,UdonBehaviour baseRig)
    {
        var arena=Find("PrismArenaRig");
        var input=Find("PrismVideoInput");
        Require(arena && input && arena.HasDoneStart && input.HasDoneStart,"running Arena and iwaSync receiver");
        var report=new List<string>{"Prism Arena: desktop ClientSim, physical world keys, actual GPU output. Static images and film are renders of the same saved world."};
        var op=new Op(desk,camera);
        var output=new PrismArenaRendering(camera,qa,desk,arena);
        try
        {
            output.CheckFixtures(baseRig,report);
            op.Click("_InputLocal");
            op.Click("_Cue4");
            op.Click("_ArenaDensity3");
            for(int mode=0; mode<=5;mode++)
            {
                op.Click("_ArenaPattern"+mode);
                var wait=Wait(.29f);while(wait.MoveNext())yield return null;
                Require(Val<int>(desk,"outArenaPattern")==mode, "physical arena pattern "+mode);
                int resolved=Val<int>(arena,"resolvedPattern");
                Require(resolved>=1 && resolved<=5 && (mode==0 || resolved==mode),"rendered arena pattern "+mode+" resolved "+resolved);
            }
            for(int density=0;density<=3;density++)
            {
                op.Click("_ArenaDensity"+density);
                var wait=Wait(.80f);while(wait.MoveNext())yield return null;
                Require(Val<int>(desk,"outArenaDensity")==density,"physical density "+density);
                int count=Val<int>(arena,"activeCount");
                if(density>0)Require(count==(density-1)*12,"density "+density+" has "+count+" active Arena heads");
                report.Add("Physical density "+density+" / additional active heads "+count);
            }
            // The former long crown-to-ceiling cut passed close to a lens.
            op.Click("_ArenaPattern4");
            var origins=Val<Vector3[]>(arena,"origins");
            float closest=float.MaxValue;
            double cutEnd=Time.realtimeSinceStartupAsDouble+1.02;
            while(Time.realtimeSinceStartupAsDouble<cutEnd)
            {
                var ends=Val<Vector3[]>(arena,"targets");
                for(int i=0;i<origins.Length;i++)closest=Mathf.Min(closest,Vector3.Distance(origins[i],ends[i]));
                yield return null;
            }
            Require(closest>.70f,"crown-to-overhead cut passed close to an optic: "+closest);
            report.Add("Physical crown to overhead cut: nearest endpoint to its own optic "+closest.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+" m.");
            op.Click("_ArenaPattern2");
            op.Click("_Target1");
            var settle=Wait(1.25f);while(settle.MoveNext())yield return null;
            var left=Val<Vector3[]>(arena,"targets").Average(t=>t.x);
            op.Click("_Target2");
            settle=Wait(1.25f);while(settle.MoveNext())yield return null;
            var right=Val<Vector3[]>(arena,"targets").Average(t=>t.x);
            Require(right>left+.75f,"left→right cross-stage aim centroid did not shift: "+left+" -> "+right);
            report.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"Manual cross-stage aim centroids left {0:F2} m, right {1:F2} m.",left,right));
            var laser=CheckLaser(op,baseRig,report);while(laser.MoveNext())yield return null;
            op.Click("_Target3");op.Click("_ArenaPattern5");
            settle=Wait(1.0f);while(settle.MoveNext())yield return null;
            var phase=output.MeasureMovement(report);while(phase.MoveNext())yield return null;
            output.MeasureViews(report);
            var board=(RectTransform)op.Button("_ArenaPattern2").GetComponentInParent<Canvas>().transform;
            var corners=new Vector3[4];board.GetWorldCorners(corners);
            float d=Vector3.Distance(corners[0],corners[1])*.61f/Mathf.Tan(19f*Mathf.Deg2Rad);
            Vector3 centre=board.TransformPoint(board.rect.center);
            PrismPlayCheck.Capture("arena-world-console",centre-board.forward*d,centre,38,board.up);
            op.Click("_Blackout");
            settle=Wait(.45f);while(settle.MoveNext())yield return null;
            var gains=Val<float[]>(arena,"gains");
            var beams=Val<MeshRenderer[]>(arena,"beams");
            var pools=Val<MeshRenderer[]>(arena,"footprints");
            Require(Val<bool>(desk,"outBlackout") && (!beams.Any(r=>r.enabled) || gains.All(v=>v<=.002f)) &&
                (!pools.Any(r=>r.enabled) || gains.All(v=>v<=.002f)),"blackout left Arena optics powered");
            var launches=Val<MeshRenderer[]>(baseRig,"laserLaunch");
            var contacts=Val<MeshRenderer[]>(baseRig,"laserContact");
            Require(launches.All(r=>!r.enabled)&&contacts.All(r=>!r.enabled),"blackout left laser launch or hits visible");
            output.BlackoutPhoto();
            op.Click("_Restore");settle=Wait(.6f);while(settle.MoveNext())yield return null;
            Require(!Val<bool>(desk,"outBlackout") && Val<float[]>(arena,"gains").Any(x=>x>.01f),"restore failed to relight Arena");
            report.Add("PASS physical all-six pattern keys, all four density keys, stage aim, lamp/laser blackout and restore.");
            op.Click("_InputVideo");
            var wire=WireTest(desk,input,report);while(wire.MoveNext())yield return null;
            var film=output.Film(input,report);while(film.MoveNext())yield return null;
            report.Add("VERDICT PASS");
        }
        finally {File.WriteAllLines(Path.Combine(qa,"arena-check.txt"),report);}
    }

    static IEnumerator CheckLaser(Op op,UdonBehaviour rig,List<string> report)
    {
        var pivot=Val<Transform[]>(rig,"laserPivots");
        var sheet=Val<MeshRenderer[]>(rig,"fanSheets");
        var hit=Val<MeshRenderer[]>(rig,"laserContact");
        var launch=Val<MeshRenderer[]>(rig,"laserLaunch");
        var block=new MaterialPropertyBlock();
        float maxTravelError=0f;
        for(int focus=0;focus<6;focus++)
        {
            op.Click("_Target"+focus);
            var wait=Wait(1.7f);while(wait.MoveNext())yield return null;
            for(int i=0;i<2;i++)
            {
                sheet[i].GetPropertyBlock(block);
                float reach=block.GetFloat("_Reach");
                Vector3 contact=hit[i].transform.position, axis=pivot[i].forward;
                maxTravelError=Mathf.Max(maxTravelError,Vector3.Distance(pivot[i].position+axis*reach,contact));
                Require(reach>1 && launch[i].enabled && hit[i].enabled,"missing launch/hit or reach for target "+focus+" laser "+i);
                RaycastHit result;
                bool onReceiver=Physics.Raycast(contact-axis*.16f,axis,out result,.33f,1<<11,QueryTriggerInteraction.Ignore);
                Require(onReceiver && result.collider.name.StartsWith("Beam receiver"),"laser target "+focus+" collider "+(onReceiver?result.collider.name:"missing"));
            }
            if(focus==0 || focus==1 || focus==3 || focus==4)
            {
                Vector3 eye=focus==1 || focus==4?new Vector3(7.3f,1.69f,-2.6f):new Vector3(0,1.66f,-6.45f);
                Vector3 aim=focus==4?new Vector3(0,4.8f,1f):new Vector3(0,3.1f,3.65f);
                PrismPlayCheck.Capture("arena-laser-target-"+focus,eye,aim,focus==4?74:58,width:1280);
            }
        }
        Require(maxTravelError<.075f,"terminal hit marker drift "+maxTravelError);
        report.Add("PASS all 6 laser target buttons × 2 real axes, lit launch + physical receiving surface; maximum endpoint drift "+maxTravelError.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+" m.");
    }

    static IEnumerator WireTest(UdonBehaviour desk,UdonBehaviour receiver,List<string> report)
    {
        var texture=new Texture2D(256,144,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        int[] f=new int[32]; f[1]=255;f[2]=80;f[3]=76;f[6]=128;
        f[10]=4;f[11]=3;f[13]=86;f[14]=65;f[15]=76;f[16]=1;f[17]=4;
        f[21]=22;f[22]=88;f[23]=70;f[24]=8;f[25]=1;f[29]=1;f[30]=90;
        receiver.SetProgramVariable("testSource",texture);
        try
        {
            for(int version=1;version<=4;version++)
            {
                f[4]=version;
                f[27]=version==1?0:222;
                f[24]=version<3?8:72;
                f[28]=version<4?2:2|(2<<3)|(3<<6);
                f[5]=(Val<int>(receiver,"lastSequence")+1)&255;
                PrismPlayCheck.DrawPacket(texture,f,version%2==0,false);
                double until=Time.realtimeSinceStartupAsDouble+2;
                while(Val<int>(receiver,"lastSequence")!=f[5] && Time.realtimeSinceStartupAsDouble<until)yield return null;
                Require(Val<int>(receiver,"lastSequence")==f[5] && Val<int>(desk,"outShape")==8 && Val<int>(desk,"outDance")==2 &&
                    Val<int>(desk,"outSpotFlags")==f[27] && Val<int>(desk,"outFx")== (version<3?0:4),"PL"+version+" compatibility or shared fields");
                if(version==4)Require(Val<int>(desk,"outArenaPattern")==2 && Val<int>(desk,"outArenaDensity")==3,"PL4 packed control fields");
            }
            int last=Val<int>(receiver,"lastSequence");
            f[5]=(last+1)&255;f[28]=2|(6<<3)|(3<<6);PrismPlayCheck.DrawPacket(texture,f,false,false);
            var wait=Wait(.32f);while(wait.MoveNext())yield return null;
            Require(Val<int>(receiver,"lastSequence")==last,"invalid PL4 pattern 6 accepted");
            f[28]=2|(5<<3)|(2<<6);PrismPlayCheck.DrawPacket(texture,f,false,true);
            wait=Wait(.32f);while(wait.MoveNext())yield return null;
            Require(Val<int>(receiver,"lastSequence")==last,"corrupted PL4 CRC accepted");
            report.Add("PASS real production GPU+Udon decoder: PL1–4, both raster orientations, independent cast/FX/dance fields; rejected reserved pattern and bad CRC.");
        }
        finally {receiver.SetProgramVariable("testSource",null);Object.DestroyImmediate(texture);}
        var stale=Wait(1.65f);while(stale.MoveNext())yield return null;
    }
}


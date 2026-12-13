using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UdonSharp;
using VRC.SDKBase;
using VRC.Udon;
using Object = UnityEngine.Object;

internal static class PrismPerformerCheck
{
    static readonly Vector3 Eye = new Vector3(.25f, 2.48f, -8.25f);
    static readonly Vector3 Subject = new Vector3(0, 2.25f, 3.2f);
    const float Fov = 39f;
    const int ImageWidth = 1600;

    static void Expect(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Encore performer check: " + detail);
    }

    static Vector3 Mark(int count, int slot)
    {
        float[] pitch = {0,0,3.6f,2.65f,0,2.3f};
        return new Vector3((slot - (count - 1) * .5f) * pitch[count], 2.04f, 3.2f);
    }

    sealed class Source
    {
        internal Texture2D texture;
        internal UdonBehaviour receiver;
        internal int[] values;
        double next;

        internal void Write(bool force = false)
        {
            if (!force && Time.realtimeSinceStartupAsDouble < next) return;
            next = Time.realtimeSinceStartupAsDouble + .14;
            values[5] = ((int)receiver.GetProgramVariable("lastSequence") + 1) & 255;
            // A real video keeps one raster orientation for the whole take.
            // The independent twelve-pattern test exercises both orientations.
            PrismPlayCheck.DrawPacket(texture, values, false, false);
        }

        internal IEnumerator Settle(double seconds)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + seconds;
            do { Write(); yield return null; } while (Time.realtimeSinceStartupAsDouble < deadline);
        }
    }

    public static IEnumerator Run(Camera camera, string qa, UdonBehaviour desk, UdonBehaviour receiver)
    {
        var performer = Object.FindObjectsOfType<UdonBehaviour>().FirstOrDefault(b =>
        {
            var program = b.programSource as UdonSharpProgramAsset;
            return program && program.sourceCsScript && program.sourceCsScript.GetClass() == typeof(PrismPerformerRig);
        });
        Expect(performer && performer.HasDoneStart, "running scene performer behaviour missing");
        var lamps = (Light[])performer.GetProgramVariable("lamps");
        var shafts = (Transform[])performer.GetProgramVariable("shafts");
        var pools = (Transform[])performer.GetProgramVariable("pools");
        Expect(lamps.Length == 5 && shafts.Length == 5 && pools.Length == 5, "physical fixture array size");
        var report = new List<string> { "Actual ClientSim single player, PL2 GPU readback, Unity spotlights. Group photographs use temporary 1.60 m figures." };
        string reportPath = Path.Combine(qa, "encore-performers.txt");
        var mats = new List<Material>();
        var figures = new GameObject[5];
        var src = new Source
        {
            receiver = receiver,
            texture = new Texture2D(256, 144, TextureFormat.RGBA32, false) {filterMode=FilterMode.Point},
            values = new int[32]
        };
        var local = Networking.LocalPlayer;
        var original = local.GetPosition();
        var rotation = local.GetRotation();
        try
        {
            MatchTest(performer, report);
            for (int i=0; i<figures.Length; i++)
            {
                figures[i] = new GameObject("Temporary measurement performer " + (i+1));
                PrismVenueCheck.BuildProxy(figures[i].transform, mats);
            }
            int[] frame = src.values;
            frame[1]=255; frame[2]=80; frame[3]=76; frame[4]=2; frame[6]=128;
            frame[10]=2; frame[13]=91; frame[14]=52; frame[15]=50; frame[16]=2;
            frame[21]=22; frame[22]=88; frame[25]=1;
            receiver.SetProgramVariable("testSource",src.texture);
            var status = (UnityEngine.UI.Text)receiver.GetProgramVariable("transportStatus");
            int[] counts = {1,2,3,5};
            for (int group=0; group<counts.Length; group++)
            {
                int count = counts[group];
                frame[27] = 128 | (group << 1);
                for(int i=0; i<figures.Length; i++)
                {
                    figures[i].SetActive(i<count);
                    if(i<count) figures[i].transform.position = performer.transform.TransformPoint(Mark(count,i) - Vector3.up * 1.24f);
                }
                src.Write(true);
                var settle = src.Settle(.95);
                while(settle.MoveNext()) yield return null;
                Expect((int)desk.GetProgramVariable("outSpotFlags")==frame[27] && status.text.Contains("PL2"), "PL2 source or HUD mismatch");
                Expect((int)performer.GetProgramVariable("activeCount")==count, "wrong active formation "+count);
                float maxAxis=0, maxPool=0;
                for (int i=0; i<5; i++)
                {
                    bool expected=i<count;
                    Expect(lamps[i].enabled==expected && shafts[i].GetComponent<MeshRenderer>().enabled==expected &&
                        pools[i].GetComponent<MeshRenderer>().enabled==expected, "lamp, shaft, pool gate for count "+count+" slot "+i);
                    if (!expected) continue;
                    var aim=performer.transform.TransformPoint(Mark(count,i));
                    var axis=(aim-lamps[i].transform.position).normalized;
                    maxAxis=Mathf.Max(maxAxis,Vector3.Angle(axis,lamps[i].transform.forward),Vector3.Angle(axis,shafts[i].forward));
                    var floor=performer.transform.TransformPoint(new Vector3(0,.819f,0));
                    var hit=lamps[i].transform.position + axis*((floor.y-lamps[i].transform.position.y)/axis.y);
                    maxPool=Mathf.Max(maxPool,Vector3.Distance(hit,pools[i].position));
                    Expect(lamps[i].type==LightType.Spot && lamps[i].intensity>2f, "real spotlight gain "+i);
                }
                Expect(maxAxis<.45f && maxPool<.055f,"fixed cone or deck pool geometry, "+maxAxis+" deg, "+maxPool+" m");
                report.Add(string.Format(CultureInfo.InvariantCulture,"PASS {0} performer(s), {0} real lamps/cones/pools, worst optical axis {1:F3} deg, floor footprint error {2:F3} m.",count,maxAxis,maxPool));
                if(count>=3) MeasureImage(camera,count,lamps,figures,report);
            }
            frame[27]=128|6|(3<<3);
            src.Write(true);
            var wait = src.Settle(.85);
            while(wait.MoveNext()) yield return null;
            Expect((int)performer.GetProgramVariable("activeSolo")==3 && lamps[2].enabled &&
                lamps.Count(l=>l.enabled)==1, "only physical slot 3 should remain after the solo fade");
            PrismPlayCheck.Capture("encore-performers-solo",Eye,Subject,Fov);
            report.Add("PASS solo 3 of 5, the third physical lamp alone stays lit.");
            double movieStart=Time.realtimeSinceStartupAsDouble;
            var clip = PrismClip.Record(camera,qa,Eye,Subject,Fov,"encore-performer-frames",4.9,() =>
            {
                src.values[27]=Time.realtimeSinceStartupAsDouble-movieStart<2.1 ? 128|6|(3<<3) : 128|6;
                src.Write();
            });
            while(clip.MoveNext()) yield return clip.Current;
            foreach(var figure in figures) figure.SetActive(false);
            frame[27]=128|6|64; src.Write(true);
            local.TeleportTo(performer.transform.TransformPoint(new Vector3(-4.6f,.86f,3.2f)),rotation);
            wait=src.Settle(1.75);while(wait.MoveNext()) yield return null;
            int[] enrolled=(int[])performer.GetProgramVariable("roster");
            int index=Array.IndexOf(enrolled,local.playerId,6,5)-6;
            Expect(index>=0 && (bool)performer.GetProgramVariable("following"),"real local player not enrolled in five-person row");
            var before=lamps[index].transform.forward;
            local.TeleportTo(performer.transform.TransformPoint(new Vector3(1.35f,.86f,4.15f)),rotation);
            wait=src.Settle(1.35);while(wait.MoveNext()) yield return null;
            enrolled=(int[])performer.GetProgramVariable("roster");
            var feet=local.GetPosition();var head=local.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
            var delta=head-feet;
            var chest=feet+(delta.y>.2f && delta.y<4.5f && delta.sqrMagnitude<24f ? .82f*delta : Vector3.up*1.24f);
            float followAxis=Vector3.Angle(chest-lamps[index].transform.position,lamps[index].transform.forward);
            Expect(enrolled[6+index]==local.playerId && Vector3.Angle(before,lamps[index].transform.forward)>12f &&
                followAxis<2.5f,"single ClientSim player did not keep slot / reach chest: "+followAxis);
            local.TeleportTo(original,rotation);
            wait=src.Settle(1.7);while(wait.MoveNext()) yield return null;
            enrolled=(int[])performer.GetProgramVariable("roster");
            var fixedAim=performer.transform.TransformPoint(Mark(5,index));
            Expect(enrolled[6+index]==-1 && Vector3.Angle(fixedAim-lamps[index].transform.position,lamps[index].transform.forward)<.6f,
                "departed performer did not release slot or restore fixed mark");
            report.Add(string.Format(CultureInfo.InvariantCulture,"PASS one real ClientSim player, slot {0} retained across stage, chest error {1:F3} deg. Exit restored fixed stage mark.",index+1,followAxis));
            frame[4]=3;frame[24]=(5<<4)|9;frame[27]=128|6|(3<<3)|64;src.Write(true);
            wait=src.Settle(.5);while(wait.MoveNext())yield return null;
            Expect(status.text.Contains("PL3") && (int)desk.GetProgramVariable("outShape")==9 &&
                (int)desk.GetProgramVariable("outFx")==5 &&
                (int)performer.GetProgramVariable("activeSolo")==3,"PL3 effect bits corrupted shape or group");
            frame[27]=0;src.Write(true);
            wait=src.Settle(.5);while(wait.MoveNext())yield return null;
            Expect(lamps.All(l=>!l.enabled) && (int)desk.GetProgramVariable("outShape")==9 &&
                (int)desk.GetProgramVariable("outFx")==5,
                "effects-only PL3 left performer spots on");
            report.Add("PASS PL3 mask 5 / shape 9 with five performers and solo 3; effects-only PL3 released the dedicated spots.");
            frame[24]=0;
            frame[4]=1;frame[27]=0;src.Write(true);
            wait=src.Settle(.5);while(wait.MoveNext())yield return null;
            Expect(status.text.Contains("PL1") && (int)desk.GetProgramVariable("outSpotFlags")==0 &&
                (int)desk.GetProgramVariable("outFx")==0 &&
                lamps.All(l => !l.enabled), "legacy PL1 failed to deactivate cast feature or correct protocol display");
            report.Add("PASS old PL1 frame restored ordinary lighting and released dedicated performer spots. Multi-client cast was not measured.");
            var console=LocalConsole(desk,performer,src,report);
            while(console.MoveNext()) yield return console.Current;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-prism-concert")>=0) {
                var concert=PrismConcertFilm.Record(camera,qa,desk,figures);
                while(concert.MoveNext()) yield return concert.Current;
            }
            report.Add("VERDICT PASS");
        }
        finally
        {
            local.TeleportTo(original,rotation);
            receiver.SetProgramVariable("testSource",null);
            Object.DestroyImmediate(src.texture);
            foreach(var figure in figures) if(figure) Object.DestroyImmediate(figure);
            foreach(var material in mats) if(material) Object.DestroyImmediate(material);
            File.WriteAllLines(reportPath,report);
        }
    }

    static IEnumerator LocalConsole(UdonBehaviour desk, UdonBehaviour performer, Source src, List<string> report)
    {
        var board=GameObject.Find("Cast and effects console").GetComponent<Canvas>();
        var buttons=board.GetComponentsInChildren<UnityEngine.UI.Button>().ToDictionary(b=>b.name.Substring(3));
        var clicked=new HashSet<string>();
        Action<string> press=name=>
        {
            var button=buttons[name];
            Expect(button.onClick.GetPersistentTarget(0)==desk && button.onClick.GetPersistentMethodName(0)=="SendCustomEvent","wrong cast console binding "+name);
            var args=new UnityEditor.SerializedObject(button).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            Expect(args.arraySize==1 && args.GetArrayElementAtIndex(0).FindPropertyRelative("m_Arguments.m_StringArgument").stringValue==name,"wrong cast event "+name);
            PrismPlayCheck.Click(button,name);clicked.Add(name);
        };
        var fx=Object.FindObjectsOfType<UdonBehaviour>().FirstOrDefault(b=>
        {
            var program=b.programSource as UdonSharpProgramAsset;
            return program && program.sourceCsScript && program.sourceCsScript.GetClass()==typeof(PrismStageEffects);
        });
        Expect(fx && fx.HasDoneStart,"stage effects behaviour and Udon startup");
        var banks=(MeshRenderer[])fx.GetProgramVariable("banks");
        Expect(banks.Length==4 && banks.All(b=>b && b.sharedMaterial && b.sharedMaterial.shader.isSupported),"four supported FX shaders");
        press("_InputLocal");
        Expect(!(bool)desk.GetProgramVariable("externalMode"),"会場卓を使う did not select world console");
        for(int g=0;g<4;g++)
        {
            int count=g==3?5:g+1;
            press("_Cast"+count);
            Expect(((int)desk.GetProgramVariable("outSpotFlags")&6)==g*2,"cast button "+count);
        }
        for(int i=1;i<=5;i++)
        {
            press("_Member"+i);
            Expect((((int)desk.GetProgramVariable("outSpotFlags")>>3)&7)==i,"solo key "+i);
        }
        press("_Everyone");
        int previous=(int)desk.GetProgramVariable("outSpotFlags");
        press("_SpotTrack");
        Expect((int)desk.GetProgramVariable("outSpotFlags")==(previous^64),"follow key");
        press("_SpotToggle");
        Expect((((int)desk.GetProgramVariable("outSpotFlags"))&128)==0,"cast on/off key");
        press("_SpotToggle");
        foreach(var entry in new[]{
            new[]{"_ShapeNext","_ShapeBack","outShape"},new[]{"_FilmMore","_FilmLess","outFill"},
            new[]{"_LowMore","_LowLess","outMin"},new[]{"_HighMore","_HighLess","outMax"}})
        {
            int prior=(int)desk.GetProgramVariable(entry[2]);
            press(entry[0]);int high=(int)desk.GetProgramVariable(entry[2]);
            press(entry[1]);int low=(int)desk.GetProgramVariable(entry[2]);
            Expect(high!=low || high!=prior,"optical controls did not change "+entry[2]);
        }
        int priorDance=(int)desk.GetProgramVariable("outDance");
        press("_OrbitNext");
        Expect((int)desk.GetProgramVariable("outDance")!=priorDance,"rotation switch");
        int priorPeriod=(int)desk.GetProgramVariable("outTurn");
        press("_PeriodNext");
        Expect((int)desk.GetProgramVariable("outTurn")!=priorPeriod,"turn period switch");
        int fxMask=(int)desk.GetProgramVariable("outFx");
        for(int i=0;i<4;i++)if((fxMask&(1<<i))!=0)press("_Fx"+i);
        for(int i=0;i<4;i++)
        {
            press("_Fx"+i);
            var wait=src.Settle(.17);while(wait.MoveNext())yield return null;
            Expect((int)desk.GetProgramVariable("outFx")==(1<<i) && banks.Count(r=>r.enabled)==1 && banks[i].enabled,"FX actual renderer "+i);
            const int width=960;
            var on=PrismPlayCheck.Capture("encore-fx-"+(i+1),Eye,Subject,Fov,default,width);
            Color32[] off;
            try {banks[i].enabled=false;off=PrismPlayCheck.Capture(null,Eye,Subject,Fov,default,width);}
            finally {banks[i].enabled=true;}
            int changed=0;
            for(int j=0;j<on.Length;j++)if(Math.Abs(on[j].r-off[j].r)+Math.Abs(on[j].g-off[j].g)+Math.Abs(on[j].b-off[j].b)>10)changed++;
            Expect(changed>30,"FX "+i+" no visible pixels ("+changed+")");
            report.Add("PASS "+banks[i].name+": world key → actual renderer; "+changed+" changed pixels at 960x540.");
            press("_Fx"+i);
        }
        for(int i=0;i<4;i++)press("_Fx"+i);
        PrismPlayCheck.Click("_Blackout");
        var settle=src.Settle(.25);while(settle.MoveNext())yield return null;
        var physical=(Light[])performer.GetProgramVariable("lamps");
        Expect(banks.All(r=>!r.enabled) && physical.All(l=>!l.enabled),"blackout left a real effect or performer spot on");
        PrismPlayCheck.Click("_Restore");
        settle=src.Settle(.4);while(settle.MoveNext())yield return null;
        Expect(banks.All(r=>r.enabled),"restore failed to light independently saved FX");
        var rt=(RectTransform)board.transform;var center=rt.TransformPoint(rt.rect.center);
        var corners=new Vector3[4];rt.GetWorldCorners(corners);
        float distance=Vector3.Distance(corners[0],corners[1])*.58f/Mathf.Tan(18f*Mathf.Deg2Rad);
        PrismPlayCheck.Capture("encore-world-console",center-rt.forward*distance,center,36,rt.up);
        press("_InputVideo");
        settle=src.Settle(.22);while(settle.MoveNext())yield return null;
        Expect((bool)desk.GetProgramVariable("externalMode") && (int)desk.GetProgramVariable("outFx")==0,"return to external source");
        Expect(clicked.Count==buttons.Count,"cast/FX console click coverage: "+clicked.Count+"/"+buttons.Count);
        report.Add("PASS all "+clicked.Count+" cast/FX/optics buttons via first-hit EventSystem and physics rays, local/remote selection, actual blackout and restore.");
    }

    static void MatchTest(UdonBehaviour rig,List<string> report)
    {
        Action<int[],float[]> enroll = (ids,xs) =>
        {
            var buffer=new int[24]; var points=new Vector3[24];
            Array.Copy(ids,buffer,ids.Length);
            for(int i=0;i<xs.Length;i++)points[i]=new Vector3(xs[i],.8f,3.2f);
            rig.SetProgramVariable("candidateIds",buffer);
            rig.SetProgramVariable("candidatePoints",points);
            rig.SetProgramVariable("candidateCount",ids.Length);
            rig.SendCustomEvent("_MatchRoster");
        };
        enroll(Array.Empty<int>(),Array.Empty<float>());
        enroll(new[]{54,53,51,55,52},new[]{2.3f,0f,-4.6f,4.6f,-2.3f});
        int[] assigned = (int[])((int[])rig.GetProgramVariable("roster")).Clone();
        Expect(assigned.SequenceEqual(new[]{53,52,54,52,53,54,51,52,53,54,55}), "nearest assignment of all four rows");
        enroll(new[]{52,55,51,53,54},new[]{2.3f,-4.6f,4.6f,0f,-2.3f});
        Expect(assigned.SequenceEqual((int[])rig.GetProgramVariable("roster")), "crossing or ordering reassigned an enrolled ID");
        enroll(new[]{52,55,51,66,54},new[]{2.3f,-4.6f,4.6f,0f,-2.3f});
        Expect(((int[])rig.GetProgramVariable("roster")).Skip(6).SequenceEqual(new[]{51,52,66,54,55}), "departed slot was not replaced");
        enroll(Array.Empty<int>(),Array.Empty<float>());
        Expect(((int[])rig.GetProgramVariable("roster")).All(n=>n==-1),"vacated cast not cleared");
        enroll(new[]{29,21},new[]{0f,0f});
        Expect(((int[])rig.GetProgramVariable("roster"))[0]==21,"equal-distance ID tie must be deterministic");
        enroll(Array.Empty<int>(),Array.Empty<float>());
        report.Add("PASS synthetic candidate list to real Udon matcher: independent 1/2/3/5 row offsets 0/1/3/6; closest, tie, reorder/cross, leave/replacement, vacant.");
    }

    static void MeasureImage(Camera camera,int count,Light[] lamps,GameObject[] figures,List<string> report)
    {
        string file="encore-performers-"+count;
        Color32[] lit=PrismPlayCheck.Capture(file,Eye,Subject,Fov);
        Color32[] dark;
        try
        {
            for(int i=0;i<count;i++)lamps[i].enabled=false;
            dark=PrismPlayCheck.Capture(null,Eye,Subject,Fov);
        }
        finally {for(int i=0;i<count;i++)lamps[i].enabled=true;}
        float dimmest=255, brightest=0, minLift=255;
        var data=new List<string>();
        for(int i=0;i<count;i++)
        {
            var origin=figures[i].transform.position;
            var shirt=camera.WorldToViewportPoint(origin+new Vector3(0,1.10f,-.114f));
            var face=camera.WorldToViewportPoint(origin+new Vector3(0,1.49f,-.095f));
            float light=Luma(lit,shirt), unlit=Luma(dark,shirt), skin=Luma(lit,face);
            dimmest=Mathf.Min(dimmest,skin);brightest=Mathf.Max(brightest,light);minLift=Mathf.Min(minLift,light-unlit);
            data.Add(string.Format(CultureInfo.InvariantCulture,"{0} shirt {1:F1}/{2:F1}, face {3:F1}",i+1,light,unlit,skin));
        }
        report.Add("Audience render "+count+"; mean 5x5 Rec.709 code value /255; dedicated real lights enabled/disabled: "+string.Join(" | ",data));
        Expect(dimmest>18f && brightest<253f && minLift>.4f,"faces or white shirts do not receive measurable physical light: "+string.Join(" | ",data));
    }

    static float Luma(Color32[] pixels,Vector3 uv)
    {
        int h=pixels.Length/ImageWidth;
        int x=Mathf.Clamp((int)(uv.x*ImageWidth),2,ImageWidth-3),y=Mathf.Clamp((int)(uv.y*h),2,h-3);
        float sum=0;
        for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++)
        {
            var c=pixels[(y+dy)*ImageWidth+x+dx];sum+=.2126f*c.r+.7152f*c.g+.0722f*c.b;
        }
        return sum/25f;
    }
}


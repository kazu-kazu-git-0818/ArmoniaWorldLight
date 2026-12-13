using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Optional repeatable player check. Supply -prism-check and an output directory to the Windows player.
public class StudioCheck : MonoBehaviour
{
    string folder;
    bool visuals;
    StudioLink desk;
    readonly List<string> log=new List<string>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-prism-check");
        bool visual=false;
        if(i<0){i=Array.IndexOf(args,"-prism-view-check");visual=true;}
        if(i<0 || i+1>=args.Length)return;
        var probe=new GameObject("Player integration check").AddComponent<StudioCheck>();
        probe.visuals=visual;probe.folder=Path.GetFullPath(args[i+1]);Directory.CreateDirectory(probe.folder);
    }
    void Record(string line){log.Add(line);File.WriteAllLines(Path.Combine(folder,"studio-check.txt"),log.ToArray());}
    void Check(bool good,string label){Record((good?"PASS ":"FAIL ")+label);}
    void Click(int x,int y)
    {
        float sc=Mathf.Min(Screen.width/1440f,Screen.height/810f);
        var pos=new Vector2(Screen.width/2f+(x-720)*sc,Screen.height/2f+(405-y)*sc);
        var e=new PointerEventData(EventSystem.current){position=pos,button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(e,hits);
        if(hits.Count==0){Check(false,"no UI hit "+x+","+y);return;}
        var hit=hits[0].gameObject;
        var button=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
        if(button==null){Check(false,"no handler "+hit.name);return;}
        ExecuteEvents.Execute(button,e,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(button,e,ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(button,e,ExecuteEvents.pointerClickHandler);
    }
    IEnumerator Shot(string file)
    {
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,file+".png"));yield return null;
    }
    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(1.5f);
        desk=FindObjectOfType<StudioLink>();Check(desk!=null && desk.Program!=null,"Windows Unity player rendered a stage RenderTexture.");
        if(desk==null)yield break;
        if(visuals)
        {
            Click(948,250);yield return new WaitForSecondsRealtime(.3f);yield return Shot("studio-easy");
            Click(1150,103);Click(1082,261);Click(215,633);yield return new WaitForSecondsRealtime(.3f);yield return Shot("studio-laser");
            Click(293,633);yield return new WaitForSecondsRealtime(.3f);yield return Shot("studio-overhead");
            Click(371,633);yield return new WaitForSecondsRealtime(.3f);yield return Shot("studio-side");
            yield return new WaitForSecondsRealtime(.5f);Application.Quit();yield break;
        }
        // Change cue and output using actual screen coordinates and the first UI raycast hit.
        Click(948,250);yield return null;Check(desk.show.Get(10)==4,"Chorus pad selected PL1 cue 4.");
        Click(1090,32);yield return null;Check(desk.show.Get(27)==1,"Master blackout engaged.");
        Click(1090,32);yield return null;Check(desk.show.Get(27)==0,"Master restored.");
        Click(1318,33);yield return null;Check(desk.Active,"Start output opened HLS.");
        float until=Time.unscaledTime+32;
        while(Time.unscaledTime<until && !(desk.Signal && desk.ReceivedPackets>=5))yield return null;
        Check(desk.Signal && desk.ReceivedCue==4,"Unity HLS loopback actual received cue "+desk.ReceivedCue+" packets "+desk.ReceivedPackets+" | "+desk.Status);
        yield return Shot("studio-easy");
        Click(1150,103);yield return null;Click(1082,261);yield return null;Check(desk.show.Get(24)==5,"Curtain pad changed morphology 5.");
        until=Time.unscaledTime+15;
        while(Time.unscaledTime<until && desk.ReceivedShape!=5)yield return null;
        Check(desk.Signal && desk.ReceivedShape==5,"H.264 reflected the changed fan after transport latency.");
        Click(215,633);yield return null;
        yield return Shot("studio-laser");
        Click(293,633);yield return null;yield return Shot("studio-overhead");
        Click(371,633);yield return null;yield return Shot("studio-side");
        Click(137,633);yield return null;
        Click(471,101);yield return null;yield return Shot("studio-signal");
        Click(360,101);yield return null;yield return Shot("studio-vj");
        Click(1329,103);yield return null;
        var fields=FindObjectsOfType<InputField>();
        foreach(var f in fields)if(f.name=="受信URL") f.text=desk.Url;
        Click(962,641);yield return null;
        until=Time.unscaledTime+18;while(Time.unscaledTime<until && !(desk.MonitorOnly&&desk.Signal)) yield return null;
        Check(desk.MonitorOnly&&desk.Signal,"External monitoring mode decoded the live HLS independently.");
        yield return Shot("studio-routing");
        Click(1140,641);yield return null;Check(!desk.MonitorOnly,"Returned to desk preview.");
        Click(249,101);Click(971,103);yield return null;
        Click(948,250);yield return null;
        Record("Finished. HLS stays on for native world connection.");
    }
}

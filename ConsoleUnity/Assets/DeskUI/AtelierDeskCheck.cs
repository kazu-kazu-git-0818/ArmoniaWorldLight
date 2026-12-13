using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Run against a built Windows player. All button checks go through its live Canvas raycaster.
public sealed partial class AtelierDeskCheck : MonoBehaviour
{
    StudioLink desk;
    string output,temporary;
    readonly StringBuilder notes=new StringBuilder();
    readonly List<RaycastResult> hits=new List<RaycastResult>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        string[] args=Environment.GetCommandLineArgs();
        int n=Array.IndexOf(args,"-armonia-desk-check");
        bool armonia=n>=0;
        if(!armonia)n=Array.IndexOf(args,"-prism-atelier-check");
        bool conductor=false;
        if(n<0){n=Array.IndexOf(args,"-conductor-desk-check");conductor=n>=0;}
        bool focus=false;
        if(n<0){n=Array.IndexOf(args,"-focus-desk-check");focus=n>=0;}
        bool palettes=false;
        if(n<0){n=Array.IndexOf(args,"-palette-desk-check");palettes=n>=0;}
        bool wash=false;
        if(n<0){n=Array.IndexOf(args,"-wash-desk-check");wash=n>=0;}
        bool programmer=false;
        if(n<0){n=Array.IndexOf(args,"-programmer-desk-check");programmer=n>=0;}
        if(n<0 || n+2>=args.Length)return;
        var check=new GameObject("Atelier operator acceptance").AddComponent<AtelierDeskCheck>();
        check.programmerCheck=programmer;
        check.washCheck=wash;check.paletteCheck=palettes;check.focusCheck=focus;check.conductorCheck=conductor;check.armoniaCheck=armonia;check.output=args[n+1];check.temporary=args[n+2];
    }
    IEnumerator Start()
    {
        Directory.CreateDirectory(output);Directory.CreateDirectory(temporary);
        desk=FindObjectOfType<StudioLink>();
        float deadline=Time.realtimeSinceStartup+30;
        while(Key("Workspace 15")==null && Time.realtimeSinceStartup<deadline)yield return null;
        yield return null;yield return new WaitForSecondsRealtime(.35f);
        bool filmCheck=programmerCheck && Array.IndexOf(Environment.GetCommandLineArgs(),"-encore-film")>=0;
        bool playbackCheck=programmerCheck && Array.IndexOf(Environment.GetCommandLineArgs(),"-playback-check")>=0;
        if(!filmCheck && !playbackCheck){Press("Workspace 15");yield return null;}
        var test=playbackCheck?RunPlaybackCheck():filmCheck?RunEncoreFilm():programmerCheck && Array.IndexOf(Environment.GetCommandLineArgs(),"-show-desk")>=0?RunShowDesk():programmerCheck && Array.IndexOf(Environment.GetCommandLineArgs(),"-ensemble-cue")>=0?RunEnsemble():programmerCheck && Array.IndexOf(Environment.GetCommandLineArgs(),"-fixture-rows")>=0?RunFixtureRows():programmerCheck && Array.IndexOf(Environment.GetCommandLineArgs(),"-executor-keys")>=0?RunExecutorKeys():programmerCheck && Array.IndexOf(Environment.GetCommandLineArgs(),"-cuelab-fixtures")>=0?RunFixtureDesk():programmerCheck?RunProgrammer():washCheck?RunWashDesk():paletteCheck?RunPaletteShelf():focusCheck?RunFocus():conductorCheck?RunConductor():armoniaCheck?RunArmonia():Run();
        while(true)
        {
            bool more;
            try{more=test.MoveNext();}
            catch(Exception ex)
            {
                notes.AppendLine("FAIL "+ex);Finish(2);yield break;
            }
            if(!more)break;
            yield return test.Current;
        }
        Finish(0);
    }
    void Finish(int code)
    {
        File.WriteAllText(Path.Combine(output,"StudioAcceptance.txt"),(code==0?"PASS":"FAIL")+" / "+
            Application.productName+" / Unity "+Application.unityVersion+Environment.NewLine+notes);
        Application.Quit(code);
    }
    static Button Key(string name) {return FindObjectsOfType<Button>().SingleOrDefault(b=>b.name==name);}
    void Require(bool good,string detail)
    {
        if(!good)throw new InvalidOperationException(detail);
        notes.AppendLine(detail);
    }
    PointerEventData Pointer(RectTransform r,float at=.5f)
    {
        Canvas.ForceUpdateCanvases();
        Vector2 pos=RectTransformUtility.WorldToScreenPoint(null,r.TransformPoint(r.rect.xMin+at*r.rect.width,r.rect.center.y,0));
        var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=pos};
        hits.Clear();EventSystem.current.RaycastAll(e,hits);
        if(hits.Count==0 || !hits[0].gameObject.transform.IsChildOf(r))
            throw new InvalidOperationException("Blocked hit area on "+r.name+" at "+pos+" on "+Screen.width+"x"+Screen.height+
                " by "+(hits.Count==0?"nothing":hits[0].gameObject.name));
        return e;
    }
    void Press(string name)
    {
        var button=Key(name);
        if(!button || !button.interactable)throw new InvalidOperationException("Missing or disabled "+name);
        var e=Pointer((RectTransform)button.transform);
        ExecuteEvents.Execute(button.gameObject,e,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(button.gameObject,e,ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(button.gameObject,e,ExecuteEvents.pointerClickHandler);
    }
    void Enter(string name,string text)
    {
        var field=FindObjectsOfType<InputField>().Single(f=>f.name==name);
        var e=Pointer((RectTransform)field.transform);
        ExecuteEvents.Execute(field.gameObject,e,ExecuteEvents.pointerClickHandler);
        field.text=text;field.onEndEdit.Invoke(text);field.DeactivateInputField();
    }
    IEnumerator Run()
    {
        Require(Application.productName=="ArmoniaWorldLight","Separate Atelier user profile");
        Press("EASY");Press("即時");Press("Song venue 1");Press("Song section 2");Press("後方");
        yield return new WaitForSecondsRealtime(2);
        Press("Response profile 1");
        Require(desk.show.GetInfluence(0)==48 && desk.show.GetInfluence(3)==70,"Easy soft recipe applied");
        Press("個別に調整 ›");yield return null;
        Press("Response less 0");Press("Response more 0");
        Require(desk.show.GetInfluence(0)==48,"One-percent nudge down and back");
        Enter("Response value 3","41");Require(desk.show.GetInfluence(3)==41,"Typed exact halo trim");
        Press("直前の調整に戻す");Require(desk.show.GetInfluence(3)==70,"Undo exact edit");
        var slider=FindObjectsOfType<PrismResponseSlider>().Single(s=>s.name=="Response fader 1");
        var e=Pointer((RectTransform)slider.transform,.31f);
        slider.OnPointerDown(e);
        e=Pointer((RectTransform)slider.transform,.63f);
        slider.OnDrag(e);slider.OnPointerUp(e);
        Require(desk.show.GetInfluence(1)>=62 && desk.show.GetInfluence(1)<=65,"Real fader accepted drag");
        Press("直前の調整に戻す");Require(desk.show.GetInfluence(1)==58,"One undo restores entire drag");
        Press("Response profile 0");
        for(int ch=0;ch<4;ch++)Require(desk.show.GetInfluence(ch)==100,"Standard restores channel "+ch);

        var ui=FindObjectOfType<LiveDeskUI>();
        Press("MIDI");yield return null;Press("MIDI 反応調整");
        for(int ch=0;ch<4;ch++)ui.midi.Rehearse(0xb0 | ((28+ch)<<8) | ((38+ch*22)<<16));
        yield return null;yield return null;
        for(int ch=0;ch<4;ch++)
            Require(desk.show.GetInfluence(ch)==Mathf.RoundToInt((38+ch*22)*100f/127),"CC"+(28+ch)+" sets channel "+ch);
        Require(ui.qaMidiProfile,"MIDI queue test uses isolated profile");
        Press("Workspace 10");yield return null;
        int[] levels={72,86,34,49};
        for(int ch=0;ch<4;ch++)Enter("Response value "+ch,levels[ch].ToString());
        Capture("StudioResponse.jpg");
        Press("プリセットに保存 ›");yield return null;
        string path=Path.Combine(temporary,Guid.NewGuid().ToString("N")+".prismlook.json");
        Enter("プリセットファイル",path);Press("現在の照明を保存");
        Require(File.Exists(path),"Named file saved by preset screen");
        Press("Workspace 10");yield return null;Press("Response profile 0");
        Press("プリセットに保存 ›");yield return null;Press("ファイルを読込");
        for(int ch=0;ch<4;ch++)Require(desk.show.GetInfluence(ch)==levels[ch],"Named preset restores channel "+ch);
        Press("PRO");yield return null;Press("Workspace 1");yield return null;
        Require(Key("固定  ·  旋回を止める")!=null,"Pro motion workspace reachable");
        Press("EASY");yield return null;Press("即時");Press("Song section 2");
        yield return new WaitForSecondsRealtime(1.7f);
        Press("次の小節");Press("頭出し");Press("Song section 1");
        Require(desk.show.ReadCueStatus().Stage==5 && desk.show.ReadCueStatus().Pending==16,"Rear-view Easy shows chorus on program with verse on standby");
        Capture("StudioEasy.jpg");
        Press("予約取消  [Esc]");Require(desk.show.ReadCueStatus().Pending<0 && !desk.Active,"Cancel keeps live cue; no external output opened");
    }
    void Capture(string name)
    {
        // A headless player has no OS back buffer. Render its actual live Canvas with its actual program texture.
        var programCamera=FindObjectsOfType<Camera>().Single(c=>c.targetTexture==desk.Program);
        programCamera.Render();
        var canvas=desk.GetComponentInChildren<Canvas>();
        var previousMode=canvas.renderMode;var previousCamera=canvas.worldCamera;
        var camera=new GameObject("Player canvas capture").AddComponent<Camera>();
        camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
        camera.transform.position=new Vector3(0,0,-500);
        var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
        var active=RenderTexture.active;
        try
        {
            camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;
            Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
            var frame=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0);frame.Apply();
            File.WriteAllBytes(Path.Combine(output,name),frame.EncodeToJPG(95));Destroy(frame);
        }
        finally
        {
            canvas.worldCamera=previousCamera;canvas.renderMode=previousMode;camera.targetTexture=null;
            RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);Destroy(camera.gameObject);
            Canvas.ForceUpdateCanvases();
        }
    }
}

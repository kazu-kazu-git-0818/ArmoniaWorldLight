using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class AtelierDeskCheck
{
    IEnumerator RunPlaybackCheck()
    {
        var show=desk.show;
        if(desk.Rehearsal){
            Require(show.Get(6)==128 && show.ReadCueStatus().Stage==2 && !desk.Active,"Rehearsal opened to Expo chorus, 128 BPM, offline.");
            yield return new WaitForSecondsRealtime(.84f);
            Require(show.GetConductor(0)==79 && show.GetConductor(31)==3 && show.PaletteMatch==4,"Film base cue, cyan/coral, wash chase, spot and blind gates match.");
            Capture("Ready.jpg");
            Press("Playback go");yield return new WaitForSecondsRealtime(.76f);
            byte[] patch=show.FixtureRowsCopy();
            for(int i=0;i<6;i++)Require(patch[i*7+1]==50+i*16 && patch[i*7+3]==0 && patch[i*7+4]==255 && patch[i*7+5]==255,"Rehearsal M"+(i+1)+" cyan, pan "+(-40+i*16));
            Capture("Fan.jpg");
            Press("Playback go");yield return null;
            Require(!show.MatchesFixtureRows(patch),"Next GO wrapped to first recorded rehearsal cue.");
            yield break;
        }
        Press("即時");Press("Playback section 1");
        yield return new WaitForSecondsRealtime(.84f);
        Capture("Playback.jpg");
        Press("Playback slot 4");Press("Playback go");yield return null;
        Require(show.ActiveFocus==13,"GO applied the selected look.");
        Press("Playback go");yield return null;
        Require(show.ActiveFocus==20,"A second GO advanced to the next cue.");
        Press("Playback previous");Press("Playback previous");Press("Playback go");
        Require(show.ActiveFocus==13,"Previous selected the intended cue.");
        Press("Playback user");yield return null;
        Require(!Key("Playback go").interactable,"An empty stack cannot play.");
        Press("Playback factory");Press("Playback wash 3");Press("Playback color 3");
        Require(show.GetConductor(31)==3 && show.PaletteMatch==4,"Direct chase and colour reached the stage.");
        int bpm=show.Get(6);
        Enter("Playback BPM","143");
        Require(show.Get(6)==bpm && show.DraftTempo==143,"Editing BPM holds the active beat.");
        Press("Playback set");Require(show.Get(6)==143,"SET committed the new BPM.");
        int gate=show.GetConductor(0);
        Press("Playback gate 1");Require((show.GetConductor(0)^gate)==2,"Only the wash channel was muted.");
        Press("Playback gate 1");
        var slider=FindObjectsOfType<Slider>().Single(s=>s.name=="Playback fader 1");
        var pointer=Pointer((RectTransform)slider.transform);
        ExecuteEvents.Execute(slider.gameObject,pointer,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(slider.gameObject,pointer,ExecuteEvents.pointerUpHandler);
        Require(Mathf.Abs(show.GetSpectrum(1)-50)<=2,"The wash fader set the level via pointer.");
        Enter("Playback encoder 2","32");
        Require(show.GetSpectrum(21)==32,"Avatar light remained individually adjustable.");
        Press("Playback hold");Require((show.GetConductor(0)&128)!=0,"Motion hold worked.");
        Press("Playback hold");Press("Playback section 2");yield return new WaitForSecondsRealtime(.83f);
        Capture("Chorus.jpg");
        Press("Playback program");yield return null;
        Press("Patch family 1");Press("Patch selection 1");Press("Patch swatch 1");Press("Noise scene 3");
        Press("Program slot 2");Enter("Motion cue name","琥珀と水面");Press("Store motion cue");
        yield return null;
        Capture("Programmer.jpg");
        Press("Workspace 17");yield return null;
        Press("Playback user");yield return null;
        Press("Playback go");yield return null;
        Require(show.EnsembleCopy()[1]==255 && show.GetConductor(2)==12,"Custom stack skips blank slots and recalls fixture and noise data.");
        Press("Direct bank 1");yield return null;
        Press("Direct key 2");yield return null;
        Require(show.EnsembleCopy()[2]==166,"A3 restored the saved look.");
        Press("Direct edit");yield return null;
        Require(!Key("Direct key 2").interactable,"Assignment mode blocks playback in the persistent footer.");
        Press("Workspace 17");yield return null;
        Press("Direct bank 0");Press("Direct key 5");yield return null;
        Require(show.ReadCueStatus().Current==5,"Function keys still reach direct cues.");
        Press("暗転");Require(show.Get(27)!=0,"Global blackout engaged.");
        Press("暗転");Require(show.Get(27)==0,"Blackout released.");
        Press("Playback factory");Press("次の小節");Press("Playback set");
        Press("Playback slot 0");Press("Playback go");yield return null;
        Require(show.ReadCueStatus().Stack==0 && show.ActiveFocus!=0,"Bar GO staged the look without applying early.");
        Press("予約取消  [Esc]");Require(show.ReadCueStatus().Stack<0 && show.ActiveFocus!=0,"Cancel drops a queued stack GO.");
        Press("Playback go");Press("Direct key 2");
        Require(show.ReadCueStatus().Stack<0 && show.ReadCueStatus().Pending==2,"Direct cue replaced pending stack GO.");
        Press("Playback go");Press("GO  今すぐ  [G]");
        Require(show.ActiveFocus==0 && show.ReadCueStatus().Pending<0 && show.ReadCueStatus().Stack<0,"Forced GO took only the most recent cue.");
        Press("Playback go");Press("暗転");
        Require(show.ReadCueStatus().Stack<0,"Blackout flushed the scheduled stack.");
        Press("暗転");Press("Playback user");Press("Playback set");Press("Playback go");
        Require(show.ReadCueStatus().Stack==10,"User slot 3 armed on next bar.");
        Press("次の拍");Press("Playback set");
        float deadline=Time.realtimeSinceStartup+3;
        while(show.ReadCueStatus().Stack>=0 && Time.realtimeSinceStartup<deadline)yield return null;
        Require(show.Beat>=1 && show.Beat<1.8 && show.ReadCueStatus().Stack<0 && show.GetConductor(2)==12,"Saved cue with FX took on the first beat after tempo SET.");
    }
}

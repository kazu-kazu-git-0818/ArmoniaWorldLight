using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed partial class AtelierDeskCheck
{
    IEnumerator RunShowDesk()
    {
        var show=desk.show;
        Press("即時");Press("Main cue 2");yield return new WaitForSecondsRealtime(.6f);
        Press("Open fixture sheet");yield return null;
        Press("Show desk surface");yield return null;
        var oldMovers=show.FixtureRowsCopy();
        var oldRows=show.EnsembleCopy();
        var oldProgram=show.ProgramCopy();
        int oldNoise=show.GetConductor(2);
        Press("Patch ID 0");Press("THRU");Press("Patch ID 5");
        Press("Patch swatch 4");Press("Patch attribute 4");
        Enter("Patch start","-40");Enter("Patch end","40");Press("FAN  均等に展開");
        Press("Patch family 1");yield return null;Press("Patch selection 1");Press("Patch swatch 1");
        Press("Patch selection 3");Press("Patch swatch 5");
        Press("Patch family 2");yield return null;Press("Patch selection 0");Enter("Patch start","63");Press("開始値で統一");
        Press("Patch family 3");yield return null;Press("Patch selection 0");Press("Patch attribute 6");
        Enter("Patch start","24");Enter("Patch end","83");Press("FAN  均等に展開");
        Press("Noise scene 4");yield return null;
        Press("Program slot 0");Enter("Motion cue name","乱流とクロス");Press("Store motion cue");
        Require(show.GetConductor(2)==oldNoise && show.MatchesEnsemble(oldRows) && show.MatchesFixtureRows(oldMovers) && show.ProgramCopy().SequenceEqual(oldProgram),
            "BLIND selection, FAN, swatches and RECORD preserved stage output.");
        var saved=new MotionCueShelf(Path.Combine(temporary,"MotionCues")).Slots[0];
        Require(saved!=null,"Multi-fixture cue stored to disk.");
        for(int n=0;n<6;n++){
            int at=n*7;
            Require(saved.fixtureRows[at+1]==50+16*n && saved.fixtureRows[at+3]==0 &&
                saved.fixtureRows[at+4]==255 && saved.fixtureRows[at+5]==255,"THRU and PAN FAN M"+(n+1));
        }
        var e=saved.ensemble;
        Require(e[1]==255 && e[2]==166 && e[6]==0 && e[8]==255 && e[328]==255,
            "Odd and inverted washes reached the last fixture.");
        Require(e[334]==63 && e[399]==63 && e[405]==24 && e[411]==83,
            "Fourteen bars at 63 percent and independent 24/83 laser apertures.");
        Press("Go motion cue");yield return new WaitForSecondsRealtime(.9f);
        Require(show.GetConductor(2)==26 && show.MatchesEnsemble(e) && show.MatchesFixtureRows(saved.fixtureRows),"GO reproduced the recorded patch and turbulence.");
        Press("Patch family 0");yield return null;Press("Patch attribute 4");Enter("Patch start","-40");Enter("Patch end","40");
        EventSystem.current.SetSelectedGameObject(null);yield return null;
        Capture("ShowDesk.jpg");
        Press("Modulation surface");yield return null;
        Press("LFO wave 0 1");Press("LFO time 0 1");
        Require(show.GetConductor(2)==26,"BLIND isolated the oscillator.");
        Press("Apply motion");yield return null;
        int low=100,high=0;
        float until=Time.realtimeSinceStartup+1.15f;
        while(Time.realtimeSinceStartup<until){
            low=Mathf.Min(low,show.GetConductor(2));high=Mathf.Max(high,show.GetConductor(2));yield return null;
        }
        Require(high-low>15,"Sine modulation moved the mixer from "+low+" to "+high+".");
        Capture("Modulation.jpg");
        Press("LFO all off");Press("Apply motion");yield return null;
        Require(show.GetConductor(2)==26,"Modulation off restored the base send.");
    }
}

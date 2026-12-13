public sealed partial class AtelierDeskCheck
{
    bool FilmAction()
    {
        switch(filmFrame)
        {
            case 281: FilmPress(filmLegacy?"Main cue 1":"Playback section 1");break;
            case 394: FilmPress(filmLegacy?"Wash alternate 3":"Playback wash 3");break;
            case 506: if(!filmLegacy)FilmPress("Playback color 3");break;
            case 591: FilmPress(filmLegacy?"Main cue 2":"Playback section 2");break;
            case 675: FilmPress(filmLegacy?"Open motion programmer":"Playback program");break;
            case 695: if(filmLegacy)FilmPress("Show desk surface");break;
            case 731: FilmPress("Patch ID 0");break;
            case 788: FilmPress("THRU");break;
            case 844: FilmPress("Patch ID 5");break;
            case 900: FilmPress("Patch swatch 4");break;
            case 984: FilmPress("Patch attribute 4");break;
            case 1069: FilmType("Patch start","-40");break;
            case 1153: FilmType("Patch end","40");break;
            case 1238: FilmPress("FAN  均等に展開");break;
            case 1350: FilmPress("Program slot 2");break;
            case 1406: FilmType("Motion cue name","シアンの扇");break;
            case 1491: FilmPress("Store motion cue");break;
            case 1575: if(!filmLegacy)FilmPress("Workspace 17");break;
            case 1631: if(!filmLegacy)FilmPress("Playback user");break;
            case 1688: FilmPress(filmLegacy?"Program slot 2":"Playback slot 2");break;
            case 1772: FilmPress(filmLegacy?"Go motion cue":"Playback go");break;
            case 2250: if(!filmLegacy)FilmPress("Playback program");break;
            case 2306: FilmPress("Noise scene 1");break;
            case 2363: FilmPress("Noise scene 4");break;
            case 2447: FilmPress("Modulation surface");break;
            case 2503: FilmPress("LFO wave 1 1");break;
            case 2559: FilmPress("LFO time 1 2");break;
            case 2616: FilmPress("Apply motion");break;
            case 2672: FilmPress("Show desk surface");break;
            case 2700: FilmPress("Patch family 3");break;
            case 2740: FilmPress("Patch selection 0");break;
            case 2779: FilmPress("Patch attribute 6");break;
            case 2813: FilmType("Patch start","24");break;
            case 2853: FilmType("Patch end","83");break;
            case 2897: FilmPress("FAN  均等に展開");break;
            case 2943: FilmPress("Apply motion");break;
            case 3010: FilmPress("Workspace 3");break;
            case 3225: FilmPress(filmLegacy?"Workspace 15":"Workspace 17");break;
            case 3280: FilmPress(filmLegacy?"Main cue 2":"Playback section 2");break;
            case 3430: FilmPress(filmLegacy?"Wash alternate 4":"Playback wash 4");break;
            case 3490: if(!filmLegacy)FilmPress("Playback color 6");break;
            default: return false;
        }
        return true;
    }
}

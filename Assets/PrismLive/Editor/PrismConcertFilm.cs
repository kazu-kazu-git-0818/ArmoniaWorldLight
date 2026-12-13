using System;
using System.Collections;
using UnityEngine;
using VRC.Udon;

// Optional audience recording driven through the same local cues as the world-space buttons.
internal static class PrismConcertFilm
{
    internal static IEnumerator Record(Camera camera,string qa,UdonBehaviour desk,GameObject[] figures)
    {
        desk.SendCustomEvent("_InputLocal");
        desk.SendCustomEvent("_Restore");
        desk.SetProgramVariable("manualFx",0);
        desk.SendCustomEvent("_Cue2");
        desk.SendCustomEvent("_Cast3");
        desk.SendCustomEvent("_Member2");
        for(int i=0;i<5;i++) {
            figures[i].SetActive(i<3);
            figures[i].transform.position=new Vector3((i-1)*2.65f,.80f,3.2f);
        }
        // The production build uses 128 BPM. A four-beat phrase lasts 1.875 s.
        desk.SetProgramVariable("bpm",128);
        desk.SendCustomEvent("_Tap");
        desk.SendCustomEvent("_Fx2");
        yield return null;
        double start=Time.realtimeSinceStartupAsDouble;
        int segment=0;
        var movie=PrismClip.Record(camera,qa,new Vector3(.3f,2.17f,-9.25f),new Vector3(0,3.05f,3.9f),45,"encore-concert-frames",15.0,()=>{
            double beat=(Time.realtimeSinceStartupAsDouble-start)*128.0/60.0;
            int next=beat<6?0:beat<14?1:beat<22?2:beat<28?3:4;
            if(segment==next)return;
            segment=next;
            if(next==1){
                desk.SendCustomEvent("_Cue3");
                desk.SendCustomEvent("_Fx2");
                desk.SendCustomEvent("_Fx3");
                desk.SendCustomEvent("_Everyone");
            } else if(next==2){
                for(int i=0;i<5;i++) {
                    figures[i].SetActive(true);
                    figures[i].transform.position=new Vector3((i-2)*2.3f,.80f,3.2f);
                }
                desk.SendCustomEvent("_Cast5");
                desk.SendCustomEvent("_Cue4");
                desk.SendCustomEvent("_Fx1");
            } else if(next==3){
                desk.SendCustomEvent("_Fx1");
                desk.SendCustomEvent("_Fx0");
                desk.SendCustomEvent("_Cue5");
            } else {
                desk.SendCustomEvent("_Fx3");
                desk.SendCustomEvent("_Member3");
                desk.SendCustomEvent("_Cue2");
            }
        });
        while(movie.MoveNext())yield return movie.Current;
    }
}

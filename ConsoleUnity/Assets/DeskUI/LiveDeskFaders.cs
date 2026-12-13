using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    void BuildDimmerSection(RectTransform panel)
    {
        string[] names={"MOVE","WASH","LASER","BAR","BLIND","SPOT","MASTER"};
        for(int f=0;f<7;f++){
            int index=f;
            bool master=f==6;
            Color gel=master?GoGreen:FamilyInk[index];
            var strip=Box(panel,names[f],7+100*f,6,96,220,master?Hex(0x20302F):Steel).rectTransform;
            Box(strip,"Channel colour",0,0,96,3,gel);
            Readout(strip,names[f],0,4,96,25,16,gel,TextAnchor.MiddleCenter);
            var value=Readout(strip,"",0,27,96,24,20,Ink,TextAnchor.MiddleCenter);
            int Level(){return master?show.Get(13):show.GetSpectrum(index);}
            var face=Box(strip,"Playback fader "+f,1,52,94,130,new Color(0,0,0,0));
            face.raycastTarget=true;
            var slider=face.gameObject.AddComponent<Slider>();
            slider.direction=Slider.Direction.BottomToTop;
            slider.navigation=new Navigation{mode=Navigation.Mode.None};
            slider.minValue=0;slider.maxValue=100;slider.wholeNumbers=true;
            Box(face.transform,"Slot",44,7,7,116,Film);
            var bar=Box(face.transform,"Travel",46,123,3,0,gel).rectTransform;
            bar.pivot=new Vector2(0,0);
            for(int step=0;step<=10;step++){
                float width=step%5==0?12:6;
                float y=8+step*11.4f;
                Box(face.transform,"Scale",37-width,y,width,1,Quiet);
                Box(face.transform,"Scale",58,y,width,1,Quiet);
            }
            var travel=Rect(face.transform,"Fader travel",28,8,39,114);
            var handle=Box(travel,"Cap",0,0,39,19,Hex(0x81909F));
            handle.rectTransform.pivot=new Vector2(.5f,.5f);
            handle.rectTransform.anchoredPosition=Vector2.zero;
            handle.rectTransform.sizeDelta=new Vector2(0,19);
            Box(handle.transform,"Top",1,1,37,5,Hex(0xCAD3DA));
            Box(handle.transform,"Shade",1,12,37,6,Hex(0x475568));
            Box(handle.transform,"Index",0,8,39,3,Film);
            Box(handle.transform,"Index colour",2,9,35,1,gel);
            slider.handleRect=handle.rectTransform;
            slider.targetGraphic=handle;
            slider.onValueChanged.AddListener(raw=>{
                if(link.MonitorOnly)return;
                if(master)show.Put(13,(int)raw);
                else show.SetSpectrum(index,(int)raw);
                nextPoll=0;
            });
            var gate=ButtonAt(strip,"ON",6,187,84,28,()=>{
                if(link.MonitorOnly)return;
                show.SwitchGate(0,index);
                Refresh();
            },14);
            gate.name="Playback gate "+f;
            var gateText=gate.GetComponentInChildren<Text>();
            refresh.Add(()=>{
                if(page!=PlaybackDesk)return;
                int level=Level();
                bool enabled=(show.GetConductor(0)&(1<<index))!=0;
                slider.SetValueWithoutNotify(level);
                slider.interactable=gate.interactable=!link.MonitorOnly;
                value.text=level+"%";
                bar.sizeDelta=new Vector2(3,level*1.14f);
                value.color=enabled?Ink:Quiet;
                gate.image.color=enabled?Color.Lerp(Board,gel,.18f):Film;
                gateText.color=enabled?gel:Quiet;
                gateText.text=enabled?"ON":"OFF";
            });
        }
    }
}

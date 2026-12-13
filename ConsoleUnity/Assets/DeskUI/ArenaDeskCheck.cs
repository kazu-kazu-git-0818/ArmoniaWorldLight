using System;
using System.Collections;
using System.IO;
using PrismLive.Control;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class EncoreDeskCheck
{
    static readonly int[] SongCues={0,3,4,5}, SongDensities={0,2,3,3}, SongLooks={0,3,2,5}, SongTargets={0,3,0,4};
    IEnumerator CheckArena()
    {
        Directory.CreateDirectory(folder);
        report=Path.Combine(folder,arenaViews?"arena-stage-view.txt":feedOnly?"arena-feed.txt":"arena-desk.txt");
        File.WriteAllText(report,"Prism Live Studio Arena / Windows player / "+DateTime.UtcNow.ToString("u")+Environment.NewLine);
        while((desk=FindObjectOfType<StudioLink>())==null || GameObject.Find("Prism Live control surface")==null)yield return null;
        ui=FindObjectOfType<LiveDeskUI>();
        yield return new WaitForSecondsRealtime(2);
        if(arenaViews){yield return ArenaReplay();yield break;}
        if(feedOnly) {yield return ArenaFeed();yield break;}
        ArenaCodecCheck();
        yield return CheckArenaMidi();
        string take=Path.Combine(folder,"ArenaTake-"+Guid.NewGuid().ToString("N")+".mp4");
        Press(1329,103);yield return Painted();
        var field=Click(1110,485).GetComponent<InputField>();
        Require(field!=null && field.name=="録画先","Record path control missing.");
        field.text=take;field.onEndEdit.Invoke(take);field.DeactivateInputField();
        Require(desk.recording==take,"Record path binding failed.");
        yield return ArenaLook(SongCues[0],SongDensities[0],SongLooks[0],SongTargets[0]);
        Press(805,733);Press(1318,33);
        Require(desk.Active,"Could not open Arena HLS and recording: "+desk.Status);
        float zero=Now;
        float[] marks={0,4,9,13};int segment=0;
        var seen=new bool[4];
        bool shot=false;
        while(Now-zero<18)
        {
            if(segment<3 && Now-zero>=marks[segment+1])
            {
                segment++;
                yield return ArenaLook(SongCues[segment],SongDensities[segment],SongLooks[segment],SongTargets[segment]);
                Pass(string.Format("Operating desk +{0:F3} s, cue {1}, density {2}, pattern {3}, target {4}.",
                    Now-zero,SongCues[segment],SongDensities[segment],SongLooks[segment],SongTargets[segment]));
            }
            if(!shot && segment==2 && ArenaReceived(SongCues[2],SongDensities[2],SongLooks[2]))
            {yield return ScreenShot("arena-studio");shot=true;}
            for(int i=0;i<=segment;i++)
                if(!seen[i] && ArenaReceived(SongCues[i],SongDensities[i],SongLooks[i]))
                {seen[i]=true;Pass(string.Format("Independent live H.264 return +{0:F3} s, cue {1}, density {2}, pattern {3}.",Now-zero,SongCues[i],SongDensities[i],SongLooks[i]));}
            yield return null;
        }
        for(int i=0;i<4;i++)Require(seen[i],"Missing HLS segment "+i);
        Press(1318,33);
        Require(!desk.Active && File.Exists(take) && new FileInfo(take).Length>500000,"New MP4 recording did not finalize.");
        string film=Path.Combine(folder,"arena-signal.mp4");
        RecordingFile.Publish(take,film,true);
        Pass("18-second UI-driven PL4 concert recording finalized.");
        yield return CheckRecordingReplace();
        yield return ArenaGpuCheck();
        File.AppendAllText(report,"VERDICT PASS"+Environment.NewLine);
    }
    IEnumerator CheckRecordingReplace()
    {
        string path=Path.Combine(folder,"ArenaOverwrite-"+Guid.NewGuid().ToString("N")+".mp4");
        File.WriteAllText(path,"PRISM pre-existing recording proof");
        byte[] saved=File.ReadAllBytes(path);
        Press(1329,103);yield return Painted();
        var field=Click(1110,485).GetComponent<InputField>();
        Require(field!=null && field.name=="録画先","Overwrite test could not locate recording field.");
        field.text=path;field.onEndEdit.Invoke(path);field.DeactivateInputField();
        try
        {
            for(int i=0;i<3;i++)
            {
                using(var held=i==2?File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read):null)
                {
                    Press(1318,33);
                    Require(!desk.Active && desk.Status.Contains("もう一度"),"Existing recording changed without confirmation.");
                    Press(1318,33);
                    Require(desk.Active,"Confirmed recording failed to start.");
                    yield return new WaitForSecondsRealtime(2.3f+i*.4f);
                    Require(System.Linq.Enumerable.SequenceEqual(saved,File.ReadAllBytes(path)),"Previous take changed while recording.");
                    Press(1318,33);
                    Require(!desk.Active,"Recording failed to stop.");
                    byte[] current=File.ReadAllBytes(path);
                    if(i<2)
                    {
                        Require(IsMovie(current) && !System.Linq.Enumerable.SequenceEqual(current,saved),
                            "Existing recording was not replaced: "+desk.Status);
                        saved=current;
                    }
                    else
                    {
                        string marker="録画原本 ";
                        int at=desk.Status.LastIndexOf(marker,StringComparison.Ordinal);
                        Require(at>=0 && System.Linq.Enumerable.SequenceEqual(current,saved),
                            "Locked recording was modified or a recovery path was missing: "+desk.Status);
                        string raw=desk.Status.Substring(at+marker.Length);
                        Require(File.Exists(raw) && IsMovie(File.ReadAllBytes(raw)),"Recoverable new recording is missing.");
                        File.Delete(raw);
                    }
                }
            }
        }
        finally {field.text="";field.onEndEdit.Invoke("");File.Delete(path);}
        Pass("Two confirmed live HLS + MP4 recordings atomically replaced the same existing path after stop. A third take against a held Windows file kept its original bytes and exposed a readable recovery MP4.");
    }
    static bool IsMovie(byte[] data)
    {return data.Length>20000 && data[4]=='f' && data[5]=='t' && data[6]=='y' && data[7]=='p';}
    void ArenaCodecCheck()
    {
        byte[] packet=desk.show.Packet(2,null), rgb=new byte[SignalMonitor.Width*SignalMonitor.Height*3], decoded=new byte[32];
        packet[12]&=7;packet[25]&=3;
        for(int version=1;version<=4;version++)
        {
            packet[4]=(byte)version;packet[24]=(byte)(version==3?20:4);packet[27]=(byte)(version==1?0:132);
            packet[28]=(byte)(version==4?235:3);
            Require(DecodeFixture(packet,rgb,decoded),"Valid PL"+version+" rejected.");
        }
        packet[28]=242;
        Require(!DecodeFixture(packet,rgb,decoded),"Invalid composition 6 accepted.");
        packet[28]=205;
        Require(!DecodeFixture(packet,rgb,decoded),"Invalid orbit 5 accepted.");
        Pass("Production RGB decoder accepted PL1, PL2, PL3, PL4 fixtures; refused CRC-valid out-of-range PL4 composition and orbit.");
    }
    static bool DecodeFixture(byte[] p,byte[] rgb,byte[] decoded)
    {
        int crc=0;
        for(int i=0;i<31;i++){crc^=p[i];for(int j=0;j<8;j++)crc=((crc<<1)^((crc&128)!=0?7:0))&255;}
        p[31]=(byte)crc;
        byte[] carrier=Show.Carrier(p);
        for(int row=0;row<8;row++)
        for(int col=0;col<32;col++)
        {
            int y=(row*2+1)*SignalMonitor.Height/144;
            int x=(col*2+1)*SignalMonitor.Width/256;
            rgb[(y*SignalMonitor.Width+x)*3+1]=carrier[(row*p.Length+col)*3+1];
        }
        return SignalMonitor.Decode(rgb,decoded,false);
    }
    IEnumerator Painted(){yield return null;yield return new WaitForEndOfFrame();}
    IEnumerator ArenaLook(int pad,int density,int look,int target)
    {
        Press(294,33);yield return Painted();
        Pad(pad);Press(927+89*target,475);Press(1293,150);
        yield return Painted();
        Press(948+134*density,208);
        Press(1015+269*(look%2),335+91*(look/2));
        byte[] d=desk.show.Packet(0,null);
        Require(d[4]==4 && d[10]==pad && d[11]==target && (d[28]>>6)==density && ((d[28]>>3)&7)==look,
            "Wrong live button routing for cue "+pad+" density "+density+" pattern "+look);
    }
    bool ArenaReceived(int pad,int density,int look)
    {return desk.Signal && desk.ReceivedVersion==4 && desk.ReceivedCue==pad && desk.ReceivedDensity==density && desk.ReceivedArenaLook==look;}
    IEnumerator ArenaFeed()
    {
        string signal=Path.Combine(folder,"arena-feed-control.txt");File.WriteAllText(signal,"full");
        yield return ArenaLook(4,3,2,0);
        Press(294,33);yield return Painted();Press(1216,614);Press(1318,33);
        Require(desk.Active,"Arena native feed could not start.");
        yield return Received(()=>ArenaReceived(4,3,2) && desk.ReceivedFx==4 && desk.ReceivedPerformers==3,"full 24 added, X, centre, cast 3, stars");
        Press(1293,150);yield return Painted();
        yield return ScreenShot("arena-studio");
        bool half=false;
        while(true)
        {
            string command=File.ReadAllText(signal).Trim();
            if(command=="stop")break;
            if(!half && command=="half")
            {
                yield return ArenaLook(5,2,5,4);
                yield return Received(()=>ArenaReceived(5,2,5) && desk.ReceivedFx==4,"12 added, crown, overhead target");
                half=true;
            }
            yield return new WaitForSecondsRealtime(.25f);
        }
        Press(1318,33);Pass("Native HLS feed closed.");
    }

    IEnumerator ArenaGpuCheck()
    {
        yield return ArenaLook(4,3,1,0);
        var bank=FindObjectOfType<ArenaBankPreview>();
        Camera cam=null;
        foreach(var c in FindObjectsOfType<Camera>())if(c.targetTexture==desk.Program)cam=c;
        Require(bank!=null && cam!=null,"Arena render components are missing.");
        Require(bank.beams.Length==24 && bank.pivots.Length==24 && bank.origins.Length==24 && bank.targets.Length==24,
            "Expected 24 individual beam renderers, pivots, origins and aim targets.");
        var p=desk.show.Packet(33,null);p[4]=4;p[7]=0;p[8]=2;p[9]=56;
        var stage=desk.GetComponent<LiveStagePreview>();
        desk.enabled=false;stage.enabled=false;
        int tw=cam.targetTexture.width/2,th=cam.targetTexture.height/2;
        var catalog=new Texture2D(tw*3,th*2,TextureFormat.RGB24,false);
        try
        {
            p[10]=0;yield return BankTestFrame(bank,cam,p,0,0,6);
            p[10]=4;
            yield return BankTestFrame(bank,cam,p,1,1,0);
            Place(catalog,arenaPicture,0,tw,th);
            yield return BankTestFrame(bank,cam,p,2,1,12);
            var half=arenaMask;
            yield return BankTestFrame(bank,cam,p,3,1,24);
            int densityChange=MaskChanges(half,arenaMask);
            Require(densityChange>25,"Half/full bank masks did not change.");
            Pass("12 / 24 fixture silhouettes differed at "+densityChange+" pixels.");
            Place(catalog,arenaPicture,1,tw,th);
            for(int i=2;i<=5;i++)
            {
                var previous=arenaMask;
                yield return BankTestFrame(bank,cam,p,3,i,24);
                int changed=MaskChanges(previous,arenaMask);
                Require(changed>25,"GPU silhouettes unchanged for pattern "+i);
                Pass("Compositions "+(i-1)+" -> "+i+": "+changed+" changed bank silhouette pixels.");
                Place(catalog,arenaPicture,i,tw,th);
            }
            catalog.Apply();File.WriteAllBytes(Path.Combine(folder,"arena-patterns.jpg"),catalog.EncodeToJPG(88));
        }
        finally {desk.enabled=true;stage.enabled=true;Destroy(catalog);}
        Pass("Catalog order, left to right: standard / fan / gate; wave / tunnel / crown. Base stage transforms held during the bank comparisons.");
        yield return ArenaLook(4,1,4,0);
        Require(desk.show.ArenaDensity==1 && desk.show.ArenaLook==4,"Base-only / tunnel pads failed.");
    }
    Color32[] arenaPicture;
    bool[] arenaMask;
    IEnumerator BankTestFrame(ArenaBankPreview bank,Camera cam,byte[] p,int density,int pattern,int expected)
    {
        p[28]=(byte)((density<<6)|(pattern<<3)|(p[28]&7));p[5]++;bank.Apply(p);
        // Normal LateUpdate applies the fixture fade and the 0.75s target interpolation.
        yield return new WaitForSecondsRealtime(1.05f);yield return new WaitForEndOfFrame();
        int resolved=pattern==0?1:pattern; // The automatic opening is a fan.
        Require(bank.activeCount==expected && bank.resolvedPattern==resolved,"Fixture state mismatch: got "+
            bank.activeCount+" fixtures / pattern "+bank.resolvedPattern+", expected "+expected+" / "+pattern);
        arenaPicture=CameraPixels(cam);
        var beams=new bool[24]; var dots=new bool[24];int enabled=0;
        for(int n=0;n<24;n++)
        {
            beams[n]=bank.beams[n].enabled;dots[n]=bank.footprints[n].enabled;
            if(beams[n]) {enabled++;Require(bank.gains[n]>0 && Vector3.Distance(bank.origins[n],bank.targets[n])>.5f,"Invalid active beam "+n);}
            bank.beams[n].enabled=false;bank.footprints[n].enabled=false;
        }
        Color32[] muted;
        try {muted=CameraPixels(cam);}
        finally {for(int n=0;n<24;n++){bank.beams[n].enabled=beams[n];bank.footprints[n].enabled=dots[n];}}
        Require(enabled==expected,"Wrong number of enabled beam renderers.");
        arenaMask=new bool[muted.Length];int lit=0;
        for(int i=0;i<muted.Length;i++)
        {
            Color32 a=muted[i],b=arenaPicture[i];
            if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>18){arenaMask[i]=true;lit++;}
        }
        Require(expected==0?lit<20:lit>25,"Unexpected bank-only pixel coverage "+lit);
        Pass("GPU frame: "+expected+" individually articulated fixtures, pattern "+pattern+", "+lit+
            " pixels changed versus same-frame bank-muted rendering.");
    }
    static int MaskChanges(bool[] a,bool[] b)
    {
        int count=0;for(int n=0;n<a.Length;n++)if(a[n]!=b[n])count++;return count;
    }
    static void Place(Texture2D sheet,Color32[] frame,int index,int w,int h)
    {
        var tile=new Color32[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)tile[y*w+x]=frame[y*4*w+x*2];
        sheet.SetPixels32(index%3*w,(1-index/3)*h,w,h,tile);
    }
    static Color32[] CameraPixels(Camera cam)
    {
        cam.Render();
        RenderTexture old=RenderTexture.active;RenderTexture.active=cam.targetTexture;
        var t=new Texture2D(cam.targetTexture.width,cam.targetTexture.height,TextureFormat.RGB24,false);
        try{t.ReadPixels(new Rect(0,0,t.width,t.height),0,0);t.Apply();return t.GetPixels32();}
        finally{RenderTexture.active=old;Destroy(t);}
    }
}

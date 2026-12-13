using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using PrismLive.Control;
using UnityEngine;

[DefaultExecutionOrder(-150)]
public class StudioLink : MonoBehaviour
{
    internal Show show=new Show();
    internal StageLookLibrary looks;
    internal string stageProfilePath;
    public string source="",push="",recording="",monitorUrl="";
    public bool lan;
    Output emitter;
    SignalMonitor monitor;
    LiveStagePreview stage;
    Texture2D pixels;
    RenderTexture received,clean;
    readonly byte[] frame=new byte[SignalMonitor.Width*SignalMonitor.Height*3];
    readonly byte[] packet=new byte[Show.EnsembleBytes];
    readonly byte[] animated=new byte[Show.EnsembleBytes];
    bool remote,seen,flipped;
    float lastGood=-100f,nextTry;
    int lastSequence=-1,frameIndex;
    string message="操作卓を使用できます",activeMonitor="",advertised=Output.Link;
    string confirmRecording="";
    float confirmUntil;
    string saveMessage="";
    float saveMessageUntil;

    public bool Active { get {return emitter!=null && emitter.Active;} }
    public bool MonitorOnly { get {return remote;} }
    public bool Signal {get{return lastSequence>=0 && MonitorAge<1.5f;}}
    public float MonitorAge {get{return Mathf.Max(0,Time.realtimeSinceStartup-lastGood);}}
    public int ReceivedPackets {get;private set;}
    public int ReceivedCue {get{return lastSequence>=0?animated[10]:-1;}}
    public int ReceivedDance {get{return lastSequence>=0?animated[28]&7:-1;}}
    public int ReceivedArenaLook {get{return ReceivedVersion>=4?(animated[28]>>3)&7:0;}}
    public int ReceivedDensity {get{return ReceivedVersion>=4?animated[28]>>6:1;}}
    public int ReceivedBarMode {get{return ReceivedVersion==5?(animated[25]>>2)&3:0;}}
    public int ReceivedScheme {get{return ReceivedVersion==5?(animated[25]>>5)&3:0;}}
    public int ReceivedBloom {get{return ReceivedVersion==5?(animated[12]>>3)*5:50;}}
    public bool ReceivedFlash {get{return ReceivedVersion==5 && (animated[25]&16)!=0;}}
    public int ReceivedLaser {get{return lastSequence>=0?animated[17]:0;}}
    public int ReceivedTurn {get{return lastSequence>=0?animated[29]:-1;}}
    public int ReceivedDepth {get{return lastSequence>=0?animated[30]:-1;}}
    public int ReceivedShape {get{return lastSequence>=0?animated[24]&15:-1;}}
    public int ReceivedVersion {get{return lastSequence>=0?animated[4]:0;}}
    public bool ReceivedProgram {get{return Signal && Show.HasProgramMarker(animated);}}
    public bool ReceivedCuePatch {get{return Signal && Show.HasPatchMarker(animated);}}
    public int ReceivedProgramWeight {get{return ReceivedProgram?animated[108]:0;}}
    public int ReceivedPerformers {get{return ReceivedVersion>=2 && (animated[27]&128)!=0?PerformerPatch.Counts[(animated[27]>>1)&3]:0;}}
    public int ReceivedSolo {get{return ReceivedPerformers>0?(animated[27]>>3)&7:0;}}
    public bool ReceivedTracking {get{return ReceivedPerformers>0 && (animated[27]&64)!=0;}}
    public int ReceivedFx {get{return ReceivedVersion>=3?animated[24]>>4:0;}}
    public string Url {get{return advertised;}}
    public Texture Program {get{return stage!=null?stage.target:null;}}
    public Texture Received {get{return seen?received:null;}}
    public Texture VJ {get{return seen?clean:null;}}
    public string Status {get{
        if(confirmRecording.Length>0 && Time.unscaledTime<=confirmUntil)
            return "同名の録画があります。もう一度「配信開始」で録画完了時に上書きします。";
        return Time.unscaledTime<saveMessageUntil ? saveMessage : message;
    }}
    public void CopyUrl(){GUIUtility.systemCopyBuffer=Url;}
    public void SetView(int index){if(stage!=null)stage.SetView(Mathf.Clamp(index,0,6));}
    internal void SetVenueView(int bank){if(stage!=null)stage.SetVenue(bank);}

    internal bool Rehearsal {get; private set;}
    void Awake()
    {
        Application.runInBackground=true;
        Application.targetFrameRate=60;
        Output.MediaDirectory=Application.streamingAssetsPath;
        stageProfilePath=Path.Combine(Application.persistentDataPath,"EncoreDesk","StageLooks");
        var args=Environment.GetCommandLineArgs();
        Rehearsal=Array.IndexOf(args,"-encore-demo")>=0;
        if(Rehearsal)stageProfilePath=Path.Combine(Application.persistentDataPath,"EncoreRehearsal","StageLooks");
        int check=Array.IndexOf(args,"-prism-preset-check");
        if(check<0)check=Array.IndexOf(args,"-wash-desk-check");
        if(check<0)check=Array.IndexOf(args,"-programmer-desk-check");
        if(check<0)check=Array.FindIndex(args,arg=>arg.EndsWith("-desk-check",StringComparison.Ordinal) || arg=="-prism-atelier-check");
        if(check>=0 && check+1<args.Length && Path.IsPathRooted(args[check+1]))
            stageProfilePath=Path.Combine(args[check+1],"showflow-studio-test-profile");
        if(check<0 && !Rehearsal)try{string previousProfile=Path.Combine(Application.persistentDataPath,"FixtureCue","StageLooks");
            if(!Directory.Exists(previousProfile))previousProfile=Path.Combine(Application.persistentDataPath,"CueLab","StageLooks");
            if(!Directory.Exists(previousProfile))previousProfile=Path.Combine(Application.persistentDataPath,"Programmer","StageLooks");
            StageLookLibrary.InheritUserLooks(Directory.Exists(previousProfile)?previousProfile:Path.Combine(Application.persistentDataPath,"StageLooks"),stageProfilePath);}
        catch(Exception e) when(e is IOException || e is UnauthorizedAccessException){message="会場プリセットの引継ぎ　"+e.Message;}
        looks=new StageLookLibrary(Path.Combine(Application.streamingAssetsPath,"Presets"),stageProfilePath,
            warning=>{message="会場設定を確認してください　"+warning;Debug.LogWarning(message);});
        var startup=looks.Get(0,1);
        if(startup!=null)
        {
            looks.LoadShowFile(show,startup);
            if(startup.spectrum==null && !looks.Modified)show.SetSpectrum(7,1);
        }
        show.SetTiming(Rehearsal?Show.CueTiming.Immediate:Show.CueTiming.NextBar);
        if(Rehearsal){
            looks.Select(show,0,2);
            // Fixture cues are overlays. Match the base colour, chase and open
            // channels from the film, leaving the spot and blinder faders down.
            show.SetConductor(0,79);
            show.SetConductor(10,58);
            show.SetConductor(16,11);
            show.SetConductor(31,3);
            show.ApplyPalette(4);
            show.Put(6,128);
            show.CommitTempo();
        }
        stage=GetComponent<LiveStagePreview>();
        if(stage==null)stage=gameObject.AddComponent<LiveStagePreview>();
        stage.Init();
        SetVenueView(0);
        pixels=new Texture2D(SignalMonitor.Width,SignalMonitor.Height,TextureFormat.RGB24,false);
        received=MakeScreen("Received PL1");clean=MakeScreen("Clean VJ");
    }
    static RenderTexture MakeScreen(string title)
    {
        var target=new RenderTexture(SignalMonitor.Width,SignalMonitor.Height,0,RenderTextureFormat.ARGB32);
        target.name=title;target.wrapMode=TextureWrapMode.Clamp;target.Create();return target;
    }
    public void Browse()
    {
        try
        {
            string path=NativePicker.Choose();if(path!=null)source=path;
        }
        catch(Exception e){message=e.Message;}
    }
    public void StartOutput()
    {
        if(Active)return;
        if(emitter!=null){emitter.Dispose();emitter=null;}
        try
        {
            string capture=String.IsNullOrWhiteSpace(recording)?null:Path.GetFullPath(recording.Trim());
            if(capture!=null && (!capture.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase) ||
                !Directory.Exists(Path.GetDirectoryName(capture))))
                throw new IOException("録画先には存在するフォルダーの .mp4 パスを指定してください。");
            string input=(source??"").Trim();
            if(capture!=null && File.Exists(input) &&
                String.Equals(Path.GetFullPath(input),capture,StringComparison.OrdinalIgnoreCase))
                throw new IOException("入力動画と別の録画先を指定してください。");
            bool replace=capture!=null && File.Exists(capture);
            if(replace && (!String.Equals(confirmRecording,capture,StringComparison.OrdinalIgnoreCase) ||
                Time.unscaledTime>confirmUntil))
            {
                confirmRecording=capture;confirmUntil=Time.unscaledTime+9;
                return;
            }
            confirmRecording="";
            saveMessageUntil=0;
            var next=new Output(show);
            try{next.Start(input,lan,(push??"").Trim(),null,0,capture,replace);}
            catch{next.Dispose();throw;}
            emitter=next;advertised=next.LocalLink;
            if(lan)foreach(var address in Dns.GetHostAddresses(Dns.GetHostName()))
                if(address.AddressFamily==AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
                {advertised=next.LocalLink.Replace("127.0.0.1",address.ToString());break;}
            if(!remote){CloseMonitor();activeMonitor=next.LocalLink;nextTry=0;}
            message="映像をエンコード中";
        }
        catch(Exception e){message="出力エラー　"+e.Message;Debug.LogWarning(message);}
    }
    public void StopOutput()
    {
        if(!remote){CloseMonitor();activeMonitor="";}
        if(emitter!=null)
        {
            emitter.Dispose();
            message=String.IsNullOrEmpty(emitter.Error)?"送出を停止しました":emitter.Error;
            if(!String.IsNullOrEmpty(emitter.Error)){saveMessage=message;saveMessageUntil=Time.unscaledTime+30;}
            emitter=null;
        }
    }
    public void Watch()
    {
        string address=(monitorUrl??"").Trim();
        if(address.Length==0){UseLocalPreview();return;}
        CloseMonitor();remote=true;activeMonitor=address;nextTry=0;message="外部映像を接続中";
    }
    public void UseLocalPreview()
    {
        CloseMonitor();remote=false;activeMonitor=Active?emitter.LocalLink:"";nextTry=0;message="手元の操作卓を表示中";
    }
    void CloseMonitor()
    {
        if(monitor!=null){monitor.Dispose();monitor=null;}
        seen=false;flipped=false;lastSequence=-1;lastGood=-100;ReceivedPackets=0;
        if(stage!=null)stage.SetVideo(null);
    }
    void Update()
    {
        if(emitter!=null && !emitter.Active)
        {
            StopOutput();
        }
        if(monitor==null && activeMonitor!="" && Time.unscaledTime>=nextTry &&
            (remote || (emitter!=null && emitter.PlaylistReady)))
        {
            nextTry=Time.unscaledTime+4f;
            try{monitor=new SignalMonitor(activeMonitor);message="受信映像を読み込み中";}
            catch(Exception e){message="受信エラー　"+e.Message;}
        }
        if(monitor!=null)
        {
            if(monitor.Next(frame))ReceiveFrame();
            if(monitor.Ended)
            {
                string error=monitor.Error;CloseMonitor();nextTry=Time.unscaledTime+3f;
                message=String.IsNullOrEmpty(error)?"映像終了・再接続待ち":"受信を再試行　"+error;
            }
        }
        if(remote && Signal)
        {
            int savedHi=animated[7], savedLo=animated[8], savedPhase=animated[9];
            double beat=savedHi*256+savedLo+savedPhase/256.0+MonitorAge*animated[6]/60.0;
            int whole=(int)beat;animated[7]=(byte)(whole>>8);animated[8]=(byte)whole;animated[9]=(byte)((beat-whole)*256);
            stage.ShowFrame(animated);
            animated[7]=(byte)savedHi;animated[8]=(byte)savedLo;animated[9]=(byte)savedPhase;
        }
        else stage.ShowFrame(show.Packet(frameIndex++,null));
        if(seen && !Signal && lastSequence>=0)message="信号待ち・操作卓でプレビュー中";
    }
    void ReceiveFrame()
    {
        bool valid=SignalMonitor.Decode(frame,packet,false);
        bool reverse=false;
        if(!valid){valid=SignalMonitor.Decode(frame,packet,true);reverse=valid;}
        if(valid)
        {
            int step=(packet[5]-lastSequence)&255;
            if(lastSequence<0 || (step>0 && (step<=127 || !Signal)))
            {
                Buffer.BlockCopy(packet,0,animated,0,packet.Length);
                lastSequence=packet[5];lastGood=Time.realtimeSinceStartup;ReceivedPackets++;
            }
            flipped=reverse;
            message=(remote?"外部映像を受信中・PL":"送出中・折り返し受信 PL")+ReceivedVersion;
            if(ReceivedProgram)message+=(ReceivedCuePatch?" / PG1+CP1　ムーブ ":" / PG1　ムーブ ")+ReceivedProgramWeight+"%";
        }
        else if(!Signal)message="映像受信中・照明信号待ち";
        pixels.LoadRawTextureData(frame);pixels.Apply(false,false);
        float factor=flipped?1f:-1f;
        var offset=new Vector2(0,flipped?0:1);
        var previous=RenderTexture.active;
        try
        {
            Graphics.Blit(pixels,received,new Vector2(1,factor),offset);
            bool header=valid||Signal;
            bool fixtures=header && Show.HasFixtureHeader(animated);
            float footer=header && Show.HasEnsembleHeader(animated)?3f:fixtures?1f:0f;
            float height=header?(8f-footer)/9f:1f;
            var pictureOffset=offset+new Vector2(0,footer*factor/9f);
            Graphics.Blit(pixels,clean,new Vector2(1,factor*height),pictureOffset);
        }
        finally {RenderTexture.active=previous;}
        seen=true;stage.SetVideo(clean);
    }
    void OnDestroy()
    {
        StopOutput();CloseMonitor();
        if(received!=null){received.Release();Destroy(received);}
        if(clean!=null){clean.Release();Destroy(clean);}
        if(pixels!=null)Destroy(pixels);
    }
}

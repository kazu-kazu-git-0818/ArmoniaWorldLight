using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PrismLive.Control
{
    internal sealed class Output : IDisposable
    {
        public const int Port=17850;
        public const string Link="http://127.0.0.1:17850/live/index.m3u8";
        readonly Show show;
        readonly string temp;
        TcpListener listener;
        public string LocalLink {get;private set;}=Link;

        void StartServer(IPAddress address)
        {
            // Keep the same URL for repeat performances when other desks are on air.
            // A successful bind reserves the chosen socket before the encoder starts.
            for(int i=0;;i++)
            {
                int requested=i<16?Port+i:0;
                var server=new TcpListener(address,requested);
                try
                {
                    server.Start();
                }
                catch(SocketException e) when (requested!=0 && e.SocketErrorCode==SocketError.AddressAlreadyInUse)
                {
                    server.Stop();
                    continue;
                }
                listener=server;
                int actual=((IPEndPoint)server.LocalEndpoint).Port;
                LocalLink="http://127.0.0.1:"+actual+"/live/index.m3u8";
                return;
            }
        }
        Process encoder;
        Thread writer;
        volatile bool running;
        string lastError="";
        string capturePath;
        bool replaceCapture;
        readonly object errorGate=new object();
        public string Error {get {lock(errorGate) return lastError;}}
        public bool Active {get{return running;}}
        public bool PlaylistReady {get{return running && File.Exists(Path.Combine(temp,"index.m3u8"));}}
        public Output(Show show)
        {
            this.show=show;
            temp=Path.Combine(Path.GetTempPath(),"PrismLiveVideo-"+Guid.NewGuid().ToString("N"));
        }
        static string Q(string arg){return "\""+arg.Replace("\"","\\\"")+"\"";}
        internal static string MediaDirectory = AppDomain.CurrentDomain.BaseDirectory;
        internal static string FFmpeg()
        {
            string bundled=Path.Combine(MediaDirectory,"ffmpeg.exe");
            if(File.Exists(bundled)) return bundled;
            string[] paths=(Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator);
            foreach(string p in paths){string path=Path.Combine(p.Trim('"'),"ffmpeg.exe");if(File.Exists(path))return path;}
            throw new FileNotFoundException("配信と録画には FFmpeg が必要です。ffmpeg.exe を PATH または StreamingAssets に配置してください。");
        }
        static string Input(string source,bool live)
        {
            if(!String.IsNullOrWhiteSpace(source))
            {
                Uri uri;
                if(Uri.TryCreate(source,UriKind.Absolute,out uri) && (uri.Scheme=="http" || uri.Scheme=="https" || uri.Scheme=="rtmp" || uri.Scheme=="rtmps" || uri.Scheme=="rtsp"))
                {
                    if(source.IndexOfAny(new[]{(char)34,(char)10,(char)13})>=0)throw new ArgumentException("入力URLをご確認ください。");
                    return "-rw_timeout 8000000 -i "+Q(source);
                }
                if(!File.Exists(source))throw new FileNotFoundException("選択した映像が見つかりません。",source);
                return (live?"-re ":"")+"-stream_loop -1 -i "+Q(source);
            }
            string loop=Path.Combine(MediaDirectory,"Prism Loop.mp4");
            if(File.Exists(loop))return (live?"-re ":"")+"-stream_loop -1 -i "+Q(loop);
            string art=Path.Combine(MediaDirectory,"Prism.png");
            if(!File.Exists(art))throw new FileNotFoundException("Prism.png is missing.",art);
            return (live?"-re ":"")+"-loop 1 -framerate 30 -i "+Q(art);
        }
        public void Start(string source,bool lan,string push,string recording,int frames,string liveCapture=null,bool replaceExisting=false)
        {
            if(running)throw new InvalidOperationException("映像出力はすでに動作中です。");
            bool live=recording==null;
            string input=Input(source,live);
            if(!String.IsNullOrEmpty(push))
            {
                Uri url;
                if(!Uri.TryCreate(push,UriKind.Absolute,out url)||(url.Scheme!="rtmp"&&url.Scheme!="rtmps")||
                    push.IndexOfAny(new[]{'|','[',']','"','\r','\n'})>=0)
                    throw new ArgumentException("配信先には RTMP または RTMPS のプッシュURLを入力してください。");
            }
            string ffmpeg=FFmpeg();
            capturePath=liveCapture;
            replaceCapture=replaceExisting;
            Directory.CreateDirectory(temp);
            string filter="[0:v]fps=30,scale=1280:720:force_original_aspect_ratio=decrease,pad=1280:720:(ow-iw)/2:(oh-ih)/2,setsar=1,scale=1280:400[art];[1:v]split=3[a][b][c];[a]crop=128:8:0:0,scale=1280:80:flags=neighbor[top];[b]crop=128:8:0:8,scale=1280:80:flags=neighbor[bottom];[c]crop=128:16:0:16,scale=1280:160:flags=neighbor[ensemble];[top][art][ensemble][bottom]vstack=inputs=4:shortest=1,format=yuv420p[out]";
            string args="-hide_banner -loglevel error -y "+input+" -f rawvideo -pixel_format rgb24 -video_size 128x32 -framerate 30 -i pipe:0 -filter_complex_threads 2 -filter_complex "+Q(filter)+" -map \"[out]\" -map 0:a:0? -c:v libx264 -preset veryfast -tune zerolatency -pix_fmt yuv420p -b:v 3400k -maxrate 4800k -bufsize 6800k -g 30 -keyint_min 30 -sc_threshold 0 -c:a aac -b:a 160k -ar 48000 -threads 4 ";
            if(live)
            {
                const string hls="-f hls -hls_time 1 -hls_list_size 6 -hls_flags delete_segments+independent_segments+temp_file -hls_segment_filename seg_%08d.ts index.m3u8";
                string outputs="[f=hls:hls_time=1:hls_list_size=6:hls_flags=delete_segments+independent_segments+temp_file:hls_segment_filename=seg_%08d.ts]index.m3u8";
                if(!String.IsNullOrEmpty(push))outputs+="|[f=flv]"+push;
                if(capturePath!=null)outputs+="|[f=mp4:movflags=frag_keyframe+empty_moov]show.mp4";
                args+="-shortest "+(String.IsNullOrEmpty(push)&&capturePath==null?hls:"-flags +global_header -f tee "+Q(outputs));
            }
            else args+="-frames:v "+frames+" -movflags +faststart "+Q(Path.GetFullPath(recording));
            try
            {
                if(live)StartServer(lan?IPAddress.Any:IPAddress.Loopback);
                encoder=new Process();
                encoder.StartInfo=new ProcessStartInfo(ffmpeg,args){WorkingDirectory=temp,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true};
                encoder.ErrorDataReceived+=(s,e)=>{if(e.Data!=null) lock(errorGate)lastError=e.Data.Replace(String.IsNullOrEmpty(push)?"\0":push,"[配信先]");};
                encoder.Start();encoder.BeginErrorReadLine();
                running=true;
                if(live)new Thread(Serve){IsBackground=true}.Start();
                writer=new Thread(()=>WriteFrames(frames,live)){IsBackground=true};writer.Start();
            }
            catch{Dispose();throw;}
        }
        void WriteFrames(int frameLimit,bool live)
        {
            var timer=Stopwatch.StartNew();int i=0;
            try
            {
                var pipe=encoder.StandardInput.BaseStream;
                while(running && (live||i<frameLimit))
                {
                    if(live)
                    {
                        int wait=(int)(i*1000.0/30.0-timer.Elapsed.TotalMilliseconds);
                        if(wait>0)Thread.Sleep(wait);
                    }
                    byte[] rgb=Show.Carrier(show.Packet(i,live?(double?)null:i*show.Get(6)/1800.0));
                    pipe.Write(rgb,0,rgb.Length);i++;
                }
                pipe.Flush();pipe.Close();
            }
            catch(Exception e){if(running)lock(errorGate){if(lastError=="")lastError=e.Message;}}
            finally {running=false;}
        }
        public void WaitRecording(){writer.Join();encoder.WaitForExit();if(encoder.ExitCode!=0)throw new IOException(Error);}
        void Serve()
        {
            try{while(running){TcpClient client=listener.AcceptTcpClient();ThreadPool.QueueUserWorkItem(_=>Respond(client));}}
            catch(SocketException){} catch(ObjectDisposedException){}
        }
        void Respond(TcpClient client)
        {
            using(client)
            try
            {
                client.ReceiveTimeout=2500;client.SendTimeout=4000;
                var io=client.GetStream();
                var request=new StringBuilder();int ch;uint tail=0;
                while(request.Length<8192 && (ch=io.ReadByte())>=0)
                {
                    request.Append((char)ch);tail=(tail<<8)|(byte)ch;
                    if(tail==0x0d0a0d0a)break;
                }
                string[] lines=request.ToString().Split(new[]{"\r\n"},StringSplitOptions.None);
                string[] parts=lines[0].Split(' ');string url=parts.Length>=2?parts[1].Split('?')[0]:"";
                bool head=parts.Length>0&&parts[0]=="HEAD";
                string name=url.StartsWith("/live/",StringComparison.Ordinal)?url.Substring(6):"";
                bool allowed=name=="index.m3u8"||(name.Length==15&&name.StartsWith("seg_")&&name.EndsWith(".ts")&&name.Substring(4,8).All(Char.IsDigit));
                byte[] bytes=null;
                if(allowed && (head||parts[0]=="GET"))
                    try{bytes=File.ReadAllBytes(Path.Combine(temp,name));}catch(IOException){}
                int begin=0,count=bytes==null?0:bytes.Length;string rangeHeader="";
                string range=lines.FirstOrDefault(x=>x.StartsWith("Range: bytes=",StringComparison.OrdinalIgnoreCase));
                if(bytes!=null && range!=null)
                {
                    string[] bounds=range.Substring(13).Split('-');int first,last;
                    if(bounds.Length==2 && Int32.TryParse(bounds[0],out first) && first>=0 && first<bytes.Length)
                    {
                        if(!Int32.TryParse(bounds[1],out last))last=bytes.Length-1;
                        begin=first;count=Math.Min(bytes.Length-1,Math.Max(first,last))-first+1;
                        rangeHeader="Content-Range: bytes "+begin+"-"+(begin+count-1)+"/"+bytes.Length+"\r\n";
                    }
                }
                string header="HTTP/1.1 "+(bytes==null?"404 Not Found":rangeHeader==""?"200 OK":"206 Partial Content")+"\r\nConnection: close\r\nCache-Control: no-cache\r\nAccess-Control-Allow-Origin: *\r\nAccept-Ranges: bytes\r\n"+rangeHeader+"Content-Type: "+(name.EndsWith(".ts")?"video/mp2t":"application/vnd.apple.mpegurl")+"\r\nContent-Length: "+count+"\r\n\r\n";
                byte[] data=Encoding.ASCII.GetBytes(header);io.Write(data,0,data.Length);
                if(bytes!=null&&!head)io.Write(bytes,begin,count);
            }
            catch(IOException){}catch(SocketException){}catch(ObjectDisposedException){}
        }
        public void Dispose()
        {
            running=false;
            bool complete=false;
            if(listener!=null){listener.Stop();listener=null;}
            if(encoder!=null)
            {
                try{if(writer!=null && !writer.Join(1700))encoder.Kill();}catch(InvalidOperationException){}
                try{if(!encoder.HasExited && !encoder.WaitForExit(1800))encoder.Kill();
                    complete=encoder.HasExited && encoder.ExitCode==0;}catch(InvalidOperationException){}
                if(writer!=null)writer.Join(600);
                encoder.Dispose();encoder=null;
            }
            if(Directory.Exists(temp))
            {
                string capture=Path.Combine(temp,"show.mp4");
                if(capturePath!=null && File.Exists(capture))
                {
                    if(!complete || new FileInfo(capture).Length==0)
                    {lock(errorGate)lastError="録画を最後まで書き出せませんでした。録画原本 "+capture;return;}
                    string pending=capturePath+"."+Guid.NewGuid().ToString("N")+".part";
                    try
                    {
                        File.Copy(capture,pending);
                        RecordingFile.Publish(pending,capturePath,replaceCapture);
                    }
                    catch(IOException e){lock(errorGate)lastError=e.Message+"  録画原本 "+capture;return;}
                    catch(UnauthorizedAccessException e){lock(errorGate)lastError=e.Message+"  録画原本 "+capture;return;}
                    finally{try{File.Delete(pending);}catch(IOException){}catch(UnauthorizedAccessException){}}
                }
                try{foreach(string p in Directory.GetFiles(temp))File.Delete(p);Directory.Delete(temp);}catch(IOException){}
            }
        }
    }
}

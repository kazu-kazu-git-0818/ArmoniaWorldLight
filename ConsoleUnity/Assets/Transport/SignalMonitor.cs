using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using PrismLive.Control;

// FFmpeg emits top-down RGB. The same pixels supply the operator image and the PL1 detector.
internal sealed class SignalMonitor : IDisposable
{
    internal const int Width=640, Height=360;
    readonly object gate=new object();
    readonly Process player;
    readonly Thread reader;
    readonly byte[] pending=new byte[Width*Height*3];
    bool fresh;
    volatile bool stopping;
    internal volatile bool Ended;
    string error="";
    internal string Error { get { lock(gate) return error; } }

    internal SignalMonitor(string address)
    {
        if(String.IsNullOrWhiteSpace(address) || address.IndexOfAny(new[]{'"','\r','\n'})>=0)
            throw new ArgumentException("受信する映像のURLまたはファイルを指定してください。");
        Uri uri;
        bool network=Uri.TryCreate(address,UriKind.Absolute,out uri) &&
            (uri.Scheme=="http" || uri.Scheme=="https" || uri.Scheme=="rtmp" || uri.Scheme=="rtmps" || uri.Scheme=="rtsp");
        if(!network && !File.Exists(address)) throw new FileNotFoundException("受信する映像が見つかりません。");
        string options=network?"-rw_timeout 8000000 ":"";
        if(network && uri.AbsolutePath.EndsWith(".m3u8",StringComparison.OrdinalIgnoreCase)) options+="-live_start_index -1 ";
        string args="-hide_banner -loglevel error -nostdin "+options+"-re -i \""+address+"\" -an -sn -dn -vf fps=15,scale=640:360 -threads 2 -f rawvideo -pix_fmt rgb24 pipe:1";
        player=new Process{StartInfo=new ProcessStartInfo(Output.FFmpeg(),args){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}};
        player.ErrorDataReceived+=(s,e)=>{if(e.Data!=null) lock(gate)error=e.Data.Replace(address,"[入力映像]");};
        player.Start();
        player.BeginErrorReadLine();
        reader=new Thread(Read){IsBackground=true,Name="Prism monitor RGB"};
        reader.Start();
    }

    void Read()
    {
        var frame=new byte[pending.Length];
        try
        {
            var stream=player.StandardOutput.BaseStream;
            while(!stopping)
            {
                int used=0;
                while(used<frame.Length)
                {
                    int count=stream.Read(frame,used,frame.Length-used);
                    if(count==0)return;
                    used+=count;
                }
                lock(gate){Buffer.BlockCopy(frame,0,pending,0,frame.Length);fresh=true;}
            }
        }
        catch(IOException){}catch(ObjectDisposedException){}
        finally{Ended=true;}
    }

    internal bool Next(byte[] destination)
    {
        lock(gate)
        {
            if(!fresh)return false;
            fresh=false;Buffer.BlockCopy(pending,0,destination,0,pending.Length);return true;
        }
    }

    static int FooterByte(byte[] rgb,bool inverted,int column,bool chroma,int baseRow=64)
    {
        int value=0;
        for(int row=0;row<8;row++)
        {
            int y=(2*(baseRow+row)+1)*Height/144;
            int line=(inverted?Height-1-y:y)*Width*3+1,cell=line+3*((2*column+1)*Width/256);
            int bit;
            if(chroma)bit=rgb[cell-1]>rgb[cell+1]?1:0;
            else
            {
                int lo=rgb[line+3*(Width/256)],hi=rgb[line+3*(3*Width/256)];
                if(hi-lo<45)return -1;
                bit=rgb[cell]>(lo+hi)/2?1:0;
                if(column>=2)bit^=(column*17+row*11+(column>>1)+(row>>1))&1;
            }
            value=value*2+bit;
        }
        return value;
    }

    internal static bool Decode(byte[] rgb,byte[] packet,bool inverted)
    {
        if(packet.Length!=32 && packet.Length!=64 && packet.Length!=Show.ConductorColumns && packet.Length!=Show.ProgramColumns && packet.Length!=Show.CueBytes && packet.Length!=Show.FixtureBytes && packet.Length!=Show.EnsembleBytes)return false;
        Array.Clear(packet,0,packet.Length);
        for(int row=0;row<8;row++)
        {
            int line=(row*2+1)*Height/144;
            int offset=(inverted?Height-1-line:line)*Width*3+1;
            int dark=rgb[offset+3*(Width/256)], light=rgb[offset+3*(3*Width/256)];
            if(light-dark<45)return false;
            int threshold=(light+dark)/2;
            for(int col=0;col<Math.Min(packet.Length,Show.ProgramColumns);col++)
            {
                int bit=rgb[offset+3*((2*col+1)*Width/256)]>threshold?1:0;
                if(col>=2)bit^=(col*17+row*11+(col>>1)+(row>>1))&1;
                packet[col]|=(byte)(bit<<(7-row));
                if(packet.Length>=Show.CueBytes && col>=Show.ChromaStart && col<Show.ChromaStart+(packet.Length>=Show.EnsembleBytes?20:packet.Length>=Show.FixtureBytes?18:16))
                {
                    int cell=offset+3*((2*col+1)*Width/256);
                    int channel=col<96?128+col-Show.ChromaStart:col<98?400+col-96:914+col-98;
                    if(rgb[cell-1]>rgb[cell+1])packet[channel]|=(byte)(1<<(7-row));
                }
            }
        }
        if(packet[0]!=0 || packet[1]!=255 || packet[2]!=80 || packet[3]!=76 ||
            !PerformerPatch.ValidFlags(packet[4],packet[27]))return false;
        if(packet.Length>=64 && !CheckCompanion(packet))return false;
        if(packet.Length>=Show.ConductorColumns)
        {
            if(packet[34]==2 && (packet[58]==67 || packet[59]==3))
            { if(packet[58]!=67 || packet[59]!=3 || !Show.ValidConductorFrame(packet))return false; }
            else Array.Clear(packet,64,40);
        }
        if(packet.Length>=Show.ProgramColumns)
        {
            if(Show.HasProgramMarker(packet))
            {
                if(packet[64]!=67 || packet[65]!=68 || !Show.ValidProgramFrame(packet))return false;
            }
            else Array.Clear(packet,104,24);
        }
        if(packet.Length>=Show.CueBytes)
        {
            if(Show.HasPatchMarker(packet))
            {
                if(!Show.HasProgramMarker(packet) || !Show.ValidPatchFrame(packet))return false;
            }
            else Array.Clear(packet,128,16);
        }
        if(packet.Length>=Show.FixtureBytes && !Show.HasFixtureHeader(packet) &&
           FooterByte(rgb,inverted,2,false)==70 && FooterByte(rgb,inverted,3,false)==82 &&
           FooterByte(rgb,inverted,119,true)==185 && FooterByte(rgb,inverted,120,true)==173)return false;
        if(packet.Length>=Show.FixtureBytes && Show.HasFixtureHeader(packet))
        {
            if(!Show.HasPatchMarker(packet))return false;
            for(int row=0;row<8;row++)
            {
                int y=(2*(64+row)+1)*Height/144;
                int line=(inverted?Height-1-y:y)*Width*3+1;
                int lo=rgb[line+3*(Width/256)],hi=rgb[line+3*(3*Width/256)];
                if(hi-lo<45)return false;
                for(int col=0;col<128;col++)
                {
                    int cell=line+3*((2*col+1)*Width/256);
                    int bit=rgb[cell]>(lo+hi)/2?1:0;
                    if(col>=2)bit^=(col*17+row*11+(col>>1)+(row>>1))&1;
                    packet[144+col]|=(byte)(bit<<(7-row));
                    if(rgb[cell-1]>rgb[cell+1])packet[272+col]|=(byte)(1<<(7-row));
                }
            }
            if(!Show.ValidFixtureFrame(packet))return false;
        }
        if(packet.Length>=Show.EnsembleBytes){
            bool footer=FooterByte(rgb,inverted,2,false,48)==69 && FooterByte(rgb,inverted,3,false,48)==78 &&
                FooterByte(rgb,inverted,124,true,56)==186 && FooterByte(rgb,inverted,125,true,56)==177;
            if(Show.HasEnsembleHeader(packet) || footer){
                if(!Show.HasFixtureHeader(packet) || !Show.HasEnsembleHeader(packet))return false;
                for(int bank=0;bank<2;bank++)for(int col=0;col<128;col++){
                    int first=402+bank*256,top=48+bank*8;
                    int value=FooterByte(rgb,inverted,col,false,top);
                    if(value<0)return false;
                    packet[first+col]=(byte)value;
                    packet[first+128+col]=(byte)FooterByte(rgb,inverted,col,true,top);
                }
                if(!Show.ValidEnsembleFrame(packet))return false;
            }else{packet[914]=0;packet[915]=0;}
        }
        return Show.Checksum(packet,0,31)==packet[31] && packet[6]>=40 && packet[6]<=240 && packet[10]<6 && packet[11]<6 &&
            (packet[4]==5?(packet[12]&7)<5 && (packet[12]>>3)<=20:packet[12]<5) &&
            packet[13]<=100 && packet[14]<=100 && packet[15]<=100 && packet[16]<6 &&
            packet[17]<5 && packet[18]<3 && packet[19]<3 && packet[20]<3 && packet[21]<=packet[22] &&
            packet[22]<=100 && packet[23]<=100 && (packet[4]>=3?(packet[24]&15)<(packet[4]==5?13:12) && (packet[4]>=4 || (packet[24]>>4)>0):packet[24]<12) &&
            (packet[4]==5?packet[25]<128:packet[25]<4) && packet[26]<=100 &&
            ArenaPatch.Valid(packet[4],packet[28]) && packet[29]<=3 && packet[30]<=100;
    }

    static bool CheckCompanion(byte[] p)
    {
        bool leading=p[32]==65 && p[33]==87, trailing=p[60]==190 && p[61]==168;
        if(p[4]!=5 || (!leading && !trailing))
        {
            Array.Clear(p,32,32);
            return true;
        }
        if(!leading || !trailing || (p[34]!=1 && p[34]!=2) || p[35]!=p[5] || p[62]!=p[31] ||
           p[63]!=Show.Checksum(p,32,63))return false;
        int channels=p[34]==1?17:22;
        for(int i=0;i<channels;i++)
            if(p[36+i]<Show.SpectrumMin[i] || p[36+i]>Show.SpectrumMax[i])return false;
        return true;
    }

    public void Dispose()
    {
        stopping=true;
        try{if(!player.HasExited)player.Kill();}catch(InvalidOperationException){}
        reader.Join(1500);
        player.Dispose();
    }
}

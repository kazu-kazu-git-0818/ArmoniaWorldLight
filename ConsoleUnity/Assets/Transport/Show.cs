using System;
using System.Diagnostics;


namespace PrismLive.Control
{
    internal sealed partial class Show
    {
        public enum CueTiming { Immediate, NextBeat, NextBar }
        public struct CueStatus
        {
            public CueTiming Timing;
            public int Current, Pending, Stage, Stack;
            public double RemainingBeats;
        }
        public static readonly string[] Shapes={"扇の開閉","素早く開く","素早く閉じる","左右交互","ワイド保持","ソフトカーテン","スペクトル","三角開閉","時間差","ピンビーム","段階開閉","ソフトホールド","開く → 保持 → 閉じる"};
        public static readonly string[] Cues={"オープニング","Aメロ","バラード","ビルド","サビ","フィナーレ"};
        public static readonly string[] Pads={Cues[0],Cues[1],Cues[2],Cues[3],Cues[4],Cues[5],
            "ソロ","デュエット","月明かり","間奏","ダンスブレイク","アンコール"};
        // Wire channels 10–26, followed by orbit, rotation period, and depth (28–30).
        static readonly int[][] Looks={
            new[]{0,0,0,60,46,20,0,1,0,0,1,12,47,28,0,2,10,1,3,45},
            new[]{1,3,0,55,63,30,4,2,0,1,1,20,62,35,3,1,24,3,2,58},
            new[]{2,0,0,42,42,10,2,1,1,0,1,12,50,65,0,3,14,0,3,0},
            new[]{3,3,0,72,65,65,3,3,0,1,2,22,82,49,0,2,40,1,2,75},
            new[]{4,3,0,86,84,90,1,4,0,2,2,22,88,64,8,3,52,2,1,90},
            new[]{5,4,0,100,94,72,0,4,2,1,2,27,96,73,11,3,48,4,1,95},
            new[]{2,0,0,68,20,30,5,1,0,0,1,10,25,24,1,2,0,1,2,46},
            new[]{1,3,0,70,40,35,1,2,0,1,1,15,70,40,3,1,18,3,2,72},
            new[]{2,0,0,38,24,20,2,2,1,0,1,10,65,64,6,3,26,1,3,58},
            new[]{3,3,0,78,45,65,3,3,0,1,1,12,82,45,9,1,46,4,2,80},
            new[]{4,3,0,92,50,85,4,4,0,2,2,8,92,70,7,0,70,2,0,98},
            new[]{5,4,0,94,60,75,0,4,2,1,2,12,96,72,11,1,52,4,1,100}
        };
        public static int PadColor(int pad) {return Looks[pad][6];}
        public readonly object Gate=new object();
        public readonly PerformerPatch performers=new PerformerPatch();
        readonly int[] values=new int[32];
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly CueFade transition=new CueFade();
        double origin, beatAtOrigin, lastTap=-100;
        readonly double[] taps=new double[5];
        int tapCount, currentPad=-1, pendingPad=-1;
        const int StageCode=12;
        int liveStage=-1;
        // A stacked playback and a direct key share a single standby position.
        // Program cues update the Unity UI, so only the player thread consumes these.
        int pendingStack=-1;
        internal void CancelStack(){lock(Gate)pendingStack=-1;}
        internal void RequestStack(int key)
        {
            lock(Gate)
            {
                double beat=BeatAt(clock.Elapsed.TotalSeconds);
                CommitDueLocked(beat);
                tourActive=tourFinished=false;
                pendingPad=pendingStack=-1;pendingStage=null;
                pendingStack=key;
                dueBeat=timing==CueTiming.Immediate?beat:NextBoundary(beat);
            }
        }
        internal int PopStack(bool force)
        {
            lock(Gate)
            {
                if(pendingStack<0 || (!force && BeatAt(clock.Elapsed.TotalSeconds)<dueBeat))return -1;
                int key=pendingStack;
                pendingStack=-1;
                return key;
            }
        }
        LookFile pendingStage;
        CueTiming timing;
        int fxMask;
        int arenaDensity,arenaLook;
        int barMode,bloom=50;
        double flashUntil=-1;
        public int colorScheme { get; private set; }
        public int BarMode {get {lock(Gate) return barMode;}}
        public int Bloom {get {lock(Gate) return bloom;}}
        public void SetColorScheme(int value) {lock(Gate) colorScheme=Math.Max(0,Math.Min(3,value));}
        public void SetBarMode(int value) {lock(Gate) barMode=Math.Max(0,Math.Min(3,value));}
        public void SetBloom(int percent) {lock(Gate) bloom=Math.Max(0,Math.Min(20,(percent+2)/5))*5;}
        public void FlashOnce() {lock(Gate) flashUntil=clock.Elapsed.TotalSeconds+.22;}
        public int ArenaDensity {get {lock(Gate) return arenaDensity;}}
        public int ArenaLook {get {lock(Gate) return arenaLook;}}
        public void SetArenaDensity(int value) {lock(Gate) arenaDensity=Math.Max(0,Math.Min(3,value));}
        public void SetArenaLook(int value) {lock(Gate) arenaLook=Math.Max(0,Math.Min(5,value));}
        public int FxMask {get {lock(Gate) return fxMask;}}
        public void ToggleFx(int index) {if(index>=0 && index<4) lock(Gate) fxMask^=1<<index;}
        // Trim the optical response after sampling the cue, before packing the public PL5 frame.
        // A legacy desk or a stream recording therefore renders exactly the same result.
        readonly int[] influence={100,100,100,100};
        public int GetInfluence(int channel) {lock(Gate) return influence[channel];}
        public void SetInfluence(int channel,int percent)
        {
            lock(Gate) influence[channel]=Math.Max(0,Math.Min(100,percent));
        }
        static int Attenuate(int value,int percent) {return (value*percent+50)/100;}
        double dueBeat;
        public Show() {ApplyLook(LookFile.Factory());}
        public int Get(int n) {lock(Gate) return values[n];}
        public void Put(int n,int value)
        {
            lock(Gate)
            {
                double now=clock.Elapsed.TotalSeconds;
                if(n==27 && value!=0)
                {
                    tourActive=tourFinished=false;
                    pendingPad=pendingStack=-1;pendingStage=null;
                    transition.Clear();
                }
                else CommitDueLocked(BeatAt(now));
                if(n==6) {draftTempo=Math.Max(40,Math.Min(240,value));return;}
                values[n]=value;
                transition.Release(n);
                // Both aperture bounds must stay ordered, even mid-fade while one knob is moved.
                if(n==21) {values[22]=Math.Max(values[22],value);transition.Release(22);}
                if(n==22) {values[21]=Math.Min(values[21],value);transition.Release(21);}
            }
        }
        double BeatAt(double seconds) {return beatAtOrigin+(seconds-origin)*values[6]/60.0;}
        public double Beat {get {lock(Gate) return BeatAt(clock.Elapsed.TotalSeconds);}}
        public void Downbeat()
        {
            lock(Gate)
            {
                if(tourActive) {StartTour();return;}
                origin=clock.Elapsed.TotalSeconds;
                beatAtOrigin=0;
                if((conductor[0]&128)==0)poseWord=0;
                transition.Clear();
                if(pendingPad>=0 || pendingStack>=0) dueBeat=NextBoundary(0);
            }
        }
        public void Tap()
        {
            lock(Gate)
            {
                double now=clock.Elapsed.TotalSeconds,span=now-lastTap;
                
                lastTap=now;
                if(span<.24||span>1.55)tapCount=0;
                else
                {
                    taps[tapCount%taps.Length]=span;tapCount++;
                    int count=Math.Min(tapCount,taps.Length);
                    var sorted=new double[count];Array.Copy(taps,sorted,count);Array.Sort(sorted);
                    double median=(sorted[(count-1)/2]+sorted[count/2])*.5;
                    draftTempo=Math.Max(40,Math.Min(240,(int)Math.Round(60/median)));
                }
                
            }
        }
        public void SetTiming(CueTiming value)
        {
            lock(Gate)
            {
                double beat=BeatAt(clock.Elapsed.TotalSeconds);
                CommitDueLocked(beat);
                timing=value;
                if(value==CueTiming.Immediate) {pendingPad=pendingStack=-1;pendingStage=null;}
                else if(pendingPad>=0 || pendingStack>=0) dueBeat=NextBoundary(beat);
            }
        }
        double NextBoundary(double beat)
        {
            int interval=timing==CueTiming.NextBar?4:1;
            return (Math.Floor(beat/interval)+1)*interval;
        }
        public void ChoosePad(int pad)
        {
            lock(Gate)
            {
                double beat=BeatAt(clock.Elapsed.TotalSeconds);
                CommitDueLocked(beat);
                tourActive=tourFinished=false;
                pendingStack=-1;
                if(timing==CueTiming.Immediate) ApplyPadLocked(pad,beat);
                else {pendingStage=null;pendingPad=pad;dueBeat=NextBoundary(beat);}
            }
        }
        public void ChooseStageLook(LookFile look,int bank,int part)
        {
            look.Validate();
            lock(Gate)
            {
                double beat=BeatAt(clock.Elapsed.TotalSeconds);
                CommitDueLocked(beat);
                int id=bank*3+part;
                tourActive=tourFinished=false;
                if(id==liveStage && SameLighting(look)){pendingPad=pendingStack=-1;pendingStage=null;return;}
                pendingStack=-1;pendingPad=StageCode+id;pendingStage=look;
                if(timing==CueTiming.Immediate)TakePending(beat);
                else dueBeat=NextBoundary(beat);
            }
        }
        internal void SetCurrentStage(int bank,int slot) {lock(Gate) liveStage=bank*3+slot;}
        void TakePending(double beat)
        {
            if(pendingPad<0)return;
            if(pendingPad<StageCode) {ApplyPadLocked(pendingPad,beat);return;}
            int id=pendingPad-StageCode;
            var incoming=pendingStage;
            pendingStage=null;
            ApplyLook(incoming,true,true,beat);
            liveStage=id;
        }
        public void Go()
        {
            lock(Gate) TakePending(BeatAt(clock.Elapsed.TotalSeconds));
        }
        public void Cancel() {lock(Gate){pendingPad=pendingStack=-1;pendingStage=null;}}
        public CueStatus ReadCueStatus()
        {
            lock(Gate)
            {
                double beat=BeatAt(clock.Elapsed.TotalSeconds);
                CommitDueLocked(beat);
                return new CueStatus{Timing=timing,Current=currentPad,Pending=pendingPad,Stage=liveStage,Stack=pendingStack,
                    RemainingBeats=pendingPad<0 && pendingStack<0?0:Math.Max(0,dueBeat-beat)};
            }
        }
        public void Recall(int pad) {lock(Gate) ApplyPadLocked(pad,BeatAt(clock.Elapsed.TotalSeconds));}
        void CommitDueLocked(double beat)
        {
            AdvanceTourLocked(beat);
            if(pendingPad>=0 && beat>=dueBeat) TakePending(dueBeat);
        }
        void ApplyPadLocked(int pad,double beat)
        {
            ActiveFocus=-1;
            if(currentPad>=0 && values[27]==0) transition.Begin(values,beat);
            program[0]=0;
            int[] look=Looks[pad];
            Array.Copy(look,0,values,10,17);
            Array.Copy(look,17,values,28,3);
            currentPad=pad;
            pendingPad=pendingStack=-1;
            liveStage=-1;pendingStage=null;
        }
        public byte[] Packet(int seq,double? fixedBeat)
        {
            return BuildPacket(seq,fixedBeat,true);
        }
        byte[] BuildPacket(int seq,double? fixedBeat,bool mix)
        {
            lock(Gate)
            {
                double beat=fixedBeat??BeatAt(clock.Elapsed.TotalSeconds);
                CommitDueLocked(beat);
                byte[] data=new byte[EnsembleBytes];
                for(int i=0;i<values.Length;i++) data[i]=(byte)values[i];
                data[0]=0;data[1]=255;data[2]=80;data[3]=76;data[4]=1;data[5]=(byte)seq;
                int whole=(int)Math.Floor(beat);
                data[7]=(byte)(whole>>8);data[8]=(byte)whole;data[9]=(byte)((beat-whole)*256);
                if(values[27]==0) transition.Sample(data,beat);
                performers.Write(data);
                data[4]=5;
                // Ribbon optics and bar controls share reserved bits with motion and division.
                int halo=bloom;
                if(mix)
                {
                    data[30]=(byte)Attenuate(data[30],influence[0]);
                    data[22]=(byte)(data[21]+Attenuate(data[22]-data[21],influence[1]));
                    data[23]=(byte)Attenuate(data[23],influence[2]);
                    halo=Attenuate(bloom,influence[3]);
                }
                data[12]=(byte)((((halo+2)/5)<<3)|(data[12]&7));
                int flash=values[27]==0 && clock.Elapsed.TotalSeconds<flashUntil ? 16 : 0;
                data[25]=(byte)((colorScheme<<5)|flash|(barMode<<2)|(data[25]&3));
                data[24]=(byte)((fxMask<<4)|(data[24]&15));
                data[28]=(byte)((arenaDensity<<6)|(arenaLook<<3)|(data[28]&7));
                data[31]=Checksum(data,0,31);
                // The first 32 columns remain valid PL5. Its companion occupies the unused header area.
                data[32]=65; data[33]=87; data[34]=2; data[35]=data[5];
                for(int i=0;i<spectrum.Length;i++) data[36+i]=(byte)spectrum[i];
                data[58]=67;data[59]=3;
                data[60]=190; data[61]=168; // Complementary marker survives damage to either end.
                data[62]=data[31];          // Pair the banks even when the sequence number wraps.
                data[63]=Checksum(data,32,63);
                data[64]=67;data[65]=68;data[66]=1;data[67]=data[5];
                for(int i=0;i<32;i++) data[68+i]=(byte)conductor[i];
                if((conductor[0]&128)!=0 || poseWord!=0)
                {
                    data[66]=2;
                    data[100]=(byte)(poseWord>>8);data[101]=(byte)poseWord;
                }
                else {data[100]=188;data[101]=187;}
                data[102]=data[63];
                data[103]=Checksum(data,64,103);
                WriteProgram(data);
                WritePatch(data);
                WriteFixtureFrame(data);
                WriteEnsembleFrame(data);
                return data;
            }
        }
        internal static byte Checksum(byte[] data,int start,int end)
        {
            int crc=0;
            for(int i=start;i<end;i++)
            {
                crc^=data[i];
                for(int bit=0;bit<8;bit++) crc=((crc<<1)^((crc&128)!=0?7:0))&255;
            }
            return (byte)crc;
        }
        public static byte[] Carrier(byte[] data)
        {
            int columns=Math.Min(ProgramColumns,data.Length);
            bool fixtures=data.Length>=FixtureBytes;
            bool ensemble=data.Length>=EnsembleBytes;
            var rgb=new byte[columns*(ensemble?32:fixtures?16:8)*3];
            for(int row=0;row<8;row++) for(int col=0;col<columns;col++)
            {
                int bit=(data[col]>>(7-row))&1;
                if(col>=2)bit^=(col*17+row*11+(col>>1)+(row>>1))&1;
                int v=(col*43+row*71+data[5]*3)%51,i=(row*columns+col)*3;
                rgb[i]=(byte)(bit==1?142+v:17+v);
                rgb[i+1]=(byte)(bit==1?219+v/3:33+v/4);
                rgb[i+2]=(byte)(bit==1?179+v:70+v);
                // Sixteen red/blue differential columns carry CP1 on the existing
                // 128x8 grid. The green PL5 channel and the picture crop stay intact.
                if(data.Length>=CueBytes && col>=ChromaStart && col<ChromaStart+(ensemble?20:fixtures?18:16))
                {
                    int channel=col<96?128+col-ChromaStart:col<98?400+col-96:914+col-98;
                    bool red=(data[channel] & (1<<(7-row)))!=0;
                    int lo=bit==1?116:12, hi=bit==1?248:149;
                    rgb[i]=(byte)(red?hi:lo);rgb[i+2]=(byte)(red?lo:hi);
                }
            }
            if(fixtures)
            {
                for(int row=0;row<8;row++)for(int col=0;col<128;col++)
                {
                    int bit=(data[144+col]>>(7-row))&1;
                    if(col>=2)bit^=(col*17+row*11+(col>>1)+(row>>1))&1;
                    int p=((row+8)*128+col)*3;
                    bool red=(data[272+col]&(1<<(7-row)))!=0;
                    byte hi=(byte)(bit!=0?248:149),lo=(byte)(bit!=0?116:12);
                    rgb[p]=red?hi:lo;rgb[p+1]=(byte)(bit!=0?224:37);rgb[p+2]=red?lo:hi;
                }
            }
            if(ensemble){
                WriteCarrierBank(rgb,data,402,16);WriteCarrierBank(rgb,data,658,24);
            }
            return rgb;
        }
        static void WriteCarrierBank(byte[] rgb,byte[] data,int bank,int top)
        {
            for(int row=0;row<8;row++)for(int col=0;col<128;col++){
                int bit=(data[bank+col]>>(7-row))&1;
                if(col>=2)bit^=(col*17+row*11+(col>>1)+(row>>1))&1;
                int p=((row+top)*128+col)*3;
                bool red=(data[bank+128+col]&(1<<(7-row)))!=0;
                byte hi=(byte)(bit!=0?248:149),lo=(byte)(bit!=0?116:12);
                rgb[p]=red?hi:lo;rgb[p+1]=(byte)(bit!=0?224:37);rgb[p+2]=red?lo:hi;
            }
        }
    }
}


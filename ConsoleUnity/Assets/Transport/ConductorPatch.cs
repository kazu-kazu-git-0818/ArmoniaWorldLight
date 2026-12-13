using System;

namespace PrismLive.Control
{
    internal sealed partial class Show
    {
        internal const int ConductorColumns = 104;
        internal static readonly int[] ConductorDefault = {
            127,0, 0,0,0,0,0,0,0, 50,50,50,50,50,50,50, 0,0,90,90,0,0,
            80,220,210,228,80,147,255,180,75,0
        };
        static readonly int[] ConductorMax = {
            255,127,100,100,100,100,100,100,100,100,100,100,100,100,100,100,
            32,7,180,180,3,3,255,255,255,255,255,255,255,255,255,5
        };
        readonly int[] conductor=(int[])ConductorDefault.Clone();
        // In hold, this is the frozen score beat. In run, it is added to the live beat.
        // The optical scores repeat on a 256-beat boundary or a divisor thereof.
        int poseWord;
        int draftTempo=120;
        static int EncodePose(double beats)
        {
            return (int)Math.Round(((beats%256d+256d)%256d)*256d)&65535;
        }
        void UpdateHold(int mask)
        {
            if(((mask^conductor[0])&128)==0)return;
            double live=BeatAt(clock.Elapsed.TotalSeconds);
            poseWord=EncodePose(poseWord/256d+((mask&128)!=0?live:-live));
        }
        internal int DraftTempo { get { lock(Gate) return draftTempo; } }
        internal int GetConductor(int i) {lock(Gate)return conductor[i];}
        internal void SetConductor(int i,int value)
        {
            lock(Gate)
            {
                value=Math.Max(0,Math.Min(ConductorMax[i],value));
                if(i==0)UpdateHold(value);
                conductor[i]=value;
            }
        }
        internal int PaletteMatch { get { lock(Gate)return ShowPalettes.Match(conductor); } }
        internal void ApplyPalette(int id)
        {
            if(id<0 || id>=ShowPalettes.Count)return;
            lock(Gate)ShowPalettes.Apply(conductor,id);
        }
        internal void SwitchGate(int channel,int family)
        {
            lock(Gate) SetConductor(channel,conductor[channel]^(1<<family));
        }
        internal static bool ValidConductor(int[] v)
        {
            if(v==null || v.Length!=32)return false;
            for(int i=0;i<v.Length;i++) if(v[i]<0 || v[i]>ConductorMax[i])return false;
            return true;
        }
        internal static bool ValidConductorFrame(byte[] v)
        {
            if(v==null || v.Length<104 || v[64]!=67 || v[65]!=68 || (v[66]!=1 && v[66]!=2) || v[67]!=v[5] ||
                v[102]!=v[63] || v[103]!=Checksum(v,64,103))return false;
            if(v[66]==1 && ((v[68]&128)!=0 || v[100]!=188 || v[101]!=187))return false;
            for(int i=0;i<32;i++) if(v[68+i]>ConductorMax[i])return false;
            return true;
        }
        internal void CommitTempo()
        {
            lock(Gate)
            {
                double now=clock.Elapsed.TotalSeconds;
                double previous=BeatAt(now);
                CommitDueLocked(previous);
                if((conductor[0]&128)==0)poseWord=0;
                origin=now;beatAtOrigin=0;values[6]=draftTempo;
                transition.Rephase(-previous);
                if(pendingPad>=0 || pendingStack>=0)dueBeat=NextBoundary(0);
                if(tourActive)tourBeatOffset+=previous;
            }
        }
    }
}
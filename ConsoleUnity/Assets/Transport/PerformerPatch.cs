using System;

namespace PrismLive.Control
{
    internal sealed class PerformerPatch
    {
        public static readonly int[] Counts={1,2,3,5};
        public bool Enabled {get; private set;}=true;
        public int Formation {get; private set;}=2;
        public int Solo {get; private set;}
        public bool Tracking {get; private set;}

        // Accesses from the desktop are serialized by Show.Gate along with the rest of the packet.
        public void Enable(bool on) {Enabled=on;}
        public void SetFormation(int index)
        {
            Formation=Math.Max(0,Math.Min(3,index));
            if(Solo>Counts[Formation]) Solo=0;
            Enabled=true;
        }
        public void SetSolo(int member)
        {
            Solo=Math.Max(0,Math.Min(Counts[Formation],member));
            Enabled=true;
        }
        public void SetTracking(bool follow) {Tracking=follow;Enabled=true;}
        public void Write(byte[] data)
        {
            data[4]=(byte)(Enabled?2:1);
            int flags=data[27]&1;
            if(Enabled) flags|=128|(Tracking?64:0)|(Solo<<3)|(Formation<<1);
            data[27]=(byte)flags;
        }
        public static bool ValidFlags(int version,int flags)
        {
            if(version==1 || (version>=3 && version<=5 && (flags&128)==0)) return flags<=1;
            return version>=2 && version<=5 && (flags&128)!=0 && ((flags>>3)&7)<=Counts[(flags>>1)&3];
        }
    }
}

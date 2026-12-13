using System;

namespace PrismLive.Control
{
    // Called under Show.Gate. Store the actual output at the start of an interrupted transition.
    internal sealed class CueFade
    {
        static readonly int[] Channels={13,14,21,22,23,26,30};
        readonly double[] from=new double[32];
        readonly bool[] active=new bool[32];
        double start;

        double Progress(double beat)
        {
            double t=Math.Max(0,Math.Min(1,beat-start));
            return t*t*(3-2*t);
        }
        public void Begin(int[] values,double beat)
        {
            double t=Progress(beat);
            foreach(int n in Channels)
            {
                from[n]=active[n]?from[n]+(values[n]-from[n])*t:values[n];
                active[n]=true;
            }
            start=beat;
        }
        public void Release(int n) {active[n]=false;}
        public void Clear() {Array.Clear(active,0,active.Length);}
        public void Rephase(double deltaBeats) {start+=deltaBeats;}
        public void Sample(byte[] data,double beat)
        {
            double t=Progress(beat);
            if(t>=1) {Clear();return;}
            foreach(int n in Channels)
                if(active[n]) data[n]=(byte)Math.Round(from[n]+(data[n]-from[n])*t);
        }
    }
}

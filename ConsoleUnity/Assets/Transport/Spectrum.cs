using System;

namespace PrismLive.Control
{
    internal sealed partial class Show
    {
        internal static readonly int[] SpectrumDefault = {100,100,100,100,100,100,0,1,60,12,0,12,0,0,0,0,100,0,70,35,55,100};
        internal static readonly int[] SpectrumMin = {0,0,0,0,0,0,0,0,0,1,0,1,0,0,0,0,0,0,0,0,0,0};
        internal static readonly int[] SpectrumMax = {100,100,100,100,100,100,8,2,100,64,64,64,64,4,100,4,100,4,100,100,100,100};
        readonly int[] spectrum = (int[])SpectrumDefault.Clone();

        public int GetSpectrum(int index)
        {
            lock(Gate) return spectrum[index];
        }
        public void SetSpectrum(int index,int value)
        {
            lock(Gate) spectrum[index] = Math.Max(SpectrumMin[index],Math.Min(SpectrumMax[index],value));
        }
        public int[] CopySpectrum() { lock(Gate) return (int[])spectrum.Clone(); }

        internal static bool ValidSpectrum(int[] patch)
        {
            if(patch == null || (patch.Length != 17 && patch.Length != SpectrumDefault.Length)) return false;
            for(int i=0;i<patch.Length;i++)
                if(patch[i]<SpectrumMin[i] || patch[i]>SpectrumMax[i])return false;
            return true;
        }
    }
}

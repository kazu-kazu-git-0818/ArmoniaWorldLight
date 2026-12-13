using PrismLive.Control;

internal static class ArmoniaPreviewPatch
{
    internal static bool ReadConductor(byte[] packet,int[] patch)
    {
        bool has=packet!=null && packet.Length>=104 && packet[64]==67 && packet[65]==68;
        bool changed=false;
        for(int i=0;i<32;i++)
        {
            int v=has?packet[68+i]:Show.ConductorDefault[i];
            changed|=patch[i]!=v;patch[i]=v;
        }
        return changed;
    }
    // The output packet is produced or validated atomically by Show/SignalMonitor.
    internal static bool ReadFixtureRows(byte[] packet,byte[] dest)
    {
        if(dest==null || dest.Length!=Show.FixtureRowsLength)return false;
        if(!Show.HasFixtureHeader(packet)){System.Array.Clear(dest,0,dest.Length);return false;}
        System.Array.Copy(packet,Show.FixturePayload,dest,0,dest.Length);
        return true;
    }
    internal static bool ReadEnsembleRows(byte[] packet,byte[] dest)
    {
        if(dest==null || dest.Length!=EnsembleChannels.Length)return false;
        if(!Show.HasEnsembleHeader(packet)){System.Array.Clear(dest,0,dest.Length);return false;}
        Show.ReadEnsembleFrame(packet,dest);return true;
    }
    internal static bool ReadPatch(byte[] packet,int[] patch)
    {
        bool has=Show.ValidPatchFrame(packet);
        for(int i=0;i<ProgrammerChannels.PatchCount;i++)
            patch[i]=has?packet[132+i]:ProgrammerChannels.PatchDefault(i);
        return has;
    }
    internal static bool ReadProgram(byte[] packet,int[] patch)
    {
        bool has=Show.ValidProgramFrame(packet);
        for(int i=0;i<ProgrammerChannels.Count;i++)
            patch[i]=has?packet[108+i]:ProgrammerChannels.Default(i);
        return has;
    }
    internal static double Pose(byte[] packet,double score)
    {
        if(packet==null || packet.Length<104 || packet[66]!=2)return score;
        double value=(packet[100]*256+packet[101])/256d;
        return (packet[68]&128)!=0?value:score+value;
    }

    internal static int At(byte[] packet,int index)
    {
        if(packet!=null && packet.Length>=64 && packet[32]==65 && packet[33]==87 && (packet[34]==2 || (packet[34]==1 && index<17)) && packet[35]==packet[5])
            return ArmoniaMix.Limit(index,packet[36+index]);
        return index==7 ? 0 : Show.SpectrumDefault[index];
    }
}

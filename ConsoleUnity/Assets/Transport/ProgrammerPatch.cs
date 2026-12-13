using System;

namespace PrismLive.Control
{
    internal sealed partial class Show
    {
        internal const int ProgramColumns=128;
        internal const int CueBytes=144;
        internal const int ChromaStart=80;
        internal const int FixtureRowsLength=238,FixtureBytes=402,FixtureBank=144;
        internal const int FixturePayload=153;
        readonly byte[] fixtureRows=new byte[FixtureRowsLength];
        internal byte[] FixtureRowsCopy(){lock(Gate)return (byte[])fixtureRows.Clone();}
        internal bool MatchesFixtureRows(byte[] rows)
        {
            if(rows==null || rows.Length!=FixtureRowsLength)return false;
            lock(Gate)for(int i=0;i<FixtureRowsLength;i++)if(fixtureRows[i]!=rows[i])return false;
            return true;
        }
        internal static bool ValidFixtureRows(byte[] rows)
        {
            if(rows==null || rows.Length!=FixtureRowsLength)return false;
            for(int i=0;i<rows.Length;i+=7)
                if(rows[i]>15 || rows[i+1]>180 || rows[i+2]>180 || rows[i+6]>100)return false;
            return true;
        }
        internal void ApplyFixtureRows(byte[] rows,int fadeDeciseconds=-1)
        {
            if(!ValidFixtureRows(rows) || fadeDeciseconds < -1 || fadeDeciseconds>100)throw new ArgumentException("個別灯体またはフェードの範囲を確認してください");
            lock(Gate)
            {
                Array.Copy(rows,fixtureRows,FixtureRowsLength);
                if(fadeDeciseconds>=0)patch[6]=fadeDeciseconds;
            }
        }
        internal void ApplyMotionCue(int[] positions,int[] address,byte[] rows)
        {
            if(!ValidFixtureRows(rows))throw new ArgumentException("個別灯体の範囲を確認してください");
            lock(Gate){ApplyMotionCue(positions,address);Array.Copy(rows,fixtureRows,FixtureRowsLength);}
        }
        internal static bool HasFixtureHeader(byte[] p)
        {
            return p!=null && p.Length>=FixtureBytes && (p[400]==70 || p[401]==82);
        }
        internal static ushort FixtureCrc(byte[] p)
        {
            int crc=0xffff;
            for(int i=144;i<397;i++)
            {
                crc^=p[i]<<8;
                for(int j=0;j<8;j++)crc=((crc<<1)^((crc&0x8000)!=0?0x1021:0))&65535;
            }
            return (ushort)crc;
        }
        internal static bool ValidFixtureFrame(byte[] p)
        {
            if(!HasFixtureHeader(p) || p[400]!=70 || p[401]!=82 || p[144]!=0 || p[145]!=255 ||
               p[146]!=70 || p[147]!=82 || p[148]!=1 || p[149]!=p[5] || p[150]!=p[143] ||
               p[151]!=34 || p[152]!=7 || p[391]!=185 || p[392]!=173 || p[399]!=165)return false;
            int crc=FixtureCrc(p);
            if(p[397]!=(crc>>8) || p[398]!=(crc&255))return false;
            for(int i=153;i<391;i+=7)
                if(p[i]>15 || p[i+1]>180 || p[i+2]>180 || p[i+6]>100)return false;
            return true;
        }
        void WriteFixtureFrame(byte[] p)
        {
            p[145]=255;p[146]=70;p[147]=82;p[148]=1;p[149]=p[5];p[150]=p[143];p[151]=34;p[152]=7;
            Array.Copy(fixtureRows,0,p,FixturePayload,FixtureRowsLength);
            p[391]=185;p[392]=173;p[399]=165;p[400]=70;p[401]=82;
            int crc=FixtureCrc(p);p[397]=(byte)(crc>>8);p[398]=(byte)crc;
        }
        readonly int[] patch=ProgrammerChannels.PatchDefaults();
        internal int[] PatchCopy(){lock(Gate)return (int[])patch.Clone();}
        internal static bool ValidPatch(int[] values){return ProgrammerChannels.ValidPatch(values);}
        internal void ApplyMotionCue(int[] positions,int[] address)
        {
            if(!ValidProgram(positions) || !ValidPatch(address))throw new ArgumentException("ムーブと灯体指定の範囲を確認してください");
            lock(Gate)
            {
                Array.Copy(positions,program,program.Length);
                Array.Copy(address,patch,patch.Length);
            }
        }
        readonly int[] program=ProgrammerChannels.Defaults();
        internal int Program(int index) { lock(Gate) return program[index]; }
        internal int[] ProgramCopy() { lock(Gate) return (int[])program.Clone(); }
        internal void SetProgram(int index,int value)
        {
            if(index<0 || index>=ProgrammerChannels.Count) throw new ArgumentOutOfRangeException(nameof(index));
            lock(Gate) program[index]=ProgrammerChannels.Clamp(index,value);
        }
        internal void ApplyProgram(int[] values)
        {
            ApplyMotionCue(values,ProgrammerChannels.PatchDefaults());
        }
        internal static bool ValidProgram(int[] values)
        {
            if(values==null || values.Length!=ProgrammerChannels.Count)return false;
            for(int i=0;i<values.Length;i++)
                if(values[i]!=ProgrammerChannels.Clamp(i,values[i]))return false;
            return true;
        }

        // PG1 occupies the final 24 columns of the 128-column PL5 header.
        // Both markers distinguish a damaged extension from unused legacy pixels.
        internal static bool HasProgramMarker(byte[] packet)
        {
            return packet!=null && packet.Length>=ProgramColumns &&
                ((packet[104]==80 && packet[105]==71) || (packet[124]==175 && packet[125]==184));
        }
        internal static bool ValidProgramFrame(byte[] packet)
        {
            if(!HasProgramMarker(packet) || packet[104]!=80 || packet[105]!=71 || packet[106]!=1 ||
                packet[107]!=packet[5] || packet[124]!=175 || packet[125]!=184 ||
                packet[126]!=packet[103] || packet[127]!=Checksum(packet,104,127))return false;
            for(int i=0;i<ProgrammerChannels.Count;i++)
                if(packet[108+i]!=ProgrammerChannels.Clamp(i,packet[108+i]))return false;
            return true;
        }
        internal static bool HasPatchMarker(byte[] p)
        {
            return p!=null && p.Length>=CueBytes && ((p[128]==67 && p[129]==80) || (p[140]==188 && p[141]==175));
        }
        internal static bool ValidPatchFrame(byte[] p)
        {
            if(!HasPatchMarker(p) || p[128]!=67 || p[129]!=80 || p[130]!=1 || p[131]!=p[5] ||
                p[139]!=7 || p[140]!=188 || p[141]!=175 || p[142]!=p[127] ||
                p[143]!=Checksum(p,128,143))return false;
            return p[136]<=3 && p[137]<=1 && p[138]<=100;
        }
        void WritePatch(byte[] p)
        {
            p[128]=67;p[129]=80;p[130]=1;p[131]=p[5];
            for(int i=0;i<patch.Length;i++)p[132+i]=(byte)patch[i];
            p[139]=7;p[140]=188;p[141]=175;p[142]=p[127];
            p[143]=Checksum(p,128,143);
        }
        void WriteProgram(byte[] packet)
        {
            packet[104]=80;packet[105]=71;packet[106]=1;packet[107]=packet[5];
            for(int i=0;i<program.Length;i++)packet[108+i]=(byte)program[i];
            packet[124]=175;packet[125]=184;packet[126]=packet[103];
            packet[127]=Checksum(packet,104,127);
        }
    }
}

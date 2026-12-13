using System;

namespace PrismLive.Control
{
    internal sealed partial class Show
    {
        internal const int EnsembleBytes=916, EnsembleBank=402;
        readonly byte[] ensembleRows=new byte[EnsembleChannels.Length];

        internal byte[] EnsembleCopy(){lock(Gate)return (byte[])ensembleRows.Clone();}
        internal bool MatchesEnsemble(byte[] rows)
        {
            if(rows==null || rows.Length!=EnsembleChannels.Length)return false;
            lock(Gate)for(int i=0;i<rows.Length;i++)if(rows[i]!=ensembleRows[i])return false;
            return true;
        }
        internal void ApplyFixtureRows(byte[] rows,int fade,byte[] ensemble)
        {
            if(!EnsembleChannels.Valid(ensemble))throw new ArgumentException("灯種・グループ設定が範囲外です");
            lock(Gate){ApplyFixtureRows(rows,fade);Array.Copy(ensemble,ensembleRows,ensemble.Length);}
        }
        internal void ApplyMotionCue(int[] program,int[] patch,byte[] rows,byte[] ensemble)
        {
            if(!EnsembleChannels.Valid(ensemble))throw new ArgumentException("灯種・グループ設定が範囲外です");
            lock(Gate){ApplyMotionCue(program,patch,rows);Array.Copy(ensemble,ensembleRows,ensemble.Length);}
        }
        internal static bool HasEnsembleHeader(byte[] p)
        {
            return p!=null && p.Length>=EnsembleBytes && (p[914]==69 || p[915]==78);
        }
        internal static int EnsemblePayloadIndex(int i){return i<246?412+i:414+i;}
        internal static void ReadEnsembleFrame(byte[] p,byte[] target)
        {
            Array.Copy(p,412,target,0,246);
            Array.Copy(p,660,target,246,EnsembleChannels.Length-246);
        }
        static int EnsembleCrc(byte[] p)
        {
            int crc=65535;
            for(int i=402;i<908;i++){
                crc^=p[i]<<8;
                for(int j=0;j<8;j++)crc=((crc<<1)^((crc&32768)!=0?4129:0))&65535;
            }
            return crc;
        }
        internal static bool ValidEnsembleFrame(byte[] p)
        {
            if(!HasEnsembleHeader(p) || p[914]!=69 || p[915]!=78 || !ValidFixtureFrame(p) ||
                p[402]!=0 || p[403]!=255 || p[404]!=69 || p[405]!=78 || p[406]!=1 ||
                p[407]!=p[5] || p[408]!=p[397] || p[409]!=p[398] || p[410]!=1 || p[411]!=187 ||
                p[658]!=0 || p[659]!=255 || p[910]!=186 || p[911]!=177 || p[912]!=165 || p[913]!=90)return false;
            if(EnsembleCrc(p)!=p[908]*256+p[909])return false;
            var data=new byte[EnsembleChannels.Length];ReadEnsembleFrame(p,data);
            return EnsembleChannels.Valid(data);
        }
        void WriteEnsembleFrame(byte[] p)
        {
            p[403]=255;p[404]=69;p[405]=78;p[406]=1;p[407]=p[5];p[408]=p[397];p[409]=p[398];
            p[410]=1;p[411]=187;p[659]=255;
            Array.Copy(ensembleRows,0,p,412,246);Array.Copy(ensembleRows,246,p,660,EnsembleChannels.Length-246);
            int crc=EnsembleCrc(p);p[908]=(byte)(crc>>8);p[909]=(byte)crc;
            p[910]=186;p[911]=177;p[912]=165;p[913]=90;p[914]=69;p[915]=78;
        }
    }
}

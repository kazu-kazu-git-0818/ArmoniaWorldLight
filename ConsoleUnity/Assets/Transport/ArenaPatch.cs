namespace PrismLive.Control
{
    internal static class ArenaPatch
    {
        public static readonly string[] Looks={"キューに追従","エアリアルファン","クロスゲート","ステージウェーブ","平行トンネル","クラウン"};
        static readonly int[] AutoExtras={6,6,0,12,24,24};
        public static int Extra(int density,int cue)
        {
            if(density==0) return AutoExtras[cue];
            return density==1?0:density==2?12:24;
        }
        public static bool Valid(int version,int encoded)
        {
            return version>=4?(encoded&7)<=4 && ((encoded>>3)&7)<Looks.Length:encoded<=4;
        }
    }
}

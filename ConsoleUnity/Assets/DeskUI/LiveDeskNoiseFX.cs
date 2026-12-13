using UnityEngine;

public sealed partial class LiveDeskUI
{
    // Six family sends, master, veil grain, colour variation, texture and aperture noise.
    static readonly int[][] FxLooks =
    {
        new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
        new[] { 8, 18, 8, 3, 0, 4, 5, 22, 3, 1, 0 },
        new[] { 14, 25, 24, 12, 0, 5, 10, 38, 9, 2, 1 },
        new[] { 12, 30, 45, 25, 3, 6, 7, 62, 16, 3, 1 },
        new[] { 26, 12, 62, 39, 10, 7, 12, 76, 30, 4, 2 },
        new[] { 19, 36, 38, 48, 4, 8, 8, 50, 68, 3, 1 }
    };

    void ApplyFxMix(int[] a, int[] b, int mix)
    {
        if(link.MonitorOnly) return;
        lock(show.Gate)
        {
            for(int i=0;i<a.Length;i++)
            {
                int value = i < 9 ? Mathf.RoundToInt(Mathf.Lerp(a[i],b[i],mix*.01f))
                                  : (mix < 50 ? a[i] : b[i]);
                WriteNoise(i,value);
            }
        }
        Refresh();
    }

    void BuildNoiseFX(RectTransform p)
    {
        var panel=Rect(p,"Live noise matrix",167,490,816,276);
        Box(panel,"Rule",0,0,816,1,Edge);
        Label(panel,"NOISE FX",0,6,110,31,17,Mint,true);
        Label(panel,"11 CH",111,6,88,31,13,Quiet,true);
        string[] looks={"クリア","薄霧","ストライプ","水面","乱流","色散り"};
        for(int i=0;i<looks.Length;i++)
        {
            int slot=i;
            ButtonAt(panel,looks[i],202+i*103,6,98,31,
                ()=>ApplyFxMix(FxLooks[slot],FxLooks[slot],0),14).name="Noise scene "+i;
        }

        string[] sends={"ムービング","ウォッシュ","レーザー","バー","ブラインド","スポット","全灯","光膜","色ゆらぎ"};
        for(int i=0;i<sends.Length;i++)
        {
            int index=i;
            float x=i%3*274, y=45+i/3*38;
            Label(panel,sends[i],x,y,88,30,14,Ink,true);
            StripSlider(panel,"FX send "+i,x+87,y,177,0,100,
                ()=>ReadNoise(index),v=>WriteNoise(index,v),v=>v+"%");
        }
        Label(panel,"膜の質感",0,161,87,31,14,Quiet,true);
        for(int i=0;i<NoiseNames.Length;i++)
        {
            int mode=i;
            Choice(panel,NoiseNames[i],87+77*i,161,72,31,()=>ReadNoise(9)==mode,()=>{
                if(link.MonitorOnly)return;
                lock(show.Gate)
                {
                    if(mode!=0 && ReadNoise(7)==0)WriteNoise(7,40);
                    WriteNoise(9,mode);
                }
                Refresh();
            },14).name="FX texture "+i;
        }
        Label(panel,"幅",490,161,34,31,14,Quiet,true);
        string[] gate={"滑らか","ゆらぎ","荒い"};
        for(int i=0;i<gate.Length;i++)
        {
            int mode=i;
            Choice(panel,gate[i],523+98*i,161,93,31,()=>ReadNoise(10)==mode,()=>{
                if(link.MonitorOnly)return;
                WriteNoise(10,mode);
                Refresh();
            },14).name="FX aperture "+i;
        }

        var a=(int[])FxLooks[1].Clone();
        var b=(int[])FxLooks[4].Clone();
        int cross=0;
        var feedback=Label(panel,"A  薄霧　／　B  乱流",0,238,814,28,13,Quiet);
        for(int i=0;i<2;i++)
        {
            string key=i==0?"A":"B";
            int[] bank=i==0?a:b;
            ButtonAt(panel,key+" に記録",i==0?0:701,202,110,32,()=>{
                lock(show.Gate)
                    for(int j=0;j<bank.Length;j++)bank[j]=ReadNoise(j);
                feedback.text=key+" に現在の11項目を一時記録しました";
            },14).name="FX store "+key;
        }
        Label(panel,"A",130,203,24,30,16,Mint,true);
        StripSlider(panel,"FX crossfade",153,203,503,0,100,()=>cross,v=>{
            cross=v;
            ApplyFxMix(a,b,v);
            feedback.text="A "+(100-v)+"%　／　B "+v+"%　　質感と幅のモードは中央で切替";
        },v=>v+"%");
        Label(panel,"B",669,203,25,30,16,Mint,true);
    }
    void BuildModulation(RectTransform p)
    {
        var rack=Rect(p,"Noise LFO rack",20,52,808,546);
        string[] waveforms={"OFF","正弦","三角","ランダム","チェイス"};
        string[] beats={"½","1","2","4","8","16","32"};
        string[] names={"ムービング","ウォッシュ","レーザー","バー","ブラインド","スポット","全灯"};
        Label(rack,"ノイズ変調",0,0,112,34,17,Mint,true);
        Label(rack,"波形",115,0,180,34,14,Quiet,true);
        Label(rack,"深さ",409,0,144,34,14,Quiet,true);
        Label(rack,"周期  /  拍",582,0,180,34,14,Quiet,true);
        for(int i=0;i<7;i++)
        {
            int f=i;
            var row=Box(rack,"LFO family "+i,0,37+64*i,808,58,i==6?Selected:i%2==0?Board:Ground).rectTransform;
            Box(row,"Lamp",0,9,3,40,i==6?Mint:FamilyInk[i]);
            Label(row,names[i],10,3,100,52,15,Ink,true);
            int[] widths={42,48,48,67,67};
            int x=112;
            for(int j=0;j<waveforms.Length;j++)
            {
                int index=j;
                Choice(row,waveforms[j],x,9,widths[j],40,()=>ReadMod(f,0)==index,()=>{
                    if(link.MonitorOnly)return;
                    WriteMod(f,0,index);
                    Refresh();
                },13).name="LFO wave "+i+" "+j;
                x+=widths[j]+3;
            }
            StripSlider(row,"LFO depth "+i,408,14,164,0,100,()=>ReadMod(f,1),v=>WriteMod(f,1,v),v=>v+"%");
            for(int j=0;j<beats.Length;j++)
            {
                int index=j;
                Choice(row,beats[j],582+j*32,9,29,40,()=>ReadMod(f,2)==index,()=>{
                    if(link.MonitorOnly)return;
                    WriteMod(f,2,index);
                    Refresh();
                },13).name="LFO time "+i+" "+j;
            }
        }
        Label(rack,"OFFで元のノイズ量に戻ります。周期は設定中のBPMに同期します。",0,491,611,39,14,Quiet);
        ButtonAt(rack,"全系統を OFF",632,490,174,39,()=>{
            if(link.MonitorOnly)return;
            for(int i=0;i<7;i++)WriteMod(i,0,0);
            Refresh();
        },15).name="LFO all off";
    }
}

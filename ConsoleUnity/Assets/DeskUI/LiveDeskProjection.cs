using UnityEngine;
using UnityEngine.UI;

public sealed partial class LiveDeskUI
{
    static readonly string[] GoboNames={"開放","リング","スリット","ブレイク","花弁"};
    ArmoniaProjectionPhoto proof;
    RawImage proofImage;
    Text proofNote;
    int lastPattern=-1,lastDepth,lastRadius,lastCore;
    Color lastInk;

    void ProjectionPage(RectTransform p)
    {
        Label(p,"床の投影",0,0,300,43,27,Ink,true);
        var shutter=ButtonAt(p,"画像で確認",349,4,183,39,UpdateProof,16);
        shutter.name="Projection capture";
        var well=Box(p,"投影画像",0,61,532,235,Film);
        proofImage=Rect(well.transform,"床模様の確認画像",0,0,532,235).gameObject.AddComponent<RawImage>();
        proofImage.raycastTarget=false;
        proofNote=Label(p,"",0,298,532,25,13,Quiet);
        Label(p,"ゴボ",0,337,532,29,18,Ink,true);
        ModeRow(p,17,GoboNames,371,SelectGobo);
        PatchFader(p,14,"Gobo depth","模様の濃さ",432,()=>show.GetSpectrum(18),v=>ApplySpectrum(18,v),0,100,FamilyInk[0],false);
        PatchFader(p,14,"Core radius","コアの半径",480,()=>show.GetSpectrum(19),v=>ApplySpectrum(19,v),0,100,FamilyInk[0],false);
        PatchFader(p,14,"Core gain","コアの光量",528,()=>show.GetSpectrum(20),v=>ApplySpectrum(20,v),0,100,Amber,false);
        refresh.Add(()=>{
            if(page!=14)return;
            if(!proof){UpdateProof();return;}
            var stamp=GoboNames[lastPattern]+"   ·   模様 "+lastDepth+"%   ／   コア "+lastRadius+"%・"+lastCore+"%";
            bool same=lastPattern==show.GetSpectrum(17) && lastDepth==show.GetSpectrum(18) &&
                lastRadius==show.GetSpectrum(19) && lastCore==show.GetSpectrum(20) && (lastInk-ProofInk()).maxColorComponent<.001f &&
                (ProofInk()-lastInk).maxColorComponent<.001f;
            proofNote.text=same?"確認画像   "+stamp:"前回の画像   "+stamp+"     ·    変更を画像で確認";
        });
    }

    Color ProofInk()
    {
        int gel=Mathf.Clamp(show.Get(16),0,Gels.Length-1);
        Color tint=ArmoniaMix.Gel(show.GetSpectrum(6),show.GetSpectrum(16),0,Gels[gel]);
        if(show.GetConductor(20)>0)tint=new Color(show.GetConductor(22)/255f,show.GetConductor(23)/255f,show.GetConductor(24)/255f);
        bool enabled=show.Get(27)==0 && (show.GetConductor(0)&65)==65;
        return tint*(enabled?show.Get(13)*.01f*show.GetSpectrum(0)*.01f:0);
    }

    void UpdateProof()
    {
        if(!proof)proof=gameObject.AddComponent<ArmoniaProjectionPhoto>();
        lastPattern=show.GetSpectrum(17);lastDepth=show.GetSpectrum(18);
        lastRadius=show.GetSpectrum(19);lastCore=show.GetSpectrum(20);lastInk=ProofInk();
        proofImage.texture=proof.Expose(lastPattern,lastDepth,lastRadius,lastCore,lastInk);
        proofImage.enabled=true;
    }
}

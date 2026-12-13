using System.IO;
using System.Linq;
using UdonSharpEditor;
using UnityEngine;
using UnityEngine.UI;

public static class ProgrammerSurface
{
    // Keep the live desk in the same position; its three existing navigation keys share the header with the new page.
    public static bool Install(GameObject root)
    {
        var panel=root.GetComponentInChildren<ConductorPanel>(true);
        if(!panel || panel.programPage)return false;
        var live=(RectTransform)panel.livePage.transform;
        var home=(RectTransform)live.Find("Programmer");
        var target=UdonSharpEditorUtility.GetBackingUdonBehaviour(panel);
        Color shell=new Color32(16,24,31,255), plate=new Color32(29,40,49,255);
        Color key=new Color32(45,61,73,255), teal=new Color32(25,104,95,255), amber=new Color32(128,76,40,255);
        ConductorSurface.MoveButton(home.Find("_OpenOptics").GetComponent<Image>(),"光学詳細",107,1,105,34,16);
        ConductorSurface.MoveButton(home.Find("_ShowLooks").GetComponent<Image>(),"プリセット 30",217,1,139,34,16);
        ConductorSurface.MoveButton(panel.holdKey,"動きを停止",515,1,159,34,17);
        ConductorSurface.Button(home,target,"_OpenPro","精密モーション",361,1,149,34,teal,16);

        var face=ConductorSurface.Area(live,"Motion programmer",8,3,1224,584,shell);
        panel.programPage=face.gameObject;
        face.GetComponent<Image>().raycastTarget=true;
        ConductorSurface.Label(face,"精密モーション",16,1,268,48,26);
        panel.proState=ConductorSurface.Label(face,"会場卓",280,1,420,48,18);
        ConductorSurface.Button(face,target,"_ProRead","出力を読み込む",716,6,190,38,key,17);
        ConductorSurface.Button(face,target,"_ClosePro","ライブ卓に戻る",1009,6,197,38,key,18);
        panel.proFields=new Image[16];panel.proReadouts=new Text[16];
        string[] names={"適用量","灯体グループ","選択順","ブロック","ウイング","波形","波形","中心角","中心角","振幅","振幅","周期","周期","開始位相","開始位相","灯体間の位相差"};
        int[][] columns={new[]{0,1,2,3,4,15},new[]{5,7,9,11,13},new[]{6,8,10,12,14}};
        string[] headings={"灯体の選択と展開","PAN   水平軸","TILT   垂直軸"};
        for(int col=0;col<3;col++)
        {
            var box=ConductorSurface.Area(face,"Attributes "+col,14+col*400,54,394,300,plate);
            ConductorSurface.Label(box,headings[col],10,0,370,36,19);
            for(int row=0;row<columns[col].Length;row++)
            {
                int id=columns[col][row];
                var field=ConductorSurface.Button(box,target,"_ProField"+id,"",8,38+row*43,378,40,key);
                ConductorSurface.Label(field.rectTransform,names[id],10,0,186,40,17);
                panel.proReadouts[id]=ConductorSurface.Label(field.rectTransform,"—",193,0,173,40,20,true);
                panel.proFields[id]=field;
            }
            if(col>0)ConductorSurface.Button(box,target,col==1?"_ProFloor":"_ProOrbit",
                col==1?"下書き   歌・床なぞり":"下書き   サビ・ミラー旋回",8,253,378,40,teal,16);
        }
        panel.proEdit=ConductorSurface.Label(face,"",16,360,450,48,19);
        string[] steps={"_ProDown10","_ProDown","_ProUp","_ProUp10"};
        string[] stepText={"−10","−1","+1","+10"};
        for(int i=0;i<4;i++)ConductorSurface.Button(face,target,steps[i],stepText[i],465+63*i,363,59,43,key,19);
        var apply=ConductorSurface.Button(face,target,"_ProApply","編集値を適用",738,363,226,43,teal,19);
        var release=ConductorSurface.Button(face,target,"_ProRelease","通常キューへ戻す",972,363,233,43,key,18);
        var bank=ConductorSurface.Area(face,"Motion memory",14,418,1194,154,plate);
        ConductorSurface.Label(bank,"モーションメモリー",10,1,286,38,20);
        panel.proSlotState=ConductorSurface.Label(bank,"",300,2,875,38,17);
        panel.proSlots=new Image[8];panel.proSlotLabels=new Text[8];
        for(int i=0;i<8;i++)
        {
            var slot=ConductorSurface.Button(bank,target,"_ProSlot"+i,(i+1)+" –",10+i*94,45,88,44,key,20);
            panel.proSlots[i]=slot;panel.proSlotLabels[i]=slot.GetComponentInChildren<Text>(true);
        }
        var store=ConductorSurface.Button(bank,target,"_ProStore","出力を記録",777,45,187,44,amber,18);
        var go=ConductorSurface.Button(bank,target,"_ProGo","GO   再生",975,45,205,44,teal,19);
        ConductorSurface.Label(bank,"項目を選んで ± で編集。適用量 100% で作成した軌道に切り替わります。",12,99,1160,42,17);
        panel.proWrites=new[]{apply,release,store,go}.Select(k=>k.GetComponent<Button>()).ToArray();
        face.gameObject.SetActive(false);
        ConductorSurface.Copy(panel);
        return true;
    }

    public static void Verify(ConductorPanel p,string path)
    {
        if(!p.programPage || p.proFields.Length!=16 || p.proSlots.Length!=8 || p.proWrites.Length!=4 ||
            !p.livePage.transform.Find("Programmer/_OpenPro") || p.programPage.activeSelf ||
            p.programPage.GetComponentsInChildren<Button>(true).Any(b=>b.onClick.GetPersistentEventCount()!=1))
            throw new InvalidDataException("Incomplete motion programmer in "+path);
    }
}

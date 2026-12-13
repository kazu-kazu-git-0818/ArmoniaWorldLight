using System;
using System.IO;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

public static class PrismInfluencePanel
{
    const string SurfaceName="Response mix";
    static readonly string[] Ids={"Motion","Aperture","Membrane","Halo"};
    static readonly string[] Titles={"ムービングの軌道幅","レーザーの開閉幅","レーザーの光膜","光輪のにじみ"};
    static readonly string[] Details={"床をなぞる距離と、両翼からの旋回の幅","固定した照射面の中で、最小幅から開く量","線と線の間に見える、光の膜の濃さ","発光部の周囲に広がる光の量"};
    static readonly Color KeyColor=new Color32(31,49,62,255), TextColor=new Color32(229,238,242,255),
        Accent=new Color32(157,231,215,255), Muted=new Color32(168,186,200,255);

    [MenuItem("ArmoniaWorldLight/会場卓に影響度パネルを反映")]
    public static void Install()
    {
        var folder=PrismVenueRigLayouts.Folder;
        var paths=new[]{PrismBuild.Prefab}
            .Concat(PrismVenueRigLayouts.Codes.Select(code=>folder+"/"+code+"Rig.prefab"))
            .Concat(PrismVenueRigLayouts.StageNames.Select(name=>folder+"/Stages/"+name+".prefab"))
            .Concat(Enumerable.Range(0,PrismVenueWorlds.Ids.Length).Select(PrismVenueWorlds.VariantPath));
        foreach(var path in paths)
        {
            GameObject asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!asset)throw new FileNotFoundException("Lighting prefab missing",path);
            if(Installed(asset.GetComponentsInChildren<PrismDesk>(true).Single()))continue;
            var root=PrefabUtility.LoadPrefabContents(path);
            // An immediate import also refreshes all dependent nested stages. Unload the
            // editable instance first so Odin never serializes invalidated UdonSharp proxies.
            AssetDatabase.StartAssetEditing();
            try
            {
                try
                {
                    var desk=root.GetComponentsInChildren<PrismDesk>(true).Single();
                    Bind(desk);
                    UdonSharpEditorUtility.CopyProxyToUdon(desk);
                    var backing=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
                    EditorUtility.SetDirty(desk);
                    EditorUtility.SetDirty(backing);
                    if(PrefabUtility.IsPartOfPrefabInstance(desk)){
                        PrefabUtility.RecordPrefabInstancePropertyModifications(desk);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(backing);
                    }
                    PrefabUtility.SaveAsPrefabAsset(root,path,out bool ok);
                    if(!ok)throw new IOException("Response console save failed: "+path);
                }
                finally {PrefabUtility.UnloadPrefabContents(root);}
            }
            finally {AssetDatabase.StopAssetEditing();}
            asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!Installed(asset.GetComponentsInChildren<PrismDesk>(true).Single()))
                throw new InvalidDataException("Response console or Udon binding missing after reopen: "+path);
        }
    }

    static bool Installed(PrismDesk desk)
    {
        if(!desk.influenceSurface || !desk.influenceTab || !desk.influenceStep || desk.influenceValues==null ||
           desk.influenceValues.Length!=4 || desk.influenceValues.Any(value=>!value))return false;
        var backing=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
        if(!backing || !backing.publicVariables.TryGetVariableValue("influenceSurface",out object surface) ||
           (surface as GameObject)!=desk.influenceSurface ||
           !backing.publicVariables.TryGetVariableValue("influenceValues",out object values) ||
           !(values is Array list) || list.Length!=4)return false;
        for(int i=0;i<4;i++)if((list.GetValue(i) as Text)!=desk.influenceValues[i])return false;
        var buttons=desk.influenceSurface.GetComponentsInChildren<Button>(true)
            .Concat(new[]{desk.influenceTab.GetComponent<Button>()}).ToArray();
        return buttons.Length==11 && buttons.All(button=>button && button.onClick.GetPersistentEventCount()==1 &&
            button.onClick.GetPersistentTarget(0)==backing);
    }

    public static void Bind(PrismDesk desk)
    {
        var face=(RectTransform)desk.castSurface.transform.parent;
        var udon=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
        var font=desk.castStatus.font;
        const string tabName="Key_InfluenceTab";
        var panel=(RectTransform)face.Find(SurfaceName);
        if(!panel)
        {
            // Three equal-sized tabs occupy the same header width as the original two.
            void Tab(Image old,string title,float x) {
                var rect=old.rectTransform;rect.sizeDelta=new Vector2(121,47);
                rect.anchoredPosition=new Vector2(x,-15);
                var t=old.GetComponentInChildren<Text>(true);t.text=title;t.rectTransform.sizeDelta=rect.sizeDelta;
            }
            Tab(desk.castTab,"演者・特効",20);Tab(desk.ribbonTab,"バー・配色",147);
            panel=PrismPanelBuilder.Place(face,SurfaceName,0,74,790,700);
            Text Label(RectTransform parent,string name,string title,float x,float y,float w,float h,int size,Color color,TextAnchor align){
                var t=PrismPanelBuilder.Place(parent,name,x,y,w,h).gameObject.AddComponent<Text>();
                t.font=font;t.fontSize=size;t.color=color;t.text=title;t.alignment=align;t.raycastTarget=false;return t;
            }
            Image Key(RectTransform parent,string action,string title,float x,float y,float w,float h,int size){
                var image=PrismPanelBuilder.Box(parent,"Key"+action,x,y,w,h,KeyColor);
                image.raycastTarget=true;
                var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;b.navigation=new Navigation{mode=Navigation.Mode.None};
                UnityEventTools.AddStringPersistentListener(b.onClick,udon.SendCustomEvent,action);
                Label(image.rectTransform,"Title",title,0,0,w,h,size,TextColor,TextAnchor.MiddleCenter);
                return image;
            }
            Key(face,"_InfluenceTab","影響度",274,15,112,47,20);
            Label(panel,"Heading","演出の影響度",20,2,620,51,30,TextColor,TextAnchor.MiddleLeft);
            Label(panel,"Hint","キューにかける量を調整　　100% で元の演出",20,60,742,42,20,Muted,TextAnchor.MiddleLeft);
            for(int i=0;i<4;i++)
            {
                float y=122+i*118;
                PrismPanelBuilder.Box(panel,"Rule "+Ids[i],20,y,747,2,KeyColor);
                Label(panel,Ids[i]+" title",Titles[i],20,y+14,385,44,24,TextColor,TextAnchor.MiddleLeft);
                Label(panel,Ids[i]+" detail",Details[i],20,y+61,420,35,17,Muted,TextAnchor.MiddleLeft);
                Key(panel,"_"+Ids[i]+"TrimLess","−",466,y+21,73,61,27);
                Label(panel,Ids[i]+" value","100%",542,y+21,140,61,26,Accent,TextAnchor.MiddleCenter);
                Key(panel,"_"+Ids[i]+"TrimMore","＋",687,y+21,80,61,25);
            }
            Key(panel,"_InfluenceStep","刻み　10%",20,621,242,54,21);
            Key(panel,"_InfluenceReset","4系統を100%に戻す",281,621,326,54,20);
            panel.gameObject.SetActive(false);
        }
        desk.influenceSurface=panel.gameObject;
        desk.influenceTab=face.Find(tabName).GetComponent<Image>();
        desk.influenceStep=panel.Find("Key_InfluenceStep/Title").GetComponent<Text>();
        desk.influenceValues=Ids.Select(id=>panel.Find(id+" value").GetComponent<Text>()).ToArray();
    }
}

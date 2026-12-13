using System;
using System.IO;
using System.Linq;
using UdonSharp.Compiler;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;

public static class ArmoniaVenueInstall
{
    static readonly string[] Families={"プロファイル","ウォッシュ","レーザー","LEDバー","ブラインダー","演者スポット"};
    static readonly Color Key=new Color32(38,60,71,255), White=new Color32(228,236,236,255), Mint=new Color32(135,231,205,255);

    [MenuItem("ArmoniaWorldLight/会場を制作/全会場の灯体とミキサーを反映")]
    public static void Install()
    {
        UdonSharpCompilerV1.CompileSync();
        PrismAtelierBuild.Install();
        RefreshMixer();
    }
    public static void RefreshMixer()
    {
        UdonSharpCompilerV1.CompileSync();
        var folder=PrismVenueRigLayouts.Folder;
        var stages=new[]{PrismBuild.Prefab}
            .Concat(PrismVenueRigLayouts.Codes.Select(code=>folder+"/"+code+"Rig.prefab"))
            .Concat(PrismVenueRigLayouts.StageNames.Select(name=>folder+"/Stages/"+name+".prefab"))
            .Concat(Enumerable.Range(0,3).Select(PrismVenueWorlds.VariantPath))
            .Concat(new[]{folder+"/WideHall Chorus Edge.prefab"});
        foreach(string path in stages) InstallPrefab(path);
        InstallSceneRouting();
        AssetDatabase.SaveAssets();
    }
    public static void InstallSceneRouting()
    {
        UdonSharpCompilerV1.CompileSync();
        for(int i=0;i<PrismVenueWorlds.Ids.Length;i++)
        {
            var scene=EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(i));
            foreach(var root in scene.GetRootGameObjects())
                foreach(var lamp in root.GetComponentsInChildren<Light>(true))
                    if(lamp.name!=AvatarCopy && lamp.name!=AvatarFill) ExcludeAvatars(lamp);
            ArmoniaScreenInstall.Apply(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
        }
        AssetDatabase.SaveAssets();
    }
    static void InstallPrefab(string path)
    {
        var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                var desk=root.GetComponentsInChildren<PrismDesk>(true).Single();
                BindAvatarLights(root,desk);
                Bind(desk);
                foreach(var fx in root.GetComponentsInChildren<PrismStageEffects>(true))
                    ArmoniaBlinderInstall.Apply(fx);
                foreach(var text in root.GetComponentsInChildren<Text>(true))
                    if(text.text=="PRISM LIVE")
                    {
                        text.text="ArmoniaWorldLight"; text.resizeTextForBestFit=true; text.resizeTextMinSize=16;
                        EditorUtility.SetDirty(text);PrefabUtility.RecordPrefabInstancePropertyModifications(text);
                    }
                UdonSharpEditorUtility.CopyProxyToUdon(desk);
                var udon=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
                EditorUtility.SetDirty(desk); EditorUtility.SetDirty(udon);
                if(PrefabUtility.IsPartOfPrefabInstance(desk))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(desk);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(udon);
                }
                PrefabUtility.SaveAsPrefabAsset(root,path,out bool saved);
                if(!saved)throw new IOException(path);
            }
            finally {AssetDatabase.StopAssetEditing();}
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
    }
    const string AvatarCopy="Avatar key", AvatarFill="Avatar front fill";
    public static int AvatarMask => LayerMask.GetMask("Player","PlayerLocal","MirrorReflection");

    static void ExcludeAvatars(Light lamp)
    {
        int mask=lamp.cullingMask & ~AvatarMask;
        if(mask==lamp.cullingMask)return;
        lamp.cullingMask=mask;
        EditorUtility.SetDirty(lamp);
        if(PrefabUtility.IsPartOfPrefabInstance(lamp))PrefabUtility.RecordPrefabInstancePropertyModifications(lamp);
    }

    static Light ChildLight(Transform mount,string name)
    {
        var child=mount.Find(name);
        if(child)return child.GetComponent<Light>();
        var go=new GameObject(name,typeof(Light));
        go.transform.SetParent(mount,false);
        return go.GetComponent<Light>();
    }

    static void BindAvatarLights(GameObject root,PrismDesk desk)
    {
        if(AvatarMask!=((1<<9)|(1<<10)|(1<<18)))throw new InvalidOperationException("VRChat avatar layer setup");
        var cast=root.GetComponentInChildren<PrismPerformerRig>(true);
        desk.avatarSources=desk.rig.stageKeys.Concat(cast.lamps).ToArray();
        desk.avatarCopies=new Light[desk.avatarSources.Length];
        for(int i=0;i<desk.avatarSources.Length;i++)
        {
            var source=desk.avatarSources[i];
            var copy=ChildLight(source.transform,AvatarCopy);
            copy.type=source.type;copy.color=source.color;copy.range=source.range;
            copy.spotAngle=source.spotAngle;copy.innerSpotAngle=source.innerSpotAngle;copy.cookie=source.cookie;
            copy.shadows=LightShadows.None;copy.renderMode=source.renderMode;
            copy.lightmapBakeType=LightmapBakeType.Realtime;
            copy.cullingMask=AvatarMask;
            copy.intensity=0;copy.enabled=false;
            desk.avatarCopies[i]=copy;
            EditorUtility.SetDirty(copy);PrefabUtility.RecordPrefabInstancePropertyModifications(copy);
        }
        var fill=ChildLight(desk.rig.transform,AvatarFill);
        fill.type=LightType.Directional;fill.transform.localRotation=Quaternion.Euler(32f,18f,0);
        fill.color=new Color(1f,.93f,.86f);fill.cullingMask=AvatarMask;
        fill.shadows=LightShadows.None;fill.lightmapBakeType=LightmapBakeType.Realtime;
        fill.intensity=0;fill.enabled=false;desk.avatarFill=fill;
        EditorUtility.SetDirty(fill);PrefabUtility.RecordPrefabInstancePropertyModifications(fill);
        PrefabUtility.RecordPrefabInstancePropertyModifications(fill.transform);
        foreach(var lamp in root.GetComponentsInChildren<Light>(true))
            if(lamp!=fill && !desk.avatarCopies.Contains(lamp))ExcludeAvatars(lamp);
        if(desk.mixSettings==null||desk.mixSettings.Length!=ArmoniaMix.Channels)
        {
            int[] bank={100,100,100,100,100,100,0,1,60,8,8,12,4,0,0,0,100,0,70,35,55,100};
            if(desk.mixSettings!=null)Array.Copy(desk.mixSettings,bank,Math.Min(desk.mixSettings.Length,bank.Length));
            desk.mixSettings=bank;
        }
    }
    static void Bind(PrismDesk desk)
    {
        var face=(RectTransform)desk.castSurface.transform.parent;
        Font font=desk.castStatus.font;
        var udon=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
        var header=new[]{desk.castTab,desk.ribbonTab,desk.influenceTab};
        string[] shortTitles={"演者・特効","バー・色","影響度"};
        for(int i=0;i<header.Length;i++)
        {
            var rect=header[i].rectTransform;
            rect.anchoredPosition=new Vector2(15+94*i,-15);
            rect.sizeDelta=new Vector2(90,47);
            var title=header[i].GetComponentInChildren<Text>(true);
            title.text=shortTitles[i];title.fontSize=18;title.rectTransform.sizeDelta=rect.sizeDelta;
        }
        Text Label(RectTransform parent,string name,string title,float x,float y,float width,float height,int size,Color color,TextAnchor align)
        {
            var t=PrismPanelBuilder.Place(parent,name,x,y,width,height).gameObject.AddComponent<Text>();
            t.font=font;t.text=title;t.fontSize=size;t.color=color;t.alignment=align;t.raycastTarget=false;return t;
        }
        Image Button(RectTransform parent,string action,string title,float x,float y,float w,float h)
        {
            var image=PrismPanelBuilder.Box(parent,"Key"+action,x,y,w,h,Key);image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
            button.navigation=new Navigation{mode=Navigation.Mode.None};
            UnityEventTools.AddStringPersistentListener(button.onClick,udon.SendCustomEvent,action);
            Label(image.rectTransform,"Label",title,0,0,w,h,19,White,TextAnchor.MiddleCenter);
            return image;
        }
        void AvatarRow(RectTransform host)
        {
            // The venue's persistent show-cue row starts at y=795 on the desk,
            // or y=721 inside this tab. Keep every mixer button above that row.
            void PlaceY(string name,float top)
            {
                var rect=(RectTransform)host.Find(name);
                rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-top);
                EditorUtility.SetDirty(rect);PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
            }
            for(int i=0;i<6;i++)
            {
                float y=60+(i/2)*94;
                PlaceY("Divider "+i,y);PlaceY("Family "+i,y+5);PlaceY("Level "+i,y+44);
                PlaceY("Key_MixLevel"+i+"Less",y+46);PlaceY("Key_MixLevel"+i+"More",y+46);
            }
            if(!desk.avatarMixText)
            {
                Label(host,"Avatar receiver","アバター受光",20,351,215,49,24,White,TextAnchor.MiddleLeft);
                Button(host,"_AvatarLightLess","−",257,352,110,47);
                desk.avatarMixText=Label(host,"Avatar level","100%",376,351,210,49,23,Mint,TextAnchor.MiddleCenter);
                Button(host,"_AvatarLightMore","＋",600,352,162,47);
            }
            PlaceY("Avatar receiver",351);PlaceY("Avatar level",351);
            PlaceY("Key_AvatarLightLess",352);PlaceY("Key_AvatarLightMore",352);
            PlaceY("Key_MixDown",654);PlaceY("Key_MixFineDown",654);
            PlaceY("Key_MixFineUp",654);PlaceY("Key_MixUp",654);
            PlaceY("Key_MixPrev",593);PlaceY("Key_MixNext",593);
        }
        if(desk.mixSurface && desk.mixTab && desk.mixLevels!=null && desk.mixLevels.Length==6 && desk.mixLevels.All(t=>t))
        {
            AvatarRow((RectTransform)desk.mixSurface.transform);return;
        }
        desk.mixTab=Button(face,"_MixTab","ミキサー",297,15,96,47);
        var panel=PrismPanelBuilder.Place(face,"Armonia mixer",0,74,790,794);
        desk.mixSurface=panel.gameObject;
        Label(panel,"Title","灯種ミキサー",20,0,400,50,32,White,TextAnchor.MiddleLeft);
        Button(panel,"_LevelDown","全体 −",513,3,123,49);Button(panel,"_LevelUp","全体 ＋",644,3,124,49);
        desk.mixLevels=new Text[6];
        for(int i=0;i<6;i++)
        {
            float x=20+(i%2)*383,y=75+(i/2)*109;
            PrismPanelBuilder.Box(panel,"Divider "+i,x,y,360,2,Key);
            Label(panel,"Family "+i,Families[i],x,y+7,260,41,24,White,TextAnchor.MiddleLeft);
            Button(panel,"_MixLevel"+i+"Less","−",x,y+53,92,45);
            desk.mixLevels[i]=Label(panel,"Level "+i,"100%",x+98,y+50,162,48,23,Mint,TextAnchor.MiddleCenter);
            Button(panel,"_MixLevel"+i+"More","＋",x+268,y+53,92,45);
        }
        Label(panel,"Detail title","配色・タイミング・ノイズ",20,416,745,48,26,White,TextAnchor.MiddleLeft);
        desk.mixStatus=Label(panel,"Current","",20,468,745,128,21,Mint,TextAnchor.MiddleLeft);
        Button(panel,"_MixPrev","前の項目",20,608,174,51);Button(panel,"_MixNext","次の項目",201,608,174,51);
        Button(panel,"_MixDown","大きく −",20,678,175,54);Button(panel,"_MixFineDown","細かく −",207,678,175,54);
        Button(panel,"_MixFineUp","細かく ＋",394,678,175,54);Button(panel,"_MixUp","大きく ＋",581,678,182,54);
        AvatarRow(panel);panel.gameObject.SetActive(false);
    }
}

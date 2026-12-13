using System;
using HoshinoLabs.IwaSync3.Udon;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDK3.Video.Components;
using VRC.SDK3.Video.Components.AVPro;
using VRC.SDKBase;
using VRC.Udon;
using static PrismPanelBuilder;

public static class PrismVideoBuilder
{
    const string Art = "Assets/PrismLive/Art/";
    const string PreviewURL = "http://127.0.0.1:17850/live/index.m3u8";
    static readonly Color Background = new Color(.055f,.079f,.094f);
    static readonly Color ButtonColor = new Color(.113f,.166f,.194f);
    static readonly Color Teal = new Color(.52f,.91f,.80f);

    public static PrismVideoInput Build(Transform parent, PrismDesk desk)
    {
        var root = new GameObject("PL1 Video Receiver");
        root.transform.SetParent(parent,false);
        var input = root.AddUdonSharpComponent<PrismVideoInput>();
        input.desk = desk;
        input.defaultUrl = new VRCUrl(PreviewURL);
        input.sampler = MaterialAsset("PL1 Decoder", "PrismLive/PL1 Sample");
        input.iwa=InstallPlayer(root.transform);
        var picture = MaterialAsset("PL1 Program Screen","PrismLive/PL1 Program Picture");
        picture.SetFloat("_ScreenAspect",10.9f/4.77f);
        EditorUtility.SetDirty(picture);
        input.cleanScreen = Quad(root.transform,"Audience program picture",new Vector3(0,3.57f,7.994f),
            new Vector3(10.9f,4.77f,1),picture);
        input.cleanScreen.enabled = false;
        Panel(root.transform,input,desk);
        UdonSharpEditorUtility.CopyProxyToUdon(input);
        UdonSharpEditorUtility.CopyProxyToUdon(desk);
        return input;
    }

    private static VideoCore InstallPlayer(Transform parent)
    {
        const string path="Assets/HoshinoLabs/iwaSync3/Prefabs/iwaSync3-Core.prefab";
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(!prefab)throw new InvalidOperationException("Missing iwaSync3 Core prefab: "+path);
        var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
        var core=instance.GetComponentInChildren<VideoCore>(true);
        if(!core)throw new InvalidOperationException("iwaSync3 VideoCore is missing.");
        var unity=core.GetComponent<VRCUnityVideoPlayer>();
        var avpro=core.GetComponent<VRCAVProVideoPlayer>();
        var unityRenderer=core.transform.Find("UnityVideo").GetComponent<Renderer>();
        var avRenderer=core.transform.Find("AVProVideo").GetComponent<Renderer>();
        var animator=core.GetComponent<Animator>();
        // These are the SDK codecs already on the official Core prefab. The
        // Core alone requests playback, owns time sync, retries and controls
        // volume. One stereo source per codec preserves the program mix.
        AudioSource fileMix=ProgramAudio(parent,"iwaSync3 • file stereo program");
        AudioSource liveMix=ProgramAudio(parent,"iwaSync3 • live stereo program");
        var speaker=liveMix.gameObject.AddComponent<VRCAVProVideoSpeaker>();
        Configure(speaker,"videoPlayer",avpro);
        Configure(speaker,"mode",(int)VRCAVProVideoSpeaker.ChannelMode.StereoMix);
        Configure(unity,"maximumResolution",1080);
        Configure(avpro,"maximumResolution",1080);
        Configure(avpro,"useLowLatency",true);
        var fileSettings=new SerializedObject(unity);
        var track=fileSettings.FindProperty("targetAudioSources");
        track.arraySize=1;track.GetArrayElementAtIndex(0).objectReferenceValue=fileMix;
        fileSettings.ApplyModifiedPropertiesWithoutUndo();
        var player=new SerializedObject(core);
        player.FindProperty("_animator").objectReferenceValue=animator;
        player.FindProperty("_unityVideoPlayer").objectReferenceValue=unity;
        player.FindProperty("_avProVideoPlayer").objectReferenceValue=avpro;
        player.FindProperty("_unityVideoRenderer").objectReferenceValue=unityRenderer;
        player.FindProperty("_avProVideoRenderer").objectReferenceValue=avRenderer;
        player.FindProperty("_queuelist").objectReferenceValue=null;
        // The supplied animator transition tests the actual pixel height.
        player.FindProperty("defaultMaximumResolution").intValue=1080;
        player.FindProperty("defaultMaxVolume").floatValue=1f;
        player.FindProperty("defaultVolume").floatValue=.65f;
        player.FindProperty("defaultMute").boolValue=false;
        var audio=player.FindProperty("speaker");audio.arraySize=2;
        audio.GetArrayElementAtIndex(0).objectReferenceValue=fileMix;
        audio.GetArrayElementAtIndex(1).objectReferenceValue=liveMix;
        player.ApplyModifiedPropertiesWithoutUndo();
        UdonSharpEditorUtility.CopyProxyToUdon(core);
        foreach(var component in new Component[]{core,unity,avpro,UdonSharpEditorUtility.GetBackingUdonBehaviour(core)})
        {
            EditorUtility.SetDirty(component);
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }
        return core;
    }

    private static AudioSource ProgramAudio(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var audio = go.AddComponent<AudioSource>();
        var spatial = go.AddComponent<VRCSpatialAudioSource>();
        spatial.EnableSpatialization = false;
        spatial.Gain = 0f;
        spatial.UseAudioSourceVolumeCurve = false;
        audio.playOnAwake = false;
        audio.spatialize = false;
        audio.spatialBlend = 0f;
        audio.dopplerLevel = 0f;
        audio.bypassReverbZones = true;
        audio.volume = .65f;
        audio.mute = false;
        return audio;
    }

    private static void Panel(Transform parent, PrismVideoInput input, PrismDesk desk)
    {
        var board = new GameObject("Video Link Console", typeof(RectTransform),typeof(Canvas),
            typeof(GraphicRaycaster),typeof(VRCUiShape));
        board.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var panel = (RectTransform)board.transform;
        panel.SetParent(parent,false);
        panel.sizeDelta = new Vector2(760,405);
        panel.localScale = Vector3.one*.00205f;
        panel.localPosition = new Vector3(2.12f,1.06f,-7.00f);
        panel.localRotation = Quaternion.Euler(22f,18f,0);
        var collider = board.GetComponent<BoxCollider>();
        if (!collider) collider=board.AddComponent<BoxCollider>();
        collider.isTrigger=true;
        collider.size=new Vector3(760,405,1f);
        collider.center=new Vector3(0,0,.5f);
        PrismPanelDepth.Fit(panel);
        var face = Box(panel,"Surface",0,0,760,405,Background).rectTransform;
        var font=AssetDatabase.LoadAssetAtPath<Font>("Assets/PrismLive/Fonts/NotoSansJP-Bold.otf");
        var deskUdon=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
        var playerUdon=UdonSharpEditorUtility.GetBackingUdonBehaviour(input);
        Box(face,"Signal accent",20,16,4,40,Teal);
        Label(face,font,"Video link","映像リンク",34,10,212,49,28);
        desk.inputKeys=new[]{
            Key(face,font,"卓","_InputLocal",deskUdon,434,12,129,45),
            Key(face,font,"映像 PL1","_InputVideo",deskUdon,573,12,166,45)
        };
        var urlBackground=Box(face,"Video URL",20,72,719,47,new Color(.018f,.026f,.035f));
        urlBackground.raycastTarget=true;
        var field=urlBackground.gameObject.AddComponent<VRCUrlInputField>();
        field.targetGraphic=urlBackground;
        var urlText=Label(urlBackground.rectTransform,font,"URL","",12,0,693,47,19);
        urlText.horizontalOverflow=HorizontalWrapMode.Wrap;
        urlText.verticalOverflow=VerticalWrapMode.Truncate;
        urlText.supportRichText=false;
        field.textComponent=urlText;
        field.lineType=VRCUrlInputField.LineType.SingleLine;
        field.navigation=new Navigation{mode=Navigation.Mode.None};
        field.characterLimit=2048;
        field.SetUrl(input.defaultUrl);
        input.urlField=field;

        Key(face,font,"ライブを再生  Ctrl+L","_Stream",playerUdon,20,130,249,48);
        Key(face,font,"動画を再生","_File",playerUdon,279,130,242,48);
        Key(face,font,"停止","_Stop",playerUdon,531,130,208,48);
        input.transportStatus=Label(face,font,"Transport status","停止中",20,185,361,39,20);
        desk.linkStatus=Label(face,font,"Source status","卓で運転中",20,225,379,40,20);
        desk.bpmText=Label(face,font,"BPM","120 BPM",20,281,160,38,23);
        Label(face,font,"Tempo label","手動テンポ",180,280,220,40,17);
        Key(face,font,"−","_BpmDown",deskUdon,20,327,87,50);
        Key(face,font,"＋","_BpmUp",deskUdon,115,327,87,50);
        Key(face,font,"タップ","_Tap",deskUdon,210,327,148,50);
        Label(face,font,"Preview title","入力モニター",405,187,336,35,17);
        var previewBg=Box(face,"Preview backing",405,223,334,158,Color.black);
        var frame=Place(previewBg.rectTransform,"Raw input video",27,0,280,158);
        input.preview=frame.gameObject.AddComponent<RawImage>();
        input.preview.raycastTarget=false;
        input.preview.enabled=false;
    }

    static Text Label(RectTransform parent, Font font, string name, string caption,
        float x,float y,float w,float h,int size)
    {
        var text=Place(parent,name,x,y,w,h).gameObject.AddComponent<Text>();
        text.font=font;
        text.text=caption;
        text.fontSize=size;
        text.color=Color.white;
        text.raycastTarget=false;
        text.alignment=TextAnchor.MiddleLeft;
        text.horizontalOverflow=HorizontalWrapMode.Overflow;
        text.verticalOverflow=VerticalWrapMode.Overflow;
        return text;
    }

    static Image Key(RectTransform parent,Font font,string caption,string method,
        UdonBehaviour handler,float x,float y,float width,float height)
    {
        var image=Box(parent,"Key"+method,x,y,width,height,ButtonColor);
        image.raycastTarget=true;
        var button=image.gameObject.AddComponent<Button>();
        button.targetGraphic=image;
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        UnityEventTools.AddStringPersistentListener(button.onClick,handler.SendCustomEvent,method);
        Label(image.rectTransform,font,"Label",caption,0,0,width,height,21).alignment=TextAnchor.MiddleCenter;
        return image;
    }

    static Renderer Quad(Transform parent,string name,Vector3 pos,Vector3 dimensions,Material material)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name=name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition=pos;
        go.transform.localScale=dimensions;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        var renderer=go.GetComponent<Renderer>();
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        return renderer;
    }

    static Material MaterialAsset(string name,string shader)
    {
        string path=Art+name+".mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        var program=Shader.Find(shader);
        if (!program) throw new InvalidOperationException("Missing shader "+shader);
        material=new Material(program){name=name};
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    // These SDK configuration fields are private in 3.10.4; their serialized
    // names match the corresponding installed SDK example player prefabs.
    static void Configure(Component component,string key,object value)
    {
        var serialized=new SerializedObject(component);
        var field=serialized.FindProperty(key);
        if (field==null) throw new InvalidOperationException(component.GetType().Name+" has no "+key);
        if (value is bool flag) field.boolValue=flag;
        else if (value is int number) field.intValue=number;
        else if (value is string text) field.stringValue=text;
        else field.objectReferenceValue=(UnityEngine.Object)value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}

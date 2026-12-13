using System;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using VRC.SDK3.Components;
using Object=UnityEngine.Object;

public static class PrismVenueMonitor
{
    const string Folder="Assets/PrismLive/VenueArrival/Monitor";
    const float Aspect=16f/9f;
    public static void Build(int venue,Transform stage,Transform rear)
    {
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/PrismLive/VenueArrival","Monitor");
        var id=PrismVenueRigLayouts.Codes[venue];
        var renderPath=Folder+"/"+id+" show return.renderTexture";
        var rt=AssetDatabase.LoadAssetAtPath<RenderTexture>(renderPath);
        if(!rt)
        {
            rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32){name=id+" show return",antiAliasing=1,
                useMipMap=false,autoGenerateMips=false,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            AssetDatabase.CreateAsset(rt,renderPath);
        }
        var mapPath=Folder+"/"+id+" show screen.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(mapPath);
        if(!mat){mat=new Material(Shader.Find("Unlit/Texture")){name=id+" show screen"};AssetDatabase.CreateAsset(mat,mapPath);}
        mat.mainTexture=rt;EditorUtility.SetDirty(mat);
        var camNode=new GameObject("Rear programme camera");
        camNode.transform.SetParent(stage,false);
        camNode.transform.localPosition=venue==0?new Vector3(0,4.65f,-60):venue==1?new Vector3(.4f,3.92f,-17.7f):new Vector3(0,3.75f,-8.6f);
        float crown=venue==0?9.62f:venue==1?7.04f:4.92f;
        float height=PrismVenueMounts.DeckHeight[venue],depth=PrismVenueMounts.Depth[venue],half=PrismVenueBackline.Width[venue]*.5f;
        var target=stage.TransformPoint(new Vector3(0,(crown-height)*.5f,depth*.45f));
        camNode.transform.rotation=Quaternion.LookRotation(target-camNode.transform.position,stage.up);
        var capture=camNode.AddComponent<Camera>();capture.enabled=false;
        capture.targetTexture=rt;capture.aspect=Aspect;capture.stereoTargetEye=StereoTargetEyeMask.None;
        capture.clearFlags=CameraClearFlags.SolidColor;capture.backgroundColor=new Color(.025f,.030f,.05f);
        capture.allowHDR=false;capture.allowMSAA=false;
        capture.farClipPlane=venue==0?110:55;capture.nearClipPlane=.12f;
        // All monitor hardware and visitor UI are excluded from the return camera.
        capture.cullingMask=~((1<<5)|(1<<12)|(1<<18)|(1<<19));
        float fit=0;
        for(int x=-1;x<=1;x+=2)foreach(float y in new[]{-height,crown})foreach(float z in new[]{-.25f,depth})
        {
            var point=camNode.transform.InverseTransformPoint(stage.TransformPoint(new Vector3(x*half,y,z)));
            fit=Mathf.Max(fit,Mathf.Abs(point.x)/(Aspect*point.z),Mathf.Abs(point.y)/point.z);
        }
        capture.fieldOfView=2f*Mathf.Atan(fit*1.14f)*Mathf.Rad2Deg;

        var station=new GameObject("Rear stage camera station");station.layer=5;
        station.transform.SetParent(rear,false);station.transform.localPosition=new Vector3(-1.74f,1.18f,.24f);
        station.transform.localRotation=Quaternion.Euler(0,-66,0);
        var logic=station.AddUdonSharpComponent<PrismVenueRearCamera>();
        logic.stageCamera=capture;
        var frame=AssetDatabase.LoadAssetAtPath<Material>("Assets/PrismLive/VenueArrival/Finishes/Carbon.mat");
        void PanelPiece(string title,Vector3 p,Vector3 size)
        {
            var b=GameObject.CreatePrimitive(PrimitiveType.Cube);b.name=title;b.layer=5;
            b.transform.SetParent(station.transform,false);b.transform.localPosition=p;b.transform.localScale=size;
            Object.DestroyImmediate(b.GetComponent<Collider>());
            var mr=b.GetComponent<MeshRenderer>();mr.sharedMaterial=frame;mr.shadowCastingMode=ShadowCastingMode.Off;
        }
        PanelPiece("Monitor frame",new Vector3(0,0,.042f),new Vector3(1.08f,.64f,.075f));
        PanelPiece("Support",new Vector3(0,-.63f,.08f),new Vector3(.068f,1.14f,.068f));
        var face=GameObject.CreatePrimitive(PrimitiveType.Quad);
        face.layer=5;face.name="Local stage picture";face.transform.SetParent(station.transform,false);
        face.transform.localPosition=Vector3.back*.006f;face.transform.localScale=new Vector3(1.016f,1.016f/Aspect,1);
        Object.DestroyImmediate(face.GetComponent<Collider>());logic.screen=face.GetComponent<MeshRenderer>();
        logic.screen.sharedMaterial=mat;logic.screen.shadowCastingMode=ShadowCastingMode.Off;logic.screen.receiveShadows=false;logic.screen.enabled=false;
        var button=new GameObject("Rear camera switch",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster),typeof(VRCUiShape));
        // VRChat targets the Default-layer world-space collider with its interaction ray.
        button.layer=0;
        var rect=(RectTransform)button.transform;rect.SetParent(station.transform,false);rect.localPosition=new Vector3(0,-.425f,-.003f);
        rect.localScale=Vector3.one*.0018f;rect.sizeDelta=new Vector2(540,92);button.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
        var collider=button.GetComponent<BoxCollider>();if(!collider)collider=button.AddComponent<BoxCollider>();
        collider.isTrigger=true;collider.size=new Vector3(540,92,1);collider.center=new Vector3(0,0,.5f);
        var bg=PrismPanelBuilder.Box(rect,"Switch backing",0,0,540,92,new Color32(19,36,46,255)).rectTransform;
        var call=PrismPanelBuilder.Box(bg,"_ToggleRearCamera",8,8,524,76,new Color32(39,64,75,255));
        call.raycastTarget=true;
        var key=call.gameObject.AddComponent<Button>();key.targetGraphic=call;
        var text=PrismPanelBuilder.Place(call.rectTransform,"Monitor command",10,0,504,76).gameObject.AddComponent<Text>();
        text.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/PrismLive/Fonts/NotoSansJP-Bold.otf");
        text.fontSize=32;text.alignment=TextAnchor.MiddleCenter;text.color=Color.white;text.text="舞台カメラを見る";text.raycastTarget=false;logic.keyLabel=text;
        UnityEventTools.AddStringPersistentListener(key.onClick,UdonSharpEditorUtility.GetBackingUdonBehaviour(logic).SendCustomEvent,"_ToggleRearCamera");
        UdonSharpEditorUtility.CopyProxyToUdon(logic);PrismBundle.BindCompiledPrograms(station);
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UdonSharpEditor;
using Object=UnityEngine.Object;

public static class PrismVenueRigLayouts
{
    public const string Folder="Assets/PrismLive/VenueKits";
    public static readonly string[] Codes={"Expo","Wide","Club"};
    public static readonly string[] StageNames={"Expo Endstage","Wide Hall","Compact Club"};
    static readonly Vector3 OldLip=new Vector3(0,.8f,.5f);
    static readonly float[] PerformerSpacing={1.12f,1.20f,.80f};
    static readonly float[] PerformerZ={3.15f,2.25f,2f};

    public static void BuildAll()
    {
        if(!AssetDatabase.IsValidFolder(Folder+"/Stages"))AssetDatabase.CreateFolder(Folder,"Stages");
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(PrismBuild.Prefab);
        if(!source)throw new InvalidDataException(PrismBuild.Prefab);
        for(int v=0;v<Codes.Length;v++)
        {
            string scenicPath=Folder+"/"+Codes[v]+"Scenery.prefab";
            var scene=AssetDatabase.LoadAssetAtPath<GameObject>(scenicPath);
            if(!scene)throw new InvalidDataException(scenicPath);
            var root=new GameObject(Codes[v]+"Rig");
            try
            {
                var kit=(GameObject)PrefabUtility.InstantiatePrefab(source);
                // Independent venue data, while vendor fixtures remain linked to their source assets.
                PrefabUtility.UnpackPrefabInstance(kit,PrefabUnpackMode.OutermostRoot,InteractionMode.AutomatedAction);
                kit.transform.SetParent(root.transform,false);
                kit.transform.localPosition=-OldLip;
                var desk=kit.GetComponentInChildren<PrismDesk>(true);
                PrismBuild.BakeStageLooks(desk,v);
                string[][] titles={new[]{"イントロ・薄明","歌・群青","サビ・琥珀"},new[]{"イントロ・青","歌・青磁","サビ・紅"},new[]{"イントロ・灯火","歌・紫","サビ・ローズ"}};
                for(int slot=0;slot<3;slot++)desk.stageLookKeys[slot].GetComponentInChildren<UnityEngine.UI.Text>(true).text=titles[v][slot];
                Shape(v,kit,scene.transform);
                UdonSharpEditorUtility.CopyProxyToUdon(desk);
                var result=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+Codes[v]+"Rig.prefab",out bool ok);
                if(!ok||!result)throw new IOException("Cannot save "+Codes[v]+"Rig");
            }
            finally {Object.DestroyImmediate(root);}
            SaveCompleteStage(v,scene);
        }
    }

    static void SaveCompleteStage(int v,GameObject scenery)
    {
        var complete=new GameObject(StageNames[v]);
        try{
            var scene=(GameObject)PrefabUtility.InstantiatePrefab(scenery);
            scene.transform.SetParent(complete.transform,false);
            var rig=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+Codes[v]+"Rig.prefab"));
            rig.transform.SetParent(complete.transform,false);
            var desk=rig.GetComponentInChildren<PrismDesk>(true);
            var practicals=scene.transform.Find("Scenic display and trim");
            desk.scenicEmission=practicals.gameObject;
            desk.scenicLamps=practicals.Find("Practical lens bank").GetComponent<MeshRenderer>();
            UdonSharpEditorUtility.CopyProxyToUdon(desk);
            PrefabUtility.RecordPrefabInstancePropertyModifications(desk);
            PrefabUtility.RecordPrefabInstancePropertyModifications(UdonSharpEditorUtility.GetBackingUdonBehaviour(desk));
            if(!PrefabUtility.SaveAsPrefabAsset(complete,Folder+"/Stages/"+StageNames[v]+".prefab"))throw new IOException(StageNames[v]);
        }finally{Object.DestroyImmediate(complete);}
    }

    public static PrismDesk InstallExpo(PrismDesk originalDesk,Transform scenery)
    {
        var variant=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Stages/"+StageNames[0]+".prefab");
        if(!variant || !scenery)throw new InvalidDataException("Expo stage and rig");
        var root=(GameObject)PrefabUtility.InstantiatePrefab(variant,originalDesk.gameObject.scene);
        root.transform.SetPositionAndRotation(scenery.position,scenery.rotation);
        PrefabUtility.RecordPrefabInstancePropertyModifications(root.transform);
        var previous=PrefabUtility.GetOutermostPrefabInstanceRoot(originalDesk.gameObject);
        if(!previous)throw new InvalidOperationException("Assembly root to replace is missing.");
        Object.DestroyImmediate(previous);
        Object.DestroyImmediate(scenery.gameObject);
        return root.GetComponentInChildren<PrismDesk>(true);
    }

    static void Shape(int v,GameObject kit,Transform scenery)
    {
        var rig=kit.GetComponentInChildren<PrismRig>(true);
        var arena=kit.GetComponentInChildren<PrismArenaRig>(true);
        var artist=kit.GetComponentInChildren<PrismPerformerRig>(true);
        rig.volumetricTrim=new[]{.46f,.52f,.60f}[v];
        var desk=kit.GetComponentInChildren<PrismDesk>(true);
        var stage=kit.GetComponentInChildren<PrismStageEffects>(true);
        var input=kit.GetComponentInChildren<PrismVideoInput>(true);
        float width=PrismVenueMounts.Width[v],depth=PrismVenueMounts.Depth[v];
        var marks=scenery.Find("RigAnchors");
        Transform Anchor(string name) {var result=marks.Find(name);if(!result)throw new InvalidDataException("Missing stage marker "+name);return result;}
        var front=PrismVenueMounts.Front[v];var rear=PrismVenueMounts.Rear[v];
        var metal=AssetDatabase.LoadAssetAtPath<Material>("Assets/PrismLive/Art/Fixture hardware.mat");
        var fixedHardware=new GameObject("Venue brackets and rigging").transform;
        fixedHardware.SetParent(kit.transform,false);
        foreach(var old in rig.transform.Cast<Transform>().Where(t=>t.name=="Suspension"||t.name=="Laser receiver architecture").ToArray())
            old.gameObject.SetActive(false);
        for(int i=0;i<8;i++){
            var local=PrismVenueMounts.Native(v,i);
            var housing=rig.transform.Cast<Transform>().Single(t=>t.name.StartsWith(i<4?"Upstage ":"Downstage ") && t.name.EndsWith(" "+(i%4+1)));
            housing.localPosition=rig.nativeOrigins[i]=local+OldLip;
            PrefabUtility.RecordPrefabInstancePropertyModifications(housing);
            Pin(fixedHardware,metal,"Mover clamp "+(i+1),local+Vector3.up*.02f,local+Vector3.up*.35f);
        }
        var bank=arena.pivots[0].parent;
        foreach(var old in bank.Cast<Transform>().Where(t=>new[]{"Boom spine","Floor pipe","Upstage carrier","Downstage carrier"}.Contains(t.name)))
            old.gameObject.SetActive(false);
        for(int i=0;i<24;i++){
            var local=PrismVenueMounts.Auxiliary(v,i);
            arena.origins[i]=arena.pivots[i].localPosition=local+OldLip;
            var joint=local;
            if(i<12)joint.y=(i<6?rear:front).y;
            else if(i<18)joint.y=v==2?.18f:.2f;
            else {joint.x=Mathf.Sign(local.x)*PrismVenueMounts.Side[v].x;joint.z=PrismVenueMounts.Side[v].z;}
            Pin(fixedHardware,metal,"Bank yoke "+(i+1),local,joint);
        }
        var guides=bank.Find("Aim surfaces");
        var deck=scenery.Find("Stage deck").GetComponent<BoxCollider>();
        var ceiling=scenery.Find("Ceiling").GetComponent<BoxCollider>();
        Bounds deckBox=BoundsInRoot(deck,scenery), sky=BoundsInRoot(ceiling,scenery);
        SetBounds(guides,"Deck",deckBox);SetBounds(guides,"Ceiling",sky);
        rig.venueWing=new Vector3[2];rig.venueArch=new Vector3[2];
        foreach(Transform wing in bank.Cast<Transform>().Where(t=>t.name=="Scenic wing reflector")){
            string label=wing.localPosition.x<0?"Left wing":"Right wing";
            var anchor=Anchor(label);
            wing.localPosition=anchor.localPosition+OldLip;
            wing.localScale=anchor.localScale;
            var box=new Bounds(anchor.localPosition,anchor.localScale);
            SetBounds(guides,label,box);
            int scanner=anchor.localPosition.x<0?1:0;
            rig.venueWing[scanner]=OldLip+new Vector3(box.center.x,box.center.y,box.min.z-.016f);
            rig.wingClearance=box.extents.x-.13f;
        }
        for(int i=0;i<2;i++){
            float s=i==0?-1:1;
            var scanner=PrismVenueMounts.Scanner(v,i);
            rig.laserPivots[i].localPosition=scanner+OldLip;
            var side=PrismVenueMounts.Side[v];
            Pin(fixedHardware,metal,"Scanner clamp "+(i+1),scanner,new Vector3(s*side.x,scanner.y,side.z));
            rig.venueArch[i]=OldLip+new Vector3(-s*width*.10f,sky.min.y-.018f,Mathf.Clamp(-depth*.47f,sky.min.z+.35f,sky.max.z-.35f));
        }
        rig.archClearance=width*.14f;rig.floorClearance=width*.205f;
        rig.discoPivot.localPosition=OldLip+new Vector3(0,front.y-1.07f,(front.z+rear.z)*.5f);
        var hang=rig.discoPivot.localPosition-OldLip;
        Pin(fixedHardware,metal,"Mirror suspension",hang+Vector3.up*.3f,new Vector3(0,sky.min.y,hang.z));
        for(int i=0;i<rig.stageKeys.Length;i++){
            var t=rig.stageKeys[i].transform;
            t.localPosition=OldLip+new Vector3((i==0?-1:1)*width*.17f,front.y-.35f,front.z);
            t.LookAt(rig.transform.TransformPoint(new Vector3(0,2.04f,PerformerZ[v]+OldLip.z)));
            rig.stageKeys[i].range=15f;
        }
        artist.markSpacing=PerformerSpacing[v];artist.markDepth=PerformerZ[v]+OldLip.z;
        artist.stageHalfRange=new Vector2(width*.5f-.3f,depth+OldLip.z-.3f);
        // The FOH batten and its ties follow the house front truss. Lamp/shaft roots remain unscaled.
        float barY=front.y-.22f,barZ=front.z-(v==2?1.35f:2.15f);
        var batten=artist.transform.Find("FOH batten");
        batten.localPosition=OldLip+new Vector3(0,barY,barZ);batten.localScale=new Vector3(width*.68f,.09f,.10f);
        var ties=artist.transform.Cast<Transform>().Where(t=>t.name=="Batten tie").ToArray();
        for(int i=0;i<ties.Length;i++){
            ties[i].gameObject.SetActive(false);
            var pin=new Vector3((i==0?-1:1)*width*.29f,barY,barZ);
            Pin(fixedHardware,metal,"FOH tie "+(i+1),pin,new Vector3(pin.x,front.y,front.z));
        }
        for(int i=0;i<5;i++){
            var lamp=artist.lamps[i].transform;
            float x=lamp.localPosition.x*width/16f;
            lamp.localPosition=OldLip+new Vector3(x,barY-.31f,barZ);
            artist.lamps[i].range=Mathf.Max(13f,front.y*2.3f);
            var hook=artist.transform.Find("Hook "+(i+1));
            hook.localPosition=OldLip+new Vector3(x,barY-.16f,barZ);
        }
        var video=Anchor("Video");var screen=input.cleanScreen.transform;
        screen.localPosition=OldLip+video.localPosition+Vector3.back*.015f;
        screen.localScale=new Vector3(video.localScale.x,video.localScale.y,1);
        stage.transform.localScale=new Vector3(width/16f,front.y/5.6f,depth/8.3f);
        stage.transform.localPosition=OldLip-Vector3.Scale(OldLip,stage.transform.localScale);
        var fog=desk.fogLayer.transform;
        fog.localPosition=OldLip+new Vector3(0,1.76f,depth*.5f);fog.localScale=new Vector3(width*.958f,3.5f,depth*.97f);
        // Place the entire FOH station, including its pedestal, behind the mid-floor audience.
        float offsetZ=new[]{-17.30f,-6.30f,-1.80f}[v];
        var shift=new Vector3(0,.8f-PrismVenueMounts.DeckHeight[v],offsetZ);
        var foh=kit.transform.Find("FOH • Prism Live");
        foh.localPosition+=shift;
        kit.transform.Find("Cast and effects console").localPosition+=shift;
        var videoDesk=input.GetComponentsInChildren<Canvas>(true).Single(c=>c.name=="Video Link Console");
        videoDesk.transform.localPosition+=shift;
        var eye=new GameObject("Venue FOH eye").transform;
        eye.SetParent(kit.transform,false);
        eye.localPosition=new Vector3(0,1.58f,-9)+shift;
        UdonSharpEditorUtility.CopyProxyToUdon(rig);UdonSharpEditorUtility.CopyProxyToUdon(arena);
        UdonSharpEditorUtility.CopyProxyToUdon(artist);UdonSharpEditorUtility.CopyProxyToUdon(input);
    }

    static Bounds BoundsInRoot(BoxCollider box,Transform root)
    {
        if(!box)throw new InvalidDataException("Missing receiving collider");
        var first=root.InverseTransformPoint(box.transform.TransformPoint(box.center));
        var bound=new Bounds(first,Vector3.zero);
        for(int i=0;i<8;i++){
            var signs=new Vector3((i&1)==0?-.5f:.5f,(i&2)==0?-.5f:.5f,(i&4)==0?-.5f:.5f);
            bound.Encapsulate(root.InverseTransformPoint(box.transform.TransformPoint(box.center+Vector3.Scale(signs,box.size))));
        }
        return bound;
    }
    static void SetBounds(Transform guides,string name,Bounds bounds)
    {
        guides.Find(name+" min").localPosition=OldLip+bounds.min;
        guides.Find(name+" max").localPosition=OldLip+bounds.max;
    }
    static void Pin(Transform root,Material metal,string name,Vector3 a,Vector3 b)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;
        Object.DestroyImmediate(obj.GetComponent<Collider>());
        var t=obj.transform;t.SetParent(root,false);t.localPosition=OldLip+(a+b)*.5f;
        t.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
        t.localScale=new Vector3(.056f,Mathf.Max(.01f,(b-a).magnitude),.056f);
        obj.GetComponent<Renderer>().sharedMaterial=metal;
    }
}

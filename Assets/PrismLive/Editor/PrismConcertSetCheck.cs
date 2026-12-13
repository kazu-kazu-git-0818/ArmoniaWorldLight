using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static class PrismConcertSetCheck
{
    const string Folder="Assets/PrismLive/VenueKits";
    static readonly string[] Names={"Orbit","Chevron","Marquee"};
    static readonly string[] Codes={"Expo","Wide","Club"};
    static readonly string[] Parts={"Intro","Verse","Chorus"};
    public static void Run()
    {
        Directory.CreateDirectory("QA");
        var report=new List<string>{"Unity editor, authored venue prefabs and AnimationClips. Local poses sampled at 64 equal time intervals through each part. Worklight views use the real hall meshes and real scenic hardware; stage beams are shown separately in ClientSim."};
        for(int v=0;v<3;v++)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var template=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+Codes[v]+"Scenery.prefab");
            if(!template)throw new InvalidDataException(Codes[v]+" missing scenery");
            var room=(GameObject)PrefabUtility.InstantiatePrefab(template);
            var trim=room.transform.Find("Scenic display and trim");
            var root=trim.Find("Concert set");
            var anim=trim.GetComponent<Animator>();
            var controller=anim.runtimeAnimatorController as AnimatorController;
            var state=controller.layers[0].stateMachine.defaultState;
            var tree=state.motion as BlendTree;
            if(!tree||tree.children.Length!=4 || !state.timeParameterActive || state.timeParameter!="Phrase" || tree.blendParameter!="Energy")
                throw new InvalidDataException("Concert set Animator phrase/energy "+Codes[v]);
            var complete=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Stages/"+PrismVenueRigLayouts.StageNames[v]+".prefab");
            var desk=complete.GetComponentInChildren<PrismDesk>(true);
            if(!desk || !desk.scenicEmission || !desk.scenicEmission.GetComponent<Animator>())throw new InvalidDataException("Whole stage missing the driven set "+Codes[v]);
            int motors=root.childCount-1;
            if(motors!=new[]{4,6,10}[v] || root.GetComponentsInChildren<Collider>(true).Length!=0)throw new InvalidDataException("Motor count or scenic collision");
            if(root.GetComponentsInChildren<MeshRenderer>().Length!=motors+1)throw new InvalidDataException("Scenic render batches");
            for(int part=0;part<4;part++)
            {
                var clip=tree.children[part].motion as AnimationClip;
                if(!clip || Mathf.Abs(clip.length-1f)>.001f)throw new InvalidDataException("Concert clip duration "+Codes[v]);
                var first=new Quaternion[motors];var prev=new Quaternion[motors];
                var max=new float[motors];float largestStep=0;
                for(int k=0;k<=64;k++)
                {
                    clip.SampleAnimation(trim.gameObject,k/64f);
                    for(int m=0;m<motors;m++)
                    {
                        var q=root.GetChild(m).localRotation;
                        if(k==0)first[m]=q;
                        else largestStep=Mathf.Max(largestStep,Quaternion.Angle(prev[m],q));
                        max[m]=Mathf.Max(max[m],Quaternion.Angle(first[m],q));prev[m]=q;
                        if(k==64 && Quaternion.Angle(first[m],q)>.20f)throw new InvalidDataException("Open loop "+clip.name);
                    }
                }
                float minTravel=Mathf.Min(max);
                if(part==0 ? largestStep>.08f : minTravel<1.5f || largestStep>28f)throw new InvalidDataException("Scenic motion range "+clip.name+" "+minTravel);
                report.Add(string.Format(CultureInfo.InvariantCulture,"{0} {1}: {2} animated assemblies; minimum excursion from initial orientation {3:F2} deg; largest sample step {4:F2} deg; closed loop.",Names[v],clip.name,motors,minTravel,largestStep));
            }
            var activeClip=tree.children[3].motion as AnimationClip;activeClip.SampleAnimation(trim.gameObject,.046875f);
            Worklights();
            var colors=new[]{new Color(.28f,.68f,1f),new Color(.96f,.43f,.21f),new Color(.99f,.47f,.55f)};
            var accent=new[]{new Color(.77f,.39f,.98f),new Color(1f,.78f,.36f),new Color(1f,.76f,.34f)};
            var ink=new MaterialPropertyBlock();ink.SetColor("_Gel",colors[v]);ink.SetColor("_Accent",accent[v]);ink.SetFloat("_Level",.67f);
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>())renderer.SetPropertyBlock(ink);
            var camera=new GameObject("Audience").AddComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.032f,.039f,.052f);
            camera.allowHDR=false;camera.allowMSAA=true;camera.nearClipPlane=.038f;camera.farClipPlane=155;
            var eyes=new[]{new Vector3(.60f,1.18f,-14.9f),new Vector3(1.3f,1.16f,-14.8f),new Vector3(0,1.03f,-7.35f)};
            var aims=new[]{new Vector3(0,3.90f,7.15f),new Vector3(0,2.55f,4.52f),new Vector3(0,2.00f,3.72f)};
            Capture(camera,eyes[v],aims[v],new[]{45f,49f,61f}[v],"QA/showflow-set-"+Codes[v]+".png");
            var detailEyes=new[]{new Vector3(3.5f,2.8f,2.1f),new Vector3(5.3f,2.05f,.0f),new Vector3(1.23f,1.07f,1.72f)};
            var detailAims=new[]{new Vector3(7.25f,3.38f,8.6f),new Vector3(8.35f,2.58f,5.55f),new Vector3(3.74f,1.55f,4.93f)};
            Capture(camera,detailEyes[v],detailAims[v],new[]{50f,48f,49f}[v],"QA/showflow-detail-"+Codes[v]+".png");
            report.Add("Two real scene views captured for "+Codes[v]+", centre audience and upstage hardware detail.");
            Object.DestroyImmediate(room);
        }
        report.Add("PASS. All 12 clips, whole-prefab Animator links, closed rotation loops and scenic hardware counts. Walking headroom/sightlines were previously measured; this pass checks new scenic parts have no colliders.");
        File.WriteAllLines("QA/showflow-scenery.txt",report);
    }
    static void Worklights()
    {
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.47f,.51f,.61f);
        RenderSettings.skybox=null;RenderSettings.fog=false;
        var a=new GameObject("House wash").AddComponent<Light>();a.type=LightType.Directional;
        a.intensity=1.03f;a.color=new Color(.91f,.95f,1f);a.transform.rotation=Quaternion.Euler(44,-32,0);
        var b=new GameObject("Warm return").AddComponent<Light>();b.type=LightType.Directional;
        b.intensity=.44f;b.color=new Color(1f,.82f,.66f);b.transform.rotation=Quaternion.Euler(38,135,0);
    }
    static void Capture(Camera camera,Vector3 eye,Vector3 aim,float fov,string path)
    {
        camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));camera.fieldOfView=fov;
        var rt=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var previous=RenderTexture.active;
        var frame=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=rt;camera.aspect=16f/9f;camera.Render();RenderTexture.active=rt;
            frame.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);frame.Apply();
            File.WriteAllBytes(path,frame.EncodeToPNG());
        }
        finally{RenderTexture.active=previous;camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(frame);}
    }
}

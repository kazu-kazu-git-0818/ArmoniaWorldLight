using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Renders the production meshes and finish under controlled camera and exposure.
public static class PrismAtelierInspection
{
    static readonly int Work=26;
    static readonly Color Cyan=new Color(.09f,.72f,1.2f), Amber=new Color(1.05f,.46f,.18f);
    static GameObject Body(Transform owner,string name,Mesh mesh,Material mat)
    {
        var go=new GameObject(name);go.layer=Work;go.transform.SetParent(owner,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;return go;
    }
    static void Fixture(Transform stage,bool wash,float x,float pan,float tilt,Color gel)
    {
        var model=new GameObject(wash?"Seven lens wash":"Zoom profile");model.transform.SetParent(stage,false);
        model.transform.localPosition=new Vector3(x,.414f,0);
        var mat=new Material(PrismFixtureModels.NativeMaterial());
        mat.enableInstancing=false;mat.SetFloat("_GlobalIntensity",.19f);mat.SetColor("_Emission",gel);
        foreach(PrismFixtureShell.Joint j in Enum.GetValues(typeof(PrismFixtureShell.Joint)))
        {
            var piece=Body(model.transform,j.ToString(),PrismFixtureModels.Native(wash,j),mat);
            piece.transform.localRotation=j==PrismFixtureShell.Joint.Base?Quaternion.identity:
                Quaternion.Euler(j==PrismFixtureShell.Joint.Head?tilt:0,pan,0);
        }
    }
    static void Spotlight(Transform stage,Vector3 position,float brightness,Color hue)
    {
        var go=new GameObject("Studio softbox");go.transform.SetParent(stage,false);go.transform.position=position;
        go.transform.LookAt(new Vector3(0,.1f,0));var light=go.AddComponent<Light>();
        light.type=LightType.Spot;light.spotAngle=120;light.range=8;light.intensity=brightness;light.color=hue;light.cullingMask=1<<Work;
    }
    static void Render(Camera camera,string path,int w=1500,int h=900)
    {
        var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){antiAliasing=4};
        var old=RenderTexture.active;camera.aspect=w/(float)h;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(w,h,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=old;Object.DestroyImmediate(image);rt.Release();Object.DestroyImmediate(rt);
    }
    static void Place(Camera camera,Vector3 position,Vector3 focus,float fov)
    {
        camera.transform.position=position;camera.transform.LookAt(focus);camera.fieldOfView=fov;
    }

    public static void VerifyShaders()
    {
        var lines=new System.Collections.Generic.List<string>();
        foreach(string name in new[]{"PrismLive/Arena lamp","PrismLive/Rear truss heads"})
        {
            var shader=Shader.Find(name);
            if(!shader||!shader.isSupported)throw new InvalidOperationException("Fixture shader unavailable: "+name);
            foreach(bool instanced in new[]{false,true})
            {
                var mat=new Material(shader){enableInstancing=instanced};
                if(instanced)mat.EnableKeyword("INSTANCING_ON");
                try
                {
                    ShaderUtil.CompilePass(mat,0,true);
                    foreach(var msg in ShaderUtil.GetShaderMessages(shader))
                        if(msg.severity.ToString()=="Error")throw new InvalidOperationException(name+" "+msg.file+" line "+msg.line+" "+msg.message);
                    if(!ShaderUtil.IsPassCompiled(mat,0))throw new InvalidOperationException("Fixture pass uncompiled: "+name);
                    lines.Add(SystemInfo.graphicsDeviceType+" | "+name+" | instancing "+instanced+" | compiled, no shader errors");
                }
                finally { Object.DestroyImmediate(mat); }
            }
        }
        string path=Environment.GetEnvironmentVariable("PRISM_FIXTURE_QA");
        if(string.IsNullOrWhiteSpace(path))path=Path.GetFullPath("QA/Atelier");
        Directory.CreateDirectory(path);File.WriteAllLines(Path.Combine(path,"FixtureShaders.txt"),lines);
    }
    [MenuItem("ArmoniaWorldLight/灯体/機材写真を撮影")]
    public static void Capture()
    {
        string folder=Environment.GetEnvironmentVariable("PRISM_FIXTURE_QA");
        if(string.IsNullOrWhiteSpace(folder))folder=Path.GetFullPath("QA/Atelier");
        Directory.CreateDirectory(folder);
        VerifyShaders();
        var scene=EditorSceneManager.NewPreviewScene();
        var stage=new GameObject("Optical bench");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stage,scene);
        try
        {
            var cam=new GameObject("Bench camera").AddComponent<Camera>();cam.transform.SetParent(stage.transform);
            cam.scene=scene;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.098f,.116f,.144f);
            cam.nearClipPlane=.025f;cam.farClipPlane=18;cam.allowHDR=false;cam.allowMSAA=true;cam.cullingMask=1<<Work;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.layer=Work;floor.transform.SetParent(stage.transform);
            floor.transform.position=new Vector3(0,-.061f,0);floor.transform.localScale=new Vector3(25,.12f,25);
            var panelShader=Shader.Find("PrismLive/Inspection bench");
            var floorMat=new Material(panelShader);floor.GetComponent<Renderer>().sharedMaterial=floorMat;
            Spotlight(stage.transform,new Vector3(-2,3,2),2.3f,new Color(.83f,.91f,1f));
            var units=new GameObject("Products").transform;units.SetParent(stage.transform,false);
            Fixture(units,true,-.343f,5,-13,Cyan);Fixture(units,false,.343f,-24,-12,Amber);
            Place(cam,new Vector3(.67f,.79f,1.72f),new Vector3(0,.26f,0),28f);
            Render(cam,Path.Combine(folder,"FixturePair.png"));
            Place(cam,new Vector3(-1.03f,.72f,.90f),new Vector3(-.35f,.30f,-.015f),30f);
            Render(cam,Path.Combine(folder,"FixtureWashDetail.png"),1000,820);
            units.gameObject.SetActive(false);floorMat.SetFloat("_Single",1);
            // Previous stock auxiliary barrel and the replacement at the same pivot, distance and lens.
            var old=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/PrismLive/Art/Arena optical barrel.asset");
            if(old)
            {
                var before=Body(stage.transform,"Previous barrel",old,new Material(Shader.Find("Hidden/PrismLive/Original barrel inspection")));
                before.transform.localPosition=new Vector3(0,.414f,0);
                before.transform.localRotation=Quaternion.Euler(-12,-11,0);
                var finish=before.GetComponent<Renderer>().sharedMaterial;finish.SetColor("_Ink",Cyan);finish.SetFloat("_Level",.19f);
                Place(cam,new Vector3(.66f,.75f,.99f),new Vector3(0,.26f,0),31f);
                Render(cam,Path.Combine(folder,"FixtureBefore.png"),800,680);
                before.SetActive(false);Fixture(stage.transform,true,0,-11,-12,Cyan);
                Render(cam,Path.Combine(folder,"FixtureAfter.png"),800,680);
            }
            var profile=PrismFixtureModels.Native(false,PrismFixtureShell.Joint.Head);
            var wash=PrismFixtureModels.Native(true,PrismFixtureShell.Joint.Head);
            Debug.Log("Actual fixture renders "+folder+"; profile head triangles "+profile.triangles.Length/3+", wash head "+wash.triangles.Length/3);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
}
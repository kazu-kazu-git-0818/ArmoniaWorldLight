using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Independent, lit architecture plates. Lighting-show captures run separately through ClientSim.
public static class PrismVenueSceneryCheck
{
    const string Folder="Assets/PrismLive/VenueKits/";
    static void Verify(bool good,string message){if(!good)throw new InvalidDataException(message);}
    static Vector3 V(float x,float y,float z){return new Vector3(x,y,z);}

    public static void Run()
    {
        var result=new List<string>{
            "Environment QA, Unity 2022.3 desktop renderer. Coordinate datum is stage lip at deck elevation.",
            "The plates use two static worklights and the standby video surface so that the audience room and stage structure can be inspected independently of a show cue."
        };
        string[] ids={"Expo","Wide","Club"};
        float[] widths={22,26,11},depths={11,7,6.2f},rises={.8f,.8f,.6f};
        foreach(string id in ids)
        {
            int i=Array.IndexOf(ids,id);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.47f,.48f,.51f);
            RenderSettings.fog=false;RenderSettings.skybox=null;
            var env=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+id+"Scenery.prefab"),scene);
            var root=env.transform;
            var collider=root.Find("Stage deck").GetComponent<BoxCollider>();
            float w=widths[i],d=depths[i],rise=rises[i];
            Physics.SyncTransforms();
            var bounds=collider.bounds;
            Verify((bounds.size-new Vector3(w,rise,d)).sqrMagnitude<.00003f &&
                Mathf.Abs(bounds.min.z)<.001f && Mathf.Abs(bounds.max.y)<.001f,"Deck dimensions "+id);
            var sections=new[]{"Exhibition roof bays","Touring goalposts","Club balcony"};
            Verify(root.Find(sections[i]),"Venue-specific architecture "+id);
            Verify(root.Find("Line arrays and flying frames") && root.Find("Subwoofers and foldback") &&
                root.Find("Modular stage carpentry") && root.Find("Wing acoustic frames"),"Sound fixtures and stage finish "+id);
            Verify(root.Find("RigAnchors/Video") && root.Find("RigAnchors/Left side truss") && root.Find("RigAnchors/Right floor rail"),"Authored mounting guides "+id);
            var meshes=env.GetComponentsInChildren<MeshFilter>(true);
            Verify(meshes.Length<110 && meshes.All(m=>m.sharedMesh),"Static render batches "+id);
            int headroomSamples=0, treads=0;
            float stairW=i==2?1.18f:1.75f,sideX=w*.5f-stairW*.5f-.28f;
            for(int side=-1;side<=1;side+=2)
            {
                float cross=i==2?-2.55f:i==0?-4.67f:-3.67f;
                // Crossover from FOH behind the crowd barrier, then approach either side stair.
                for(int j=0;j<=13;j++)Clear(Vector3.Lerp(V(0,-rise,-10),V(0,-rise,cross),j/13f),ref headroomSamples);
                for(int j=0;j<=30;j++)Clear(V(sideX*side*j/30,-rise,cross),ref headroomSamples);
                int steps=Mathf.RoundToInt(rise/.16f);
                float previous=-rise;
                for(int j=0;j<steps-1;j++)
                {
                    float z=-.34f*(steps-1-j)+.17f;
                    Vector3 point=V(side*sideX,2.1f,z);
                    Verify(Physics.Raycast(point,Vector3.down,out var hit,5,1<<11,QueryTriggerInteraction.Ignore),"Missing stage stair "+id);
                    Verify(hit.point.y>previous+.11f && hit.point.y<previous+.202f,"Riser exceeds 0.20m "+id);
                    previous=hit.point.y;treads++;Clear(hit.point,ref headroomSamples);
                }
                Clear(V(side*sideX,0,.24f),ref headroomSamples);
            }
            foreach(float x in new[]{-1.55f,0,1.55f})
            {
                Vector3 eye=V(x,1.59f-rise,-5.2f), target=V(0,1.45f,i==0?3.15f:i==1?2.25f:2);
                Verify(!Physics.Linecast(eye,target,1<<11,QueryTriggerInteraction.Ignore),"Standing audience sightline "+id);
            }
            var camera=new GameObject("Architecture proof camera").AddComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.045f,.054f,.070f);
            camera.nearClipPlane=.04f;camera.farClipPlane=150;camera.allowHDR=false;camera.allowMSAA=true;
            var key=new GameObject("House worklight").AddComponent<Light>();
            key.type=LightType.Directional;key.intensity=1.12f;key.color=new Color(.89f,.92f,1);
            key.transform.rotation=Quaternion.Euler(43,-28,0);
            var fill=new GameObject("Warm house return").AddComponent<Light>();
            fill.type=LightType.Directional;fill.intensity=.39f;fill.color=new Color(1,.83f,.66f);
            fill.transform.rotation=Quaternion.Euler(36,144,0);
            camera.fieldOfView=i==2?61:57;
            Capture(camera,id+"-front",V(0,1.63f-rise,i==0?-16:i==1?-15:-7.35f),V(0,i==0?4.6f:i==1?3.25f:2.0f,d*.6f));
            Capture(camera,id+"-side",V(i==0?14.4f:i==1?14.5f:5.5f,1.63f-rise,i==0?-9:i==1?-8:-4.5f),V(0,i==0?3.95f:i==1?2.65f:1.9f,d*.53f));
            Vector3 elevated=i==2?V(1.6f,3.9f,-9.4f):V((i==0?19.1f:16.9f),i==0?6.75f:4.6f,i==0?-12:-11);
            Capture(camera,id+"-overview",elevated,V(0,i==0?3.75f:i==1?2.25f:1.9f,d*.33f));
            if(i==0)
            {
                var house=root.Find("Audience floor").GetComponent<BoxCollider>().bounds;
                Verify(Mathf.Abs(house.size.x-60)<.002f && Mathf.Abs(house.size.z-112.5f)<.002f,"Exhibition full-span floor");
                var bays=root.Find("Exhibition roof bays").GetComponentsInChildren<MeshRenderer>();
                float ridge=bays.Max(r=>r.bounds.max.y)-house.max.y;
                Verify(ridge>29.9f && ridge<30.5f,"Exhibition ridge");
                // Walk the service floor throughout the length. Scan a full-width cross aisle
                // above head height, behind the stage, to catch accidental intermediate posts.
                for(int j=0;j<90;j++)Clear(V(1.1f,-rise,-97.5f+j),ref headroomSamples);
                Verify(!Physics.Linecast(V(-28,1,-55),V(28,1,-55),1<<11,QueryTriggerInteraction.Ignore),"Blocked middle hall");
                Capture(camera,"Expo-hall-bays",V(-24,1.65f-rise,-66),V(0,9.2f,4));
                Capture(camera,"Expo-hall-reverse",V(12,5.60f,7),V(-3,11.4f,-54));
                Capture(camera,"Expo-pa",V(8.55f,2.85f,-2.39f),V(10.30f,4.90f,.53f));
                Capture(camera,"Expo-return-grid",V(6.3f,2.40f,-10),V(0,11.65f,-4.1f));
                Verify(root.Find("Inspection grid under flown acoustic return") && root.Find("Stage power and road cases"),
                    "Expo return grid and stage service");
                result.Add("Expo house interior 60.00 x 112.50 m; 15 repeated 7.5 m bays, 15.0 m eaves, ridge approximately "+ridge.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" m above audience floor. Mid-floor cross aisle and service floor centre line clear.");
            }
            result.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}: {1:F2} x {2:F2} m stage, rise {3:F2} m. {4} rendered mesh batches including collidable surfaces, {5:N0} drawn triangles. {6} headroom samples for a 1.60 m person, {7} measured stair treads, left/centre/right audience eye lines clear. Front, side and elevated worklight plates saved.",
                id,w,d,rise,meshes.Length,meshes.Sum(m=>(long)m.sharedMesh.triangles.Length/3),headroomSamples,treads));
        }
        result.Add("PASS. Headroom and sightlines computed against physical colliders, eye-height views rendered on GPU. No VR-headset tracking measured.");
        File.WriteAllLines("QA/venue-architecture.txt",result);
        EditorSceneManager.OpenScene(PrismBuild.Scene);
    }
    static void Clear(Vector3 foot,ref int count)
    {
        Verify(!Physics.CheckCapsule(foot+Vector3.up*.34f,foot+Vector3.up*1.44f,.16f,1<<11,QueryTriggerInteraction.Ignore),
            "Blocked 1.60 m route at "+foot.ToString("F2"));
        count++;
    }
    static void Capture(Camera cam,string name,Vector3 point,Vector3 target)
    {
        cam.transform.position=point;cam.transform.LookAt(target);
        var surface=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,2);
        var prev=RenderTexture.active;
        var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
        try{
            cam.targetTexture=surface;cam.Render();RenderTexture.active=surface;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();
            File.WriteAllBytes("QA/venue-"+name+".jpg",pixels.EncodeToJPG(89));
        } finally{cam.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(surface);Object.DestroyImmediate(pixels);}
    }
}

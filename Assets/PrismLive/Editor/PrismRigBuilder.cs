using System;
using System.IO;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRSL;

public static class PrismRigBuilder
{
    private const string Prefabs = "Packages/com.acchosen.vr-stage-lighting/Runtime/Prefabs/";
    private const string Audio = "AudioLink/VRSL-AudioLink-";
    private const string MetalAsset = "Assets/PrismLive/Art/Fixture hardware.mat";

    public static PrismRig Build(Transform parent)
    {
        Transform root = Child(parent, "PRISM • Lighting rig", Vector3.zero);
        PrismRig rig = root.gameObject.AddUdonSharpComponent<PrismRig>();
        rig.mainColors = new[]
        {
            new Color(1.50f,.55f,.12f), new Color(1.65f,.09f,.35f),
            new Color(.20f,.52f,1.65f), new Color(.54f,.18f,1.55f),
            new Color(.04f,1.13f,.98f), new Color(1.30f,1.30f,1.30f)
        };
        rig.accentColors = new[]
        {
            new Color(1.55f,1.04f,.53f), new Color(1.35f,.58f,.24f),
            new Color(.50f,1.11f,1.52f), new Color(.99f,.30f,.85f),
            new Color(.14f,.44f,1.35f), new Color(.91f,1.10f,1.30f)
        };
        rig.moverTargets = new Transform[8];
        rig.nativeOrigins=new Vector3[8];
        rig.moverRenderers = new MeshRenderer[40];
        rig.laserPivots = new Transform[2];
        rig.laserRenderers = new MeshRenderer[2];
        rig.fanSheets = new MeshRenderer[2];
        rig.laserLaunch = new MeshRenderer[2];
        rig.laserContact = new MeshRenderer[2];
        rig.laserGuide = new MeshRenderer[2];
        rig.laserMeshDepth = new float[2];
        rig.laserMeshRadius = new float[2];
        rig.stageKeys = new Light[2];
        Material hardware = HardwareMaterial();
        float[] xs = { -5.4f, -1.9f, 1.9f, 5.4f, -5.4f, -2f, 2f, 5.4f };
        for (int i = 0; i < xs.Length; i++)
        {
            bool rear = i < 4;
            Vector3 mounting = new Vector3(xs[i], 5.9f, rear ? 6.35f : .65f);
            rig.nativeOrigins[i]=mounting;
            bool wash = i == 4 || i == 7;
            GameObject go = Spawn(root, Audio + (wash ? "Mover-Washlight" : "Mover-Spotlight") + ".prefab");
            go.name = (rear ? "Upstage" : "Downstage") + " " + (wash ? "wash " : "spot ") + (i % 4 + 1);
            go.transform.localPosition = mounting;
            go.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
            go.transform.localScale = Vector3.one * .82f;
            PrismAtelierFixtures.DressNative(go.transform,wash);

            VRStageLighting_AudioLink_Static lamp = go.GetComponent<VRStageLighting_AudioLink_Static>();
            if (lamp == null || lamp.objRenderers.Length != 5 || lamp.targetToFollow == null)
                throw new InvalidOperationException("Incomplete VRSL mover " + go.name);
            float brightness = i == 1 || i == 2 ? .60f * .82f : wash ? .60f * .55f : 0f;
            lamp.EnableAudioLink = false;
            lamp.LightColorTint = rear ? rig.mainColors[0] : rig.accentColors[0];
            lamp.GlobalIntensity = brightness;
            lamp.ConeWidth = Mathf.Lerp(.45f, 4.75f, .3f);
            // The vendor component maps authored length to abs(10-length).
            // Mesh reach and the longitudinal shader fade are independent.
            lamp.ConeLength = 9.77f;
            lamp.MaxConeLength = wash ? 3.1f : 3.85f;
            lamp.ProjectionSpin = false;
            lamp.SelectGOBO = 1;
            lamp.FinalIntensityComponentMode = true;
            lamp.FinalIntensityVolumetric = 1f;
            lamp.FinalIntensityProjection = .63f;
            lamp.FinalIntensityFixture = 1f;
            float lane = (i % 4 - 1.5f) / 1.5f;
            lamp.targetToFollow.position = root.TransformPoint(new Vector3(lane * 1.15f, rear ? .92f : 1.55f, rear ? 2.25f : 3.9f));
            rig.moverTargets[i] = lamp.targetToFollow;
            for (int j = 0; j < 5; j++)
            {
                MeshRenderer pass = lamp.objRenderers[j];
                rig.moverRenderers[5 * i + j] = pass;
                if (j >= 3)
                {
                    pass.enabled = brightness > 0f;
                    pass.allowOcclusionWhenDynamic = false;
                    pass.sharedMaterial = OpticalMaterial(pass.sharedMaterial,j==3,wash);
                    if (j==3) ExpandBounds(pass,wash);
                }
                SaveOverride(pass);
            }
            SaveOverride(lamp.targetToFollow);
            SaveOverride(lamp);
            SaveOverride(go.transform);
            Join(root, mounting, 6.2f, hardware);
        }

        var portMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/PrismLive/Art/Scanner optics.mat");
        if(!portMaterial)
        {
            portMaterial=new Material(Shader.Find("PrismLive/Scanner optical contact"));
            portMaterial.SetFloat("_Level",.09f);
            portMaterial.SetColor("_Emission",new Color(.12f,.20f,.23f));
            AssetDatabase.CreateAsset(portMaterial,"Assets/PrismLive/Art/Scanner optics.mat");
        }
        ArenaLaserMounts.FitRoom(root,hardware,portMaterial,0,true);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Transform pivot = Child(root, "Laser fan " + (i + 1), ArenaLaserMounts.Emitter(side));
            rig.laserPivots[i] = pivot;
            GameObject item = Spawn(pivot, Audio + "BasicLaser.prefab");
            item.transform.localPosition = Vector3.zero;
            // The original mesh extends on Y, while the pan/tilt pivot aims
            // its +Z axis. Read the FBX axis sign from its undeformed bounds.
            Bounds bounds=item.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 axis = bounds.center.y < 0 ? Vector3.down : Vector3.up;
            rig.laserMeshDepth[i]=Mathf.Max(Mathf.Abs(bounds.min.y),Mathf.Abs(bounds.max.y));
            rig.laserMeshRadius[i]=bounds.extents.x;
            item.transform.localRotation = Quaternion.FromToRotation(axis, Vector3.forward);
            item.transform.localScale = new Vector3(.41f,.75f,.56f);
            VRStageLighting_AudioLink_Laser fan = item.GetComponent<VRStageLighting_AudioLink_Laser>();
            fan.EnableAudioLink = false;
            fan.ConeXRotation = 0f;
            fan.ConeYRotation = 0f;
            fan.ConeZRotation = 0f;
            fan.GlobalIntensity = 0f;
            fan.ConeFlatness = 1.94f;
            fan.ConeLength = .65f;
            fan.LaserScroll = 0f;
            MeshRenderer pass = fan.objRenderers[0];
            pass.enabled = false;
            pass.allowOcclusionWhenDynamic = false;
            rig.laserRenderers[i] = pass;
            rig.fanSheets[i] = FanSurface(pivot);
            pivot.localRotation = Quaternion.LookRotation(new Vector3(-side*1.9f,6.23f,7.358f)-pivot.localPosition)
                * Quaternion.Euler(0,0,side*15f);
            ArenaLaserMounts.FitEmitter(pivot,hardware,portMaterial,0,out rig.laserLaunch[i],out rig.laserContact[i],out rig.laserGuide[i],root);
            SaveOverride(pass);
            SaveOverride(fan);
            SaveOverride(item.transform);
        }

        GameObject disco = Spawn(root, Audio + "DiscoBall.prefab");
        disco.transform.localPosition = new Vector3(0f, 5.15f, 3.5f);
        disco.transform.localScale = Vector3.one * 32f;
        VRStageLighting_AudioLink_Static bulb = disco.GetComponent<VRStageLighting_AudioLink_Static>();
        bulb.EnableAudioLink = false;
        bulb.GlobalIntensity = 0f;
        rig.discoPivot = disco.transform;
        rig.discoProjection = bulb.objRenderers[0];
        rig.discoProjection.sharedMaterial = OpticalMaterial(rig.discoProjection.sharedMaterial,false,false);
        MeshRenderer mirrorFacets=disco.transform.Find("MirrorBallMesh").GetComponent<MeshRenderer>();
        mirrorFacets.sharedMaterial=MirrorSurface();
        SaveOverride(mirrorFacets);
        rig.discoProjection.enabled = false;
        rig.discoProjection.allowOcclusionWhenDynamic = false;
        SaveOverride(rig.discoProjection);
        SaveOverride(bulb);
        SaveOverride(disco.transform);
        Join(root, disco.transform.localPosition + Vector3.up * .28f, 6.2f, hardware);

        for (int i = 0; i < 2; i++)
        {
            Transform lamp = Child(root, i == 0 ? "Performer key" : "Performer fill",
                new Vector3(i == 0 ? -3.2f : 3.2f, 5.85f, .65f));
            lamp.LookAt(root.TransformPoint(new Vector3(0f, 1.45f, 3.35f)));
            Light light = lamp.gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 12f;
            light.spotAngle = Mathf.Lerp(35f, 64f, .3f);
            light.color = Color.Lerp(i == 0 ? rig.mainColors[0] : rig.accentColors[0], Color.white, .83f);
            light.intensity = Mathf.Sqrt(.60f) * (i == 0 ? 4.5f : 3.0f);
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            rig.stageKeys[i] = light;
        }
        Spawn(root, "Directional Light (For Depth).prefab");
        EditorUtility.SetDirty(rig);
        return rig;
    }

    private static MeshRenderer FanSurface(Transform pivot)
    {
        const string folder = "Assets/PrismLive/Art/";
        const int bands = 36, spans = 8, layers = 3;
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder+"Laser membrane mesh.asset");
        if (!mesh)
        {
            int stride = bands+1, layerSize = stride*(spans+1);
            var verts = new Vector3[layerSize*layers];
            var uv = new Vector2[verts.Length];
            var layersUV = new Vector2[verts.Length];
            var tris = new int[layers*spans*bands*6];
            int tri = 0;
            for(int layer=0;layer<layers;layer++)
            for(int z=0;z<=spans;z++)
            for(int x=0;x<=bands;x++)
            {
                int k=layer*layerSize+z*stride+x;
                float u=x/(float)bands, v=z/(float)spans;
                float depth=.055f+v*22f;
                verts[k]=new Vector3((u*2-1)*depth,0,depth);
                uv[k]=new Vector2(u,v);
                layersUV[k]=new Vector2(layer-1,0);
                if(x==bands || z==spans) continue;
                tris[tri++]=k; tris[tri++]=k+stride; tris[tri++]=k+1;
                tris[tri++]=k+1; tris[tri++]=k+stride; tris[tri++]=k+stride+1;
            }
            mesh=new Mesh {name="Three laser membranes",vertices=verts,uv=uv,uv2=layersUV,triangles=tris};
            mesh.bounds=new Bounds(new Vector3(0,0,11f),new Vector3(52f,28f,24f));
            AssetDatabase.CreateAsset(mesh,folder+"Laser membrane mesh.asset");
        }
        var material=AssetDatabase.LoadAssetAtPath<Material>(folder+"Laser membrane.mat");
        if (!material)
        {
            material=new Material(Shader.Find("PrismLive/Laser fan membrane"));
            AssetDatabase.CreateAsset(material,folder+"Laser membrane.mat");
        }
        Transform membrane=Child(pivot,"Laser membranes",Vector3.zero);
        membrane.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=membrane.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        renderer.allowOcclusionWhenDynamic=false;
        renderer.enabled=false;
        return renderer;
    }

    private static GameObject Spawn(Transform parent, string suffix)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + suffix);
        if (asset == null) throw new InvalidOperationException("Missing VRSL prefab " + suffix);
        return (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
    }

    private static Transform Child(Transform parent, string name, Vector3 pos)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        child.localPosition = pos;
        return child;
    }

    private static void SaveOverride(UnityEngine.Object item)
    {
        PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        EditorUtility.SetDirty(item);
    }

    private static void Join(Transform parent, Vector3 mounting, float top, Material metal)
    {
        float height = top - mounting.y;
        Box(parent, "Suspension", mounting + Vector3.up * (height / 2f), new Vector3(.052f,height,.052f), metal);
    }

    private static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material metal)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = pos;
        box.transform.localScale = size;
        UnityEngine.Object.DestroyImmediate(box.GetComponent<BoxCollider>());
        MeshRenderer renderer = box.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = metal;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Material OpticalMaterial(Material source,bool volume,bool wash)
    {
        string path="Assets/PrismLive/Art/"+source.name+" Prism.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat) { mat=new Material(source); AssetDatabase.CreateAsset(mat,path); }
        if(volume)
        {
            // Contract with VRSL-StandardMover-VolumetricFrag.cginc: the
            // gradient and empirical intensity ceiling attenuate mid-throw.
            mat.SetFloat("_FixtureMaxIntensity",wash?1.52f:1.9f);
            mat.SetFloat("_GradientMod",1.2f);
            mat.SetFloat("_FadeStrength",2.8f);
            mat.SetFloat("_InnerFadeStrength",3.1f);
            mat.SetFloat("_InnerIntensityCurve",5.8f);
            mat.SetFloat("_DistFade",.08f);
            mat.SetFloat("_BlindingStrength",0f);
            mat.SetFloat("_UniversalIntensity",1f);
            mat.SetFloat("_LensMaxBrightness",1.15f);
        }
        else
        {
            // Native VRSL transparent projection mode, as configured by its
            // inspector. Dithered opaque mode dotted skin and white cloth.
            mat.SetOverrideTag("RenderType","Transparent");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetInt("_RenderMode",1);
            mat.SetInt("_BlendDst",1);
            mat.SetInt("_ZWrite",0);
            mat.SetInt("_AlphaToCoverage",0);
            mat.renderQueue=3001;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void ExpandBounds(MeshRenderer pass,bool wash)
    {
        string path="Assets/PrismLive/Art/"+(wash?"Wash":"Spot")+" volume bounds.asset";
        MeshFilter filter=pass.GetComponent<MeshFilter>();
        Mesh mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh)
        {
            mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
            AssetDatabase.CreateAsset(mesh,path);
        }
        // VRSL stretches vertices in the shader; stock FBX bounds only cover
        // the undeformed cone and can drop a still-visible beam near the FOV edge.
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*70f);
        filter.sharedMesh=mesh;
        EditorUtility.SetDirty(mesh);
        SaveOverride(filter);
    }

    private static Material MirrorSurface()
    {
        const string dir="Assets/PrismLive/Art/";
        const string image=dir+"Mirror tiles.png";
        const string asset=dir+"Cut silver mirrors.mat";
        const int w=512,h=256,rows=21;
        var pixels=new Color32[w*h];
        for(int y=0;y<h;y++)
        {
            float rowCoord=(y+.5f)*rows/h;
            int row=(int)rowCoord;
            float latitude=((row+.5f)/rows-.5f)*Mathf.PI;
            int cells=Mathf.Max(6,Mathf.RoundToInt(45f*Mathf.Cos(latitude)));
            for(int x=0;x<w;x++)
            {
                float colCoord=(x+.5f)*cells/w + (row%2)*.5f;
                int col=(int)colCoord;
                float longitude=(col+.5f-(row%2)*.5f)/cells*Mathf.PI*2f;
                // Each glass tile reflects a different part of the room. A
                // small emissive map keeps facets distinct in unbaked venues.
                float v=Mathf.PerlinNoise(col*1.39f+.73f,row*2.23f+.26f);
                float strip=Mathf.Pow(Mathf.Max(0f,Mathf.Cos(4f*longitude+.8f*Mathf.Sin(latitude*3f))),6f);
                float sky=.07f+.12f*(Mathf.Sin(latitude)+1f)+.33f*strip;
                float silver=Mathf.Clamp01(sky+.50f*v*v*v);
                float seam=Mathf.Min(Mathf.Min(Mathf.Repeat(colCoord,1f),1f-Mathf.Repeat(colCoord,1f)),
                    Mathf.Min(Mathf.Repeat(rowCoord,1f),1f-Mathf.Repeat(rowCoord,1f)));
                silver*=Mathf.Lerp(.33f,1f,Mathf.Clamp01(seam/.09f));
                pixels[y*w+x]=new Color(silver*.95f,silver,silver*1.04f,1f);
            }
        }
        var map=new Texture2D(w,h,TextureFormat.RGB24,false);
        map.SetPixels32(pixels); map.Apply();
        File.WriteAllBytes(Path.Combine(Application.dataPath,"PrismLive/Art/Mirror tiles.png"),map.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(map);
        AssetDatabase.ImportAsset(image,ImportAssetOptions.ForceSynchronousImport);
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(image);
        var mat=AssetDatabase.LoadAssetAtPath<Material>(asset);
        if(!mat){mat=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(mat,asset);}
        mat.mainTexture=tex; mat.color=Color.white;
        mat.SetFloat("_Metallic",.80f);mat.SetFloat("_Glossiness",.82f);
        mat.SetTexture("_EmissionMap",tex);mat.SetColor("_EmissionColor",Color.white*.48f);
        mat.EnableKeyword("_EMISSION");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material HardwareMaterial()
    {
        Material metal = AssetDatabase.LoadAssetAtPath<Material>(MetalAsset);
        if (metal != null) return metal;
        metal = new Material(Shader.Find("Standard")) { color = new Color(.12f,.13f,.15f) };
        metal.SetFloat("_Metallic", .58f);
        metal.SetFloat("_Glossiness", .32f);
        metal.enableInstancing = true;
        AssetDatabase.CreateAsset(metal, MetalAsset);
        return metal;
    }
}

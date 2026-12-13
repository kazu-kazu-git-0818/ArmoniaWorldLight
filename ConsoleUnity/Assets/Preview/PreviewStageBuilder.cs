using UnityEngine;
using UnityEngine.Rendering;

public partial class LiveStagePreview
{
    static T World<T>(string name) where T:Object => Resources.Load<T>(ResourcesRoot+"World/"+name);

    Transform Child(Transform parent,string label,Vector3 position)
    {
        var obj=new GameObject(label);
        obj.layer=Layer;
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=position;
        return obj.transform;
    }

    Material CreateMaterial(Shader shader,Color color)
    {
        var m=new Material(shader);
        if(m.HasProperty("_Color"))m.color=color;
        transientMaterials.Add(m);
        return m;
    }

    MeshRenderer MeshPart(Transform parent,string name,Mesh mesh,Material material)
    {
        var part=Child(parent,name,Vector3.zero);
        part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=part.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;
        r.receiveShadows=false;
        return r;
    }

    Renderer Shape(string name,PrimitiveType type,Vector3 pos,Vector3 scale,Material mat,Transform parent=null)
    {
        var obj=GameObject.CreatePrimitive(type);
        obj.name=name;
        obj.layer=Layer;
        obj.transform.SetParent(parent?parent:stage,false);
        obj.transform.localPosition=pos;
        obj.transform.localScale=scale;
        var c=obj.GetComponent<Collider>();if(c){c.enabled=false;Destroy(c);}
        var r=obj.GetComponent<Renderer>();
        r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
        return r;
    }

    void Box(string name,Vector3 pos,Vector3 size,Material mat)
    {
        Shape(name,PrimitiveType.Cube,pos,size,mat);
    }

    void BuildRoom()
    {
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.041f,.047f,.069f);
        RenderSettings.reflectionIntensity=.16f;
        var deck=new Material(World<Material>("Deck")); transientMaterials.Add(deck);
        deck.color=new Color(.16f,.15f,.18f);
        var displayShader=Resources.Load<Shader>(ResourcesRoot+"Display");
        accentLamp=CreateMaterial(displayShader,Color.white);
        Box("Audience floor",new Vector3(0,-.14f,-1),new Vector3(25,.28f,26),deck);
        Box("Main deck",new Vector3(0,.4f,4.65f),new Vector3(16,.8f,8.3f),deck);
        defaultArt=World<Texture2D>("PrismKeyArt");
        screen=CreateMaterial(displayShader,Color.white);
        screen.mainTexture=cleanFeed?cleanFeed:defaultArt;
        videoWall=Shape("Live video wall",PrimitiveType.Quad,Vector3.zero,Vector3.one,screen).transform;
        var house=Child(stage,"House key",new Vector3(-2,7,-4));
        house.localRotation=Quaternion.Euler(48,-24,0);
        var houseLight=house.gameObject.AddComponent<Light>();
        houseLight.type=LightType.Directional;houseLight.color=new Color(.72f,.78f,.90f);
        houseLight.intensity=.23f;houseLight.cullingMask=1<<Layer;houseLight.shadows=LightShadows.None;

        Material fogMaterial=CreateMaterial(World<Shader>("StageFog"),Color.white);
        fogMaterial.SetTexture("_Flow",World<Texture2D>("Fog flow"));
        haze=(MeshRenderer)Shape("Stage haze volume",PrimitiveType.Cube,new Vector3(0,2.72f,4.50f),
            new Vector3(15.25f,3.84f,8.1f),fogMaterial);
    }

    GameObject Fixture(string name,Transform parent)
    {
        var go=Instantiate(Resources.Load<GameObject>(ResourcesRoot+name),parent,false);
        foreach(Transform child in go.GetComponentsInChildren<Transform>(true))child.gameObject.layer=Layer;
        return go;
    }

    void BuildFixtures()
    {
        float[] x={-5.4f,-1.9f,1.9f,5.4f,-5.4f,-2,2,5.4f};
        for(int i=0;i<8;i++)
        {
            bool wash=i==4||i==7;
            var light=Fixture(wash?"Mover-Washlight":"Mover-Spotlight",stage);
            PrismFixtureModels.DressPreview(light.transform,wash);
            nativeFixtures[i]=light.transform;
            light.transform.localPosition=new Vector3(x[i],5.9f,i<4?6.35f:.65f);
            nativeOrigins[i]=light.transform.localPosition;
            light.transform.localRotation=Quaternion.Euler(180,0,0);
            light.transform.localScale=Vector3.one*.82f;
            moverTargets[i]=light.transform.Find("PanTiltTarget");
            moverPasses[i]=light.GetComponentsInChildren<Renderer>();
            foreach(var pass in moverPasses[i])
            {
                if(pass.name.Contains("Volumetric")||pass.name.Contains("Projection"))pass.enabled=false;
                if(pass.name.Contains("LampFixture-Head"))fixtureHeads[i]=pass.transform;
                pass.allowOcclusionWhenDynamic=false;
            }
        }
        BuildSpotlights();
        var laserHardware=World<Material>("Rigging");
        var laserOptical=CreateMaterial(World<Shader>("ScannerOptics"),Color.white);
        laserOptical.SetFloat("_Level",.09f);
        laserOptical.SetColor("_Emission",new Color(.12f,.20f,.23f));
        ArenaLaserMounts.FitRoom(stage,laserHardware,laserOptical,Layer,false);
        for(int i=0;i<2;i++)
        {
            float side=i==0?-1f:1f;
            var p=Child(stage,"Fixed laser "+(i+1),ArenaLaserMounts.Emitter(side));
            p.localRotation=Quaternion.LookRotation(new Vector3(-side*1.9f,6.23f,7.358f)-p.localPosition)*Quaternion.Euler(0,0,side*15f);
            var core=Fixture("BasicLaser",p);
            core.transform.localPosition=Vector3.zero;
            Bounds bounds=core.GetComponent<MeshFilter>().sharedMesh.bounds;
            laserMeshDepth[i]=Mathf.Max(Mathf.Abs(bounds.min.y),Mathf.Abs(bounds.max.y));
            laserMeshRadius[i]=bounds.extents.x;
            core.transform.localRotation=Quaternion.FromToRotation(bounds.center.y<0
                ?Vector3.down:Vector3.up,Vector3.forward);
            laserPivots[i]=p;
            laserRenderers[i]=core.GetComponent<MeshRenderer>();
            laserRenderers[i].allowOcclusionWhenDynamic=false;
            fanSheets[i]=MeshPart(p,"Laser membrane",World<Mesh>("Laser membrane mesh"),World<Material>("Laser membrane"));
            ArenaLaserMounts.FitEmitter(p,laserHardware,laserOptical,Layer,out laserLaunch[i],out laserContact[i],out laserGuide[i],stage);
            // The internal mirrors steer the fan. Bolt the metal enclosure and window to the truss.
            var chassis=Child(stage,"Fixed scanner chassis "+i,p.localPosition);
            chassis.localRotation=p.localRotation;
            p.Find("Scanner body").SetParent(chassis,true);
            p.Find("Aperture barrel").SetParent(chassis,true);
            laserLaunch[i].transform.SetParent(chassis,true);
            laserHousings[i]=chassis;
            var key=Child(stage,"Performer key",new Vector3(i==0?-3.2f:3.2f,5.85f,.65f)).gameObject.AddComponent<Light>();
            key.type=LightType.Spot;key.range=12;key.shadows=LightShadows.None;key.cullingMask=1<<Layer;
            key.renderMode=LightRenderMode.ForcePixel;keys[i]=key;
        }
        var ball=Fixture("DiscoBall",stage);
        ballPivot=ball.transform;ballPivot.localPosition=new Vector3(0,5.15f,3.5f);ballPivot.localScale=Vector3.one*32;
        ball.GetComponent<MeshRenderer>().enabled=false;
        var mirrorFinish=CreateMaterial(Resources.Load<Shader>("ArmoniaMirrorFloor"),Color.white);
        ballProjector=(MeshRenderer)Shape("Mirror effects on deck",PrimitiveType.Quad,Vector3.zero,Vector3.one,mirrorFinish);
        ballPivot.Find("MirrorBallMesh").GetComponent<MeshRenderer>().sharedMaterial=World<Material>("Cut silver mirrors");
    }
}

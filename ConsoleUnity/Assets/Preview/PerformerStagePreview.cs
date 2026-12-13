using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class PerformerStagePreview : MonoBehaviour
{
    readonly Transform[] cast=new Transform[5], rays=new Transform[5], pools=new Transform[5];
    readonly Light[] lamps=new Light[5],avatarLamps=new Light[5];
    float avatarLevel=1f;
    readonly MeshRenderer[] airPasses=new MeshRenderer[5], poolPasses=new MeshRenderer[5];
    readonly bool[] landed=new bool[5];
    readonly float[] gains=new float[5];
    readonly Vector3[] targets=new Vector3[5];
    readonly List<Object> resources=new List<Object>();
    MaterialPropertyBlock paint;
    static readonly float[] FixtureX={-3.65f,.88f,-1.15f,3.1f,5.35f};
    readonly Transform[] bodies=new Transform[5];
    Transform space;
    int venue;
    int stageLayer,count,solo,lastCount;
    float master;
    bool blackout;
    Material graphite,skin,hair,cloth,trousers,metal,accent;

    public void Init(Transform stage,int layer)
    {
        if(space)return;
        paint=new MaterialPropertyBlock();
        space=stage;stageLayer=layer;
        var shaft=ArenaBankGeometry.Rays();var disc=PrismSpecialMesh.Pool();
        resources.Add(shaft);resources.Add(disc);
        var shader=Resources.Load<Shader>("PLView/PerformerSpecial");
        var air=new Material(Resources.Load<Shader>("ArenaShaft"));var floor=new Material(shader);floor.SetFloat("_Pool",1);
        resources.Add(air);resources.Add(floor);
        graphite=Resources.Load<Material>("PLView/World/Graphite");
        skin=Fabric(new Color(.83f,.60f,.49f),.31f);hair=Fabric(new Color(.110f,.085f,.104f),.26f);
        cloth=Fabric(new Color(.86f,.87f,.91f),.32f);trousers=Fabric(new Color(.16f,.165f,.21f),.24f);
        metal=Fabric(new Color(.30f,.31f,.37f),.50f);accent=Fabric(new Color(.31f,.43f,.49f),.37f);
        Cube(space,"FOH batten",new Vector3(.25f,6.03f,-1.66f),new Vector3(12.1f,.09f,.10f),graphite);
        for(int side=-1;side<=1;side+=2)
            Cube(space,"Batten tie",new Vector3(side*5.50f,6.09f,-.49f),new Vector3(.075f,.13f,2.42f),graphite);
        for(int i=0;i<5;i++)
        {
            var lamp=Child(space,"Special "+(i+1),new Vector3(FixtureX[i],5.72f,-1.66f));
            lamps[i]=lamp.gameObject.AddComponent<Light>();
            Light l=lamps[i];l.type=LightType.Spot;l.spotAngle=26f;l.innerSpotAngle=17.2f;l.range=16.5f;
            l.color=i%2==0?new Color(1,.87f,.74f):new Color(1,.92f,.81f);
            l.renderMode=LightRenderMode.ForcePixel;l.shadows=LightShadows.None;l.cullingMask=1<<layer;l.enabled=false;
            avatarLamps[i]=LiveStagePreview.AvatarReceiver(l,"Avatar special "+(i+1));
            var body=Primitive(space,"Fixed FOH lantern "+i,PrimitiveType.Cube,lamp.localPosition,new Vector3(.24f,.24f,.35f),graphite);
            body.localRotation=Quaternion.LookRotation(new Vector3(-FixtureX[i]*.28f,-4,5));
            bodies[i]=body;
            Cube(space,"Hook",new Vector3(FixtureX[i],5.88f,-1.66f),new Vector3(.064f,.28f,.08f),graphite);
            rays[i]=Child(space,"Special shaft",Vector3.zero);
            pools[i]=Child(space,"Floor pool",Vector3.zero);
            airPasses[i]=Draw(rays[i],shaft,air);poolPasses[i]=Draw(pools[i],disc,floor);
            airPasses[i].enabled=false;poolPasses[i].enabled=false;
            cast[i]=BuildCast(i);
            foreach(var part in cast[i].GetComponentsInChildren<Transform>())part.gameObject.layer=LiveStagePreview.AvatarLayer;
            cast[i].gameObject.SetActive(false);
        }
    }

    readonly int[] conductor=new int[32];
    float conductorBeat;
    public void Apply(byte[] packet)
    {
        if(!space || packet==null || packet.Length<28)return;
        ArmoniaPreviewPatch.ReadConductor(packet,conductor);conductorBeat=packet[7]*256+packet[8]+packet[9]/256f;
        int flags=packet[4]>=2?packet[27]:0;
        int formation=(flags>>1)&3;
        int next=(flags&128)==0?0:formation==3?5:formation+1;
        int selected=(flags>>3)&7;
        blackout=(packet[27]&1)!=0;
        master=Mathf.Clamp01(packet[13]*.01f)*ArmoniaPreviewPatch.At(packet,5)*.01f;
        float newAvatar=ArmoniaPreviewPatch.At(packet,21)*.01f;
        if(!Mathf.Approximately(avatarLevel,newAvatar))
            for(int i=0;i<5;i++)LiveStagePreview.MatchAvatar(avatarLamps[i],lamps[i],newAvatar);
        avatarLevel=newAvatar;
        if(count!=next)
        {
            count=next;
            float pitch=(count==5?2.3f:count==3?2.65f:3.6f)*(venue==0?1.12f:venue==1?1.20f:.80f);
            for(int i=0;i<5;i++)
            {
                bool active=i<count;
                cast[i].gameObject.SetActive(active);
                if(active)cast[i].localPosition=new Vector3((i-(count-1)*.5f)*pitch,PrismVenueMounts.DeckHeight[venue]+.004f,LiveStagePreview.MarkDepth[venue]);
            }
        }
        solo=selected;
        if(blackout || count==0 || master==0)
            for(int i=0;i<5;i++)SetGain(i,0);
    }

    internal void FitVenue(int index)
    {
        venue=index;count=-1;lastCount=0;
        float width=PrismVenueMounts.Width[index],height=PrismVenueMounts.DeckHeight[index]+PrismVenueMounts.Front[index].y;
        float frontZ=PrismVenueMounts.Front[index].z-2.05f;
        var bar=space.Find("FOH batten");
        LiveStagePreview.PlaceBox(bar,new Vector3(0,height,frontZ),new Vector3(width*.73f,.1f,.12f));
        foreach(Transform child in space)if(child.name=="Batten tie" || child.name=="Hook")child.gameObject.SetActive(false);
        for(int i=0;i<5;i++)
        {
            Vector3 mounting=new Vector3(FixtureX[i]*width/16f,height-.26f,frontZ);
            lamps[i].transform.localPosition=bodies[i].localPosition=mounting;
            var mark=new Vector3(FixtureX[i],PrismVenueMounts.DeckHeight[index]+1.23f,LiveStagePreview.MarkDepth[index]);
            bodies[i].localRotation=Quaternion.LookRotation(mark-mounting);
        }
    }

    void LateUpdate()
    {
        if(!space || count==0 || blackout || master==0)return;
        float damp=1-Mathf.Exp(-Time.deltaTime*10);
        for(int i=0;i<5;i++)
        {
            bool inCast=i<count;
            bool selected=inCast && (solo==0||i+1==solo);
            float gain=Mathf.MoveTowards(gains[i],selected?master:0,Time.deltaTime*3.8f);
            if(gain>.001f)
            {
                if(inCast)
                {
                    Vector3 next=cast[i].localPosition+Vector3.up*1.236f;
                    targets[i]=gains[i]<=.001f || i>=lastCount?next:Vector3.Lerp(targets[i],next,damp);
                }
                Transform lamp=lamps[i].transform;
                Vector3 origin=lamp.localPosition,axis=(ConductorOptics.LaserAim(conductor,origin,targets[i])-origin).normalized;
                float floorDistance=(PrismVenueMounts.DeckHeight[venue]+.019f-origin.y)/Mathf.Min(-.001f,axis.y);
                landed[i]=axis.y<-.025f && floorDistance>.2f && floorDistance<=lamps[i].range;
                float length=landed[i]?floorDistance:lamps[i].range;
                lamps[i].spotAngle=Mathf.Clamp(26f*ConductorOptics.Width(conductor,5),8f,75f);
                float radius=length*Mathf.Tan(.5f*lamps[i].spotAngle*Mathf.Deg2Rad);
                Quaternion orientation=Quaternion.LookRotation(axis);
                lamp.localRotation=orientation;rays[i].localPosition=origin;rays[i].localRotation=orientation;
                rays[i].localScale=new Vector3(radius,radius,length);
                pools[i].localPosition=origin+axis*length;
                pools[i].localRotation=Quaternion.AngleAxis(Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg,Vector3.up);
                pools[i].localScale=new Vector3(radius*2,1,radius*2/Mathf.Max(.32f,-axis.y));
            }
            SetGain(i,gain);
        }
        lastCount=count;
    }

    void SetGain(int i,float gain)
    {
        
        gains[i]=gain;gain*=ConductorOptics.Gate(conductor,5,Time.realtimeSinceStartupAsDouble);bool on=gain>.001f;
        lamps[i].enabled=airPasses[i].enabled=on;poolPasses[i].enabled=on && landed[i];
        lamps[i].intensity=1.95f*gain;
        LiveStagePreview.MatchAvatar(avatarLamps[i],lamps[i],avatarLevel);
        if(!on)return;
        ConductorOptics.Surface(paint,conductor,5,conductorBeat);
        lamps[i].color=ConductorOptics.Tint(conductor,i%2==0?new Color(1f,.87f,.74f):new Color(1f,.92f,.81f),i,5,conductorBeat);
        avatarLamps[i].color=lamps[i].color;paint.SetColor("_Emission",lamps[i].color);paint.SetFloat("_Level",gain);
        poolPasses[i].SetPropertyBlock(paint);
        paint.SetColor("_Ink",lamps[i].color);
        paint.SetFloat("_SoftEdge",.22f);paint.SetFloat("_Bloom",.30f);
        paint.SetFloat("_Level",gain*.65f);airPasses[i].SetPropertyBlock(paint);
    }

    Transform Child(Transform root,string label,Vector3 pos)
    {
        var node=new GameObject(label);node.layer=stageLayer;
        node.transform.SetParent(root,false);node.transform.localPosition=pos;return node.transform;
    }

    MeshRenderer Draw(Transform root,Mesh mesh,Material material)
    {
        root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=root.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.allowOcclusionWhenDynamic=false;
        return r;
    }

    Material Fabric(Color color,float smoothness)
    {
        var m=new Material(Resources.Load<Material>("PLView/World/Deck"));
        m.color=color;m.SetColor("_EmissionColor",Color.black);m.SetFloat("_Glossiness",smoothness);
        m.SetFloat("_Metallic",0);resources.Add(m);return m;
    }

    Transform Primitive(Transform parent,string name,PrimitiveType kind,Vector3 pos,Vector3 size,Material mat)
    {
        var obj=GameObject.CreatePrimitive(kind);
        obj.layer=stageLayer;obj.name=name;obj.transform.SetParent(parent,false);
        obj.transform.localPosition=pos;obj.transform.localScale=size;
        var c=obj.GetComponent<Collider>();c.enabled=false;Destroy(c);
        var r=obj.GetComponent<Renderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
        return obj.transform;
    }

    void Cube(Transform parent,string name,Vector3 pos,Vector3 scale,Material mat)
    {
        Primitive(parent,name,PrimitiveType.Cube,pos,scale,mat);
    }

    void OnDestroy()
    {
        foreach(var asset in resources)if(asset)Destroy(asset);
    }
}

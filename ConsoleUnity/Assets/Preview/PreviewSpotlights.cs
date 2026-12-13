using UnityEngine;

public partial class LiveStagePreview
{
    readonly MeshRenderer[] shafts=new MeshRenderer[8], pools=new MeshRenderer[8];
    readonly Transform[] fixtureHeads=new Transform[8];
    Mesh ribbon;

    void BuildSpotlights()
    {
        ribbon=ArenaBankGeometry.Rays();
        var shaftMaterial=CreateMaterial(Resources.Load<Shader>("ArenaShaft"),Color.white);
        var goboMaterial=CreateMaterial(Resources.Load<Shader>("ArmoniaProjection"),Color.white);
        for(int i=0;i<8;i++)
        {
            Transform head=fixtureHeads[i];
            shafts[i]=MeshPart(stage,"Air beam",ribbon,shaftMaterial);
            shafts[i].transform.position=head.position;
            pools[i]=(MeshRenderer)Shape("Floor pool",PrimitiveType.Quad,Vector3.zero,Vector3.one,goboMaterial);
        }
    }

    void SpotLook(int i,Color gel,float dim)
    {
        bool lit=dim>.001f;
        shafts[i].enabled=pools[i].enabled=lit;
        bool wash=i==4 || i==7;
        var shaft=shafts[i];
        shaft.GetPropertyBlock(block);
        block.SetColor("_Ink",gel);
        block.SetFloat("_Level",dim*(.78f+.11f*fog));
        block.SetFloat("_SoftEdge",wash?1f:0f);
        block.SetFloat("_Bloom",finalBloom?finalBloom.amount:.45f);
        block.SetVector("_Gobo",ArmoniaMix.Projection(mix));
        ConductorOptics.Surface(block,conductor,wash?1:0,(float)mixBeat);
        shaft.SetPropertyBlock(block);
        var pool=pools[i];
        pool.GetPropertyBlock(block);
        block.SetColor("_Ink",gel);
        block.SetFloat("_Level",dim*(wash?.19f:.62f));
        block.SetFloat("_SoftEdge",wash?1f:0f);
        block.SetVector("_Gobo",ArmoniaMix.Projection(mix));
        pool.SetPropertyBlock(block);
    }

    void AimSpot(int i,Vector3 at)
    {
        if(!shafts[i].enabled)return;
        var shaft=shafts[i].transform;
        Vector3 origin=nativeOrigins[i];
        Vector3 direction=(at-origin).normalized;
        bool roof=direction.y>.012f;
        float plane=roof ? roofLow.y-.025f : deckHigh.y+.019f;
        Vector3 low=roof ? roofLow : deckLow,high=roof ? roofHigh : deckHigh;
        float hitDistance=Mathf.Abs(direction.y)>.012f ? (plane-origin.y)/direction.y : -1f;
        Vector3 hit=origin+direction*hitDistance;
        bool landed=hitDistance>.20f && hit.x>low.x && hit.x<high.x && hit.z>low.z && hit.z<high.z;
        bool houseFloor=false;
        if(!landed && direction.y<-.012f) {
            float house=(.024f-origin.y)/direction.y;
            Vector3 apron=origin+direction*house;
            if(house>.20f && apron.z<deckLow.z && apron.z>roofLow.z && Mathf.Abs(apron.x)<Mathf.Max(Mathf.Abs(roofLow.x),Mathf.Abs(roofHigh.x))) {
                hitDistance=house;hit=apron;landed=true;houseFloor=true;low=roofLow;high=roofHigh;high.z=deckLow.z;
            }
        }
        float extent=landed ? hitDistance : Mathf.Clamp(Vector3.Distance(at,origin),2f,45f);
        bool soft=i==4 || i==7;
        float angle=soft?Mathf.Lerp(32f,52f,spread):Mathf.Lerp(18f,34f,spread);
        float slope=Mathf.Tan(angle*.5f*Mathf.Deg2Rad)*ConductorOptics.Width(conductor,soft?1:0);
        Vector3 start=origin+direction*.17f;
        if(soft)slope*=Mathf.Max(.065f,1f+ensemble.trim[EnsembleOptics.Ordinal(0,i)].z);
        float field=.092f+Mathf.Max(.05f,extent-.17f)*slope;
        shaft.localPosition=start;
        shaft.localRotation=Quaternion.LookRotation(direction);
        shaft.localScale=new Vector3(field,field,Mathf.Max(.05f,extent-.17f));
        var pool=pools[i];
        pool.enabled=landed;
        if(pool.enabled){
                pool.transform.localPosition=hit;
                float yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                pool.transform.localRotation=Quaternion.Euler(0,yaw,0)*Quaternion.Euler(roof ? -90f : 90f,0,0);
                pool.transform.localScale=new Vector3(2f*field,2f*field/Mathf.Max(.25f,Mathf.Abs(direction.y)),1);
                // Clip spill at the real deck edge independently of the iris diameter.
                pool.GetPropertyBlock(block);
                block.SetVector("_HouseSource",houseFloor ? new Vector4(origin.x,Mathf.Abs(origin.y-hit.y),origin.z,1f) : Vector4.zero);
                block.SetVector("_FloorLimits",new Vector4(low.x,low.z,high.x,high.z));
                block.SetVector("_FloorAim",new Vector4(hit.x,hit.z,direction.x,direction.z));
                block.SetVector("_Footprint",new Vector4(field,field/Mathf.Max(.25f,Mathf.Abs(direction.y)),1,roof?-1:1));
                pool.SetPropertyBlock(block);
        }
    }
}

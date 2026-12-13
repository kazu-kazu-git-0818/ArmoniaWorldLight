using UnityEngine;

public partial class LiveStagePreview
{
    int venue, fittedVenue=-1;
    Transform videoWall;
    readonly Transform[] nativeFixtures=new Transform[8];
    internal static readonly float[] WingX={8.10f,9.4f,4.10f},WingY={3.16f,2.35f,1.72f};
    internal static readonly float[] WingZ={8.95f,5.92f,5.16f},WingWidth={2.5f,2.9f,1.3f};
    internal static readonly float[] MarkDepth={3.15f,2.25f,2.0f};

    public void SetVenue(int index)
    {
        index=Mathf.Clamp(index,0,2);
        if(!started || fittedVenue==index)return;
        venue=fittedVenue=index;
        float height=PrismVenueMounts.DeckHeight[index],w=PrismVenueMounts.Width[index],d=PrismVenueMounts.Depth[index];
        Vector3 lip=Vector3.up*height;
        InstallConcertPreview(index,lip);
        FitRearTruss(index,lip);
        Vector3 scale=new Vector3(w/16f,PrismVenueMounts.Front[index].y/5.6f,d/8.3f);
        Vector3 effectsOffset=lip-Vector3.Scale(new Vector3(0,.8f,.5f),scale);
        PlaceBox(stage.Find("Main deck"),new Vector3(0,height*.5f,d*.5f),new Vector3(w,height,d));
        float roof=height+new[]{11.65f,7.05f,4.95f}[index];
        float houseBack=new[]{-99f,-21f,-13f}[index], houseWidth=new[]{60f,38.4f,15.3f}[index];
        videoWall.localPosition=lip+new Vector3(0,new[]{3.42f,2.60f,1.93f}[index],new[]{9.35f,6.15f,5.65f}[index]-.015f);
        videoWall.localScale=new Vector3(new[]{10.24f,10.08f,5.76f}[index],new[]{5.76f,3.94f,3.24f}[index],1);
        haze.transform.localPosition=lip+new Vector3(0,1.76f,d*.5f);
        haze.transform.localScale=new Vector3(w*.958f,3.5f,d*.97f);
        var floor=stage.Find("Audience floor");
        PlaceBox(floor,new Vector3(0,-.14f,(houseBack+d+2.5f)*.5f),new Vector3(houseWidth,.28f,d+2.5f-houseBack));
        floor.GetComponent<Renderer>().sharedMaterial=HouseSurface(index==2?"Oiled oak":"Concrete");
        deckMin.localPosition=new Vector3(-w*.5f,0,0);
        deckMax.localPosition=new Vector3(w*.5f,height,d);
        float ceilWidth=index==0?14.8f:houseWidth;
        float ceilDepth=index==0?8.8f:d+2.5f-houseBack;
        float ceilZ=index==0?-4.1f:(houseBack+d+2.5f)*.5f;
        ceilingMin.localPosition=new Vector3(-ceilWidth*.5f,roof,ceilZ-ceilDepth*.5f);
        ceilingMax.localPosition=new Vector3(ceilWidth*.5f,roof+.16f,ceilZ+ceilDepth*.5f);
        var cover=stage.Find("Arena optical banks/House ceiling underside");
        cover.localPosition=new Vector3(0,roof,ceilZ);
        cover.localScale=new Vector3(ceilWidth,ceilDepth,1);
        for(int i=0;i<8;i++)
        {
            nativeOrigins[i]=lip+PrismVenueMounts.Native(index,i);
            nativeFixtures[i].localPosition=nativeOrigins[i];
        }
        for(int i=0;i<2;i++)
        {
            var opticalOrigin=lip+PrismVenueMounts.Scanner(index,i);
            laserPivots[i].localPosition=laserHousings[i].localPosition=opticalOrigin;
            float hand=i==0?-1f:1f;
            laserHousings[i].localRotation=Quaternion.LookRotation(new Vector3(-hand*w*.115f,height+.018f,d*.68f)-opticalOrigin);
            keys[i].transform.localPosition=lip+new Vector3((i==0?-.24f:.24f)*w,PrismVenueMounts.Front[index].y-.35f,PrismVenueMounts.Front[index].z);
        }
        ballProjector.transform.localPosition=new Vector3(0,height+.028f,d*.5f);
        ballProjector.transform.localRotation=Quaternion.Euler(90,0,0);
        ballProjector.transform.localScale=new Vector3(w,d,1);
        ballPivot.localPosition=lip+new Vector3(0,PrismVenueMounts.Rear[index].y-1.0f,d*.50f);
        var oldReceiver=stage.Find("Laser receiver architecture");
        if(oldReceiver)oldReceiver.gameObject.SetActive(false);
        arenaBanks.FitVenue(index);
        stageEffects.FitVenue(scale,effectsOffset);
        performerSpots.FitVenue(index);
        measured=poseReady=false;
        SetView(viewIndex);
        if(previousFrame){ApplyLook();AnimateStage(true);}
    }

    internal static void PlaceBox(Transform t,Vector3 position,Vector3 size)
    {
        t.localPosition=position;t.localScale=size;
    }
}

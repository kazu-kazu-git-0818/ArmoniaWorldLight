using UnityEngine;

// Coordinates in metres from the centre of the stage lip at deck height, +Z upstage.
public static class PrismVenueMounts
{
    public static readonly float[] Width={22f,26f,11f}, Depth={11f,7f,6.2f}, DeckHeight={.8f,.8f,.6f};
    public static readonly float[] Span={9.4f,11.5f,4.65f};
    public static readonly Vector3[] Front={new Vector3(0,7,.65f),new Vector3(0,5.4f,.45f),new Vector3(0,4.2f,.4f)};
    public static readonly Vector3[] Rear={new Vector3(0,7.35f,8.5f),new Vector3(0,5.2f,5.6f),new Vector3(0,3.9f,5.1f)};
    public static readonly Vector3[] Side={new Vector3(9.45f,3.35f,6.15f),new Vector3(11.6f,2.60f,4.20f),new Vector3(4.70f,1.92f,3.50f)};
    static readonly float[,] NativeSpread={{-.78f,-.29f,.29f,.78f},{-.90f,-.42f,.42f,.90f},{-.72f,-.20f,.20f,.72f}};
    static readonly float[,] AuxSpread={{.11f,.48f,.90f},{.19f,.54f,.97f},{.16f,.43f,.88f}};
    static readonly float[,] FloorDepth={{1.45f,4.35f,7.25f},{.83f,2.97f,5.10f},{.88f,2.66f,4.46f}};
    static readonly float[] FloorX={7.95f,10.10f,4.10f};
    public static Vector3 Native(int venue,int i)
    {
        var centre=i<4?Rear[venue]:Front[venue];
        return centre+new Vector3(Span[venue]*NativeSpread[venue,i%4],-.35f,0);
    }
    public static Vector3 Auxiliary(int venue,int i)
    {
        int bank=i/6,slot=i%6,pair=slot<3?2-slot:slot-3;
        float sign=slot<3?-1:1;
        if(bank<2) return (bank==0?Rear[venue]:Front[venue])+new Vector3(sign*Span[venue]*AuxSpread[venue,pair],-.46f,0);
        if(bank==2) return new Vector3(sign*FloorX[venue],venue==2?.51f:.55f,FloorDepth[venue,pair]);
        var side=Side[venue];
        return new Vector3(sign*(side.x-.27f),side.y*(.39f+pair*.54f),side.z-.18f);
    }
    public static Vector3 Scanner(int venue,int i)
    {
        var side=Side[venue];
        return new Vector3((i==0?-1:1)*(side.x-.27f),side.y*1.65f,side.z-.28f);
    }
}

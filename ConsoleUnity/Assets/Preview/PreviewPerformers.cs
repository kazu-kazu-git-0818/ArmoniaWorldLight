using UnityEngine;

public sealed partial class PerformerStagePreview
{
    // Neutral wardrobe makes skin, bright fabric and dark trousers visible
    // separately under the front specials. These figures exist in Studio.
    Transform BuildCast(int index)
    {
        var person=Child(space,"Rehearsal performer "+(index+1),Vector3.zero);
        float hand=index%2==0?1:-1;
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 hip=new Vector3(side*.089f,.82f,0);
            Vector3 knee=new Vector3(side*.103f,.44f,side*.018f);
            Vector3 ankle=new Vector3(side*.111f,.091f,side*.026f+.02f);
            Limb(person,"Trouser thigh",hip,knee,.15f,trousers);
            Limb(person,"Trouser leg",knee+Vector3.up*.033f,ankle,.125f,trousers);
            Primitive(person,"Boot",PrimitiveType.Sphere,ankle+new Vector3(0,-.040f,-.060f),
                new Vector3(.133f,.109f,.248f),hair);
        }
        Profile(person,"Tailored jacket",Vector3.zero,cloth,new[]{
            new Vector3(.697f,.062f,.063f),new Vector3(.735f,.189f,.108f),new Vector3(.862f,.188f,.115f),
            new Vector3(.975f,.148f,.105f),new Vector3(1.105f,.166f,.109f),new Vector3(1.228f,.197f,.120f),
            new Vector3(1.272f,.201f,.110f),new Vector3(1.312f,.101f,.077f),new Vector3(1.319f,.061f,.06f)});
        Profile(person,"Neck",Vector3.zero,skin,new[]{new Vector3(1.295f,.060f,.056f),new Vector3(1.386f,.058f,.057f)});
        Profile(person,"Face",new Vector3(0,0,-.005f),skin,new[]{new Vector3(1.362f,.045f,.047f),
            new Vector3(1.399f,.074f,.077f),new Vector3(1.461f,.093f,.092f),new Vector3(1.535f,.102f,.097f),
            new Vector3(1.589f,.097f,.090f),new Vector3(1.622f,.069f,.065f),new Vector3(1.635f,.008f,.009f)});
        Profile(person,"Hair",new Vector3(0,0,.012f),hair,new[]{new Vector3(1.555f,.095f,.092f),
            new Vector3(1.590f,.104f,.101f),new Vector3(1.624f,.081f,.078f),new Vector3(1.649f,.022f,.026f),
            new Vector3(1.65f,.004f,.005f)});
        Primitive(person,"Nose",PrimitiveType.Sphere,new Vector3(0,1.475f,-.097f),new Vector3(.026f,.041f,.031f),skin);
        for(int side=-1;side<=1;side+=2)
        {
            bool mic=side==hand;
            Vector3 shoulder=new Vector3(side*.176f,1.247f,.010f);
            Vector3 elbow=mic?new Vector3(side*.264f,1.051f,-.054f):new Vector3(side*.232f,1.016f,.042f);
            Vector3 wrist=mic?new Vector3(side*.097f,1.292f,-.162f):new Vector3(side*.225f,.808f,-.019f);
            Limb(person,"Upper sleeve",shoulder,elbow,.109f,cloth);
            Limb(person,"Cuff",elbow,wrist,.089f,cloth);
            Primitive(person,"Hand",PrimitiveType.Sphere,wrist,new Vector3(.068f,.088f,.062f),skin);
            Limb(person,"Lapel",new Vector3(side*.087f,1.301f,-.075f),
                new Vector3(side*.018f,1.166f,-.115f),.014f,accent);
            if(mic)
            {
                Vector3 top=new Vector3(side*.046f,1.398f,-.140f);
                Limb(person,"Handheld microphone",wrist-Vector3.up*.041f,top,.025f,metal);
                Primitive(person,"Microphone grille",PrimitiveType.Sphere,top,new Vector3(.041f,.052f,.044f),hair);
            }
        }
        return person;
    }

    void Limb(Transform parent,string name,Vector3 a,Vector3 b,float diameter,Material material)
    {
        Vector3 delta=b-a;
        Transform t=Primitive(parent,name,PrimitiveType.Capsule,(a+b)*.5f,
            new Vector3(diameter,(delta.magnitude+.039f)*.5f,diameter),material);
        t.localRotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
    }

    void Profile(Transform parent,string name,Vector3 origin,Material material,Vector3[] rings)
    {
        const int sides=18;
        var vertices=new Vector3[rings.Length*sides];
        var indices=new int[(rings.Length-1)*sides*6];
        int index=0;
        for(int k=0;k<rings.Length;k++)
        {
            Vector3 section=rings[k];
            for(int i=0;i<sides;i++)
            {
                float a=2*Mathf.PI*i/sides;
                int v=k*sides+i;
                vertices[v]=new Vector3(section.y*Mathf.Cos(a),section.x,section.z*Mathf.Sin(a));
                if(k==rings.Length-1)continue;
                int next=k*sides+(i+1)%sides;
                indices[index++]=v;indices[index++]=v+sides;indices[index++]=next+sides;
                indices[index++]=v;indices[index++]=next+sides;indices[index++]=next;
            }
        }
        var mesh=new Mesh {name=name,vertices=vertices,triangles=indices};
        mesh.RecalculateNormals();mesh.RecalculateBounds();resources.Add(mesh);
        Draw(Child(parent,name,origin),mesh,material);
    }
}

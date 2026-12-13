using System;
using UnityEngine;

public static class PrismFixtureModels
{
    // All housings share these meshes, including the live desktop preview.
    static readonly Mesh[,] native = new Mesh[2,3];
    static readonly Mesh[] banks = new Mesh[4];
    static Material control;
    public static Material NativeMaterial()
    {
        if(control)return control;
        control=new Material(Shader.Find("PrismLive/Arena lamp")) {name="Fixture VRSL enamels",enableInstancing=true};
        control.SetFloat("_Native",1);return control;
    }

    public static Mesh Native(bool wash,PrismFixtureShell.Joint part)
    {
        int w=wash?1:0;
        if(native[w,(int)part])return native[w,(int)part];
        var p=new PrismFixtureShell.Parts();
        if(part==PrismFixtureShell.Joint.Head)PrismFixtureShell.AddHead(p,wash,true);
        else if(part==PrismFixtureShell.Joint.Yoke)PrismFixtureShell.AddYoke(p,true);
        else PrismFixtureShell.AddBase(p,true);
        // VRSL base and leg nodes are inverted with the truss; head stays in its constrained +Z space.
        if(part!=PrismFixtureShell.Joint.Head)
            for(int i=0;i<p.points.Count;i++)
            {
                Vector3 v=p.points[i],n=p.normals[i];p.points[i]=new Vector3(-v.x,-v.y,v.z);p.normals[i]=new Vector3(-n.x,-n.y,n.z);
            }
        for(int j=0;j<p.points.Count;j++)p.points[j]*=.80f;
        var name=(wash?"Wash seven ":"Profile zoom ")+part;
        native[w,(int)part]=p.Bake(name);return native[w,(int)part];
    }
    public static Mesh Bank(int bank)
    {
        if(banks[bank])return banks[bank];
        var p=PrismFixtureShell.Create(bank==1||bank==3,true);
        for(int j=0;j<p.joints.Count;j++)p.joints[j]=new Vector2(p.joints[j].x,bank==2?-1:1);
        for(int j=0;j<p.points.Count;j++)p.points[j]*=.80f;
        banks[bank]=p.Bake("Fixture bank "+(bank+1));
        // Chassis vertices articulate independently of the constrained optical barrel.
        banks[bank].bounds=new Bounds(Vector3.zero,Vector3.one*1.10f);
        return banks[bank];
    }
    public static bool PartOf(string name,out PrismFixtureShell.Joint part)
    {
        part=PrismFixtureShell.Joint.Head;
        if(!name.Contains("LampFixture-"))return false;
        if(name.EndsWith("-Head",StringComparison.Ordinal))return true;
        if(name.EndsWith("-Legs",StringComparison.Ordinal)){part=PrismFixtureShell.Joint.Yoke;return true;}
        if(name.EndsWith("-Base",StringComparison.Ordinal)){part=PrismFixtureShell.Joint.Base;return true;}
        return false;
    }
    public static void DressPreview(Transform root,bool wash)
    {
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!PartOf(filter.name,out var part))continue;
            filter.sharedMesh=Native(wash,part);
            filter.GetComponent<MeshRenderer>().sharedMaterial=NativeMaterial();
        }
    }
}
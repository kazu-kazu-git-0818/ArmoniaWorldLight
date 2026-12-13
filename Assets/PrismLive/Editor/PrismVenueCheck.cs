using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

public static class PrismVenueCheck
{
    const float Radius = .20f;
    const float Height = 1.60f;
    static readonly Vector3[] Footprint = { Vector3.zero, Vector3.forward * .12f, Vector3.back * .12f, Vector3.left * .12f, Vector3.right * .12f };

    public static void Run(Camera cam, string qaFolder)
    {
        var report = new StringBuilder();
        var failures = new List<string>();
        Directory.CreateDirectory(qaFolder);
        Physics.SyncTransforms();
        report.AppendLine("Prism Live / ClientSim Play scene • room and stage QA");
        report.AppendLine("Eye ray starts 1.60 m above the preceding floor. Five vertical rays sample a 0.24 m footprint. Clearance uses a 0.40 m wide, 1.60 m tall capsule with 0.18 m toe allowance on steps. Sample spacing <= 0.08 m.");
        foreach (int side in new[] { -1, 1 })
        {
            Vector3[] path = {
                new Vector3(0,0,-9), new Vector3(side*2.65f,0,-9), new Vector3(side*6.45f,0,-3.1f),
                new Vector3(side*6.45f,0,-1.45f), new Vector3(side*6.45f,0,1.26f),
                new Vector3(side*5.5f,0,2.25f), new Vector3(.6f*side,0,3.2f)
            };
            Route(path, side < 0 ? "Stage left / outbound" : "Stage right / outbound", report, failures);
            Array.Reverse(path);
            Route(path, side < 0 ? "Stage left / return" : "Stage right / return", report, failures);
        }
        var screen = GameObject.Find("Prism • centre screen");
        if (screen == null)
        {
            failures.Add("Lit scene screen is missing.");
        }
        else
        {
            Vector3 centre = screen.transform.position;
            Probe(report, failures, new Vector3(0,1.60f,-5), centre, "Rear wall", true);
            Probe(report, failures, new Vector3(0,3.57f,10), centre, "Rear wall", false);
            Probe(report, failures, new Vector3(14,3.57f,4), centre, "Side wall", false);
            Probe(report, failures, new Vector3(0,10,5), centre, "Ceiling", false);
        }
        var mark = new GameObject("Temporary 1.60 m performer");
        var mats = new List<Material>();
        Vector3 pos = cam.transform.position;
        Quaternion rotation = cam.transform.rotation;
        float fov = cam.fieldOfView, aspect = cam.aspect;
        var target = cam.targetTexture;
        var previous = RenderTexture.active;
        var depth = cam.depthTextureMode;
        try
        {
            BuildProxy(mark.transform, mats);
            cam.depthTextureMode |= DepthTextureMode.Depth;
            Vector3 markPos = mark.transform.position;
            Photo(cam,qaFolder,"performer-white",new Vector3(.42f,1.62f,-1.65f),
                markPos + Vector3.up*.91f,32f,markPos+Vector3.up*1.12f,report);
            Photo(cam,qaFolder,"performer-eye-to-foh",new Vector3(-.48f,.8f+1.48f,3.35f),
                new Vector3(.1f,1.28f,-7.5f),62f,Vector3.zero,report);
            Photo(cam,qaFolder,"stage-side",new Vector3(7.17f,2.33f,6.3f),
                new Vector3(-1.2f,2.65f,2.65f),65f,Vector3.zero,report);
        }
        finally
        {
            cam.transform.SetPositionAndRotation(pos, rotation);
            cam.targetTexture = target;
            cam.fieldOfView = fov;
            cam.aspect = aspect;
            cam.depthTextureMode = depth;
            RenderTexture.active = previous;
            Object.DestroyImmediate(mark);
            foreach (var material in mats) Object.DestroyImmediate(material);
        }
        foreach (string issue in failures) report.AppendLine("FAIL " + issue);
        report.AppendLine("The performer model is a temporary 1.60 m white-costume proxy on an actual stage mark. Luminance values are 8-bit rendered sRGB, not photometric measurements. The desktop capsule and camera probes do not measure VR tracking, player-controller stair locomotion, avatar shaders, multiplayer or headset performance.");
        File.WriteAllText(Path.Combine(qaFolder,"venue-check.txt"), report.ToString());
        if (failures.Count != 0) throw new InvalidOperationException(string.Join(" | ", failures));
    }

    static void Route(Vector3[] points, string name, StringBuilder report, List<string> failures)
    {
        int samples = 0, unsupported = 0, blocked = 0;
        float y = points[0].z > 2 ? .80f : 0f, maxRise = 0f;
        string firstIssue = "";
        var floors = new HashSet<string>();
        for (int segment=1; segment<points.Length; segment++)
        {
            Vector3 a=points[segment-1], b=points[segment];
            int steps=Mathf.CeilToInt(Vector3.Distance(a,b)/.08f);
            for(int j=segment==1?0:1; j<=steps; j++)
            {
                Vector3 p=Vector3.Lerp(a,b,j/(float)steps);
                float support = float.MinValue;
                samples++;
                foreach(var foot in Footprint)
                {
                    RaycastHit hit;
                    if(Physics.Raycast(p+foot+Vector3.up*(y+Height),Vector3.down,out hit,3f,1<<11,QueryTriggerInteraction.Ignore) && hit.normal.y>.85f)
                    {
                        support=Mathf.Max(support,hit.point.y);
                        floors.Add(hit.collider.name);
                    }
                }
                if(support==float.MinValue) {unsupported++; if(firstIssue=="") firstIssue="no floor at "+p; continue;}
                maxRise=Mathf.Max(maxRise,Mathf.Abs(support-y));
                y=support;
                Vector3 footPoint=p+Vector3.up*y;
                var obstructions=Physics.OverlapCapsule(footPoint+Vector3.up*(Radius+.18f),
                    footPoint+Vector3.up*(Height-Radius),Radius,~0,QueryTriggerInteraction.Ignore);
                foreach(var collider in obstructions)
                {
                    // ClientSim's local player stands at FOH and is not room geometry.
                    if(collider is CharacterController || collider.gameObject.layer==9 || collider.gameObject.layer==10 ||
                        collider.GetComponentInParent<Rigidbody>() != null) continue;
                    blocked++;
                    if(firstIssue=="") firstIssue=collider.name+" at "+p;
                    break;
                }
            }
        }
        bool ok=unsupported==0 && blocked==0 && maxRise<.22f && floors.Contains("Stage access 4") && floors.Contains("Stage deck");
        string line=name+" • "+samples+" samples, missing floor "+unsupported+", capsule contacts "+blocked+
            ", maximum vertical change "+maxRise.ToString("F3",CultureInfo.InvariantCulture)+" m. "+firstIssue;
        report.AppendLine((ok?"PASS ":"FAIL ")+line);
        if(!ok) failures.Add(line);
    }

    static void Probe(StringBuilder log,List<string> failures,Vector3 eye,Vector3 screen,string expected,bool wallBehindScreen)
    {
        Vector3 delta=screen-eye;
        RaycastHit hit;
        bool found=Physics.Raycast(eye,delta.normalized,out hit,35f,1<<11,QueryTriggerInteraction.Ignore);
        bool ok=found && hit.collider.name==expected && (hit.distance>delta.magnitude)==wallBehindScreen;
        string line="Ray "+eye+" to screen centre: screen at "+delta.magnitude.ToString("F2")+" m, first room collider "+
            (found ? hit.collider.name+" at "+hit.distance.ToString("F2")+" m" : "none")+".";
        log.AppendLine((ok?"PASS ":"FAIL ")+line);
        if(!ok) failures.Add(line);
    }

    internal static void BuildProxy(Transform mark,List<Material> mats)
    {
        mark.position=new Vector3(.38f,.80f,3.46f);
        Material shirt=new Material(Shader.Find("Standard")){color=new Color(.8f,.8f,.8f)};
        Material face=new Material(Shader.Find("Standard")){color=new Color(.62f,.43f,.32f)};
        Material pants=new Material(Shader.Find("Standard")){color=new Color(.18f,.2f,.23f)};
        mats.Add(shirt); mats.Add(face); mats.Add(pants);
        foreach(var m in mats) m.SetFloat("_Glossiness",.15f);
        Ellipsoid(mark,"Head",new Vector3(0,1.49f,0),new Vector3(.174f,.22f,.19f),face);
        Ellipsoid(mark,"Torso",new Vector3(0,1.09f,0),new Vector3(.40f,.65f,.23f),shirt);
        for(int s=-1;s<=1;s+=2)
        {
            var arm=Ellipsoid(mark,"Sleeve",new Vector3(s*.242f,1.12f,0),new Vector3(.125f,.41f,.135f),shirt);
            arm.localRotation=Quaternion.Euler(0,0,s*10);
            Ellipsoid(mark,"Forearm",new Vector3(s*.27f,.84f,-.013f),new Vector3(.088f,.25f,.10f),face);
            Ellipsoid(mark,"Trouser leg",new Vector3(s*.105f,.41f,0),new Vector3(.16f,.81f,.17f),pants);
            Ellipsoid(mark,"Shoe",new Vector3(s*.105f,.054f,-.04f),new Vector3(.155f,.108f,.23f),pants);
        }
    }

    static Transform Ellipsoid(Transform parent,string name,Vector3 pos,Vector3 scale,Material material)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        obj.name=name;
        Object.DestroyImmediate(obj.GetComponent<Collider>());
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=pos;
        obj.transform.localScale=scale;
        obj.GetComponent<MeshRenderer>().sharedMaterial=material;
        return obj.transform;
    }

    static void Photo(Camera cam,string folder,string name,Vector3 eye,Vector3 aim,float fov,Vector3 patch,StringBuilder report)
    {
        const int w=1280,h=720;
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
        var pic=new Texture2D(w,h,TextureFormat.RGB24,false);
        var oldRt=RenderTexture.active;
        var oldTarget=cam.targetTexture;
        try
        {
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
            cam.aspect=w/(float)h;
            cam.fieldOfView=fov;
            cam.targetTexture=rt;
            cam.Render();
            RenderTexture.active=rt;
            pic.ReadPixels(new Rect(0,0,w,h),0,0);
            pic.Apply(false);
            File.WriteAllBytes(Path.Combine(folder,name+".png"),pic.EncodeToPNG());
            report.AppendLine("Image "+name+" • eye "+eye+" aim "+aim+", vertical FOV "+fov+", "+w+"x"+h+".");
            if(patch!=Vector3.zero)
            {
                Vector3 pixel=cam.WorldToScreenPoint(patch);
                Color[] colors=pic.GetPixels((int)pixel.x-4,(int)pixel.y-4,9,9);
                float[] luma=colors.Select(c=>(.2126f*c.r+.7152f*c.g+.0722f*c.b)*255f).OrderBy(x=>x).ToArray();
                int clip=colors.Count(c=>Mathf.Max(c.r,c.g,c.b)>=.995f);
                report.AppendLine("White shirt centre 9x9 rendered patch: median luma "+luma[40].ToString("F1")+"/255; pixels with a clipped channel "+clip+"/81.");
            }
        }
        finally
        {
            cam.targetTexture=oldTarget; RenderTexture.active=oldRt;
            RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(pic);
        }
    }
}

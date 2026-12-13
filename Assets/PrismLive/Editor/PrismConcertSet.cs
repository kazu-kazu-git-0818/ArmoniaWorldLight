using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Builds reusable scenery in stage-lip metres. The video surface and the wing focus
// marks stay in place. All moving parts are upstage, away from walking routes.
public static class PrismConcertSet
{
    const string Root = "Assets/PrismLive/VenueKits";
    const string Path = Root + "/Concert sets";
    static readonly string[] Names = { "Orbit", "Chevron", "Marquee" };
    static readonly string[] Looks = { "Park", "Intro", "Verse", "Chorus" };
    static readonly Color Frame = new Color(0,0,0,1);
    static readonly Color Brass = new Color(0,0,1,1);

    static Color Lens(float brightness, float secondGel)
    {
        return new Color(brightness,secondGel,0,1);
    }

    // A single opaque mesh per moving assembly. Vertex colours distinguish the
    // diffuser, its housing, and the bronze retaining clips without extra draws.
    sealed class Hardware
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color> codes = new List<Color>();
        readonly List<int> indices = new List<int>();
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color code)
        {
            int head=vertices.Count;
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            for(int i=0;i<4;i++){normals.Add(n);codes.Add(code);}
            indices.Add(head);indices.Add(head+1);indices.Add(head+2);
            indices.Add(head);indices.Add(head+2);indices.Add(head+3);
        }
        // Extruded rectangular bar in the XY plane with its front facing the audience (-Z).
        public void Strip(Vector2 a,Vector2 b,float width,float depth,float z,Color code)
        {
            Vector2 line=b-a;
            if(line.sqrMagnitude<.000001f)return;
            Vector2 side=new Vector2(-line.y,line.x).normalized*width*.5f;
            Vector3 offset=Vector3.forward*depth;
            Vector3 p=(Vector3)(a-side)+Vector3.forward*z,q=(Vector3)(a+side)+Vector3.forward*z;
            Vector3 r=(Vector3)(b+side)+Vector3.forward*z,s=(Vector3)(b-side)+Vector3.forward*z;
            Face(p,q,r,s,code);Face(s+offset,r+offset,q+offset,p+offset,code);
            Face(q,q+offset,r+offset,r,code);Face(p,s,s+offset,p+offset,code);
            Face(q,p,p+offset,q+offset,code);Face(r,r+offset,s+offset,s,code);
        }
        public void Light(Vector2 a,Vector2 b,float width,float hue,float z=0)
        {
            Strip(a,b,width*1.9f,width*1.5f,z,Frame);
            Strip(Vector2.Lerp(a,b,.022f),Vector2.Lerp(a,b,.978f),width,width*.25f,z-.014f,Lens(1,hue));
        }
        public GameObject Save(Transform parent,string file,Material finish)
        {
            var obj=new GameObject(file);
            obj.transform.SetParent(parent,false);
            var path=Path+"/"+file+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh=!mesh;
            if(fresh)mesh=new Mesh();
            mesh.name=file;
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(codes);mesh.SetTriangles(indices,0);
            mesh.RecalculateBounds();
            if(fresh)AssetDatabase.CreateAsset(mesh,path);else EditorUtility.SetDirty(mesh);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=finish;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return obj;
        }
    }

    static Vector2 Circle(float a,float radius)
    {
        a*=Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;
    }
    static void OrbitWheel(Hardware h,int tier)
    {
        float r=tier==0?2.18f:1.72f;
        int count=tier==0?12:8;
        for(int k=0;k<count;k++)
        {
            float baseAngle=k*360f/count;
            float length=(360f/count)*(tier==0 ? .83f : .69f);
            for(int j=0;j<5;j++)
            {
                Vector2 a=Circle(baseAngle+j*length/5,r),b=Circle(baseAngle+(j+1)*length/5,r);
                h.Light(a,b,tier==0?.080f:.055f,k%3==0?.92f:.1f);
            }
            Vector2 axis=Circle(baseAngle,r);
            h.Strip(axis*.93f,axis*1.027f,.038f,.09f,-.019f,Brass);
        }
    }
    static void Chevron(Hardware h,int side,int tier)
    {
        float scale=1f-.075f*tier;
        Vector2 a=new Vector2(-side*1.06f,1.45f)*scale;
        Vector2 mid=new Vector2(side*.42f,.11f)*scale;
        Vector2 b=new Vector2(-side*1.06f,-1.45f)*scale;
        for(int i=0;i<4;i++)
        {
            float start=i/4f,end=(i+.96f)/4f;
            h.Light(Vector2.Lerp(a,mid,start),Vector2.Lerp(a,mid,end),.095f,tier*.41f);
            h.Light(Vector2.Lerp(mid,b,start),Vector2.Lerp(mid,b,end),.095f,tier*.41f);
        }
        h.Strip(mid+Vector2.left*.09f,mid+Vector2.right*.09f,.18f,.12f,.07f,Brass);
    }
    static void FanBlade(Hardware h,int side,int tier)
    {
        float angle=90f+side*(tier-2)*10f;
        Vector2 axis=Circle(angle,1),normal=new Vector2(-axis.y,axis.x);
        float height=2.29f+.12f*(2-Mathf.Abs(tier-2));
        h.Strip(axis*.04f,axis*height,.098f,.083f,0,Frame);
        for(int k=0;k<5;k++)
            h.Light(axis*(.18f+height*k*.15f),axis*(height*(k+1)*.15f+.15f),.040f,tier*.23f,-.033f);
        h.Strip(axis*(height-.29f),axis*height,.073f,.06f,-.020f,Brass);
        h.Light(axis*height+normal*.025f,axis*(height+.09f)+normal*.025f,.062f,.85f,-.045f);
    }

    public static void Build(int venue,Transform trim)
    {
        if(!AssetDatabase.IsValidFolder(Path))AssetDatabase.CreateFolder(Root,"Concert sets");
        string materialPath=Path+"/Touring diffusers.mat";
        var finish=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        var shader=Shader.Find("Prism Live/Scenic diffusers");
        if(!shader)throw new InvalidDataException("Missing scenic diffuser shader");
        if(!finish){finish=new Material(shader);AssetDatabase.CreateAsset(finish,materialPath);}
        var root=new GameObject("Concert set").transform;root.SetParent(trim,false);
        string title=Names[venue];
        var motors=new List<Transform>();
        var baseFrame=new Hardware();
        for(int s=-1;s<=1;s+=2)
        {
            float centre=s*(venue==0?7.25f:venue==1?7.10f:3.77f);
            int count=venue==0?2:venue==1?3:5;
            for(int i=0;i<count;i++)
            {
                var assembly=new Hardware();
                Vector3 pivot;
                if(venue==0)
                {
                    OrbitWheel(assembly,i);
                    pivot=new Vector3(centre,3.38f,8.66f-i*.14f);
                }
                else if(venue==1)
                {
                    Chevron(assembly,s,i);
                    pivot=new Vector3(centre+s*i*1.52f,2.65f,5.58f-i*.07f);
                }
                else
                {
                    FanBlade(assembly,s,i);
                    pivot=new Vector3(centre+s*(i-2)*.075f,.32f,4.98f-i*.055f);
                }
                string tag=title+(s<0?" L":" R")+(i+1);
                var fixture=assembly.Save(root,tag,finish);
                fixture.transform.localPosition=pivot;
                motors.Add(fixture.transform);
            }
            if(venue==0)
            {
                baseFrame.Strip(new Vector2(centre-.40f,.18f),new Vector2(centre+.40f,.18f),.19f,.25f,8.81f,Brass);
                baseFrame.Strip(new Vector2(centre,.19f),new Vector2(centre,3.39f),.16f,.23f,8.88f,Frame);
                // A fixed segmented crown joins the two rings above the screen.
                for(int i=0;i<15;i++)
                {
                    float start=i/15f,end=(i+.91f)/15f;
                    Vector2 a=new Vector2(s*(.13f+start*6.7f),7.15f-Mathf.Pow(start,2)*1.76f);
                    Vector2 b=new Vector2(s*(.13f+end*6.7f),7.15f-Mathf.Pow(end,2)*1.76f);
                    baseFrame.Light(a,b,.047f,.68f,9.78f);
                }
            }
            else if(venue==1)
            {
                baseFrame.Strip(new Vector2(s*6.33f,2.65f),new Vector2(s*11.1f,2.65f),.11f,.19f,5.83f,Frame);
            }
            else
            {
                baseFrame.Strip(new Vector2(centre-.38f,.20f),new Vector2(centre+.38f,.20f),.27f,.36f,4.73f,Brass);
            }
        }
        baseFrame.Save(root,title+" stage frame",finish);
        var animator=trim.gameObject.AddComponent<Animator>();
        animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.applyRootMotion=false;
        animator.runtimeAnimatorController=CreateController(venue,motors);
    }

    static AnimatorController CreateController(int venue,List<Transform> motors)
    {
        string name=Names[venue], controllerPath=Path+"/"+name+".controller";
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        BlendTree blend;
        if(!controller)
        {
            controller=AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Phrase",AnimatorControllerParameterType.Float);
            controller.AddParameter("Energy",AnimatorControllerParameterType.Float);
            var state=controller.layers[0].stateMachine.AddState("Concert phrase");
            blend=new BlendTree();AssetDatabase.AddObjectToAsset(blend,controller);state.motion=blend;
            blend.name="Intensity of movement";blend.blendType=BlendTreeType.Simple1D;blend.blendParameter="Energy";blend.useAutomaticThresholds=false;
            state.timeParameter="Phrase";state.timeParameterActive=true;state.writeDefaultValues=false;
            controller.layers[0].stateMachine.defaultState=state;
        }
        else
        {
            blend=controller.layers[0].stateMachine.defaultState.motion as BlendTree;
            if(!blend)throw new InvalidDataException(controllerPath);
        }
        var children=new ChildMotion[4];
        for(int part=0;part<4;part++)
        {
            var clip=MakeClip(venue,motors,part);
            children[part]=new ChildMotion{motion=clip,threshold=part,timeScale=1f};
        }
        blend.children=children;EditorUtility.SetDirty(blend);EditorUtility.SetDirty(controller);
        return controller;
    }

    static AnimationClip MakeClip(int venue,List<Transform> motors,int part)
    {
        string name=Names[venue]+" "+Looks[part],path=Path+"/"+name+".anim";
        var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if(!clip){clip=new AnimationClip{name=name,frameRate=30};AssetDatabase.CreateAsset(clip,path);}
        for(int i=0;i<motors.Count;i++)
        {
            int perSide=motors.Count/2, tier=i%perSide, side=i<perSide?-1:1;
            float amplitude=venue==0?49f:venue==1?17f:7.8f;
            float offset=tier*(venue==0?.23f:venue==1?.12f:.065f);
            float strength=part==0?0:part==1?.31f:part==2?.65f:1f;
            int cycles=part<2?1:part==2?2:4;
            Vector3 axis=venue==1?Vector3.up:Vector3.forward;
            string bone="Concert set/"+motors[i].name;
            var component=new AnimationCurve();var real=new AnimationCurve();
            // Explicit quaternion curves stay continuous at the end of a 16-beat phrase.
            for(int k=0;k<=64;k++)
            {
                float t=k/64f, wave=Mathf.Sin(2*Mathf.PI*(cycles*t+offset));
                float angle=amplitude*strength*wave*side*(venue==0 && tier==1?-1f:1f);
                Quaternion q=Quaternion.AngleAxis(angle,axis);
                component.AddKey(t,venue==1?q.y:q.z);real.AddKey(t,q.w);
            }
            foreach(var curve in new[]{component,real})
                for(int k=0;k<curve.length;k++)curve.SmoothTangents(k,0);
            var zero=AnimationCurve.Constant(0,1,0);
            var qs=new[]{zero,venue==1?component:zero,venue==1?zero:component,real};
            for(int c=0;c<4;c++)
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(bone,typeof(Transform),"m_LocalRotation."+"xyzw"[c]),qs[c]);
        }
        var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;
        AnimationUtility.SetAnimationClipSettings(clip,settings);EditorUtility.SetDirty(clip);
        return clip;
    }
}

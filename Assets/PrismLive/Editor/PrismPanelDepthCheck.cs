using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using VRC.Udon;
using Object=UnityEngine.Object;
using static PrismArenaCheck;

public static class PrismPanelDepthCheck
{
    public static void Run(){PrismPlayCheck.Run();}

    internal static IEnumerator Exercise(Camera camera,string qa,UdonBehaviour desk)
    {
        var op=new Op(desk,camera);
        op.Click("_InputLocal");op.Click("_LookChorus");op.Click("_CastTab");
        var wait=Wait(1.35f);while(wait.MoveNext())yield return null;
        var effects=Object.FindObjectsOfType<Renderer>().Where(r=>r.enabled && r.gameObject.activeInHierarchy &&
            r.bounds.center.z>-.1f && r.sharedMaterials.Any(m=>m && m.renderQueue>=2450)).ToArray();
        Require(effects.Length>=32,"stage transparent lamp and laser meshes for optical A/B");
        var results=new List<string>{"Windows D3D11, actual saved Expo world in ClientSim, full Chorus. One FOH camera per panel; old backing disabled, current backing enabled. The stage geometry and lamp phase were held identical for all four captures within each comparison."};
        string[] names={"Cast and effects console","Video Link Console"};
        for(int i=0;i<names.Length;i++)
        {
            bool video=i==1;
            var panel=(RectTransform)Object.FindObjectsOfType<Canvas>(true).Single(c=>c.name==names[i]).transform;
            var depth=panel.Find(PrismPanelDepth.Backing).GetComponent<MeshRenderer>();
            var center=panel.TransformPoint(new Vector3(0,video?12:80,0));
            // Place the actual emitters behind the upper control rows, as in the operator's native report.
            Vector3 stage=desk.transform.TransformPoint(new Vector3(video?1.6f:-1.4f,3.1f,4.5f));
            var eye=center+(center-stage).normalized*(video?2.25f:2.10f);
            var crop=new Rect(-panel.rect.width*.5f+12,-panel.rect.height*.5f+12,panel.rect.width-24,panel.rect.height-24);
            string file="panel-depth-"+(video?"video":"cast");
            const int width=1280,height=720;
            Color32[] old,correct,referenceOld,referenceCorrect;
            try
            {
                depth.enabled=false;
                old=PrismPlayCheck.Capture(file+"-before",eye,center,52,default,width);
                depth.enabled=true;
                correct=PrismPlayCheck.Capture(file+"-after",eye,center,52,default,width);
                foreach(var optic in effects)optic.enabled=false;
                referenceCorrect=PrismPlayCheck.Capture(null,eye,center,52,default,width);
                depth.enabled=false;
                referenceOld=PrismPlayCheck.Capture(null,eye,center,52,default,width);
            }
            finally{depth.enabled=true;foreach(var optic in effects)optic.enabled=true;}
            var plane=new Plane(panel.forward,panel.position);
            int pixels=0,contaminatedBefore=0,contaminatedAfter=0;
            for(int y=0;y<height;y+=2)for(int x=0;x<width;x+=2)
            {
                Ray ray=camera.ViewportPointToRay(new Vector3((x+.5f)/width,(y+.5f)/height,0));
                if(!plane.Raycast(ray,out var distance))continue;
                Vector3 uv=panel.InverseTransformPoint(ray.GetPoint(distance));
                if(!crop.Contains(new Vector2(uv.x,uv.y)))continue;
                pixels++;
                int j=y*width+x;
                if(Difference(old[j],referenceOld[j])>18)contaminatedBefore++;
                if(Difference(correct[j],referenceCorrect[j])>18)contaminatedAfter++;
            }
            results.Add(names[i]+": "+pixels+" panel interior pixels sampled at 2px stride; differences caused by visible stage optics before "+contaminatedBefore+", after "+contaminatedAfter+".");
            File.WriteAllLines(Path.Combine(qa,"panel-depth-measurements.txt"),results);
            Require(contaminatedBefore>25 && contaminatedAfter<=Math.Max(3,contaminatedBefore/30),"transparent optical contamination "+names[i]+": "+contaminatedBefore+" -> "+contaminatedAfter);
        }
        var controls=new Op(desk,camera);
        controls.Click("_LookIntro");Require(Val<int>(desk,"outLevel")==34,"Intro action through backing");
        controls.Click("_LookVerse");Require(Val<int>(desk,"outLevel")==48,"Verse action through backing");
        var videoDesk=Object.FindObjectsOfType<Canvas>().Single(c=>c.name=="Video Link Console");
        var videoKeys=videoDesk.GetComponentsInChildren<UnityEngine.UI.Button>();
        PrismPlayCheck.Click(videoKeys.Single(b=>b.name=="Key_InputVideo"),"_InputVideo");
        Require(Val<bool>(desk,"externalMode"),"video input action through backing");
        PrismPlayCheck.Click(videoKeys.Single(b=>b.name=="Key_InputLocal"),"_InputLocal");
        Require(!Val<bool>(desk,"externalMode"),"local input action through backing");
        results.Add("PASS. World-space live look and signal-input keys retained their original hit targets.");
        File.WriteAllLines(Path.Combine(qa,"panel-depth-measurements.txt"),results);
    }
    static int Difference(Color32 a,Color32 b)
    {
        return Math.Max(Math.Abs(a.r-b.r),Math.Max(Math.Abs(a.g-b.g),Math.Abs(a.b-b.b)));
    }
}


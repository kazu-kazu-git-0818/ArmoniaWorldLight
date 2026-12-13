using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class PrismVenuePlot
{
    // Measured from the serialized stage, using the same front-lip origin as the artist kit.
    [MenuItem("Tools/Prism Live/会場別の仕込み表を書き出す")]
    public static void Export()
    {
        var rows=new List<string>{"venue,fixture,bank,unit,x_m,y_m,z_m"};
        for(int v=0;v<3;v++){
            string code=PrismVenueRigLayouts.Codes[v];
            string path=PrismVenueRigLayouts.Folder+"/Stages/"+PrismVenueRigLayouts.StageNames[v]+".prefab";
            var obj=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!obj)throw new FileNotFoundException(path);
            var rig=obj.GetComponentInChildren<PrismRig>(true);
            var arena=obj.GetComponentInChildren<PrismArenaRig>(true);
            var cast=obj.GetComponentInChildren<PrismPerformerRig>(true);
            var room=obj.transform.Find(code+"Scenery");
            void Add(string fixture,string bank,int unit,Vector3 world){
                var position=obj.transform.InverseTransformPoint(world);
                rows.Add(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4:F3},{5:F3},{6:F3}",code,fixture,bank,unit,position.x,position.y,position.z));
            }
            for(int i=0;i<8;i++){
                var lamp=rig.moverRenderers[i*5].transform;
                while(lamp.parent && lamp.parent!=rig.transform)lamp=lamp.parent;
                Add("mover",i<4?"rear":"front",i+1,lamp.position);
            }
            string[] banks={"rear","front","floor","tower"};
            for(int i=0;i<24;i++)Add("beam",banks[i/6],i+1,arena.pivots[i].position);
            for(int i=0;i<2;i++)Add("laser","tower",i+1,rig.laserPivots[i].position);
            for(int i=0;i<5;i++)Add("spot","foh",i+1,cast.lamps[i].transform.position);
            for(int i=0;i<3;i++)Add("mark","performer",i+1,cast.transform.TransformPoint(new Vector3((i-1)*2.65f*cast.markSpacing,.8f,cast.markDepth)));
            var video=obj.GetComponentInChildren<PrismVideoInput>(true).cleanScreen.transform;
            Add("screen","video",1,video.position);
        }
        File.WriteAllLines("Presets/VenuePatch.csv",rows,new UTF8Encoding(true));
    }
}

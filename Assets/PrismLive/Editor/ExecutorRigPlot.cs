using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Origins are taken from the active rig, including the emitter positions encoded
// in the venue's combined overhead mesh. All positions share the native rig's axes.
internal sealed class ExecutorRigPlot
{
    internal readonly Vector3[] points = new Vector3[35];
    internal readonly bool[] present = new bool[35];
    internal readonly Vector3[] world = new Vector3[35];

    internal static ExecutorRigPlot Read(ConductorPanel panel)
    {
        var plot = new ExecutorRigPlot();
        if (!panel || !panel.desk || !panel.desk.rig) return plot;
        var native = panel.desk.rig;
        void Add(int rig,int index,Vector3 position)
        {
            int number = MotionProgram.FixtureNumber(rig,index);
            if (number == 0) return;
            plot.present[number] = true;
            plot.world[number] = position;
            plot.points[number] = native.transform.InverseTransformPoint(position);
        }
        if (native.nativeOrigins != null)
            for (int i=0; i<Mathf.Min(8,native.nativeOrigins.Length); i++)
                Add(0,i,native.transform.TransformPoint(native.nativeOrigins[i]));
        var root = panel.transform.root;
        var arena = root.GetComponentsInChildren<PrismArenaRig>(true).FirstOrDefault(r => r.desk == panel.desk);
        if (arena && arena.pivots != null)
            for (int i=0; i<arena.pivots.Length; i++)
                if (arena.pivots[i]) Add(1,i,arena.pivots[i].position);
        var rear = root.GetComponentsInChildren<PrismRearRig>(true).FirstOrDefault(r => r.desk == panel.desk);
        if (!rear || !rear.optics) return plot;
        var filter = rear.optics.GetComponent<MeshFilter>();
        var mesh = filter ? filter.sharedMesh : null;
        if (!mesh || !mesh.isReadable) return plot;
        var units = new List<Vector4>();
        var points = new List<Vector3>();
        mesh.GetUVs(1,units);
        mesh.GetVertices(points);
        int last = -1;
        for (int i=0; i<units.Count && i<points.Count; i++)
        {
            int index = Mathf.RoundToInt(units[i].z);
            if (index == last) continue;
            last = index;
            Add(2,index,filter.transform.TransformPoint(points[i]));
        }
        return plot;
    }
}
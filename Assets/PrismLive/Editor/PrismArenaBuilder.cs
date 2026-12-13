using UnityEngine;
using UdonSharpEditor;

public static class PrismArenaBuilder {
    public static PrismArenaRig Build(Transform parent,PrismDesk desk) {
        var host=new GameObject("Arena 24 • optical sequencer");host.transform.SetParent(parent,false);
        var rig=host.AddUdonSharpComponent<PrismArenaRig>();
        rig.desk=desk;
        ArenaBankGeometry.Build(host.transform,0,out rig.pivots,out rig.beams,out rig.hardware,out rig.footprints,out rig.origins,true);
        return rig;
    }
}
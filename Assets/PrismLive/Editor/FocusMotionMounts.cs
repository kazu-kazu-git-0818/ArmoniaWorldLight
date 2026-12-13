using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;

public static class FocusMotionMounts
{
    public static bool Bind(GameObject root)
    {
        bool changed=false;
        foreach(var rig in root.GetComponentsInChildren<PrismRig>(true))
        foreach(var head in rig.GetComponentsInChildren<AimConstraint>(true))
        {
            if(head.sourceCount!=1)continue;
            Transform mark=head.GetSource(0).sourceTransform;
            if(!mark || System.Array.IndexOf(rig.moverTargets,mark)<0)continue;
            if(head.worldUpType==AimConstraint.WorldUpType.ObjectRotationUp && head.worldUpObject==mark)continue;
            // The operator may sweep past 90 degrees without reversing the pan yoke.
            head.worldUpObject=mark;
            head.worldUpVector=Vector3.up;
            head.worldUpType=AimConstraint.WorldUpType.ObjectRotationUp;
            mark.rotation=rig.transform.rotation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(mark);
            PrefabUtility.RecordPrefabInstancePropertyModifications(head);
            EditorUtility.SetDirty(head);changed=true;
        }
        return changed;
    }
}

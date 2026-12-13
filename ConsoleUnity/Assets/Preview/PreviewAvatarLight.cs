using UnityEngine;

public partial class LiveStagePreview
{
    internal static Light AvatarReceiver(Light source,string name)
    {
        var node=new GameObject(name);
        node.transform.SetParent(source.transform,false);
        var light=node.AddComponent<Light>();
        light.type=source.type;light.cullingMask=1<<AvatarLayer;
        light.shadows=LightShadows.None;light.renderMode=LightRenderMode.ForcePixel;
        MatchAvatar(light,source,1);
        return light;
    }

    internal static void MatchAvatar(Light target,Light source,float trim)
    {
        target.enabled=source.enabled && trim>.0001f;
        target.color=source.color;target.range=source.range;
        target.spotAngle=source.spotAngle;target.innerSpotAngle=source.innerSpotAngle;
        target.intensity=source.intensity*trim;
    }
}

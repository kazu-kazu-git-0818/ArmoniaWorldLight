using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class PrismVenueTransit : UdonSharpBehaviour
{
    public Transform audience;
    public Transform lightingDesk;
    public Transform stageWing;
    public Transform foyer;
    public Transform rear;
    public GameObject rearPanel;
    public Text rearToggleLabel;

    public void _RearView() { Travel(rear); }
    public void _RearPanel()
    {
        if (!Utilities.IsValid(rearPanel)) return;
        bool open = !rearPanel.activeSelf;
        rearPanel.SetActive(open);
        if (Utilities.IsValid(rearToggleLabel)) rearToggleLabel.text = open ? "演出卓を閉じる" : "演出卓を開く";
    }

    public void _Audience() { Travel(audience); }
    public void _LightingDesk() { Travel(lightingDesk); }
    public void _StageWing() { Travel(stageWing); }
    public void _Foyer() { Travel(foyer); }

    private void Travel(Transform destination)
    {
        var player = Networking.LocalPlayer;
        if (Utilities.IsValid(player) && Utilities.IsValid(destination))
            player.TeleportTo(destination.position, destination.rotation);
    }
}

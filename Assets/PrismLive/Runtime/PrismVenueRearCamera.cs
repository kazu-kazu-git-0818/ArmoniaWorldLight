using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

// A spectator's local video return. No owner or published show state is involved.
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class PrismVenueRearCamera : UdonSharpBehaviour
{
    public Camera stageCamera;
    public MeshRenderer screen;
    public Text keyLabel;
    public float viewingRadius=5.0f;
    private bool running;
    private bool checkQueued;

    private void Start() { Display(false); }

    public void _ToggleRearCamera()
    {
        Display(!running);
        if(running&&!checkQueued)
        {
            checkQueued=true;
            SendCustomEventDelayedSeconds(nameof(_CheckDistance),.45f);
        }
    }
    public void _CheckDistance()
    {
        checkQueued=false;
        if(!running)return;
        var player=Networking.LocalPlayer;
        if(!Utilities.IsValid(player)||(player.GetPosition()-transform.position).sqrMagnitude>viewingRadius*viewingRadius)
        {
            Display(false);
            return;
        }
        checkQueued=true;
        SendCustomEventDelayedSeconds(nameof(_CheckDistance),.45f);
    }
    private void Display(bool active)
    {
        running=active;
        if(Utilities.IsValid(stageCamera))stageCamera.enabled=active;
        if(Utilities.IsValid(screen))screen.enabled=active;
        if(Utilities.IsValid(keyLabel))keyLabel.text=active?"舞台カメラを消す":"舞台カメラを見る";
    }
}

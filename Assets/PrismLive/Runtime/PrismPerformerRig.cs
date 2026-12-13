using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

// The rig owner enrolls on-stage players even when that client is using the local desk.
// Each client can consequently select the cast carried by its own delayed video frame.
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class PrismPerformerRig : UdonSharpBehaviour
{
    public PrismDesk desk;
    public Light[] lamps;
    public float markSpacing = 1f, markDepth = 3.2f;
    public Vector2 stageHalfRange = new Vector2(7.7f,8.3f);
    public Transform[] shafts, pools;
    [UdonSynced] public int[] roster = {-1, -1,-1, -1,-1,-1, -1,-1,-1,-1,-1};
    [System.NonSerialized] public int[] candidateIds = new int[24];
    [System.NonSerialized] public Vector3[] candidatePoints = new Vector3[24];
    [System.NonSerialized] public int candidateCount, activeCount, activeSolo;
    [System.NonSerialized] public bool following;

    private VRCPlayerApi[] players = new VRCPlayerApi[24];
    private float nextScan;
    private bool rosterChanged;
    private int lastCount;
    private float[] gains = new float[5];
    private Vector3[] aim = new Vector3[5];
    private MeshRenderer[] cones = new MeshRenderer[5], discs = new MeshRenderer[5];
    private MaterialPropertyBlock paint;
    private float deckY=.8f;

    private int CountFor(int group) { return group == 3 ? 5 : group + 1; }
    private int OffsetFor(int group) { return group * (group + 1) / 2; }

    private Vector3 Mark(int count, int slot)
    {
        float pitch = count == 5 ? 2.3f : count == 3 ? 2.65f : 3.6f;
        return new Vector3((slot - (count - 1) * .5f) * pitch * markSpacing, deckY+1.24f, markDepth);
    }

    private bool OnStage(Vector3 point)
    {
        return Mathf.Abs(point.x) < stageHalfRange.x && point.z >= .5f && point.z <= stageHalfRange.y &&
               point.y >= -.25f && point.y <= 3.2f;
    }

    private void Start()
    {
        if(desk && desk.rig && desk.rig.deckMax)deckY=transform.InverseTransformPoint(desk.rig.deckMax.position).y;
        paint = new MaterialPropertyBlock();
        for (int i=0; i<5; i++)
        {
            cones[i] = shafts[i].GetComponent<MeshRenderer>();
            discs[i] = pools[i].GetComponent<MeshRenderer>();
            lamps[i].enabled = false;
            cones[i].enabled = false;
            discs[i].enabled = false;
        }
    }

    private void ScanStage()
    {
        int count = VRCPlayerApi.GetPlayerCount();
        if (players.Length < count)
        {
            players = new VRCPlayerApi[count];
            candidateIds = new int[count];
            candidatePoints = new Vector3[count];
        }
        VRCPlayerApi.GetPlayers(players);
        candidateCount = 0;
        for (int i=0; i<count; i++)
        {
            VRCPlayerApi player = players[i];
            if (!Utilities.IsValid(player)) continue;
            Vector3 position = transform.InverseTransformPoint(player.GetPosition());
            if (!OnStage(position)) continue;
            candidateIds[candidateCount] = player.playerId;
            candidatePoints[candidateCount++] = position;
        }
        _MatchRoster();
        if (rosterChanged) RequestSerialization();
    }

    public void _MatchRoster()
    {
        rosterChanged = false;
        for (int group=0; group<4; group++)
        {
            int first = OffsetFor(group);
            int count = CountFor(group);
            for (int j=0; j<count; j++)
            {
                int id = roster[first+j];
                if (id < 0) continue;
                bool present = false;
                for (int k=0; k<candidateCount; k++)
                    if (candidateIds[k] == id) { present = true; break; }
                if (!present) { roster[first+j] = -1; rosterChanged = true; }
            }
            for (int vacancy=0; vacancy<count; vacancy++)
            {
                int bestSlot = -1, bestPlayer = -1;
                float bestDistance = float.MaxValue;
                for (int k=0; k<candidateCount; k++)
                {
                    int id = candidateIds[k];
                    bool assigned = false;
                    for (int j=0; j<count; j++)
                        if (roster[first+j] == id) { assigned = true; break; }
                    if (assigned) continue;
                    for (int j=0; j<count; j++)
                    {
                        if (roster[first+j] >= 0) continue;
                        Vector3 delta = candidatePoints[k] - Mark(count,j);
                        float distance = delta.x*delta.x + delta.z*delta.z;
                        if (distance < bestDistance || (distance == bestDistance && (bestPlayer < 0 || id < bestPlayer)))
                        {
                            bestDistance = distance; bestPlayer = id; bestSlot = first+j;
                        }
                    }
                }
                if (bestSlot < 0) break;
                roster[bestSlot] = bestPlayer;
                rosterChanged = true;
            }
        }
    }

    private Vector3 TrackedAim(int id, Vector3 fallback)
    {
        if (id < 0) return fallback;
        VRCPlayerApi player = VRCPlayerApi.GetPlayerById(id);
        if (!Utilities.IsValid(player)) return fallback;
        Vector3 feet = transform.InverseTransformPoint(player.GetPosition());
        if (!OnStage(feet)) return fallback;
        Vector3 head = transform.InverseTransformPoint(player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position);
        Vector3 offset = head - feet;
        if (!(offset.y > .2f && offset.y < 4.5f && offset.sqrMagnitude < 24f))
            return feet + Vector3.up * 1.24f;
        return feet + offset * .82f;
    }

    private void LateUpdate()
    {
        if (paint == null || desk == null) return;
        if (Time.time >= nextScan && Networking.IsOwner(gameObject))
        {
            nextScan = Time.time + .85f;
            ScanStage();
        }
        int flags = desk.outSpotFlags;
        int group = (flags >> 1) & 3;
        activeCount = (flags & 128) != 0 ? CountFor(group) : 0;
        activeSolo = (flags >> 3) & 7;
        following = (flags & 64) != 0;
        float level = desk.outLevel * desk.outMix[5] * .0001f;
        int[] live=desk.outConductor;
        double seconds=Networking.GetServerTimeInSeconds();
        float beat=(float)((desk.beatBase+(seconds-desk.beatStamp)*desk.outBpm/60d)%4096d);
        float damp = 1f - Mathf.Exp(-Time.deltaTime * 10f);
        for (int i=0; i<5; i++)
        {
            bool inCast = i < activeCount;
            bool selected = inCast && (activeSolo == 0 || activeSolo == i+1);
            float target = selected ? level : 0f;
            float gain = desk.outBlackout || level <= 0f || activeCount == 0 ? 0f : Mathf.MoveTowards(gains[i],target,Time.deltaTime*3.8f);
            Light lamp = lamps[i];
            float output=gain*ConductorOptics.Gate(live,5,seconds);
            bool visible = output > .001f;
            if (lamp.enabled != visible)
            {
                lamp.enabled = visible;
                cones[i].enabled = visible;
                discs[i].enabled = visible;
            }
            if (visible)
            {
                if (inCast)
                {
                    Vector3 next = Mark(activeCount,i);
                    if (following) next = TrackedAim(roster[OffsetFor(group)+i],next);
                    aim[i] = gains[i] <= .001f || i >= lastCount ? next : Vector3.Lerp(aim[i],next,damp);
                }
                Vector3 origin = transform.InverseTransformPoint(lamp.transform.position);
                Vector3 axis = (ConductorOptics.LaserAim(live,origin,aim[i])-origin).normalized;
                float floorDistance=(deckY+.019f-origin.y)/Mathf.Min(axis.y,-.001f);
                bool landed=axis.y<-.025f && floorDistance>.2f && floorDistance<=lamp.range;
                float projection=landed ? floorDistance : lamp.range;
                discs[i].enabled=landed;
                lamp.spotAngle=Mathf.Clamp(26f*ConductorOptics.Width(live,5),8f,75f);
                float halfWidth = Mathf.Tan(lamp.spotAngle * Mathf.Deg2Rad * .5f) * projection;
                Quaternion orientation = Quaternion.LookRotation(axis);
                lamp.transform.localRotation = orientation;
                Transform shaft = shafts[i];
                shaft.position = lamp.transform.position;
                shaft.localRotation = orientation;
                shaft.localScale = new Vector3(halfWidth,halfWidth,projection);
                Transform pool = pools[i];
                pool.localPosition = origin + axis * projection;
                pool.localRotation = Quaternion.AngleAxis(Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg,Vector3.up);
                pool.localScale = new Vector3(2f*halfWidth,1f,2f*halfWidth / Mathf.Max(.32f,-axis.y));
                lamp.intensity = output * 1.95f;
                lamp.color=ConductorOptics.Tint(live,i%2==0?new Color(1f,.87f,.74f):new Color(1f,.92f,.81f),i,5,beat);
                ConductorOptics.Surface(paint,live,5,beat);
                paint.SetColor("_Emission",lamp.color);
                paint.SetColor("_Ink",lamp.color);
                paint.SetFloat("_Level",output*.65f);
                paint.SetFloat("_SoftEdge",.22f);
                paint.SetFloat("_Bloom",.30f);
                cones[i].SetPropertyBlock(paint);
                paint.SetFloat("_Level",output);
                discs[i].SetPropertyBlock(paint);
            }
            gains[i] = gain;
        }
        lastCount = activeCount;
    }
}

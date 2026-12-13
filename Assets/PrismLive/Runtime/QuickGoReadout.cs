using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

// Mirror the main desk on the small performance surface. The desk owns all shared state.
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class QuickGoReadout : UdonSharpBehaviour
{
    public PrismDesk desk;
    public Text status, holdLabel;
    public Image[] sources, looks, cues;
    public Text[] labels;
    public Image motion, blackout, next;
    public Color key, selected, accent, empty, standby, warning;
    private int previous = -1;

    private void Start() { _Refresh(); }

    public void _Refresh()
    {
        SendCustomEventDelayedSeconds(nameof(_Refresh), .2f);
        if (!desk || desk.outConductor == null || !status) return;
        int stored = 0;
        for (int i=0; i<8; i++) if (desk.HasProgramSlot(i)) stored |= 1 << i;
        bool locked = desk.IsStreamDriving();
        bool held = (desk.outConductor[0] & 128) != 0;
        int requested = desk.requestProgramSlot;
        int hash = stored + (held ? 256 : 0) + (locked ? 512 : 0) + (desk.outBlackout ? 1024 : 0)
            + (desk.externalMode ? 2048 : 0) + (desk.videoHold ? 4096 : 0);
        hash = hash * 31 + desk.outBpm;
        hash = hash * 31 + desk.outCue;
        hash = hash * 31 + desk.fixtureRevision;
        hash = hash * 31 + desk.ensembleRevision;
        hash = hash * 31 + requested;
        int[] program = desk.outProgram;
        int[] patch = desk.outPatch;
        for (int i=0; i<program.Length; i++) hash = hash * 31 + program[i];
        for (int i=0; i<patch.Length; i++) hash = hash * 31 + patch[i];
        if (previous == hash) return;
        previous = hash;
        int current = !locked && desk.MotionSlotIsOnAir(requested) ? requested : -1;

        string source = !desk.externalMode ? "会場操作" : !locked ? "信号待ち" : desk.videoHold ? "信号保持" : "配信受信";
        status.text = (desk.outBlackout ? "暗転中   /   " : "") + source + "     " + desk.outBpm + " BPM";
        status.color = desk.outBlackout ? warning : accent;
        sources[0].color = desk.externalMode ? key : selected;
        sources[1].color = desk.externalMode ? selected : key;
        int[] looksTable = desk.stageLooks;
        int columns = looksTable == null ? 0 : looksTable.Length / 3;
        for (int i=0; i<3; i++)
        {
            looks[i].color = !locked && columns > 0 && desk.outCue == looksTable[i*columns] ? selected : key;
            looks[i].GetComponent<Button>().interactable = !locked;
        }
        for (int i=0; i<8; i++)
        {
            bool used = (stored & (1<<i)) != 0;
            labels[i].text = i == current ? "再生中" : !used ? "空き" : locked ? "配信中" : "記録済";
            labels[i].color = i == current ? accent : used ? standby : Color.gray;
            cues[i].color = i == current ? selected : used ? key : empty;
            cues[i].GetComponent<Button>().interactable = !locked && used;
        }
        holdLabel.text = held ? "動きを再開" : "動きを停止";
        motion.color = held ? selected : key;
        motion.GetComponent<Button>().interactable = !locked;
        next.GetComponent<Button>().interactable = stored != 0 && !locked;
        blackout.color = desk.outBlackout ? new Color(.78f,.12f,.2f) : new Color(.38f,.10f,.14f);
    }
}

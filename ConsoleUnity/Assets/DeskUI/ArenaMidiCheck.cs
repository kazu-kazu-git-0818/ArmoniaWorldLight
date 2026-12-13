using System;
using System.Collections;
using UnityEngine;

// Runs in the isolated player acceptance profile. Messages enter the same
// queue drained by the MIDI page; no device is opened by this check.
public sealed partial class EncoreDeskCheck
{
    IEnumerator CheckArenaMidi()
    {
        Require(ui.qaMidiProfile,"Arena MIDI verification must use the isolated profile.");
        var old=new string[26];
        for(int i=0;i<old.Length;i++)old[i]=ui.MidiKey(i).ToString();
        var upgraded=LiveDeskUI.ReadMidiBindings(string.Join(",",old));
        Require(upgraded!=null && upgraded.Length==28,"Legacy MIDI profile length did not migrate.");
        for(int i=0;i<26;i++)Require(upgraded[i].ToString()==old[i],"Legacy MIDI slot changed: "+i);
        Require(upgraded[26]==((11<<12)|22) && upgraded[27]==((11<<12)|23),"Arena MIDI defaults did not migrate.");
        int learned=(11<<12)|(2<<7)|22;
        old[15]=learned.ToString();
        upgraded=LiveDeskUI.ReadMidiBindings(string.Join(",",old));
        Require(upgraded[15]==learned && upgraded[26]==0 && upgraded[27]!=0,"Old learned CC22 was shadowed.");

        var show=desk.show;
        int keptDensity=show.ArenaDensity,keptLook=show.ArenaLook;
        // Each edge checks both the inclusive first value and its predecessor.
        int[] values={127,0,21,22,31,32,42,43,63,64,85,86,95,96,106,107,127};
        try
        {
            for(int i=0;i<values.Length;i++)
            {
                int value=values[i];
                ui.midi.Rehearse(0xB2|(22<<8)|(value<<16));
                ui.midi.Rehearse(0xBE|(23<<8)|(value<<16));
                yield return null;yield return null;
                int density=value<32?0:value<64?1:value<96?2:3;
                int look=value<22?0:value<43?1:value<64?2:value<86?3:value<107?4:5;
                Require(show.ArenaDensity==density && show.ArenaLook==look,"MIDI quantization at "+value);
                byte[] actual=show.Packet(i,null);
                Require(actual[4]==4 && (actual[28]>>6)==density && ((actual[28]>>3)&7)==look,
                    "Arena MIDI values missing from PL4 at "+value);
            }
        }
        finally
        {
            show.SetArenaDensity(keptDensity);show.SetArenaLook(keptLook);
        }
        Pass("WinMM input queue -> live desk -> PL4 bytes: CC22 selected all four beam counts and CC23 all six compositions at every MIDI boundary, including auto. All 26 old bindings survived migration; an existing CC22 assignment retained priority.");
    }
}

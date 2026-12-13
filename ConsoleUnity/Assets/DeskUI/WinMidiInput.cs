using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

internal sealed class WinMidiInput : IDisposable
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Caps
    {
        public ushort manufacturer,product;
        public uint version;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
        public uint support;
    }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate void InProc(IntPtr handle,uint message,UIntPtr instance,UIntPtr param1,UIntPtr param2);
    [DllImport("winmm.dll")] static extern uint midiInGetNumDevs();
    [DllImport("winmm.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern uint midiInGetDevCapsW(UIntPtr index,out Caps caps,uint size);
    [DllImport("winmm.dll")] static extern uint midiInOpen(out IntPtr handle,uint index,InProc callback,UIntPtr instance,uint flags);
    [DllImport("winmm.dll")] static extern uint midiInStart(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint midiInStop(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint midiInReset(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint midiInClose(IntPtr handle);

    readonly ConcurrentQueue<int> messages=new ConcurrentQueue<int>();
    readonly InProc callback;
    IntPtr handle;
    volatile bool disconnected;
    readonly List<uint> ids=new List<uint>();
    public readonly List<string> Names=new List<string>();
    public string Status {get;private set;}="";
    public string Connected {get;private set;}="";
    public WinMidiInput() {callback=Receive;Scan();}
    public void Scan()
    {
        ids.Clear();Names.Clear();
        if(Application.platform!=RuntimePlatform.WindowsPlayer && Application.platform!=RuntimePlatform.WindowsEditor)
        {Status="Windows MIDI入力を使用してください";return;}
        try
        {
            uint count=midiInGetNumDevs();
            for(uint i=0;i<count;i++)
            {
                Caps caps;
                if(midiInGetDevCapsW(new UIntPtr(i),out caps,(uint)Marshal.SizeOf(typeof(Caps)))==0)
                {ids.Add(i);Names.Add(caps.name);}
            }
            Status=Connected!=""?"接続中　"+Connected:Names.Count==0?"入力機器なし":"入力機器を選択";
        }
        catch(DllNotFoundException) {Status="Windows MIDI入力を開けません";}
    }
    public bool Open(int selected)
    {
        Close();
        if(selected<0 || selected>=ids.Count) {Status="入力機器なし";return false;}
        uint result=midiInOpen(out handle,ids[selected],callback,UIntPtr.Zero,0x30000);
        if(result==0) result=midiInStart(handle);
        if(result!=0) {Close();Status="接続失敗　WinMM "+result;return false;}
        Connected=Names[selected];Status="接続中　"+Connected;
        return true;
    }
    void Receive(IntPtr source,uint message,UIntPtr instance,UIntPtr p1,UIntPtr p2)
    {
        if(source!=handle) return;
        if(message==0x3C3 || message==0x3CC) messages.Enqueue(unchecked((int)p1.ToUInt64()));
        else if(message==0x3C2) disconnected=true;
    }
    internal void Rehearse(int message) {messages.Enqueue(message);}
    public bool Next(out int message)
    {
        if(disconnected) {Close();Status="接続が切れました。機器を確認して更新してください";}
        return messages.TryDequeue(out message);
    }
    public void Close()
    {
        IntPtr previous=handle;
        handle=IntPtr.Zero;
        if(previous!=IntPtr.Zero) {midiInStop(previous);midiInReset(previous);midiInClose(previous);}
        disconnected=false; Connected="";Status="未接続";
        int ignored;while(messages.TryDequeue(out ignored)) {}
    }
    public void Dispose() {Close();}
}

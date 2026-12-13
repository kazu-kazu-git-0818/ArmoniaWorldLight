using System;
using System.IO;
using PrismLive.Control;

// The same nine portable files are used by the operator, the venue builder and the receiver.
internal sealed class StageLookLibrary
{
    internal static readonly string[] Venues={"展示ホール","ワイド","ライブハウス"};
    static readonly string[] VenueIds={"expo","wide","club"},PartIds={"intro","verse","chorus"};
    internal static readonly string[][] Titles={
        new[]{"イントロ・薄明","歌・群青","サビ・琥珀"},
        new[]{"イントロ・青","歌・青磁","サビ・紅"},
        new[]{"イントロ・灯火","歌・紫","サビ・ローズ"}};
    internal static readonly string[][] Files={
        new[]{"01-Twilight","02-Blue-hour","03-Amber"},
        new[]{"10-Wide-intro","11-Wide-verse","12-Wide-chorus"},
        new[]{"20-Club-intro","21-Club-verse","22-Club-chorus"}};
    readonly LookFile[,] originals=new LookFile[3,3];
    readonly LookFile[,] overrides=new LookFile[3,3];
    readonly string directory;
    internal int Bank {get; private set;}
    internal int Slot {get; private set;}=1;

    internal StageLookLibrary(string shipped,string user,Action<string> warn)
    {
        directory=user;
        for(int venue=0;venue<3;venue++)
        {
            for(int part=0;part<3;part++)
            {
                string name=Files[venue][part]+".prismlook.json";
                try {originals[venue,part]=LookFile.Read(Path.Combine(shipped,name));}
                catch(Exception e){warn(name+"　"+e.Message);}
                string path=Path.Combine(directory,name);
                if(!File.Exists(path))continue;
                try {overrides[venue,part]=LookFile.Read(path);}
                catch(Exception e){warn(name+"　"+e.Message);}
            }
        }
    }

    internal static void InheritUserLooks(string legacy,string destination)
    {
        if(!Directory.Exists(legacy))return;
        string marker=Path.Combine(destination,".first-import");
        if(File.Exists(marker))return;
        Directory.CreateDirectory(destination);
        foreach(var bank in Files)foreach(string key in bank){
            string name=key+".prismlook.json";
            string source=Path.Combine(legacy,name),copy=Path.Combine(destination,name);
            if(!File.Exists(source)||File.Exists(copy))continue;
            string staging=Path.Combine(destination,Guid.NewGuid().ToString("N")+".importing");
            try{
                File.Copy(source,staging,false);
                try{File.Move(staging,copy);}
                catch(IOException) when(File.Exists(copy)){ }
            }
            finally{if(File.Exists(staging))File.Delete(staging);}
        }
        // A restored factory cue must stay restored after the next app launch.
        using(new FileStream(marker,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.ReadWrite)) { }
    }

    internal LookFile Get(int bank,int slot) {return overrides[bank,slot]??originals[bank,slot];}
    internal bool Modified {get{return overrides[Bank,Slot]!=null;}}
    internal string CurrentName {get{return Venues[Bank]+"／"+Titles[Bank][Slot];}}

    internal bool Select(Show show,int bank,int slot)
    {
        var look=Get(bank,slot);
        if(look==null)return false;
        show.ChooseStageLook(look,bank,slot);
        Sync(show.ReadCueStatus().Stage);
        return true;
    }
    internal void Sync(int stage)
    {
        if(stage<0)return;
        Bank=stage/3;Slot=stage%3;
    }

    internal void Save(Show show)
    {
        var look=Snapshot(show);
        Directory.CreateDirectory(directory);
        look.Write(Path.Combine(directory,Files[Bank][Slot]+".prismlook.json"),true);
        overrides[Bank,Slot]=look;
    }

    internal LookFile Snapshot(Show show)
    {
        var look=show.CaptureLook();
        look.venue=VenueIds[Bank];look.part=PartIds[Slot];
        return look;
    }

    internal void LoadShowFile(Show show,LookFile look)
    {
        show.ApplyLook(look);
        int room=Array.IndexOf(VenueIds,look.venue),section=Array.IndexOf(PartIds,look.part);
        if(room<0 || section<0)return;
        Bank=room;Slot=section;
        show.SetCurrentStage(Bank,Slot);
    }

    internal void Restore(Show show)
    {
        if(originals[Bank,Slot]==null)throw new IOException("初期設定ファイルを読み直してください");
        string path=Path.Combine(directory,Files[Bank][Slot]+".prismlook.json");
        if(File.Exists(path))File.Delete(path);
        overrides[Bank,Slot]=null;
        show.RecallStageLook(originals[Bank,Slot]);
        show.SetCurrentStage(Bank,Slot);
    }
}

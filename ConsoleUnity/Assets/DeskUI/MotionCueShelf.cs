using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

[DataContract]
internal sealed class MotionCue
{
    [DataMember(IsRequired=true)] public int version = 1;
    [DataMember(IsRequired=true)] public string label;
    [DataMember(IsRequired=true)] public int[] program;
    [DataMember] public int followBeats;
    [DataMember(EmitDefaultValue=false)] public byte[] fixtureRows;
    [DataMember(EmitDefaultValue=false)] public byte[] ensemble;
    [DataMember(EmitDefaultValue=false)] public int[] patch;
    [DataMember(EmitDefaultValue=false)] public int[] noise;
}

internal sealed class MotionCueShelf
{
    internal const int Capacity = 8;
    internal readonly MotionCue[] Slots = new MotionCue[Capacity];
    internal string ReadError { get; private set; }
    readonly string directory;

    internal MotionCueShelf(string directory,string inherited=null,string older=null,string oldest=null)
    {
        this.directory = directory;
        for (int i = 0; i < Slots.Length; i++)
        {
            try
            {
                string path = FileName(i);
                if (!File.Exists(path) && inherited!=null)path=Path.Combine(inherited, Path.GetFileName(path));
                if (!File.Exists(path) && older!=null)path=Path.Combine(older,Path.GetFileName(path));
                if (!File.Exists(path) && oldest!=null)path=Path.Combine(oldest,Path.GetFileName(path));
                if (!File.Exists(path)) continue;
                if (new FileInfo(path).Length > 4096) throw new InvalidDataException();
                MotionCue cue;
                using(var stream=File.OpenRead(path))cue=Codec().ReadObject(stream) as MotionCue;
                if (cue == null || cue.version != 1 || string.IsNullOrWhiteSpace(cue.label)
                    || cue.label.Length > 24 || !ValidFollow(cue.followBeats) || !PrismLive.Control.Show.ValidProgram(cue.program)) throw new InvalidDataException();
                if(!ValidNoise(cue.noise))throw new InvalidDataException();
                if(cue.ensemble==null)cue.ensemble=new byte[EnsembleChannels.Length];
                if(!EnsembleChannels.Valid(cue.ensemble))throw new InvalidDataException();
                if(cue.fixtureRows==null)cue.fixtureRows=new byte[238];
                if(!PrismLive.Control.Show.ValidFixtureRows(cue.fixtureRows))throw new InvalidDataException();
                if(cue.patch==null)cue.patch=ProgrammerChannels.PatchDefaults();
                if(!PrismLive.Control.Show.ValidPatch(cue.patch))throw new InvalidDataException();
                Slots[i] = cue;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is SerializationException || ex is System.Xml.XmlException)
            {
                ReadError = "キュー " + (i + 1) + " を読み込めません";
            }
        }
    }

    static DataContractJsonSerializer Codec() { return new DataContractJsonSerializer(typeof(MotionCue),new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=1024}); }

    string FileName(int slot) { return Path.Combine(directory, "cue-" + (slot + 1).ToString("00") + ".json"); }

    // The file is committed before its in-memory button becomes available.
    internal void Store(int slot, string title, int[] values, int followBeats, int[] patch,byte[] fixtureRows=null,byte[] ensemble=null,int[] noise=null)
    {
        if(!ValidNoise(noise))throw new InvalidDataException("FXの設定を確認してください");
        if (slot < 0 || slot >= Capacity || !PrismLive.Control.Show.ValidProgram(values) || !ValidFollow(followBeats) || !PrismLive.Control.Show.ValidPatch(patch)) throw new InvalidDataException("動きの値を確認してください");
        if(ensemble==null)ensemble=new byte[EnsembleChannels.Length];
        if(!EnsembleChannels.Valid(ensemble))throw new InvalidDataException("グループ・灯種の設定を確認してください");
        if(fixtureRows==null)fixtureRows=new byte[238];
        if(!PrismLive.Control.Show.ValidFixtureRows(fixtureRows))throw new InvalidDataException("灯体設定を確認してください");
        title = (title ?? "").Trim();
        if (title.Length == 0) title = "キュー " + (slot + 1).ToString("00");
        if (title.Length > 24) title = title.Substring(0, 24);
        var cue = new MotionCue { noise=noise==null?null:(int[])noise.Clone(), label = title, program = (int[])values.Clone(), followBeats = followBeats, patch=(int[])patch.Clone(), fixtureRows=(byte[])fixtureRows.Clone(), ensemble=(byte[])ensemble.Clone() };
        Directory.CreateDirectory(directory);
        string path = FileName(slot);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))Codec().WriteObject(stream,cue);
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
            Slots[slot] = cue;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    static bool ValidNoise(int[] values)
    {
        if(values==null)return true;
        if(values.Length!=32)return false;
        for(int i=0;i<32;i++){
            int max=100;
            if(i==9)max=4;
            if(i==10)max=2;
            if(i>=11 && (i-11)%3==0)max=4;
            if(i>=11 && (i-11)%3==2)max=6;
            if(values[i]<0 || values[i]>max)return false;
        }
        return true;
    }

    static bool ValidFollow(int beats)
    { return beats==0 || beats==1 || beats==2 || beats==4 || beats==8 || beats==16 || beats==32; }
}
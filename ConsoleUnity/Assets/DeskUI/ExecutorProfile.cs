using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

// Portable A1..A8, B1..B8 assignment page. Cue contents and live state stay separate.
[DataContract]
internal sealed class ExecutorProfile
{
    internal const int Count=16;
    internal const string Suffix=".awlexec.json";
    [DataMember(Order=0,IsRequired=true)] public string format;
    [DataMember(Order=1,IsRequired=true)] public int version;
    [DataMember(Order=2,IsRequired=true)] public int[] actions;
    [DataMember(Order=3,IsRequired=true)] public string[] labels;

    internal static ExecutorProfile Defaults()
    {
        var p=new ExecutorProfile{format="ArmoniaWorldLight.Executors",version=1,
            actions=new[]{1,2,3,4,5,6,7,8,9,10,11,12,13,14,101,0},labels=new string[Count]};
        for(int i=0;i<Count;i++)p.labels[i]="";
        return p;
    }
    internal static string Id(int slot){return (slot<8?"A":"B")+(slot%8+1);}
    internal static bool Allowed(int action){return action>=0 && action<=14 || action>=101 && action<=134 || action>=201 && action<=230 || action>=241 && action<=264 || action>=301 && action<=305 || action>=311 && action<=316;}
    internal void Validate()
    {
        if(format!="ArmoniaWorldLight.Executors" || version!=1 || actions==null || actions.Length!=Count || labels==null || labels.Length!=Count)
            throw new InvalidDataException("16キーのエグゼキューター設定 v1 が必要です");
        for(int i=0;i<Count;i++){
            if(!Allowed(actions[i]) || labels[i]==null || labels[i].Length>24 || Array.Exists(labels[i].ToCharArray(),char.IsControl))
                throw new InvalidDataException(Id(i)+" の機能またはキー名を確認してください");
        }
    }
    static DataContractJsonSerializer Codec(){return new DataContractJsonSerializer(typeof(ExecutorProfile),new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=96});}
    internal static ExecutorProfile Read(string path)
    {
        using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(input.Length<2 || input.Length>16384)throw new InvalidDataException("割当ファイルのサイズが不正です");
            var next=Codec().ReadObject(input) as ExecutorProfile;
            if(next==null)throw new InvalidDataException("割当ファイルを読み取れません");
            next.Validate();return next;
        }
    }
    internal static bool FileError(Exception ex){return ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is SerializationException || ex is XmlException || ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException;}
    internal static string PortablePath(string value)
    {
        string path=(value??"").Trim();
        if(!Path.IsPathRooted(path) || !path.EndsWith(Suffix,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("絶対パスと拡張子 "+Suffix+" を指定してください");
        return Path.GetFullPath(path);
    }
    internal void Write(string path,bool replace)
    {
        Validate();
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=JsonReaderWriterFactory.CreateJsonWriter(file,Encoding.UTF8,false,true,"  ")){
                Codec().WriteObject(writer,this);writer.Flush();file.Flush(true);
            }
            if(replace && File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static ExecutorProfile UpdateKey(string path,int slot,int action,string label)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using(new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
            var next=Defaults();
            if(File.Exists(path))try{next=Read(path);}
            catch(Exception e) when(e is InvalidDataException || e is SerializationException || e is XmlException){
                File.Copy(path,path+"."+Guid.NewGuid().ToString("N")+".bak");
            }
            next.actions[slot]=action;next.labels[slot]=label;
            next.Write(path,true);return next;
        }
    }
    internal void Activate(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using(new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))Write(path,true);
    }
}
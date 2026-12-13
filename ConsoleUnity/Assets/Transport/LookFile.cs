using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace PrismLive.Control
{
    [DataContract]
    internal sealed class LookFile
    {
        [DataMember(Order=0, IsRequired=true)] public string format;
        [DataMember(Order=1, IsRequired=true)] public int version;
        [DataMember(Order=2, IsRequired=true)] public Dictionary<string,int> settings;
        [DataMember(Order=3, EmitDefaultValue=false)] public string venue;
        [DataMember(Order=4, EmitDefaultValue=false)] public string part;
        // Optional in v1. Stock looks inherit a live mix, complete files remember all four trims.
        [DataMember(Order=5, EmitDefaultValue=false)] public int[] influence;
        [DataMember(Order=6, EmitDefaultValue=false)] public int[] spectrum;
        [DataMember(Order=7, EmitDefaultValue=false)] public int[] conductor;
        [DataMember(Order=8, EmitDefaultValue=false)] public double poseClock;
        [DataMember(Order=9, EmitDefaultValue=false)] public int[] program;
        [DataMember(Order=10, EmitDefaultValue=false)] public int[] patch;

        [DataMember(Order=11, EmitDefaultValue=false)] public byte[] fixtureRows;
        [DataMember(Order=12, EmitDefaultValue=false)] public byte[] ensembleRows;

        const string Format = "Prism Live lighting preset";
        const int MaxBytes = 32768;
        struct Field
        {
            internal string name;
            internal int minimum, maximum, initial;
            internal Field(string name,int minimum,int maximum,int initial)
            {this.name=name; this.minimum=minimum; this.maximum=maximum; this.initial=initial;}
        }
        static readonly Field[] fields = {
            new Field("bpm",40,240,128),
            new Field("cue",0,5,4),
            new Field("target",0,5,0),
            new Field("motion",0,4,0),
            new Field("level",0,100,75),
            new Field("beamWidth",0,100,65),
            new Field("movementSpeed",0,100,0),
            new Field("palette",0,5,4),
            new Field("laserCountMode",0,4,1),
            new Field("mirrorBall",0,2,0),
            new Field("widthNoise",0,2,0),
            new Field("fog",0,2,1),
            new Field("minimumWidth",0,100,14),
            new Field("maximumWidth",0,100,78),
            new Field("membrane",0,100,65),
            new Field("shape",0,12,12),
            new Field("division",0,3,2),
            new Field("colourNoise",0,100,0),
            new Field("orbit",0,4,0),
            new Field("orbitPeriod",0,3,2),
            new Field("orbitDepth",0,100,0),
            new Field("extraBeams",0,3,3),
            new Field("beamFormation",0,5,1),
            new Field("effects",0,15,0),
            new Field("barMode",0,3,0),
            new Field("bloom",0,100,50),
            new Field("colourScheme",0,3,1),
            new Field("performerFormation",0,3,2),
            new Field("performerSolo",0,5,0),
            new Field("performerTracking",0,1,0),
            new Field("performerSpots",0,1,1)
        };

        internal void LoadFocusSettings(int id)
        {
            // The score controls the lighting. The operator owns the current clock and cast.
            for(int n=1;n<=26;n++)settings[fields[n].name]=FocusLooks.Main(id,n);
        }

        public static LookFile Factory()
        {
            var result=new LookFile {format=Format,version=1,settings=new Dictionary<string,int>(),spectrum=(int[])Show.SpectrumDefault.Clone()};
            foreach(var f in fields)result.settings.Add(f.name,f.initial);
            return result;
        }
        public void Validate()
        {
            if(format!=Format || version!=1)throw new InvalidDataException("対応する照明プリセット v1 を指定してください");
            if(double.IsNaN(poseClock) || poseClock<0 || poseClock>=256d)throw new InvalidDataException("動きの停止位置が範囲外です");
            if(ensembleRows!=null && !EnsembleChannels.Valid(ensembleRows))throw new InvalidDataException("灯種グループの設定が範囲外です");
            if(fixtureRows!=null && !Show.ValidFixtureRows(fixtureRows))throw new InvalidDataException("灯体ごとの設定が範囲外です");
            if(patch!=null && !Show.ValidPatch(patch))throw new InvalidDataException("灯体指定が範囲外です");
            if(program!=null && !Show.ValidProgram(program))throw new InvalidDataException("ムーブの設定が範囲外です");
            if(conductor!=null && !Show.ValidConductor(conductor))throw new InvalidDataException("Invalid conductor parameters");
            if(spectrum!=null && !Show.ValidSpectrum(spectrum))throw new InvalidDataException("灯種・配色・レーザー設定の範囲を確認してください");
            if(spectrum!=null && spectrum.Length==17)
            {
                var upgraded=(int[])Show.SpectrumDefault.Clone();
                Array.Copy(spectrum,upgraded,17);
                spectrum=upgraded;
            }
            if(influence!=null && (influence.Length!=4 || Array.Exists(influence,v=>v<0 || v>100)))
                throw new InvalidDataException("影響度は4系統とも0～100%で指定してください");
            if(settings==null || settings.Count!=fields.Length)throw new InvalidDataException("設定項目の数が一致しません");
            foreach(var f in fields)
                if(!settings.TryGetValue(f.name,out int v) || v<f.minimum || v>f.maximum)
                    throw new InvalidDataException("設定範囲を確認してください　"+f.name);
            if(settings["minimumWidth"]>settings["maximumWidth"] || settings["bloom"]%5!=0 ||
                settings["performerSolo"]>PerformerPatch.Counts[settings["performerFormation"]])
                throw new InvalidDataException("開き幅・にじみ・出演人数の組み合わせを確認してください");
        }
        static DataContractJsonSerializer Codec()
        {
            return new DataContractJsonSerializer(typeof(LookFile),new DataContractJsonSerializerSettings{UseSimpleDictionaryFormat=true,MaxItemsInObjectGraph=1024});
        }
        public static LookFile Read(string path)
        {
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                if(stream.Length<2 || stream.Length>MaxBytes)throw new InvalidDataException("ファイルの大きさを確認してください");
                var look=Codec().ReadObject(stream) as LookFile;
                if(look==null)throw new InvalidDataException("照明プリセットを読み取れません");
                look.Validate();return look;
            }
        }
        public void Write(string path,bool replace)
        {
            Validate();
            path=Path.GetFullPath(path);
            if(!path.EndsWith(".prismlook.json",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("保存名の末尾に .prismlook.json を指定してください");
            string temp=Path.Combine(Path.GetDirectoryName(path),".prism-"+Guid.NewGuid().ToString("N")+".tmp");
            try {
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=JsonReaderWriterFactory.CreateJsonWriter(output,Encoding.UTF8,false,true,"  "))
                {Codec().WriteObject(writer,this);writer.Flush();}
                if(replace && File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
        }
    }

    internal sealed partial class Show
    {
        static readonly string[] fieldNames = {
            "cue","target","motion","level","beamWidth","movementSpeed","palette","laserCountMode","mirrorBall",
            "widthNoise","fog","minimumWidth","maximumWidth","membrane","shape","division","colourNoise"
        };

        public LookFile CaptureLook()
        {
            lock(Gate)
            {
                var look=LookFile.Factory();
                var s=look.settings;
                // Sample the current cue fade as the operator sees it, then unpack the PL5 channel overlays.
                byte[] frame=BuildPacket(0,null,false);
                look.influence=(int[])influence.Clone();
                look.spectrum=CopySpectrum();
                look.conductor=(int[])conductor.Clone();
                look.poseClock=poseWord/256d;
                look.program=ProgramCopy();
                look.patch=PatchCopy();
                look.fixtureRows=FixtureRowsCopy();look.ensembleRows=EnsembleCopy();
                for(int n=0;n<fieldNames.Length;n++)s[fieldNames[n]]=frame[10+n];
                s["motion"]=frame[12]&7;s["shape"]=frame[24]&15;s["division"]=frame[25]&3;
                s["bpm"]=values[6];s["orbit"]=values[28];s["orbitPeriod"]=values[29];s["orbitDepth"]=frame[30];
                s["extraBeams"]=arenaDensity;s["beamFormation"]=arenaLook;s["effects"]=fxMask;
                s["barMode"]=barMode;s["bloom"]=bloom;s["colourScheme"]=colorScheme;
                s["performerFormation"]=performers.Formation;s["performerSolo"]=performers.Solo;
                s["performerTracking"]=performers.Tracking?1:0;s["performerSpots"]=performers.Enabled?1:0;
                return look;
            }
        }
        internal int ActiveFocus {get; private set;}=-1;
        internal void TakeFocus(int id)
        {
            if(id<0 || id>=FocusLooks.Count)return;
            lock(Gate)
            {
                var next=CaptureLook();
                next.LoadFocusSettings(id);
                next.program[0]=0;
                for(int n=0;n<21;n++)next.spectrum[n]=FocusLooks.Mix(id,n);
                for(int n=0;n<32;n++)next.conductor[n]=FocusLooks.Control(id,n);
                // Grand master gate and motion hold remain under operator control.
                next.conductor[0]=(next.conductor[0]&63)|(conductor[0]&192);
                for(int n=0;n<4;n++)next.influence[n]=FocusLooks.Influence(id,n);
                ApplyLook(next,true,true,BeatAt(clock.Elapsed.TotalSeconds));
                ActiveFocus=id;
            }
        }

        public void ApplyLook(LookFile look)
        {
            ApplyLook(look,false,false,0);
        }

        public void RecallStageLook(LookFile look)
        {
            ApplyLook(look,true,false,0);
        }

        internal bool SameLighting(LookFile look)
        {
            if(look==null)return false;
            var s=look.settings;
            lock(Gate)
            {
                for(int n=0;n<fieldNames.Length;n++)
                    if(values[10+n]!=s[fieldNames[n]])return false;
                for(int i=0;i<ensembleRows.Length;i++)if(ensembleRows[i]!=(look.ensembleRows==null?0:look.ensembleRows[i]))return false;
                for(int i=0;i<fixtureRows.Length;i++)if(fixtureRows[i]!=(look.fixtureRows==null?0:look.fixtureRows[i]))return false;
                for(int i=0;i<patch.Length;i++)
                    if(patch[i]!=(look.patch==null?ProgrammerChannels.PatchDefault(i):look.patch[i]))return false;
                if(look.program==null)
                {
                    if(program[0]!=0)return false;
                }
                else for(int i=0;i<program.Length;i++)if(program[i]!=look.program[i])return false;
                if(look.influence!=null)
                    for(int i=0;i<influence.Length;i++)if(look.influence[i]!=influence[i])return false;
                if(look.conductor!=null)
                    for(int i=0;i<32;i++)if(look.conductor[i]!=conductor[i])return false;
                if(look.spectrum!=null)
                    for(int i=0;i<spectrum.Length;i++)if(look.spectrum[i]!=spectrum[i])return false;
                return values[28]==s["orbit"] && values[29]==s["orbitPeriod"] && values[30]==s["orbitDepth"]
                    && arenaDensity==s["extraBeams"] && arenaLook==s["beamFormation"] && fxMask==s["effects"]
                    && barMode==s["barMode"] && bloom==s["bloom"] && colorScheme==s["colourScheme"];
            }
        }

        void ApplyLook(LookFile look,bool keepPerformance,bool fade,double beat)
        {
            look.Validate();
            lock(Gate)
            {
                var s=look.settings;
                if(look.ensembleRows==null)Array.Clear(ensembleRows,0,ensembleRows.Length);
                else Array.Copy(look.ensembleRows,ensembleRows,ensembleRows.Length);
                if(look.fixtureRows==null)Array.Clear(fixtureRows,0,fixtureRows.Length);
                else Array.Copy(look.fixtureRows,fixtureRows,fixtureRows.Length);
                for(int i=0;i<patch.Length;i++)patch[i]=look.patch==null?ProgrammerChannels.PatchDefault(i):look.patch[i];
                if(look.program!=null)Array.Copy(look.program,program,program.Length);
                else if(!keepPerformance)Array.Copy(ProgrammerChannels.Defaults(),program,program.Length);
                else program[0]=0;
                ActiveFocus=-1;
                tourActive=tourFinished=false;pendingPad=pendingStack=-1;pendingStage=null;liveStage=-1;flashUntil=-1;
                if(fade && values[27]==0)transition.Begin(values,beat);
                else transition.Clear();
                for(int n=0;n<fieldNames.Length;n++)values[10+n]=s[fieldNames[n]];
                values[28]=s["orbit"];values[29]=s["orbitPeriod"];values[30]=s["orbitDepth"];
                arenaDensity=s["extraBeams"];arenaLook=s["beamFormation"];fxMask=s["effects"];
                barMode=s["barMode"];bloom=s["bloom"];colorScheme=s["colourScheme"];
                if(look.influence!=null) Array.Copy(look.influence,influence,influence.Length);
                else if(!keepPerformance) for(int i=0;i<influence.Length;i++)influence[i]=100;
                if(look.conductor!=null || !keepPerformance)
                {
                    Array.Copy(look.conductor??ConductorDefault,conductor,32);
                    poseWord=EncodePose(look.poseClock);
                }
                if(look.spectrum!=null) Array.Copy(look.spectrum,spectrum,spectrum.Length);
                else if(!keepPerformance)
                {
                    Array.Copy(SpectrumDefault,spectrum,spectrum.Length);
                    spectrum[7]=0; // Older saved files retain their programmed shape/timing.
                }
                currentPad=values[10];
                if(!keepPerformance)
                {
                    draftTempo=values[6]=s["bpm"];
                    performers.SetFormation(s["performerFormation"]);performers.SetSolo(s["performerSolo"]);
                    performers.SetTracking(s["performerTracking"]==1);performers.Enable(s["performerSpots"]==1);
                    origin=clock.Elapsed.TotalSeconds;beatAtOrigin=0;lastTap=-100;tapCount=0;
                }
            }
        }
    }
}

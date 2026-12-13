using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using VRC.Udon;
using VRC.SDKBase;
using Object=UnityEngine.Object;

namespace PrismLive.Rehearsal.Editor
{
    // Works with both the namespaced portable package and the rehearsal project's Udon programs.
    public sealed class PrismSaveVenueLook : EditorWindow
    {
        const string Key="Prism.StageLook.Memory.v1";
        const string Format="Prism Live lighting preset";
        const string Menu="GameObject/ArmoniaWorldLight/現在の照明と配置をプレハブ保存";
        [DataContract] sealed class Look
        {
            [DataMember] public string format;
            [DataMember] public int version;
            [DataMember] public Dictionary<string,int> settings;
            [DataMember(EmitDefaultValue=false)] public int[] influence;
            [DataMember(EmitDefaultValue=false)] public int[] spectrum;
            [DataMember(EmitDefaultValue=false)] public int[] conductor;
            [DataMember(EmitDefaultValue=false)] public int[] program;
            [DataMember(EmitDefaultValue=false)] public int[] patch;
            [DataMember(EmitDefaultValue=false)] public byte[] fixtureRows;
            [DataMember(EmitDefaultValue=false)] public byte[] ensembleRows;
            [DataMember(EmitDefaultValue=false)] public bool blackout;
            [DataMember(EmitDefaultValue=false)] public double beat;
            [DataMember(EmitDefaultValue=false)] public double poseClock;
        }
        struct Field
        {
            public string json,manual,live; public int lo,hi;
            public Field(string j,string m,string l,int low,int high){json=j;manual=m;live=l;lo=low;hi=high;}
        }
        static readonly string[] MixFields={"motionInfluence","apertureInfluence","membraneInfluence","haloInfluence"};
        static readonly Field[] Fields={
            new Field("bpm","bpm","outBpm",40,240),new Field("cue","cue","outCue",0,5),
            new Field("target","target","outTarget",0,5),new Field("motion","motion","outMotion",0,4),
            new Field("level","level","outLevel",0,100),new Field("beamWidth","width","outWidth",0,100),
            new Field("movementSpeed","speed","outSpeed",0,100),new Field("palette","palette","outPalette",0,5),
            new Field("laserCountMode","laser","outLaser",0,4),new Field("mirrorBall","ball","outBall",0,2),
            new Field("widthNoise","noise","outNoise",0,2),new Field("fog","fog","outFog",0,2),
            new Field("minimumWidth","customLow","outMin",0,100),new Field("maximumWidth","customHigh","rawMax",0,100),
            new Field("membrane","customFill","rawFill",0,100),new Field("shape","customShape","outShape",0,12),
            new Field("division","customDivision","outDivision",0,3),new Field("colourNoise","customColorNoise","outColorNoise",0,100),
            new Field("orbit","dance","outDance",0,4),new Field("orbitPeriod","turn","outTurn",0,3),
            new Field("orbitDepth","depth","rawDepth",0,100),new Field("extraBeams","manualArenaDensity","outArenaDensity",0,3),
            new Field("beamFormation","manualArenaPattern","outArenaPattern",0,5),new Field("effects","manualFx","outFx",0,15),
            new Field("barMode","manualBarMode","outBarMode",0,3),new Field("bloom","manualBloom","rawBloom",0,100),
            new Field("colourScheme","manualColorScheme","outColorScheme",0,3)
        };
        static readonly int[] Formations={1,2,3,5};
        GameObject selected;
        string path="", message="";
        int choice;
        [MenuItem(Menu,false,23)]
        static void Open()
        {
            var w=GetWindow<PrismSaveVenueLook>(false,"舞台プリセットの保存");
            w.selected=Selection.activeGameObject;w.minSize=new Vector2(480,260);w.Show();
        }
        void OnGUI()
        {
            EditorGUILayout.Space();
            selected=(GameObject)EditorGUILayout.ObjectField("保存する舞台・照明一式",selected,typeof(GameObject),true);
            if(EditorApplication.isPlaying){
                EditorGUILayout.HelpBox("会場卓または配信卓のムービング幅とレーザーの開き幅を別々に記録します。再生を止めてから、配置と一緒に保存します。",MessageType.Info);
                if(GUILayout.Button("現在の点灯状態を記録",GUILayout.Height(32)))Try(()=>{Capture(selected);message="照明を記録しました。再生を止め、編集モードで同じ舞台を選んでください。";});
            } else {
                choice=EditorGUILayout.Popup("開始時の照明",choice,new[]{"選んだプレハブの設定","Windows卓のプリセット","Play中に記録した照明"});
                if(choice==1){
                    EditorGUILayout.BeginHorizontal();
                    path=EditorGUILayout.TextField("設定ファイル",path);
                    if(GUILayout.Button("参照",GUILayout.Width(56))){var next=EditorUtility.OpenFilePanel("照明設定を選択","","json");if(next.Length>0)path=next;}
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.HelpBox("舞台のルートを選択します。灯体・投射面・卓の配置と照明設定を、新しいプレハブに保存します。",MessageType.Info);
                using(new EditorGUI.DisabledScope(!selected || (choice==1 && !File.Exists(path)) || (choice==2 && SessionState.GetString(Key,"").Length==0)))
                    if(GUILayout.Button("新しいプレハブに保存",GUILayout.Height(32))){
                        var dst=EditorUtility.SaveFilePanelInProject("新しい舞台プリセット",selected.name+" Custom","prefab","保存先を選んでください。");
                        if(dst.Length>0)Try(()=>{var asset=Save(selected,choice==2?Key:choice==1?path:"",dst);EditorGUIUtility.PingObject(asset);message="保存しました　"+dst;});
                    }
            }
            if(message.Length>0)EditorGUILayout.HelpBox(message,MessageType.None);
        }
        void Try(Action action){try{action();}catch(Exception e){message=e.Message;}}
        static DataContractJsonSerializer Codec(){return new DataContractJsonSerializer(typeof(Look),new DataContractJsonSerializerSettings{UseSimpleDictionaryFormat=true});}

        public static void Capture(GameObject source)
        {
            if(!EditorApplication.isPlaying || !source)throw new InvalidOperationException("Play中に、照明卓を含む舞台ルートを選択してください。");
            var desks=source.GetComponentsInChildren<UdonBehaviour>(true).Where(b=>{
                var program=b.programSource as UdonSharpProgramAsset;
                return program && program.sourceCsScript && program.sourceCsScript.GetClass()?.Name=="PrismDesk";
            }).ToArray();
            if(desks.Length!=1 || !desks[0].HasDoneStart)throw new InvalidOperationException("動作中の照明卓を1台含むルートを選んでください。");
            var live=desks[0];
            var s=Fields.ToDictionary(f=>f.json,f=>(int)live.GetProgramVariable(f.live));
            int flags=(int)live.GetProgramVariable("outSpotFlags");
            s["performerFormation"]=(flags>>1)&3;s["performerSolo"]=(flags>>3)&7;
            s["performerTracking"]=(flags>>6)&1;s["performerSpots"]=(flags>>7)&1;
            var look=new Look{format=Format,version=1,settings=s,blackout=(bool)live.GetProgramVariable("outBlackout")};
            bool received=(bool)live.GetProgramVariable("externalMode") && ((bool)live.GetProgramVariable("videoLive") || (bool)live.GetProgramVariable("videoHold"));
            look.influence=MixFields.Select(field=>received ? 100 : (int)live.GetProgramVariable(field)).ToArray();
            var bank=live.GetProgramVariable("outMix") as int[];
            if(bank!=null) look.spectrum=(int[])bank.Clone();
            var controls=live.GetProgramVariable("outConductor") as int[];
            if(controls!=null) look.conductor=(int[])controls.Clone();
            if(live.GetProgramVariable("outProgram") is int[] motion)look.program=(int[])motion.Clone();
            if(live.GetProgramVariable("outEnsembleRows") is byte[] en)look.ensembleRows=(byte[])en.Clone();
            if(live.GetProgramVariable("outFixtureRows") is byte[] rows)look.fixtureRows=(byte[])rows.Clone();
            if(live.GetProgramVariable("outPatch") is int[] address)look.patch=(int[])address.Clone();
            double pose=(double)live.GetProgramVariable(received ? "videoPoseClock" : "manualPoseClock");
            look.poseClock=(pose%256d+256d)%256d;
            double baseBeat=(double)live.GetProgramVariable("beatBase");
            double stamp=(double)live.GetProgramVariable("beatStamp");
            double elapsed=(Networking.GetServerTimeInSeconds()-stamp)*s["bpm"]/60d;
            look.beat=(baseBeat+elapsed)%65536d;
            if(look.beat<0d)look.beat+=65536d;
            using(var ms=new MemoryStream()){Codec().WriteObject(ms,look);SessionState.SetString(Key,Encoding.UTF8.GetString(ms.ToArray()));}
        }

        public static GameObject SaveCaptured(GameObject source,string targetPath) { return Save(source,Key,targetPath); }

        public static GameObject Save(GameObject source,string lookFile,string targetPath)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !source)throw new InvalidOperationException("編集モードで舞台ルートを選んでください。");
            string target=Path.GetFullPath(targetPath);
            string assetRoot=Path.GetFullPath(Application.dataPath)+Path.DirectorySeparatorChar;
            if(!target.StartsWith(assetRoot,StringComparison.OrdinalIgnoreCase)||!targetPath.StartsWith("Assets/",StringComparison.Ordinal)||
                !targetPath.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)||File.Exists(target)||AssetDatabase.LoadMainAssetAtPath(targetPath))
                throw new IOException("Assets内の新しい .prefab ファイル名を指定してください。");
            Look look=null;
            if(!string.IsNullOrEmpty(lookFile))
            {
                if(lookFile!=Key && new FileInfo(lookFile).Length>32768)throw new InvalidDataException("照明設定のファイルサイズが大きすぎます。");
                byte[] bytes=lookFile==Key?Encoding.UTF8.GetBytes(SessionState.GetString(Key,"")):File.ReadAllBytes(lookFile);
                using(var stream=new MemoryStream(bytes))look=(Look)Codec().ReadObject(stream);
                Validate(look);
            }
            var clone=Object.Instantiate(source);
            try{
                if(PrefabUtility.IsOutermostPrefabInstanceRoot(clone))
                    PrefabUtility.UnpackPrefabInstance(clone,PrefabUnpackMode.OutermostRoot,InteractionMode.AutomatedAction);
                clone.name=Path.GetFileNameWithoutExtension(targetPath);
                clone.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var proxies=clone.GetComponentsInChildren<UdonSharpBehaviour>(true);
                var desk=proxies.SingleOrDefault(b=>b.GetType().Name=="PrismDesk");
                if(!desk)throw new ArgumentException("舞台ルートにはPrism照明卓が1台必要です。");
                if(look!=null){
                    var s=look.settings;
                    var config=new SerializedObject(desk);
                    foreach(var entry in Fields) Int(config,entry.manual,s[entry.json]);
                    for(int i=0;i<MixFields.Length;i++)Int(config,MixFields[i],look.influence==null?100:look.influence[i]);
                    var mix=config.FindProperty("mixSettings");
                    if(mix!=null)
                    {
                        int[] values={100,100,100,100,100,100,0,0,60,8,8,12,4,0,0,0,100,0,70,35,55,100};
                        if(look.spectrum!=null)Array.Copy(look.spectrum,values,look.spectrum.Length);
                        mix.arraySize=values.Length;
                        for(int i=0;i<values.Length;i++) mix.GetArrayElementAtIndex(i).intValue=values[i];
                    }
                    var controls = config.FindProperty("conductor");
                    if (controls != null)
                    {
                        int[] values = look.conductor ?? ConductorChannels.Defaults();
                        controls.arraySize = values.Length;
                        for (int i=0;i<values.Length;i++) controls.GetArrayElementAtIndex(i).intValue=values[i];
                    }
                    else if (look.conductor != null) throw new InvalidDataException("この照明卓は Conductor プリセットに対応していません。");
                    WriteArray(config,"program",look.program,ProgrammerChannels.Defaults());
                    WriteArray(config,"patch",look.patch,ProgrammerChannels.PatchDefaults());
                    var en=look.ensembleRows??new byte[EnsembleChannels.Length];
                    WriteArray(config,"ensembleRows",Array.ConvertAll(en,value=>(int)value),new int[EnsembleChannels.Length]);
                    var rows=look.fixtureRows??new byte[238];
                    WriteArray(config,"fixtureRows",Array.ConvertAll(rows,value=>(int)value),new int[238]);
                    Int(config,"manualSpotFlags",(s["performerSpots"]<<7)|(s["performerTracking"]<<6)|(s["performerSolo"]<<3)|(s["performerFormation"]<<1));
                    Int(config,"performerId",-1);
                    config.FindProperty("manualBeatBase").doubleValue=look.beat;
                    config.FindProperty("manualPoseClock").doubleValue=look.poseClock;
                    config.FindProperty("blackout").boolValue=look.blackout;
                    config.FindProperty("externalMode").boolValue=false;
                    config.FindProperty("tourRunning").boolValue=false;
                    config.ApplyModifiedPropertiesWithoutUndo();
                    Commit(desk);
                    // UdonSharp's proxy copy can omit a synchronized array override on a newly
                    // instantiated prefab. Persist the complete mixer in the actual world heap.
                    SaveHeapArray(config,desk,"mixSettings");
                    SaveHeapArray(config,desk,"conductor");
                    SaveHeapArray(config,desk,"program");
                    SaveHeapArray(config,desk,"patch");
                    var bytes=look.fixtureRows??new byte[238];
                    var backing=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
                    if(!backing.publicVariables.TrySetVariableValue("ensembleRows",en)){
                        backing.publicVariables.RemoveVariable("ensembleRows");
                        if(!backing.publicVariables.TryAddVariable(new VRC.Udon.Common.UdonVariable<byte[]>("ensembleRows",en)))throw new InvalidDataException("灯種グループを保存できませんでした");
                    }
                    if(!backing.publicVariables.TrySetVariableValue("fixtureRows",bytes))
                    {
                        backing.publicVariables.RemoveVariable("fixtureRows");
                        if(!backing.publicVariables.TryAddVariable(new VRC.Udon.Common.UdonVariable<byte[]>("fixtureRows",bytes)))
                            throw new InvalidDataException("個別灯体データを保存できませんでした");
                    }
                    ((ISerializationCallbackReceiver)backing).OnBeforeSerialize();
                    EditorUtility.SetDirty(backing);
                    if(PrefabUtility.IsPartOfPrefabInstance(backing))PrefabUtility.RecordPrefabInstancePropertyModifications(backing);
                }
                foreach(var b in proxies.Where(c=>c.GetType().Name=="PrismRig"||c.GetType().Name=="PrismArenaRig"))RebindMounts(b);
                var asset=PrefabUtility.SaveAsPrefabAsset(clone,targetPath,out bool ok);
                if(!ok || !asset)throw new IOException("プレハブを保存できませんでした。");
                return asset;
            }finally{Object.DestroyImmediate(clone);}
        }
        static void WriteArray(SerializedObject config,string name,int[] saved,int[] defaults)
        {
            var field=config.FindProperty(name);
            if(field==null)
            {
                if(saved!=null)throw new InvalidDataException("この卓に保存項目がありません　"+name);
                return;
            }
            var values=saved??defaults;
            field.arraySize=values.Length;
            for(int i=0;i<values.Length;i++)field.GetArrayElementAtIndex(i).intValue=values[i];
        }
        static void SaveHeapArray(SerializedObject config,UdonSharpBehaviour desk,string name)
        {
            var field = config.FindProperty(name);
            if (field == null) return;
            var values = new int[field.arraySize];
            for (int i=0;i<values.Length;i++) values[i] = field.GetArrayElementAtIndex(i).intValue;
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
            var table = backing.publicVariables;
            if (!table.TrySetVariableValue(name,values))
            {
                table.RemoveVariable(name);
                if (!table.TryAddVariable(new VRC.Udon.Common.UdonVariable<int[]>(name,values)))
                    throw new InvalidDataException("照明設定をUdonに保存できませんでした。 "+name);
            }
            EditorUtility.SetDirty(backing);
            if (PrefabUtility.IsPartOfPrefabInstance(backing)) PrefabUtility.RecordPrefabInstancePropertyModifications(backing);
        }

        static void Int(SerializedObject config,string field,int value){
            var item=config.FindProperty(field);
            if(item==null)throw new InvalidDataException("照明卓に保存項目がありません　"+field);
            item.intValue=value;
        }
        static void Validate(Look look){
            if(look==null||look.format!=Format||look.version!=1||look.settings==null||look.settings.Count!=31)throw new InvalidDataException("Prism Live形式の照明プリセット v1 を選んでください。");
            var s=look.settings;
            if(look.influence!=null && (look.influence.Length!=4 || look.influence.Any(v=>v<0 || v>100)))throw new InvalidDataException("影響度の範囲を確認してください。");
            if(look.spectrum!=null)
            {
                int[] high={100,100,100,100,100,100,8,2,100,64,64,64,64,4,100,4,100,4,100,100,100,100};
                if(look.spectrum.Length!=17 && look.spectrum.Length!=high.Length)throw new InvalidDataException("灯種ミキサーの項目数を確認してください。");
                for(int i=0;i<look.spectrum.Length;i++)
                    if(look.spectrum[i]<(i==9||i==11?1:0)||look.spectrum[i]>high[i])
                        throw new InvalidDataException("灯種ミキサーの範囲を確認してください。");
            }
            if (look.conductor != null)
            {
                if (look.conductor.Length != ConductorChannels.Count) throw new InvalidDataException("Conductor の項目数を確認してください。");
                for (int i=0;i<look.conductor.Length;i++)
                    if (ConductorChannels.Limit(i,look.conductor[i]) != look.conductor[i])
                        throw new InvalidDataException("Conductor の範囲を確認してください。 "+i);
            }
            if(look.program!=null && (look.program.Length!=ProgrammerChannels.Count ||
                look.program.Where((v,i)=>v!=ProgrammerChannels.Clamp(i,v)).Any()))throw new InvalidDataException("ムービング設定の範囲を確認してください。");
            if(look.ensembleRows!=null && !EnsembleChannels.Valid(look.ensembleRows))throw new InvalidDataException("灯種グループの範囲を確認してください");
            if(look.fixtureRows!=null)
            {
                var rows=look.fixtureRows;
                if(rows.Length!=238)throw new InvalidDataException("個別灯体の数を確認してください");
                for(int i=0;i<238;i+=7)if(rows[i]>15 || rows[i+1]>180 || rows[i+2]>180 || rows[i+6]>100)
                    throw new InvalidDataException("個別灯体の位置・光量を確認してください");
            }
            if(look.patch!=null && !ProgrammerChannels.ValidPatch(look.patch))throw new InvalidDataException("灯体指定の範囲を確認してください。");
            if(double.IsNaN(look.poseClock)||double.IsInfinity(look.poseClock)||look.poseClock<0||look.poseClock>=256d)throw new InvalidDataException("保存したムービング位相が範囲外です。");
            if(double.IsNaN(look.beat)||double.IsInfinity(look.beat)||look.beat<0||look.beat>=65536d)throw new InvalidDataException("拍の位置が範囲外です。");
            foreach(var f in Fields)if(!s.TryGetValue(f.json,out int v)||v<f.lo||v>f.hi)throw new InvalidDataException("設定値の範囲　"+f.json);
            if(!s.ContainsKey("performerFormation")||!s.ContainsKey("performerSolo")||!s.ContainsKey("performerTracking")||!s.ContainsKey("performerSpots"))throw new InvalidDataException("出演者の設定が必要です。");
            int group=s["performerFormation"];
            if(group<0||group>3||s["performerSolo"]<0||s["performerSolo"]>Formations[group]||s["performerTracking"]<0||s["performerTracking"]>1||
                s["performerSpots"]<0||s["performerSpots"]>1||s["minimumWidth"]>s["maximumWidth"]||s["bloom"]%5!=0)throw new InvalidDataException("出演者または光学設定の組み合わせを確認してください。");
        }
        static void RebindMounts(UdonSharpBehaviour b)
        {
            var cfg=new SerializedObject(b);
            bool bank=b.GetType().Name=="PrismArenaRig";
            var reference=cfg.FindProperty(bank?"pivots":"moverRenderers");
            var coords=cfg.FindProperty(bank?"origins":"nativeOrigins");
            for(int i=0;i<coords.arraySize;i++){
                var c=reference.GetArrayElementAtIndex(bank?i:5*i).objectReferenceValue as Component;
                if(!c)throw new InvalidDataException("灯体の参照が未設定です。");
                var mount=c.transform;
                if(!bank){
                    // A fixture may have been parented to a custom truss in the venue.
                    while(mount && mount!=b.transform && !mount.GetComponents<UdonSharpBehaviour>()
                        .Any(proxy=>proxy && proxy.GetType().Name=="VRStageLighting_AudioLink_Static"))
                        mount=mount.parent;
                    if(!mount || mount==b.transform)throw new InvalidDataException("ムービングの取付位置を確認してください。");
                }
                coords.GetArrayElementAtIndex(i).vector3Value=bank ? mount.localPosition : b.transform.InverseTransformPoint(mount.position);
            }
            cfg.ApplyModifiedPropertiesWithoutUndo();Commit(b);
        }
        static void Commit(UdonSharpBehaviour b){
            UdonSharpEditorUtility.CopyProxyToUdon(b);EditorUtility.SetDirty(b);
            var backing=UdonSharpEditorUtility.GetBackingUdonBehaviour(b);
            if(backing)EditorUtility.SetDirty(backing);
            if(PrefabUtility.IsPartOfPrefabInstance(b)){
                PrefabUtility.RecordPrefabInstancePropertyModifications(b);
                if(backing)PrefabUtility.RecordPrefabInstancePropertyModifications(backing);
            }
        }
    }
}

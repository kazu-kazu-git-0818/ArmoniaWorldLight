using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ExecutorLayoutAcceptance
{
    static void Check(bool value,string why){if(!value)throw new InvalidDataException("Executor venue defaults: "+why);}
    public static void Run()
    {
        const string dir="QA/CueLab/Executors";
        Directory.CreateDirectory(dir);
        var logs=new List<string>();
        string temp="Library/ExecutorVenueRoundtrip.awlexec.json";
        foreach(var path in Directory.GetFiles("Presets/ExecutorLayouts","*.awlexec.json"))
        {
            var input=ExecutorLayoutFile.Read(path);
            input.Write(temp);
            var reopened=ExecutorLayoutFile.Read(temp);
            Check(reopened.actions.SequenceEqual(input.actions) && reopened.labels.SequenceEqual(input.labels),path);
            logs.Add("File roundtrip "+Path.GetFileName(path));
        }
        var show=ExecutorLayoutFile.Read("Presets/ExecutorLayouts/歌とサビ.awlexec.json");
        for(int i=0;i<PrismVenueWorlds.Ids.Length;i++)
        {
            var scene=EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(i));
            string venue=scene.name;
            var panel=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<ConductorPanel>(true)).Single();
            var plot=ExecutorRigPlot.Read(panel);
            Check(plot.present.Count(x=>x)==34,scene.name+" missing heads "+string.Join(",",Enumerable.Range(1,34).Where(n=>!plot.present[n])));
            Check(plot.world.Skip(1).Distinct().Count()==34,scene.name+" duplicate mount positions");
            var baseline=ExecutorLayoutFile.FromPanel(panel);
            string invalid=show.Encode().Replace("134,","135,");
            bool rejected=false;
            try {ExecutorVenueWindow.Apply(panel,ExecutorLayoutFile.Decode(invalid));}catch(InvalidDataException){rejected=true;}
            Check(rejected && ExecutorLayoutFile.FromPanel(panel).actions.SequenceEqual(baseline.actions),"invalid mapping changed the venue");
            ExecutorVenueWindow.Apply(panel,show);
            var persisted=ExecutorLayoutFile.FromPanel(panel);
            Check(persisted.actions.SequenceEqual(show.actions) && persisted.labels.SequenceEqual(show.labels),"apply");
            string copy="Assets/__CueLab_ExecutorAcceptance_"+scene.name+".unity";
            if(File.Exists(copy))throw new IOException("QA scene path in use: "+copy);
            try
            {
                Check(EditorSceneManager.SaveScene(scene,copy,true),"saving independent scene copy");
                var sample=EditorSceneManager.OpenScene(copy);
                var read=sample.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<ConductorPanel>(true)).Single();
                var back=ExecutorLayoutFile.FromPanel(read);
                Check(back.actions.SequenceEqual(show.actions) && back.labels.SequenceEqual(show.labels),"persisted scene values");
                var heap=UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(read).publicVariables;
                Check(heap.TryGetVariableValue("executorDefaults",out int[] numbers) && numbers.SequenceEqual(show.actions),"Udon scene fixture assignments");
                Check(heap.TryGetVariableValue("executorLabels",out string[] names) && names.SequenceEqual(show.labels),"Udon scene operator labels");
                logs.Add(venue+" 34 mapped physical heads. Separate scene copy closed and reopened; all 16 proxy and serialized Udon actions and labels exact.");
            }
            finally
            {
                var original=EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(i));
                var restored=original.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<ConductorPanel>(true)).Single();
                var unchanged=ExecutorLayoutFile.FromPanel(restored);
                Check(unchanged.actions.SequenceEqual(baseline.actions) && unchanged.labels.SequenceEqual(baseline.labels),"source scene changed "+venue);
                UnityEditor.AssetDatabase.DeleteAsset(copy);
            }
        }
        File.WriteAllLines(dir+"/UnityLayout.txt",new[]{"PASS editable venue defaults, shared file validation, original venue scenes preserved."}.Concat(logs));
    }
}
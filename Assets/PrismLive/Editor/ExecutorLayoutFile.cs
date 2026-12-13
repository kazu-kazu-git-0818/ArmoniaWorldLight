using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Shared interchange contract with the standalone console; scene-local defaults
// and each operator's personal playback page can use the same file.
internal sealed class ExecutorLayoutFile
{
    internal const string Format = "ArmoniaWorldLight.Executors";
    internal const string Extension = ".awlexec.json";
    internal int[] actions;
    internal string[] labels;

    internal static ExecutorLayoutFile FromPanel(ConductorPanel panel)
    {
        var result = new ExecutorLayoutFile
        {
            actions = (int[])panel.executorDefaults.Clone(),
            labels = panel.executorLabels == null ? new string[16] : (string[])panel.executorLabels.Clone()
        };
        for (int i = 0; i < result.labels.Length; i++)
            if (result.labels[i] == null) result.labels[i] = "";
        result.Validate();
        return result;
    }

    internal void Validate()
    {
        if (actions == null || actions.Length != 16 || labels == null || labels.Length != 16)
            throw new InvalidDataException("A/B 各8キー、計16件が必要です。");
        for (int i = 0; i < actions.Length; i++)
        {
            int a = actions[i];
            if (!(a >= 0 && a <= 14 || a >= 101 && a <= 134
                || a >= 201 && a <= 230 || a >= 241 && a <= 264 || a >= 301 && a <= 305 || a >= 311 && a <= 316))
                throw new InvalidDataException("未対応の操作番号 " + a);
            string label = labels[i];
            if (label == null || label.Length > 24 || label.Any(char.IsControl))
                throw new InvalidDataException("キー名は改行を含まない24文字以内です。");
        }
    }

    internal string Encode()
    {
        Validate();
        return JsonConvert.SerializeObject(new { format=Format, version=1, actions, labels }, Formatting.Indented);
    }

    internal static ExecutorLayoutFile Decode(string source)
    {
        if (source.Length > 32768) throw new InvalidDataException("割り当てファイルのサイズを確認してください。");
        var data = JObject.Parse(source, new JsonLoadSettings { DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error });
        if ((string)data["format"] != Format || data["version"]?.Type != JTokenType.Integer || (int)data["version"] != 1)
            throw new InvalidDataException("対応する照明卓の割り当てファイルを選んでください。");
        var a = data["actions"] as JArray;
        var labels = data["labels"] as JArray;
        if (a == null || a.Count != 16 || a.Any(x => x.Type != JTokenType.Integer)
            || labels == null || labels.Count != 16 || labels.Any(x => x.Type != JTokenType.String))
            throw new InvalidDataException("操作番号またはキー名の配列が不正です。");
        var result = new ExecutorLayoutFile {actions=a.Values<int>().ToArray(), labels=labels.Values<string>().ToArray()};
        result.Validate();
        return result;
    }

    internal static ExecutorLayoutFile Read(string path)
    {
        if (new FileInfo(path).Length > 32768) throw new InvalidDataException("割り当てファイルが大きすぎます。");
        return Decode(File.ReadAllText(path,Encoding.UTF8));
    }

    internal void Write(string path)
    {
        string full = Path.GetFullPath(path);
        if (!full.EndsWith(Extension,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(Extension + " のファイル名を指定してください。");
        string json = Encode();
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        string tmp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp,json,new UTF8Encoding(false));
            if (File.Exists(full)) File.Replace(tmp,full,null);
            else File.Move(tmp,full);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}
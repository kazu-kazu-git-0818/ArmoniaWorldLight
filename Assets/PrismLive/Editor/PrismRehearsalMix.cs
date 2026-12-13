using System;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Udon;

// The rehearsal desk sends the same input to the live world program as its physical faders.
internal sealed class PrismRehearsalMix
{
    static readonly string[] Fields = { "motionInfluence", "apertureInfluence", "membraneInfluence", "haloInfluence" };
    static readonly string[] Labels = { "ムービング軌道", "レーザー開閉", "レーザー光膜", "ブルーム" };
    static readonly string[] Recipes = { "標準", "やわらか", "輪郭くっきり" };
    static readonly int[,] RecipeValues = { {100,100,100,100}, {48,58,82,70}, {90,100,18,28} };
    readonly int[] current = new int[4];
    readonly int[] pending = { -1, -1, -1, -1 };
    double nextSend;
    UdonBehaviour lastDesk;
    const string FoldoutKey = "PrismAtelier.Rehearsal.ShowInfluence";

    internal void Draw(UdonBehaviour desk, bool ready, bool external, string venue)
    {
        bool expanded = SessionState.GetBool(FoldoutKey, true);
        bool nextExpanded = EditorGUILayout.Foldout(expanded, "演出の影響度", true);
        if (nextExpanded != expanded)
        {
            expanded = nextExpanded;
            SessionState.SetBool(FoldoutKey, expanded);
        }
        if (!expanded) return;
        if (lastDesk != desk || !ready || external)
            for (int i = 0; i < pending.Length; i++) pending[i] = -1;
        lastDesk = desk;
        if (!ready || external)
        {
            EditorGUILayout.HelpBox(external ? "配信卓が送出中です。手動で試すには「会場卓を使う」を押してください。" : "会場を再生すると、この画面から照明を操作できます。", MessageType.Info);
            return;
        }

        int match = -1;
        for (int recipe = 0; recipe < Recipes.Length; recipe++)
        {
            bool equal = true;
            for (int channel = 0; channel < Fields.Length; channel++)
                equal &= desk.GetProgramVariable(Fields[channel]) is int value && value == RecipeValues[recipe, channel];
            if (equal) match = recipe;
        }
        int chosen = GUILayout.Toolbar(match, Recipes, EditorStyles.miniButton);
        if (chosen >= 0 && chosen != match)
        {
            for (int channel = 0; channel < Fields.Length; channel++)
            {
                pending[channel] = -1;
                Send(desk, channel, RecipeValues[chosen, channel]);
            }
        }
        double now = EditorApplication.timeSinceStartup;
        bool flush = GUIUtility.hotControl == 0 || now >= nextSend;
        bool sent = false;
        for (int i = 0; i < Fields.Length; i++)
        {
            object value = desk.GetProgramVariable(Fields[i]);
            if (!(value is int)) return;
            int actual = (int)value;
            int shown = pending[i] >= 0 ? pending[i] : actual;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(Labels[i], GUILayout.Width(106));
                int slide = Mathf.RoundToInt(GUILayout.HorizontalSlider(shown, 0f, 100f));
                int exact = Mathf.Clamp(EditorGUILayout.DelayedIntField(slide, GUILayout.Width(39)), 0, 100);
                GUILayout.Label("%", GUILayout.Width(16));
                if (exact != shown) pending[i] = exact;
                current[i] = pending[i] >= 0 ? pending[i] : actual;
            }
            if (pending[i] >= 0 && flush)
            {
                Send(desk, i, pending[i]); pending[i] = -1; sent = true;
            }
        }
        if (sent) nextSend = now + .10;
        using (new EditorGUILayout.HorizontalScope())
        {
            Slot("A", venue, desk); Slot("B", venue, desk);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("100%に戻す", EditorStyles.miniButton))
                desk.SendCustomEvent("_InfluenceReset");
        }
    }

    static void Send(UdonBehaviour desk, int channel, int percent)
    {
        desk.SetProgramVariable("requestInfluenceChannel", channel);
        desk.SetProgramVariable("requestInfluencePercent", percent);
        desk.SendCustomEvent("_SetInfluence");
    }

    void Slot(string name, string venue, UdonBehaviour desk)
    {
        string key = "PrismAtelier.Mix." + Application.dataPath + "." + venue + "." + name;
        if (GUILayout.Button(new GUIContent(name + " 記録", "この会場の4つの影響度を保存"), EditorStyles.miniButtonLeft))
            EditorPrefs.SetString(key, string.Join(",", current));
        string stored = EditorPrefs.GetString(key, "");
        var values = stored.Split(',');
        bool valid = values.Length == Fields.Length && values.All(s => int.TryParse(s, out int n) && n >= 0 && n <= 100);
        bool matches = valid && stored == string.Join(",", current);
        Color before = GUI.backgroundColor;
        if (matches) GUI.backgroundColor = new Color(.53f,.88f,.77f);
        using (new EditorGUI.DisabledScope(!valid))
            if (GUILayout.Button(new GUIContent("呼出", valid ? stored + " %" : "記録したあとに呼び出せます"), EditorStyles.miniButtonRight))
                for (int i = 0; i < Fields.Length; i++) Send(desk, i, int.Parse(values[i], CultureInfo.InvariantCulture));
        GUI.backgroundColor = before;
    }
}

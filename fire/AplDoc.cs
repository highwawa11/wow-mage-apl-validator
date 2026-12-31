// 火法 APL 文档：内置 12.2火v1.simc，支持编辑、校验与按行查找
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

static class AplDoc
{
    public static readonly string DefaultText = LoadEmbedded();

    static string LoadEmbedded()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream("FireApl.simc"))
            {
                if (s != null)
                {
                    using (var sr = new StreamReader(s, Encoding.UTF8))
                        return sr.ReadToEnd().Replace("\r\n", "\n").TrimEnd() + "\n";
                }
            }
        }
        catch { }
        try
        {
            string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "12.2火v1.simc");
            if (File.Exists(p)) return File.ReadAllText(p, Encoding.UTF8);
        }
        catch { }
        return "# 未找到内置 12.2火v1.simc\n";
    }

    public static Cfg Parse(string text, string src, out string err)
    {
        err = "";
        text = (text ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
        if (string.IsNullOrWhiteSpace(text)) { err = "APL 文本为空"; return null; }
        if (text[0] == '\uFEFF') text = text.Substring(1);
        var cfg = new Cfg();
        cfg.AplText = text;
        cfg.Src = src ?? "APL";
        var lines = text.Split('\n');
        var actions = new List<string>();
        foreach (string raw in lines)
        {
            string l = raw.Trim();
            if (l.StartsWith("actions")) actions.Add(l);
        }
        if (actions.Count == 0) { err = "APL 里没有 actions 行"; return null; }
        string[] need = new string[] {
            "run_action_list,name=ff_combustion", "run_action_list,name=sf_combustion",
            "run_action_list,name=ff_filler", "run_action_list,name=sf_filler",
            "actions.fireblast=", "actions.ff_combustion+=", "actions.sf_combustion+=",
            "actions.ff_filler+=", "actions.sf_filler+="
        };
        var missing = new List<string>();
        foreach (string n in need)
        {
            bool hit = false;
            foreach (string a in actions) if (a.IndexOf(n, StringComparison.Ordinal) >= 0) { hit = true; break; }
            if (!hit) missing.Add(n);
        }
        if (missing.Count > 0) err = "APL 缺少关键动作：" + string.Join("、", missing.ToArray());
        return cfg;
    }

    public static int FindLine(Cfg cfg, string needle)
    {
        if (cfg == null || string.IsNullOrEmpty(cfg.AplText)) return 0;
        string[] lines = cfg.AplText.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
            if (lines[i].IndexOf(needle, StringComparison.Ordinal) >= 0) return i + 1;
        return 0;
    }

    public static string GetLine(Cfg cfg, int line)
    {
        if (cfg == null || line <= 0) return "";
        string[] lines = cfg.AplText.Replace("\r", "").Split('\n');
        return line <= lines.Length ? lines[line - 1].Trim() : "";
    }
}
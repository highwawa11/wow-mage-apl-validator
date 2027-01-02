// 火法循环验证器 · S3（WinForms / CLI，C#5 兼容）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Theme
{
    public static readonly string UiFamilyName = PickFamily("Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑");
    public static readonly string MonoFamilyName = PickFamily("Consolas", "Courier New");
    static string PickFamily(params string[] names)
    {
        var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { foreach (var f in FontFamily.Families) have.Add(f.Name); } catch { }
        foreach (var n in names) if (have.Contains(n)) return n;
        try { return SystemFonts.MessageBoxFont.FontFamily.Name; } catch { }
        return FontFamily.GenericSansSerif.Name;
    }
    public static readonly Color Sky1 = Color.FromArgb(0xf4, 0xfb, 0xff);
    public static readonly Color Sky2 = Color.FromArgb(0xbe, 0xdd, 0xf3);
    public static readonly Color Panel = Color.White;
    public static readonly Color Line = Color.FromArgb(0xd9, 0xd9, 0xd9);
    public static readonly Color Fg = Color.FromArgb(0x26, 0x26, 0x26);
    public static readonly Color Dim = Color.FromArgb(0x6e, 0x6e, 0x6e);
    public static readonly Color Acc = Color.FromArgb(0x10, 0x7c, 0x41);
    public static readonly Color AccHover = Color.FromArgb(0x0c, 0x5f, 0x35);
    public static readonly Color OkC = Color.FromArgb(0x10, 0x7c, 0x41);
    public static readonly Color Bad = Color.FromArgb(0xc0, 0x00, 0x00);
    public static readonly Color Warn = Color.FromArgb(0x9c, 0x65, 0x00);
    public static readonly Color BadBg = Color.FromArgb(0xff, 0xc7, 0xce);
    public static readonly Color BadFg = Color.FromArgb(0x9c, 0x00, 0x06);
    public static readonly Color BorderBg = Color.FromArgb(0xff, 0xeb, 0x9c);
    public static readonly Color BorderFg = Color.FromArgb(0x9c, 0x65, 0x00);
    public static readonly Color SelBg = Color.FromArgb(0xdf, 0xf0, 0xe6);
    public static readonly Color HeadBg = Color.FromArgb(0xf2, 0xf2, 0xf2);
    public static readonly Color CtrlLine = Color.FromArgb(0xc8, 0xc8, 0xc8);

    public static Font Ui = new Font(UiFamilyName, 12F, FontStyle.Regular, GraphicsUnit.Pixel);
    public static Font UiB = new Font(UiFamilyName, 12F, FontStyle.Bold, GraphicsUnit.Pixel);
    public static Font Big = new Font(UiFamilyName, 23F, FontStyle.Bold, GraphicsUnit.Pixel);
    public static Font Title = new Font(UiFamilyName, 19F, FontStyle.Bold, GraphicsUnit.Pixel);
    public static Font Small = new Font(UiFamilyName, 11F, FontStyle.Regular, GraphicsUnit.Pixel);
    public static Font SmallB = new Font(UiFamilyName, 11F, FontStyle.Bold, GraphicsUnit.Pixel);
    public static Font Mono = new Font(MonoFamilyName, 12F, FontStyle.Regular, GraphicsUnit.Pixel);
}

static class Ids
{
    public const int Fireball = 133, Frostfire = 431044, Pyro = 11366, Flame = 2120, Meteor = 153561,
                     Scorch = 2948, FireBlast = 108853, Combust = 190319;
    public const int Heating = 48107, Hot = 48108, Hyper = 383874, Shimmer = 458964;

    public static readonly Dictionary<int, string> SpName = new Dictionary<int, string> {
        {Fireball, "fireball"}, {Frostfire, "frostfire"}, {Pyro, "pyro"}, {Flame, "flame"},
        {Meteor, "meteor"}, {Scorch, "scorch"}, {FireBlast, "fireblast"}, {Combust, "combust"} };

    public static readonly Dictionary<string, int> IdOf = new Dictionary<string, int> {
        {"fireball", Fireball}, {"frostfire", Frostfire}, {"pyro", Pyro}, {"flame", Flame},
        {"meteor", Meteor}, {"scorch", Scorch}, {"fireblast", FireBlast}, {"combust", Combust} };

    public static readonly Dictionary<string, string> Cn = new Dictionary<string, string> {
        {"fireball", "火球术"}, {"frostfire", "霜火箭"}, {"pyro", "炎爆术"}, {"flame", "烈焰风暴"},
        {"meteor", "流星"}, {"scorch", "灼烧"}, {"fireblast", "火焰冲击"}, {"combust", "燃烧"} };

    public static readonly Dictionary<string, string> En = new Dictionary<string, string> {
        {"fireball", "Fireball"}, {"frostfire", "Frostfire Bolt"}, {"pyro", "Pyroblast"}, {"flame", "Flamestrike"},
        {"meteor", "Meteor"}, {"scorch", "Scorch"}, {"fireblast", "Fire Blast"}, {"combust", "Combustion"} };

    // 参与判定的 7 个法术（燃烧只作为条件/冷却，不作为被判定施法行）
    public static readonly string[] CheckSp = new string[] { "fireball", "frostfire", "pyro", "flame", "meteor", "scorch", "fireblast", "combust" };
    public static readonly HashSet<string> CheckSet = new HashSet<string>(CheckSp);
    public static readonly HashSet<int> CastIds = new HashSet<int> { Fireball, Frostfire, Pyro, Flame, Meteor, Scorch, FireBlast, Combust };
    public static readonly HashSet<int> CoreDisplay = new HashSet<int> { Fireball, Frostfire, Pyro, Flame, Meteor, Scorch, FireBlast, Combust };
    public static readonly HashSet<int> AuraIds = new HashSet<int> { Heating, Hot, Combust, Hyper, Shimmer };

    public static string Name(string sp)
    {
        string c;
        return Cn.TryGetValue(sp ?? "", out c) ? c : (sp ?? "");
    }
    public static string Label(string sp)
    {
        string c, e;
        Cn.TryGetValue(sp ?? "", out c); En.TryGetValue(sp ?? "", out e);
        return c == null ? (sp ?? "") : c + " " + e;
    }
    public static string SpecLabel(string spec)
    {
        return spec == "frostfire" ? "霜火 Frostfire" : (spec == "sunfury" ? "日怒 Sunfury" : spec ?? "");
    }
}

class Pull
{
    public DateTime Start, End;
    public string Name = "";
    public int Enemies = 1;
    public double Dur { get { return (End - Start).TotalSeconds; } }
}

class RawCast
{
    public DateTime TStart, TSucc;
    public int Id;
    public long SeqStart, SeqSucc;
}

class Cast
{
    public int Id;
    public string Sp;
    public DateTime T;       // 施法成功时间
    public DateTime Start;   // 施法起点（读条技能为 begincast；瞬发为施法成功）
    public long Seq;
}

class AuraEv
{
    public DateTime T;
    public string Ev;
    public long Seq;
}

class State
{
    public DateTime T;
    public bool Heating, Hot, Comb, Hyper, Shimmer;
    public double CombRemain, CombCdRemain, MetCdRemain;
    public bool CombSoon, MetReady, ScorchExec, RecentScorchHeat;
}

class Row
{
    public int Pi;
    public string Sp, Name, Exp, Grade, Why, Prev, LineText, BorderAlt;
    public string Tag;      // 偏差分类标号，形如 "D3 无热力迸发仍打火焰冲击"（与奥法验证器一致）
    public DateTime T, Start;
    public long Seq;
    public bool Aoe, IsBoundary, IsDeviation;
    public int AplLine;
    public State St;
    public double InPull { get { return Program.PullsStatic != null && Pi >= 1 && Pi <= Program.PullsStatic.Count ? (Start - Program.PullsStatic[Pi - 1].Start).TotalSeconds : 0; } }
}

class Cfg
{
    public double CombustionCd = 54.5;     // 四场实测相邻燃烧 54.8~55.6s，留少量提前量
    public double SfMeteorCd = 54.5;       // 日怒：流星与燃烧对齐（约 54.5~55.6s）
    public double FfMeteorCd = 18.0;       // 霜火：流星约 18.4~19.3s 一次
    public double PrecastSec = 1.8;        // 燃烧前预读窗口
    public double ScorchHeatMs = 220.0;    // prev_gcd.1.scorch & time-action.scorch.last_used<0.2
    public string Spec = "sunfury";        // 自动识别后的实际分支
    public string SpecMode = "auto";       // auto / sunfury / frostfire
    public string AoeMode = "auto";        // auto / on / off
    public bool Aoe;
    public string Src = "内置 12.2火v1.simc";
    public string AplText = "";
    public bool HasScorch = true;      // 灼烧 Scorch 天赋是否已点（按整份日志是否有灼烧施法推断）
    public string TalentNote = "";     // 天赋推断说明，写进报告口径
}

class Res
{
    public int Total, Ok, Dev, Border, Ignore;
    public int Dec { get { return Ok + Dev; } }
    public double Rate { get { return Dec > 0 ? 100.0 * Ok / Dec : 0; } }
    public Dictionary<string, int[]> BySp = new Dictionary<string, int[]>(); // [total, ok, dev, border]
    public void Add(Row r)
    {
        if (r == null) return;
        Total++;
        int[] a;
        if (!BySp.TryGetValue(r.Sp, out a)) { a = new int[4]; BySp[r.Sp] = a; }
        a[0]++;
        if (r.Grade == "一致") { Ok++; a[1]++; }
        else if (r.Grade == "边界") { Border++; a[3]++; }
        else if (r.Grade == "偏差") { Dev++; a[2]++; }
        else Ignore++;
    }
}

static class LogParser
{
    const string TsFormat = "MM/dd/yyyy HH:mm:ss.fff";
    public static string[] CsvFields(string line, int max)
    {
        var res = new List<string>(max);
        var sb = new StringBuilder();
        bool q = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (q)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else q = false;
                }
                else sb.Append(c);
            }
            else
            {
                if (c == '"') q = true;
                else if (c == ',')
                {
                    res.Add(sb.ToString()); sb.Length = 0;
                    if (res.Count >= max) return res.ToArray();
                }
                else sb.Append(c);
            }
        }
        res.Add(sb.ToString());
        return res.ToArray();
    }

    static bool TryTs(string d, string t, out DateTime ts)
    {
        if (DateTime.TryParseExact(d + " " + t, TsFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out ts)) return true;
        return DateTime.TryParse(d + " " + t, CultureInfo.InvariantCulture, DateTimeStyles.None, out ts);
    }

    static string EventOf(string line, out DateTime ts)
    {
        ts = DateTime.MinValue;
        int p = line.IndexOf(',');
        if (p < 10) return null;
        string[] tk = line.Substring(0, p).Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (tk.Length < 3) return null;
        if (!TryTs(tk[0], tk[1], out ts)) return null;
        return tk[2];
    }

    public static string DetectSpec(string path, string guid)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
        bool sun = false;
        using (var sr = new StreamReader(path, Encoding.UTF8, false, 1 << 16))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                if (!string.IsNullOrEmpty(guid) && line.IndexOf(guid, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (line.IndexOf(",431044,", StringComparison.Ordinal) >= 0) return "frostfire";
                if (line.IndexOf(",133,", StringComparison.Ordinal) >= 0 || line.IndexOf(",11366,", StringComparison.Ordinal) >= 0
                    || line.IndexOf(",108853,", StringComparison.Ordinal) >= 0 || line.IndexOf(",190319,", StringComparison.Ordinal) >= 0)
                    sun = true;
            }
        }
        return sun ? "sunfury" : "";
    }

    public static int ParseEnemies(string name)
    {
        if (string.IsNullOrEmpty(name)) return 1;
        var m = Regex.Match(name, @"^\s*(\d+)\s*Enem", RegexOptions.IgnoreCase);
        int v;
        if (m.Success && int.TryParse(m.Groups[1].Value, out v) && v > 1) return v;
        return 1;
    }

    public static void Scan(string path, string guid, List<Pull> pulls, List<Cast> casts,
                            Dictionary<int, List<AuraEv>> auras, out Dictionary<string, string> names,
                            Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg = null)
    {
        names = new Dictionary<string, string>();
        if (dmg == null) dmg = new Dictionary<int, List<KeyValuePair<DateTime, string>>>();
        var raw = new List<RawCast>();
        var beginQ = new Dictionary<int, List<RawCast>>();
        long seq = 0;
        Pull cur = null;
        var openPulls = new List<Pull>();
        var pendingBegins = new Dictionary<int, List<KeyValuePair<DateTime, long>>>();
        using (var sr = new StreamReader(path, Encoding.UTF8, false, 1 << 16))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                int comma = line.IndexOf(',');
                if (comma < 10) continue;
                DateTime ts;
                string ev = EventOf(line, out ts);
                if (ev == null) continue;
                if (ev == "ENCOUNTER_START")
                {
                    var f = CsvFields(line, 8);
                    cur = new Pull();
                    cur.Start = ts;
                    cur.Name = f.Length > 2 ? f[2] : "";
                    cur.Enemies = ParseEnemies(cur.Name);
                    cur.End = ts.AddMinutes(15);
                    pulls.Add(cur); openPulls.Add(cur);
                    continue;
                }
                if (ev == "ENCOUNTER_END")
                {
                    if (cur != null) cur.End = ts;
                    cur = null;
                    continue;
                }
                if (ev == "SPELL_CAST_SUCCESS" || ev == "SPELL_CAST_START")
                {
                    if (string.IsNullOrEmpty(guid) || line.IndexOf(guid, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var f = CsvFields(line, 14);
                    if (f.Length <= 9 || !string.Equals(f[1], guid, StringComparison.OrdinalIgnoreCase)) continue;
                    int id;
                    if (!int.TryParse(f[9], out id) || !Ids.CastIds.Contains(id)) continue;
                    if (!names.ContainsKey(guid)) names[guid] = f.Length > 2 ? f[2] : guid;
                    if (ev == "SPELL_CAST_START")
                    {
                        List<KeyValuePair<DateTime, long>> q;
                        if (!pendingBegins.TryGetValue(id, out q)) { q = new List<KeyValuePair<DateTime, long>>(); pendingBegins[id] = q; }
                        q.Add(new KeyValuePair<DateTime, long>(ts, seq++));
                    }
                    else
                    {
                        DateTime st = ts;
                        long stSeq = seq;
                        List<KeyValuePair<DateTime, long>> q;
                        if (pendingBegins.TryGetValue(id, out q) && q.Count > 0)
                        {
                            st = q[q.Count - 1].Key; stSeq = q[q.Count - 1].Value;
                            q.RemoveAt(q.Count - 1);
                        }
                        var rc = new RawCast();
                        rc.Id = id; rc.TStart = st; rc.TSucc = ts; rc.SeqStart = stSeq; rc.SeqSucc = seq++;
                        raw.Add(rc);
                    }
                    continue;
                }
                if (ev == "SPELL_DAMAGE" || ev == "SPELL_PERIODIC_DAMAGE")
                {
                    if (string.IsNullOrEmpty(guid) || line.IndexOf(guid, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var fd = CsvFields(line, 16);
                    if (fd.Length <= 9 || !string.Equals(fd[1], guid, StringComparison.OrdinalIgnoreCase)) continue;
                    int did;
                    if (!int.TryParse(fd[9], out did)) continue;
                    if (did != 12654 && did != 153564 && did != 153561 && did != 2120 && did != 2121 && did != 1325140) continue;
                    List<KeyValuePair<DateTime, string>> dl;
                    if (!dmg.TryGetValue(did, out dl)) { dl = new List<KeyValuePair<DateTime, string>>(); dmg[did] = dl; }
                    dl.Add(new KeyValuePair<DateTime, string>(ts, fd[5] ?? ""));
                    continue;
                }
                if (ev == "SPELL_AURA_APPLIED" || ev == "SPELL_AURA_REMOVED" || ev == "SPELL_AURA_REFRESH"
                    || ev == "SPELL_AURA_APPLIED_DOSE" || ev == "SPELL_AURA_REMOVED_DOSE")
                {
                    if (string.IsNullOrEmpty(guid) || line.IndexOf(guid, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var f = CsvFields(line, 16);
                    if (f.Length <= 9) continue;
                    int id;
                    if (!int.TryParse(f[9], out id) || !Ids.AuraIds.Contains(id)) continue;
                    bool mine = string.Equals(f[1], guid, StringComparison.OrdinalIgnoreCase)
                             || (f.Length > 5 && string.Equals(f[5], guid, StringComparison.OrdinalIgnoreCase));
                    if (!mine) continue;
                    List<AuraEv> lst;
                    if (!auras.TryGetValue(id, out lst)) { lst = new List<AuraEv>(); auras[id] = lst; }
                    lst.Add(new AuraEv { T = ts, Ev = ev, Seq = seq++ });
                }
            }
        }
        raw.Sort(delegate(RawCast a, RawCast b)
        {
            int c = a.TStart.CompareTo(b.TStart);
            return c != 0 ? c : a.SeqStart.CompareTo(b.SeqStart);
        });
        foreach (RawCast rc in raw)
        {
            var c = new Cast();
            c.Id = rc.Id; c.Sp = Ids.SpName[rc.Id]; c.Start = rc.TStart; c.T = rc.TSucc; c.Seq = rc.SeqSucc;
            casts.Add(c);
        }
        foreach (var lst in auras.Values)
            lst.Sort(delegate(AuraEv a, AuraEv b)
            {
                int c = a.T.CompareTo(b.T);
                return c != 0 ? c : a.Seq.CompareTo(b.Seq);
            });
        if (pulls.Count == 0)
        {
            var p = new Pull();
            p.Name = "";
            p.Start = casts.Count > 0 ? casts[0].Start.AddSeconds(-1) : DateTime.Now;
            p.End = casts.Count > 0 ? casts[casts.Count - 1].T.AddSeconds(1) : DateTime.Now.AddMinutes(5);
            pulls.Add(p);
        }
        foreach (Pull p in pulls)
            if (p.End <= p.Start) p.End = p.Start.AddMinutes(5);
    }

    public static string ReadTextSmart(string path)
    {
        byte[] b = File.ReadAllBytes(path);
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
        if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
        try { return new UTF8Encoding(false, true).GetString(b); } catch { }
        return Encoding.GetEncoding(936).GetString(b);
    }
}

static class Program
{
    public static List<Pull> PullsStatic = new List<Pull>();
    public static string AppDir = "";
    public static string CacheDir = "";
    public static string LastLogPath = "";

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        AppDir = AppDomain.CurrentDomain.BaseDirectory;
        CacheDir = Path.Combine(AppDir, "wcl_cache");
        WclImport.LoadConfig(AppDir);

        string url = null, outPath = null, shotPath = null, filePath = null, reportPath = null;
        int fightId = 0, actorId = 0, fightIdx = 0;
        string spec = "auto", aoe = "auto";
        bool doSummary = false, doReport = false;
        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string nx = i + 1 < args.Length ? args[i + 1] : null;
                if (a == "--wcl") { url = nx; i++; }
                else if (a == "--fight") { int.TryParse(nx, out fightId); i++; }
                else if (a == "--actor") { int.TryParse(nx, out actorId); i++; }
                else if (a == "--fight-index") { int.TryParse(nx, out fightIdx); i++; }
                else if (a == "--out") { outPath = nx; i++; }
                else if (a == "--file") { filePath = nx; i++; }
                else if (a == "--spec") { spec = nx; i++; }
                else if (a == "--aoe") { aoe = nx; i++; }
                else if (a == "--summary") doSummary = true;
                else if (a == "--report") { doReport = true; reportPath = nx; i++; }
                else if (a == "--shot") { shotPath = nx; i++; }
            }
        }
        catch { }

        if (url != null && outPath != null)
        {
            try
            {
                WclReport rep = WclImport.Fetch(url);
                WclFight wf = null;
                foreach (WclFight f in rep.Fights) if (f.Id == fightId) wf = f;
                if (wf == null && rep.Fights.Count > 0) wf = rep.Fights[0];
                WclActor wa = null;
                foreach (WclActor x in rep.Actors) if (x.Id == actorId) wa = x;
                if (wa == null)
                {
                    var ms = WclImport.Mages(rep);
                    if (ms.Count > 0) wa = ms[0]; else if (rep.Actors.Count > 0) wa = rep.Actors[0];
                }
                if (wf == null || wa == null) throw new Exception("没有找到指定场次或玩家");
                Console.WriteLine("拉取 " + rep.Title + " · #" + wf.Id + " " + wf.Name + " · " + wa.Name);
                int n = WclImport.BuildLog(rep, wf, wa, outPath, delegate(string s) { Console.WriteLine("  " + s); });
                Console.WriteLine("已写出 " + outPath + "（" + n + " 条事件）");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("WCL 拉取失败：" + ex.Message);
                return 2;
            }
        }

        if (filePath != null && string.IsNullOrEmpty(shotPath))
        {
            RunCli(filePath, spec, aoe, doReport ? reportPath : null, doSummary);
            return 0;
        }

        Application.Run(new MainForm(filePath, spec, aoe, shotPath));
        return 0;
    }

    public static Cfg LoadCfg(string aplPath, string spec, string aoe)
    {
        string err;
        Cfg cfg = null;
        if (!string.IsNullOrEmpty(aplPath) && File.Exists(aplPath))
            cfg = AplDoc.Parse(File.ReadAllText(aplPath, Encoding.UTF8), Path.GetFileName(aplPath), out err);
        if (cfg == null) cfg = AplDoc.Parse(AplDoc.DefaultText, "内置 12.2火v1.simc", out err);
        cfg.SpecMode = spec ?? "auto";
        cfg.AoeMode = aoe ?? "auto";
        return cfg;
    }

    static void RunCli(string file, string specMode, string aoeMode, string reportPath, bool summary)
    {
        string guid = null, text = null;
        text = LogParser.ReadTextSmart(file);
        foreach (string l in text.Split('\n'))
        {
            if (l.IndexOf("SPELL_CAST_SUCCESS", StringComparison.Ordinal) >= 0 && l.IndexOf(",190319,", StringComparison.Ordinal) >= 0)
            {
                var f = LogParser.CsvFields(l.TrimEnd('\r'), 8);
                if (f.Length > 1) { guid = f[1]; break; }
            }
        }
        Cfg cfg = LoadCfg(null, specMode, aoeMode);
        List<ResultSet> sets = Engine.AnalyzeFile(file, guid, cfg, null);
        foreach (ResultSet rs in sets)
        {
            Console.WriteLine("场次 #" + rs.Pi + "  " + rs.PullName + "  " + Ids.SpecLabel(rs.Spec) + "  " + (rs.Aoe ? "AOE" : "单体")
                + "  判定 " + rs.Res.Dec + "  一致 " + rs.Res.Ok + "  偏差 " + rs.Res.Dev + "  边界 " + rs.Res.Border
                + "  一致率 " + rs.Res.Rate.ToString("0.00") + "%");
            foreach (string sp in Ids.CheckSp)
            {
                int[] a;
                if (!rs.Res.BySp.TryGetValue(sp, out a) || a[0] == 0) continue;
                Console.WriteLine("  " + Ids.Label(sp) + ": 一致 " + a[1] + " / 偏差 " + a[2] + " / 边界 " + a[3]);
            }
            if (summary || !reportPathOnly(reportPath))
            {
                foreach (Row r in rs.Rows)
                {
                    if (r.Grade != "偏差") continue;
                    Console.WriteLine("  ✗ " + r.InPull.ToString("0.0", CultureInfo.InvariantCulture) + "s  " + Ids.Name(r.Sp)
                        + "  期望 " + Ids.Name(r.Exp) + "  " + r.Why);
                }
            }
        }
        if (reportPath != null)
        {
            string md = Engine.BuildReport(sets, cfg);
            File.WriteAllText(reportPath, md, new UTF8Encoding(false));
            Console.WriteLine("报告已写出：" + reportPath);
        }
    }

    static bool reportPathOnly(string p) { return !string.IsNullOrEmpty(p); }
}

class ResultSet
{
    public int Pi;
    public string PullName = "";
    public string Spec = "sunfury";
    public bool Aoe;
    public List<Row> Rows = new List<Row>();
    public Res Res = new Res();
    public int Enemies = 1;
}
// 奥法 APL 验证器 · 图形界面（WinForms，无需 Python）
// 奥法 APL 验证器 · 图形界面（WinForms，无需 Python）
// 判定逻辑与 apl_validator.py 的 analyze() 完全一致（同一套状态机 + 同一套 expected 优先级）
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Theme
{
    // v42：改成 Excel 风格浅色主题（窗口灰 #F3F3F3 / 工作表白 / 单元格线 #D9D9D9 / 主色绿 #107C41）
    // v43：背景改成天蓝渐变（Sky1 顶 → Sky2 底），其余配色沿用 Excel 浅色
    public static readonly Color Sky1 = Color.FromArgb(0xf4, 0xfb, 0xff);
    public static readonly Color Sky2 = Color.FromArgb(0xbe, 0xdd, 0xf3);
    public static readonly Color Bg = Color.FromArgb(0xe4, 0xf2, 0xfb);
    public static readonly Color Panel = Color.FromArgb(0xff, 0xff, 0xff);
    public static readonly Color Panel2 = Color.FromArgb(0xff, 0xff, 0xff);
    public static readonly Color Line = Color.FromArgb(0xd9, 0xd9, 0xd9);
    public static readonly Color Fg = Color.FromArgb(0x26, 0x26, 0x26);
    public static readonly Color Dim = Color.FromArgb(0x6e, 0x6e, 0x6e);
    public static readonly Color Acc = Color.FromArgb(0x10, 0x7c, 0x41);      // Excel 主色绿
    public static readonly Color AccDark = Color.FromArgb(0x0e, 0x6b, 0x38);
    public static readonly Color AccHover = Color.FromArgb(0x0c, 0x5f, 0x35);
    public static readonly Color OkC = Color.FromArgb(0x10, 0x7c, 0x41);
    public static readonly Color Bad = Color.FromArgb(0xc0, 0x00, 0x00);
    public static readonly Color Warn = Color.FromArgb(0x9c, 0x65, 0x00);
    public static readonly Color BadBg = Color.FromArgb(0xff, 0xc7, 0xce);    // Excel 条件格式：浅红填充
    public static readonly Color BadFg = Color.FromArgb(0x9c, 0x00, 0x06);
    public static readonly Color BorderBg = Color.FromArgb(0xff, 0xeb, 0x9c); // 浅黄填充
    public static readonly Color BorderFg = Color.FromArgb(0x9c, 0x65, 0x00);
    public static readonly Color NaFg = Color.FromArgb(0xa6, 0xa6, 0xa6);
    // v110：角色死亡行 —— 时间轴用紫色填充（浅紫底 + 深紫字）
    public static readonly Color DeathBg = Color.FromArgb(0xe4, 0xd5, 0xf7);
    public static readonly Color DeathFg = Color.FromArgb(0x5b, 0x2e, 0x8f);
    public static readonly Color HeadBg = Color.FromArgb(0xf2, 0xf2, 0xf2);
    public static readonly Color SelBg = Color.FromArgb(0xdf, 0xf0, 0xe6);    // 选区淡绿
    public static readonly Color HoverBg = Color.FromArgb(0xf5, 0xf5, 0xf5);
    public static readonly Color DownBg = Color.FromArgb(0xe8, 0xe8, 0xe8);
    public static readonly Color CtrlLine = Color.FromArgb(0xc8, 0xc8, 0xc8); // 控件描边
    public static readonly Color ComboHi = Color.FromArgb(0xcc, 0xe4, 0xf7);   // v48：下拉展开时鼠标所在项填蓝
    public static readonly Color ComboHiFg = Color.FromArgb(0x0f, 0x3f, 0x6e); // 蓝底上的深蓝字

    // v126：字体改成像素单位 + 显式字体族回退。
    //   A) 原先全部用 pt（9/8/17/14）。程序在 Main 里调了 SetProcessDPIAware()，进程是 DPI-aware，
    //      pt → px 会跟系统缩放走（150% 时 9 pt = 18 px），而这套界面所有控件高度都是硬编码像素
    //      （按钮 26、卡片标题 19、卡片数字 34、表格行 22–30），AutoScaleMode = None 又不会放大布局，
    //      于是字体一变大就被框裁掉半截。改成 Pixel 单位后，1 px 就是 1 px，任何缩放比例下行高不变。
    //      换算按 96 dpi：9 pt→12 px、8 pt→11 px、17 pt→23 px、14 pt→19 px（和本机原样完全一致）。
    //   B) 原先字体族写死 "Microsoft YaHei UI"。目标机没有这个族时 GDI+ 不报错，静默回退到别的字体，
    //      行高、字宽、基线全变，同样会裁字。这里显式探测：YaHei UI → 微软雅黑 → 系统 UI 字体。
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

    public static Font Ui = new Font(UiFamilyName, 12F, FontStyle.Regular, GraphicsUnit.Pixel);
    public static Font UiB = new Font(UiFamilyName, 12F, FontStyle.Bold, GraphicsUnit.Pixel);
    public static Font Big = new Font(UiFamilyName, 23F, FontStyle.Bold, GraphicsUnit.Pixel);
    public static Font Title = new Font(UiFamilyName, 19F, FontStyle.Bold, GraphicsUnit.Pixel);
    public static Font Small = new Font(UiFamilyName, 11F, FontStyle.Regular, GraphicsUnit.Pixel);
        public static Font SmallB = new Font(UiFamilyName, 11F, FontStyle.Bold, GraphicsUnit.Pixel);   // v85：选中行加粗
    public static Font Mono = new Font(MonoFamilyName, 12F, FontStyle.Regular, GraphicsUnit.Pixel);

    // v126 自检：把实际解析到的字体族 / 行高 / 屏幕 DPI 拼成几行文本（--fontinfo 用）
    public static string Describe()
    {
        var sb = new StringBuilder();
        float dpi = 96f;
        try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX; } catch { }
        sb.AppendLine("DPI=" + dpi.ToString("0.#") + "  scale=" + (dpi / 96f * 100f).ToString("0") + "%");
        sb.AppendLine("UiFamily=" + UiFamilyName + "  MonoFamily=" + MonoFamilyName);
        sb.AppendLine("Ui    " + Ui.Size.ToString("0.#") + " " + Ui.Unit + "  height=" + Ui.Height);
        sb.AppendLine("Small " + Small.Size.ToString("0.#") + " " + Small.Unit + "  height=" + Small.Height);
        sb.AppendLine("Big   " + Big.Size.ToString("0.#") + " " + Big.Unit + "  height=" + Big.Height);
        sb.AppendLine("Title " + Title.Size.ToString("0.#") + " " + Title.Unit + "  height=" + Title.Height);
        sb.AppendLine("Mono  " + Mono.Size.ToString("0.#") + " " + Mono.Unit + "  height=" + Mono.Height);
        sb.AppendLine("yahei_ui=" + HasFamily("Microsoft YaHei UI") + " yahei=" + HasFamily("Microsoft YaHei")
            + " consolas=" + HasFamily("Consolas"));
        return sb.ToString();
    }

    static bool HasFamily(string name)
    {
        try { foreach (var f in FontFamily.Families) if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return true; } catch { }
        return false;
    }
}
// 冰法循环验证器 S3 · 判定内核（12.2 冰霜：霜火 Frostfire / 疾咒 Spellslinger）
static class Ids
{
    public const int Frostbolt = 116, FrostfireBolt = 431044, GlacialSpike = 199786, FrozenOrb = 84714,
        Blizzard = 190356, RayOfFrost = 205021, IceLance = 30455, Flurry = 44614, CometStorm = 153595;
    public const int GSProc = 1222865, Freezing = 1221389, BrainFreeze = 190446, FingersOfFrost = 44544,
        ThermalVoid = 1247730, Icicles = 205473, FrostfireEmpowerment = 431177, CometProc = 1247778,
        Splinterstorm = 1247908, FreezingRain = 240555, SplinterDmg = 443722, CritMassRune = 1325140,
        SplinteringRay = 418735, Shatter = 1246949;

    public static readonly Dictionary<int, string> SpName = new Dictionary<int, string> {
        {Frostbolt, "frostbolt"}, {FrostfireBolt, "frostfire"}, {GlacialSpike, "glacial"},
        {FrozenOrb, "orb"}, {Blizzard, "blizzard"}, {RayOfFrost, "ray"}, {IceLance, "lance"},
        {Flurry, "flurry"}, {CometStorm, "comet"} };

    public static readonly Dictionary<string, string> Cn = new Dictionary<string, string> {
        {"frostbolt", "寒冰箭"}, {"frostfire", "霜火箭"}, {"glacial", "冰川尖刺"},
        {"orb", "寒冰宝珠"}, {"blizzard", "暴风雪"}, {"ray", "冰霜射线"}, {"lance", "冰枪术"},
        {"flurry", "冰风暴"}, {"comet", "彗星风暴"} };

    public static readonly Dictionary<string, string> En = new Dictionary<string, string> {
        {"frostbolt", "Frostbolt"}, {"frostfire", "Frostfire Bolt"}, {"glacial", "Glacial Spike"},
        {"orb", "Frozen Orb"}, {"blizzard", "Blizzard"}, {"ray", "Ray of Frost"}, {"lance", "Ice Lance"},
        {"flurry", "Flurry"}, {"comet", "Comet Storm"} };

    // 参照奥法验证器：法术名统一成「中文 English」
    public static string Lab(string sp)
    {
        if (string.IsNullOrEmpty(sp)) return "";
        string en, cn;
        En.TryGetValue(sp, out en);
        Cn.TryGetValue(sp, out cn);
        if (cn == null && en == null) return sp;
        return (cn == null ? sp : cn) + (en == null ? "" : " " + en);
    }

    // 自动识别：霜火 = 霜火箭 431044 / 霜火赋能 431177；疾咒 = 寒冰箭 116 / 裂片风暴 1247908 / 冰霜裂片 443722
    public static readonly HashSet<int> Core = new HashSet<int> { 431044, 116, 443722, 1247908, 431177 };
    public static readonly HashSet<string> DecSp = new HashSet<string> {
        "frostbolt", "frostfire", "glacial", "orb", "blizzard", "ray", "lance", "flurry", "comet" };
    public static readonly HashSet<int> DmgIds = new HashSet<int> {
        228597, 468655, 431044, 228600, 199786, 228598, 84721, 190357, 205021, 269748, 228354, 153596, 228601, 443722, 1325140, 418735, 1246949 };

    // AOE 命中数量判断：寒冰宝珠 84721 / 暴风雪 190357 / 临界爆发符文 1325140 / 解离射线 418735 / 碎裂 1246949
    public static readonly int[] AoeOrbIds = new int[] { 84721 };
    public static readonly int[] AoeBlizzardIds = new int[] { 190357 };
    public static readonly int[] AoeRuneIds = new int[] { 1325140 };
    public static readonly int[] AoeRayIds = new int[] { 418735 };
    public static readonly int[] AoeShatterIds = new int[] { 1246949 };
}

static class AplMap
{
    public static string Text(int line)
    {
        if (line < 1) return "";
        string[] lines = AplDoc.DefaultText.Replace("\r", "").Split('\n');
        return line <= lines.Length ? lines[line - 1].Trim() : "";
    }
    public static string Short(int line, int max)
    {
        string s = Text(line);
        if (s == "") return "";
        string head = "L" + line + " " + s;
        return head.Length <= max ? head : head.Substring(0, max) + "…";
    }
}

class EncEv { public string Kind; public DateTime T; public string[] F; }

class Pull
{
    public DateTime Start, End;
    public string Name;
    public double Dur { get { return (End - Start).TotalSeconds; } }
}

class Cast
{
    public int Id;
    public string Sp;
    public DateTime T;
    public long Seq;
}

class AuraEv
{
    public DateTime T;
    public string Ev;
    public int? Amt;
    public long Seq;
    public string Target;
}

class ChgEv
{
    public DateTime T;
    public int Gain;
    public long Seq;
    public int Kind;
}

class Row
{
    public int Pi;
    public string Sp, Name, Exp, Tag, Prev, Grade;
    public DateTime T, Start;
    public long Seq;
    // 保留旧字段以兼容界面
    public int Salvo, Clear, ClearNow, Hits, ClearAfter = -1, SalvoAfter = -1, SalvoJudge = -1, Charge = -1, ChargeAfter = -2;
    public bool Aoe, Soul, Proc, TotmReady, Chain;
    public int AplLine;
    public double? ProcAge, SurgeAge, OmAge, CdDelay;
    public bool Om, OmNow, MaskedProc;
    public double? OmNowAge;
    public string Probe, Why;
    // 冰法五个核心判定条件 + 辅助状态（判定时点）
    public int GS, Frz, BF, FoF, TV, Icicles, Comet, FreezingRain, FFE;
    public int FrzAfter = -1, FoFAfter = -1, BFAfter = -1, TVAfter = -1, GSAfter = -1;
    public double OrbRemain, RayTimer, FlurryTimer;
    public int RayCharges, FlurryCharges;
    public bool OrbReady, RayReady, FlurryReady;
    public double InPull { get { return (T - Program.PullsStatic[Pi].Start).TotalSeconds; } }
}

class Cfg
{
    public int MissileMax = 30, BarrageMin = 29;   // 兼容旧界面调试字段
    public int AoeCount = 5, SpAoeCount = 2;
    public int AoeThreshold { get { return Spec == "spellslinger" ? SpAoeCount : AoeCount; } }
    public string Spec = "frostfire";    // frostfire（霜火 Frostfire）/ spellslinger（疾咒 Spellslinger）
    public int OrbMaxCharges = 1;
    public double OrbCd = 41.0;          // 寒冰宝珠基础冷却 41 秒
    public double OrbSplinterCdr = 0.30; // 疾咒：冰霜裂片直接伤害命中使宝珠 CD -0.3s
    public double OrbLanceBaseCdr = 0.50; // 冰枪术命中使宝珠 CD -0.5s
    public double OrbLanceStackCdr = 0.10; // 冰枪术每粉碎 1 层冻结额外使宝珠 CD -0.1s
    public double RayRecharge = 60.0;    // 冰霜射线每层充能 60s
    public int RayMaxCharges = 2;        // 冰霜射线最大充能层数：点出寒冰之手等级 3 天赋为 2，否则为 1
    public bool HasGlaciate = true;      // 冻结（Glaciate）：冰枪每粉碎 1 层冻结使射线 CD -0.1s
    public bool HasHandOfFrost4 = false; // 最终 Apex 天赋：寒冰之手等级 4（Hand of Frost），点出后高优先级射线行条件 !talent.hand_of_frost_4 为假
    public bool F_RayNoHof4 = true;      // APL 霜火第一行射线带 if=!talent.hand_of_frost_4
    public double RayCdrPerStack = 0.10; // 冻结天赋下，冰枪术每粉碎 1 层冻结使射线 CD -0.1s
    public double FlurryRecharge = 30.0; // 冰风暴 2 层充能，未急速时基础 30 秒（SimC 44614: charges 2 / charge_cooldown 30000ms）；充能速度受面板急速与临时急速增益影响
    public double HastePct = 0.0;        // 面板急速百分比（0.355 表示 35.5%，WCL hasteSpell 按 32 等级=1% 换算）
    public double LanceStacksBaseSS = 6.0;  // 疾咒普通形态：冰枪消耗冻结层数上限
    public double LanceStacksTVSS = 12.0;   // 疾咒热能真空：冰枪消耗冻结层数上限
    public double LanceStacksBaseFF = 5.0;  // 霜火普通形态：冰枪消耗冻结层数上限
    public double LanceStacksTVFF = 10.0;   // 霜火热能真空：冰枪消耗冻结层数上限
    public double LanceFoFSS = 6.0;      // 疾咒：有寒冰指时冰枪术视为粉碎 6 层（不消耗实际冻结层数）
    public double LanceFoFFF = 5.0;      // 霜火：有寒冰指时普通形态视为粉碎 5 层；热能真空下按上限翻倍为 10 层（不消耗实际冻结层数）
    public int TolMs = 60;
    public string Src = "";
    public string AplText = "";
    // 12.2冰v1 默认行号（APL 导入后会按文本重算）
    public int F_GS = 92, F_Orb = 93, F_Ray = 94, F_Comet = 95, F_FlurryBF = 96, F_Lance2 = 97, F_Blizz = 98,
        F_LanceTV = 99, F_LanceFrz = 100, F_FlurryCD = 101, F_Ray2 = 102, F_Bolt = 103;
    public int S_Orb = 112, S_FlurryBF = 113, S_Lance2 = 114, S_GS = 115, S_Blizz5 = 117, S_LanceTV = 118,
        S_LanceDown = 119, S_FlurryCD = 121, S_Blizz4 = 122, S_Ray = 123, S_Bolt = 124;
    public int F_RayOpen = 82, F_OrbOpen = 84, S_OrbOpen = 86, S_LanceOpen = 87, S_RayOpen = 88, RayCd = 89;

    public string Line(int n)
    {
        string text = string.IsNullOrEmpty(AplText) ? AplDoc.DefaultText : AplText;
        string[] lines = text.Replace("\r", "").Split('\n');
        return n >= 1 && n <= lines.Length ? lines[n - 1].Trim() : "";
    }
}

class CdPull { public int Pi, Count, Late; public double Sum, Max, Tail, Avg; }
class CdStat { public string Name, SpId; public double Cd, Sum, Max, Tail, Avg; public bool FromCastEnd; public int Count, Late; public List<CdPull> Pulls = new List<CdPull>(); }

class Res
{
    public List<Row> Rows = new List<Row>();
    public List<KeyValuePair<string, int>> Tags = new List<KeyValuePair<string, int>>();
    public int Border, Casts, Auras, Dmg, Dec, Ok;
    public double Rate;
    public List<CdStat> Cds = new List<CdStat>();
}

static class LogParser
{
    static readonly string[] TsFormat = new string[] { "M/d/yyyy H:mm:ss.fff", "M/d/yyyy HH:mm:ss.fff", "yyyy-MM-dd HH:mm:ss.fff" };

    static string[] CsvFields(string line, int n)
    {
        var res = new List<string>();
        var sb = new StringBuilder();
        for (int i = 0; i < line.Length && res.Count < n; i++)
        {
            char c = line[i];
            if (c == ',') { res.Add(sb.ToString()); sb.Length = 0; }
            else sb.Append(c);
        }
        res.Add(sb.ToString());
        return res.ToArray();
    }

    static bool TryTs(string d, string t, out DateTime ts)
    {
        ts = DateTime.MinValue;
        if (DateTime.TryParseExact(d + " " + t, TsFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out ts)) return true;
        return DateTime.TryParse(d + " " + t, CultureInfo.InvariantCulture, DateTimeStyles.None, out ts);
    }

    static string EventOf(string line, int commaPos, out DateTime ts)
    {
        ts = DateTime.MinValue;
        string pre = line.Substring(0, commaPos);
        string[] tk = pre.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (tk.Length < 3) return null;
        if (!TryTs(tk[0], tk[1], out ts)) return null;
        return tk[2];
    }

    public static string DetectSpec(string path, string guid)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
        bool ff = false, ss = false;
        using (var sr = new StreamReader(path, Encoding.UTF8, false, 1 << 16))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                if (!string.IsNullOrEmpty(guid) && line.IndexOf(guid, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (line.IndexOf(",431044,", StringComparison.Ordinal) >= 0 || line.IndexOf(",431177,", StringComparison.Ordinal) >= 0) ff = true;
                else if (line.IndexOf(",116,", StringComparison.Ordinal) >= 0 || line.IndexOf(",443722,", StringComparison.Ordinal) >= 0
                    || line.IndexOf(",1247908,", StringComparison.Ordinal) >= 0 || line.IndexOf(",443763,", StringComparison.Ordinal) >= 0) ss = true;
            }
        }
        if (ff) return "frostfire";
        if (ss) return "spellslinger";
        return "";
    }

    public static void ScanMeta(string path, out List<EncEv> enc, out Dictionary<string, int> cnt, out Dictionary<string, string> names)
    {
        Dictionary<string, int> fights;
        ScanMeta(path, out enc, out cnt, out names, out fights);
    }

    public static void ScanMeta(string path, out List<EncEv> enc, out Dictionary<string, int> cnt,
                                out Dictionary<string, string> names, out Dictionary<string, int> fights)
    {
        enc = new List<EncEv>(); cnt = new Dictionary<string, int>(); names = new Dictionary<string, string>(); fights = new Dictionary<string, int>();
        var pullGuids = new List<HashSet<string>>();
        int curPull = -1;
        using (var sr = new StreamReader(path, Encoding.UTF8, false, 1 << 16))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                int p = line.IndexOf(',');
                if (p < 12) continue;
                DateTime ts;
                string ev = EventOf(line, p, out ts);
                if (ev == null) continue;
                if (ev == "ENCOUNTER_START" || ev == "ENCOUNTER_END")
                {
                    var f = CsvFields(line, 12);
                    enc.Add(new EncEv { Kind = ev, T = ts, F = f });
                    if (ev == "ENCOUNTER_START") { pullGuids.Add(new HashSet<string>()); curPull = pullGuids.Count - 1; }
                    else curPull = -1;
                }
                else if (ev == "SPELL_CAST_SUCCESS")
                {
                    var f = CsvFields(line, 12);
                    if (f.Length <= 9) continue;
                    int id;
                    if (!int.TryParse(f[9], out id) || !Ids.Core.Contains(id)) continue;
                    string g = f[1];
                    int n; cnt.TryGetValue(g, out n); cnt[g] = n + 1;
                    if (f.Length > 2) names[g] = f[2];
                    if (curPull >= 0 && curPull < pullGuids.Count) pullGuids[curPull].Add(g);
                }
            }
        }
        foreach (var set in pullGuids)
            foreach (var g in set) { int v; fights.TryGetValue(g, out v); fights[g] = v + 1; }
    }

    public static void ScanTalents(string path, Cfg cfg)
    {
        if (cfg == null) return;
        // 没有天赋标记的普通日志保持默认口径；WCL 合成日志会在顶部写入 # BF_TALENT,<id>,<0/1>
        cfg.RayMaxCharges = 2;
        cfg.HasGlaciate = true;
        cfg.HasHandOfFrost4 = false;
        cfg.HastePct = 0.0;
        cfg.FlurryRecharge = 30.0;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        using (var sr = new StreamReader(path, Encoding.UTF8, false, 1 << 16))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                if (line.StartsWith("# BF_HASTE,", StringComparison.Ordinal))
                {
                    double hp;
                    if (double.TryParse(line.Substring(11).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hp))
                        cfg.HastePct = hp / 100.0;
                    continue;
                }
                if (line.StartsWith("# BF_HOF4,", StringComparison.Ordinal))
                {
                    int h4;
                    if (int.TryParse(line.Substring(10).Trim(), out h4)) cfg.HasHandOfFrost4 = h4 > 0;
                    continue;
                }
                if (!line.StartsWith("# BF_TALENT,", StringComparison.Ordinal)) continue;
                string[] p = line.Split(',');
                if (p.Length < 3) continue;
                int id, on;
                if (!int.TryParse(p[1].Trim(), out id) || !int.TryParse(p[2].Trim(), out on)) continue;
                if (id == 1263249) cfg.RayMaxCharges = on > 0 ? 2 : 1;       // 寒冰之手等级 3：射线额外 1 层充能
                else if (id == 1247798) cfg.HasGlaciate = on > 0;            // 冻结：冰枪粉碎冻结缩短射线冷却
            }
        }
        // FlurryRecharge 存的是未急速时的基础充能秒数；实际推进在 CdSim.Advance 中乘当前急速倍率（面板 + 临时增益）
        cfg.FlurryRecharge = 30.0;
    }

    public static void ScanEvents(string path, string guid, List<Pull> pulls,
                                  out List<Cast> casts,
                                  out Dictionary<int, List<DateTime>> starts,
                                  out Dictionary<int, List<AuraEv>> auras,
                                  out Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg,
                                  out List<ChgEv> chg)
    {
        casts = new List<Cast>();
        starts = new Dictionary<int, List<DateTime>>();
        auras = new Dictionary<int, List<AuraEv>>();
        dmg = new Dictionary<int, List<KeyValuePair<DateTime, string>>>();
        chg = new List<ChgEv>();
        var auraIds = new HashSet<int> { Ids.GSProc, Ids.Freezing, Ids.BrainFreeze, Ids.FingersOfFrost, Ids.ThermalVoid,
            Ids.Icicles, Ids.FrostfireEmpowerment, Ids.CometProc, Ids.Splinterstorm, Ids.FreezingRain,
            2825, 80353, 1328807, 1319367 };
        long seq = 0;
        using (var sr = new StreamReader(path, Encoding.UTF8, false, 1 << 16))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                if (line.IndexOf(guid, StringComparison.Ordinal) < 0) continue;
                int p = line.IndexOf(',');
                if (p < 12) continue;
                DateTime ts;
                string ev = EventOf(line, p, out ts);
                if (ev == null) continue;
                if (ev == "SPELL_CAST_SUCCESS" || ev == "SPELL_CAST_START")
                {
                    var f = CsvFields(line, 12);
                    if (f.Length <= 9 || f[1] != guid) continue;
                    int id;
                    if (!int.TryParse(f[9], out id)) continue;
                    if (!Ids.SpName.ContainsKey(id)) continue;
                    if (ev == "SPELL_CAST_SUCCESS")
                        casts.Add(new Cast { Id = id, Sp = Ids.SpName[id], T = ts, Seq = seq++ });
                    else
                    {
                        List<DateTime> lst;
                        if (!starts.TryGetValue(id, out lst)) { lst = new List<DateTime>(); starts[id] = lst; }
                        lst.Add(ts);
                    }
                }
                else if (ev == "SPELL_AURA_APPLIED" || ev == "SPELL_AURA_REMOVED" || ev == "SPELL_AURA_REFRESH"
                    || ev == "SPELL_AURA_APPLIED_DOSE" || ev == "SPELL_AURA_REMOVED_DOSE")
                {
                    var f = CsvFields(line, 16);
                    if (f.Length <= 9) continue;
                    int id;
                    if (!int.TryParse(f[9], out id) || !auraIds.Contains(id)) continue;
                    bool mine = f[1] == guid;
                    if (f.Length > 5 && f[5] == guid) mine = true;
                    if (!mine) continue;
                    int? amt = null;
                    if (f.Length > 13)
                    {
                        int a;
                        if (int.TryParse(f[13], out a)) amt = a;
                    }
                    List<AuraEv> lst;
                    if (!auras.TryGetValue(id, out lst)) { lst = new List<AuraEv>(); auras[id] = lst; }
                    lst.Add(new AuraEv { T = ts, Ev = ev, Amt = amt, Seq = seq++, Target = f.Length > 5 ? f[5] : "" });
                }
                else if (ev == "UNIT_DIED")
                {
                    var f = CsvFields(line, 12);
                    if (f.Length > 5 && f[5] == guid) chg.Add(new ChgEv { T = ts, Gain = 0, Seq = seq++, Kind = 4 });
                }
                else if (ev == "SPELL_DAMAGE" || ev == "SPELL_ABSORBED" || ev == "RANGE_DAMAGE" || ev == "SPELL_PERIODIC_DAMAGE")
                {
                    var f = CsvFields(line, 16);
                    if (f.Length <= 9 || f[1] != guid) continue;
                    if (f.Length <= 5 || string.IsNullOrEmpty(f[5]) || f[5] == guid) continue;
                    int id;
                    if (!int.TryParse(f[9], out id) || !Ids.DmgIds.Contains(id)) continue;
                    List<KeyValuePair<DateTime, string>> lst;
                    if (!dmg.TryGetValue(id, out lst)) { lst = new List<KeyValuePair<DateTime, string>>(); dmg[id] = lst; }
                    lst.Add(new KeyValuePair<DateTime, string>(ts, f[5]));
                }
            }
        }
        foreach (var k in starts.Keys.ToList()) starts[k].Sort();
        foreach (var k in auras.Keys.ToList()) auras[k].Sort(delegate(AuraEv a, AuraEv b)
        { int c = a.T.CompareTo(b.T); return c != 0 ? c : a.Seq.CompareTo(b.Seq); });
        foreach (var k in dmg.Keys.ToList()) dmg[k].Sort(delegate(KeyValuePair<DateTime, string> a, KeyValuePair<DateTime, string> b)
        { return a.Key.CompareTo(b.Key); });
    }
}

// 自动识别并解析 12.2 冰法 APL 的行号与分支
static class AplParser
{
    public static Cfg Parse(string text, string source, out string err)
    {
        err = "";
        Cfg c = new Cfg();
        c.AplText = text ?? "";
        c.Src = source ?? "";
        string[] lines = c.AplText.Replace("\r", "").Split('\n');
        int ffCount = 0, ssCount = 0;
        bool fRayFound = false, fRay2Found = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string ln = lines[i].Trim();
            if (!ln.StartsWith("actions")) continue;
            int n = i + 1;
            string body = null;
            int eq = ln.IndexOf('=');
            if (eq > 0) body = ln.Substring(eq + 1);
            if (body == null) continue;
            if (body.StartsWith("/")) body = body.Substring(1);
            string act = body;
            int comma = act.IndexOf(',');
            if (comma >= 0) act = act.Substring(0, comma);
            act = act.Trim();
            string cond = comma >= 0 ? body.Substring(comma + 1) : "";
            if (ln.StartsWith("actions.frostfire"))
            {
                ffCount++;
                if (act == "glacial_spike" && c.F_GS == 92) c.F_GS = n;
                else if (act == "frozen_orb") c.F_Orb = n;
                else if (act == "ray_of_frost")
                {
                    if (!fRayFound)
                    {
                        c.F_Ray = n;
                        c.F_RayNoHof4 = cond.IndexOf("!talent.hand_of_frost_4", StringComparison.Ordinal) >= 0;
                        fRayFound = true;
                    }
                    else if (!fRay2Found) { c.F_Ray2 = n; fRay2Found = true; }
                }
                else if (act == "comet_storm") c.F_Comet = n;
                else if (act == "flurry" && cond.IndexOf("cooldown_react", StringComparison.Ordinal) >= 0) c.F_FlurryCD = n;
                else if (act == "flurry") c.F_FlurryBF = n;
                else if (act == "ice_lance" && cond.IndexOf("react=2", StringComparison.Ordinal) >= 0) c.F_Lance2 = n;
                else if (act == "ice_lance" && cond.IndexOf("stack>=11", StringComparison.Ordinal) >= 0) c.F_LanceFrz = n;
                else if (act == "ice_lance") c.F_LanceTV = n;
                else if (act == "blizzard") c.F_Blizz = n;
                else if (act == "frostbolt") c.F_Bolt = n;
            }
            else if (ln.StartsWith("actions.spellslinger"))
            {
                ssCount++;
                if (act == "frozen_orb" && c.S_Orb == 112) c.S_Orb = n;
                else if (act == "flurry" && cond.IndexOf("cooldown_react", StringComparison.Ordinal) >= 0) c.S_FlurryCD = n;
                else if (act == "flurry") c.S_FlurryBF = n;
                else if (act == "ice_lance" && cond.IndexOf("react=2", StringComparison.Ordinal) >= 0) c.S_Lance2 = n;
                else if (act == "ice_lance" && cond.IndexOf("thermal_void.up", StringComparison.Ordinal) >= 0) c.S_LanceTV = n;
                else if (act == "ice_lance") c.S_LanceDown = n;
                else if (act == "glacial_spike") c.S_GS = n;
                else if (act == "blizzard" && cond.IndexOf(">=5", StringComparison.Ordinal) >= 0) c.S_Blizz5 = n;
                else if (act == "blizzard") c.S_Blizz4 = n;
                else if (act == "ray_of_frost") c.S_Ray = n;
                else if (act == "frostbolt") c.S_Bolt = n;
            }
            else if (ln.StartsWith("actions.cds"))
            {
                if (cond.IndexOf("line_cd=9999", StringComparison.Ordinal) >= 0)
                {
                    if (act == "ray_of_frost" && cond.IndexOf("!talent.frostfire_bolt", StringComparison.Ordinal) >= 0) c.S_RayOpen = n;
                    else if (act == "ray_of_frost") c.F_RayOpen = n;
                    else if (act == "frozen_orb" && cond.IndexOf("!talent.frostfire_bolt", StringComparison.Ordinal) >= 0) c.S_OrbOpen = n;
                    else if (act == "frozen_orb") c.F_OrbOpen = n;
                    else if (act == "ice_lance") c.S_LanceOpen = n;
                }
                else if (act == "ray_of_frost" && cond.IndexOf("charges=2", StringComparison.Ordinal) >= 0) c.RayCd = n;
            }
        }
        if (ffCount < 10 || ssCount < 10)
            err = "APL 中未找到完整的 actions.frostfire / actions.spellslinger 列表。";
        return c;
    }
}
static class Engine
{
    public const int ToleranceMs = 60, LeadMs = 40, ClearLagMs = 0;
    public const double OrbJudgeWindow = 0.75;   // 寒冰宝珠 CD 完成判断窗口（秒）
    public const double FrzJudgeWindowMs = 750.0; // 冻结层数判断窗口（毫秒）
    public static readonly List<DateTime> DeathT = new List<DateTime>();

    static List<AuraEv> LA(Dictionary<int, List<AuraEv>> a, int id)
    {
        List<AuraEv> l;
        return a != null && a.TryGetValue(id, out l) ? l : new List<AuraEv>();
    }

    static int StackAt(Dictionary<int, List<AuraEv>> auras, int id, DateTime t)
    {
        int v = 0;
        foreach (var e in LA(auras, id))
        {
            if (e.T > t) break;
            if (e.Ev == "SPELL_AURA_APPLIED")
                v = (e.Amt.HasValue && e.Amt.Value > 0) ? e.Amt.Value : 1;
            else if (e.Ev == "SPELL_AURA_APPLIED_DOSE")
                v = e.Amt.HasValue ? e.Amt.Value : v + 1;
            else if (e.Ev == "SPELL_AURA_REMOVED_DOSE")
                v = e.Amt.HasValue ? e.Amt.Value : Math.Max(0, v - 1);
            else if (e.Ev == "SPELL_AURA_REFRESH")
            {
                if (e.Amt.HasValue && e.Amt.Value > 0) v = e.Amt.Value;
            }
            else if (e.Ev == "SPELL_AURA_REMOVED") v = 0;
        }
        if (v < 0) v = 0;
        return v;
    }

    static int StackAtTarget(List<AuraEv> list, string target, DateTime t)
    {
        int v = 0;
        if (list == null) return 0;
        foreach (var e in list)
        {
            if (e.T > t) break;
            if (!string.IsNullOrEmpty(target) && e.Target != target) continue;
            if (e.Ev == "SPELL_AURA_APPLIED")
                v = (e.Amt.HasValue && e.Amt.Value > 0) ? e.Amt.Value : 1;
            else if (e.Ev == "SPELL_AURA_APPLIED_DOSE")
                v = e.Amt.HasValue ? e.Amt.Value : v + 1;
            else if (e.Ev == "SPELL_AURA_REMOVED_DOSE")
                v = e.Amt.HasValue ? e.Amt.Value : Math.Max(0, v - 1);
            else if (e.Ev == "SPELL_AURA_REFRESH")
            {
                if (e.Amt.HasValue && e.Amt.Value > 0) v = e.Amt.Value;
            }
            else if (e.Ev == "SPELL_AURA_REMOVED") v = 0;
        }
        if (v < 0) v = 0;
        return v;
    }

    public static List<Pull> BuildPulls(List<EncEv> enc, double minDur)
    {
        var pulls = new List<Pull>();
        var s = enc.Where(delegate(EncEv e) { return e.Kind == "ENCOUNTER_START"; }).ToList();
        var e2 = enc.Where(delegate(EncEv e) { return e.Kind == "ENCOUNTER_END"; }).ToList();
        for (int i = 0; i < s.Count && i < e2.Count; i++)
        {
            double dur = (e2[i].T - s[i].T).TotalSeconds;
            if (dur < minDur) continue;
            pulls.Add(new Pull { Start = s[i].T, End = e2[i].T, Name = (s[i].F != null && s[i].F.Length > 2 ? s[i].F[2] : "?") });
        }
        return pulls;
    }

    class SimEv { public DateTime T; public int Kind; public double Val; public int Hits = 1; public int CastIndex = -1; public double PrimaryConsume; }
    class Snap
    {
        public double Orb; public int RayCh, RayMaxCh, FlCh; public double RayT, FlT;
        public int GS, Frz, BF, FoF, TV, Ic, Comet, FR, FFE, AE;
        public bool AoeMode;
        public double BFAgeMs = 1e9, GSAgeMs = 1e9, FoFAgeMs = 1e9;
        public bool BFSoon, GSSoon, FoFSoon;
    }

    // 影响冰风暴充能速度的临时急速增益区间：
    // 2825 嗜血 / 80353 时间扭曲：+30%；1328807 Chronosurge：+8%；1319367 Sliver of Resonating Echoes：+10%。
    // 面板急速由 cfg.HastePct 提供（WCL hasteSpell / 32 / 100）。冰风暴基础充能 30 秒，2 层充能。
    class HasteIv { public DateTime S, E; public double F; }
    class HasteTimeline
    {
        public double StaticH = 1.0;
        List<HasteIv> ivs = new List<HasteIv>();
        static readonly int[] BuffIds = new int[] { 2825, 80353, 1328807, 1319367 };
        static readonly double[] BuffF = new double[] { 1.30, 1.30, 1.08, 1.10 };

        public HasteTimeline(Cfg cfg, Dictionary<int, List<AuraEv>> auras, DateTime pullStart, DateTime pullEnd)
        {
            StaticH = 1.0 + Math.Max(0.0, cfg.HastePct);
            for (int bi = 0; bi < BuffIds.Length; bi++)
            {
                List<AuraEv> list;
                if (auras == null || !auras.TryGetValue(BuffIds[bi], out list) || list == null) continue;
                DateTime open = DateTime.MinValue; bool on = false;
                foreach (var ae in list)
                {
                    if (ae.T < pullStart || ae.T > pullEnd) continue;
                    if (ae.Ev == "SPELL_AURA_APPLIED" || ae.Ev == "SPELL_AURA_REFRESH")
                    {
                        if (!on) { open = ae.T; on = true; }
                    }
                    else if (ae.Ev == "SPELL_AURA_REMOVED")
                    {
                        if (!on) { open = pullStart; on = true; }   // 战斗开始前已生效的增益（如开场时间扭曲）
                        if (ae.T > open) ivs.Add(new HasteIv { S = open, E = ae.T, F = BuffF[bi] });
                        on = false;
                    }
                }
                if (on && pullEnd > open) ivs.Add(new HasteIv { S = open, E = pullEnd, F = BuffF[bi] });
            }
        }

        // 返回包含面板急速与临时增益的总急速倍率（1.0 = 无急速）
        public double MultAt(DateTime t)
        {
            double m = StaticH;
            for (int i = 0; i < ivs.Count; i++)
                if (t >= ivs[i].S && t < ivs[i].E) m *= ivs[i].F;
            return m;
        }
    }

    class CdSim
    {
        public double Orb = 0;
        public int RayCh = 2; public double RayT = 0;
        public int FlCh = 2; public double FlT = 0;
        public double LastHaste = 1.0;
        Cfg cfg; bool ss; HasteTimeline ht;

        public CdSim(Cfg c, HasteTimeline timeline)
        {
            cfg = c; ss = c.Spec == "spellslinger"; ht = timeline;
            RayCh = c.RayMaxCharges > 0 ? c.RayMaxCharges : 1;
            LastHaste = ht != null ? ht.StaticH : (1.0 + Math.Max(0.0, c.HastePct));
        }

        // tNow 为本次推进区间起点；dt 秒内按区间中点的总急速倍率消耗冰风暴的“未急速基础充能秒数”
        public void Advance(DateTime tNow, double dt)
        {
            if (dt <= 0) return;
            double hm = ht != null ? ht.MultAt(tNow.AddSeconds(dt * 0.5)) : LastHaste;
            LastHaste = hm;
            int rayMax = cfg.RayMaxCharges > 0 ? cfg.RayMaxCharges : 1;
            if (Orb > 0) { Orb -= dt; if (Orb < 0) Orb = 0; }
            if (RayCh < rayMax)
            {
                RayT -= dt;
                while (RayT <= 0 && RayCh < rayMax)
                {
                    RayCh++;
                    if (RayCh < rayMax) RayT += cfg.RayRecharge; else RayT = 0;
                }
            }
            if (FlCh < 2)
            {
                FlT -= dt * hm;
                while (FlT <= 0 && FlCh < 2)
                {
                    FlCh++;
                    if (FlCh < 2) FlT += cfg.FlurryRecharge; else FlT = 0;
                }
            }
        }

        public void Apply(SimEv e)
        {
            if (e.Kind == 1) // 冰冷智慧触发：刷新当前充能（立刻返还 1 层，若已满 2 层则取消剩余充能计时）
            {
                if (FlCh < 2)
                {
                    FlCh++;
                    if (FlCh == 2) FlT = 0;
                }
            }
            else if (e.Kind == 2) // 施放寒冰宝珠
            {
                Orb = cfg.OrbCd;
            }
            else if (e.Kind == 3) // 施放冰霜射线
            {
                int rayMax = cfg.RayMaxCharges > 0 ? cfg.RayMaxCharges : 1;
                if (RayCh > 0)
                {
                    if (RayCh == rayMax && RayT <= 0) RayT = cfg.RayRecharge;
                    RayCh--;
                }
                else RayT = cfg.RayRecharge;
            }
            else if (e.Kind == 4) // 施放冰风暴
            {
                if (FlCh > 0)
                {
                    if (FlCh == 2 && FlT <= 0) FlT = cfg.FlurryRecharge;
                    FlCh--;
                }
                else FlT = cfg.FlurryRecharge;
            }
            else if (e.Kind == 5) // 施放冰枪术：粉碎冻结，触发宝珠/射线冷却缩减
            {
                if (Orb > 0)
                {
                    // 冰枪术每命中一个目标（主目标 + 分裂冰副目标）都触发命中缩减与粉碎层数缩减
                    Orb -= cfg.OrbLanceBaseCdr * (e.Hits > 0 ? e.Hits : 1) + cfg.OrbLanceStackCdr * e.Val;
                    if (Orb < 0) Orb = 0;
                }
                int rayMax = cfg.RayMaxCharges > 0 ? cfg.RayMaxCharges : 1;
                if (cfg.HasGlaciate && RayCh < rayMax && e.Val > 0)
                {
                    RayT -= cfg.RayCdrPerStack * e.Val;
                    while (RayT <= 0 && RayCh < rayMax)
                    {
                        RayCh++;
                        if (RayCh < rayMax) RayT += cfg.RayRecharge; else RayT = 0;
                    }
                }
            }
            else if (e.Kind == 6) // 疾咒：冰霜裂片直接伤害，宝珠 CD -0.25s
            {
                if (ss && Orb > 0)
                {
                    Orb -= cfg.OrbSplinterCdr;
                    if (Orb < 0) Orb = 0;
                }
            }
        }
    }

    // 游戏窗口 [t0,t1) 内命中的不同目标 GUID 数（参考奥法验证器的 AoeTargets）
    static void UpdateAoeMode(int hits, int threshold, ref bool mode, ref int want, ref int cnt)
    {
        int w = hits >= threshold ? 1 : 0;
        int cur = mode ? 1 : 0;
        if (w == cur) { want = -1; cnt = 0; }
        else
        {
            if (w == want) cnt++; else { want = w; cnt = 1; }
            if (cnt >= 2) { mode = (w == 1); want = -1; cnt = 0; }
        }
    }

    static int AoeTargets(Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg,
                          int[] spIds, DateTime t0, DateTime t1)
    {
        if (dmg == null || t1 <= t0) return 0;
        var set = new HashSet<string>();
        foreach (int spId in spIds)
        {
            List<KeyValuePair<DateTime, string>> arr;
            if (!dmg.TryGetValue(spId, out arr) || arr.Count == 0) continue;
            foreach (var kv in arr)
            {
                if (kv.Key < t0 || kv.Key >= t1) continue;
                if (string.IsNullOrEmpty(kv.Value)) continue;
                set.Add(kv.Value);
            }
        }
        return set.Count;
    }

    static double ApplyAgeMs(Dictionary<int, List<AuraEv>> auras, int id, DateTime t)
    {
        double age = 1e9;
        foreach (var e in LA(auras, id))
        {
            if (e.T > t) break;
            if (e.Ev == "SPELL_AURA_APPLIED" || e.Ev == "SPELL_AURA_APPLIED_DOSE" || e.Ev == "SPELL_AURA_REFRESH")
                age = (t - e.T).TotalMilliseconds;
        }
        return age;
    }

    static DateTime NextApplyTime(Dictionary<int, List<AuraEv>> auras, int id, DateTime t)
    {
        foreach (var ae in LA(auras, id))
        {
            if (ae.T <= t) continue;
            if (ae.Ev == "SPELL_AURA_APPLIED" || ae.Ev == "SPELL_AURA_APPLIED_DOSE" || ae.Ev == "SPELL_AURA_REFRESH")
                return ae.T;
        }
        return DateTime.MinValue;
    }

    static bool NearCast(DateTime t, List<DateTime> casts)
    {
        if (t == DateTime.MinValue || casts == null) return false;
        for (int i = 0; i < casts.Count; i++)
            if (Math.Abs((t - casts[i]).TotalMilliseconds) <= 200.0) return true;
        return false;
    }

    static bool ApplySoon(Dictionary<int, List<AuraEv>> auras, int id, DateTime t, double ms)
    {
        DateTime end = t.AddMilliseconds(ms);
        foreach (var e in LA(auras, id))
        {
            if (e.T <= t) continue;
            if (e.T > end) break;
            if (e.Ev == "SPELL_AURA_APPLIED" || e.Ev == "SPELL_AURA_APPLIED_DOSE" || e.Ev == "SPELL_AURA_REFRESH") return true;
        }
        return false;
    }

    static void AddUnique(List<int> vals, HashSet<int> seen, int v)
    {
        if (seen.Add(v)) vals.Add(v);
    }

    // 冻结是挂在目标身上的减益：多目标时必须按单个目标取层数，不能被其他目标的层数事件覆盖
    static string FreezePrimaryTarget(Dictionary<int, List<AuraEv>> auras, DateTime t)
    {
        var list = LA(auras, Ids.Freezing);
        var seen = new HashSet<string>();
        foreach (var e in list) if (!string.IsNullOrEmpty(e.Target)) seen.Add(e.Target);
        string best = null;
        int bv = -1;
        foreach (string tg in seen)
        {
            int v = StackAtTarget(list, tg, t);
            if (v > bv) { bv = v; best = tg; }
        }
        return best;
    }

    static int FreezeStackAt(Dictionary<int, List<AuraEv>> auras, DateTime t)
    {
        string tg = FreezePrimaryTarget(auras, t);
        if (tg == null) return StackAt(auras, Ids.Freezing, t);
        return StackAtTarget(LA(auras, Ids.Freezing), tg, t);
    }

    // 收集判断时点前后窗口内出现过的层数状态，用于层数阈值的判断窗口
    static List<int> StackValuesInWindow(Dictionary<int, List<AuraEv>> auras, int id, DateTime t, double ms)
    {
        var vals = new List<int>();
        var seen = new HashSet<int>();
        DateTime a = t.AddMilliseconds(-ms), b = t.AddMilliseconds(ms);
        string tg = id == Ids.Freezing ? FreezePrimaryTarget(auras, t) : null;
        if (id == Ids.Freezing && tg != null)
        {
            var list = LA(auras, id);
            AddUnique(vals, seen, StackAtTarget(list, tg, t));
            AddUnique(vals, seen, StackAtTarget(list, tg, a));
            foreach (var e in list)
            {
                if (e.T < a) continue;
                if (e.T > b) break;
                if (e.Target != tg) continue;
                AddUnique(vals, seen, StackAtTarget(list, tg, e.T.AddMilliseconds(-1)));
                AddUnique(vals, seen, StackAtTarget(list, tg, e.T));
            }
            AddUnique(vals, seen, StackAtTarget(list, tg, b));
            return vals;
        }
        AddUnique(vals, seen, StackAt(auras, id, t));
        AddUnique(vals, seen, StackAt(auras, id, a));
        foreach (var e in LA(auras, id))
        {
            if (e.T < a) continue;
            if (e.T > b) break;
            AddUnique(vals, seen, StackAt(auras, id, e.T.AddMilliseconds(-1)));
            AddUnique(vals, seen, StackAt(auras, id, e.T));
        }
        AddUnique(vals, seen, StackAt(auras, id, b));
        return vals;
    }

    // 最近一次获得冰川尖刺！的时间和，用于判断上一发冰川尖刺是否已经消耗掉该增益
    static DateTime LastApplyTime(Dictionary<int, List<AuraEv>> auras, int id, DateTime t)
    {
        DateTime r = DateTime.MinValue;
        List<AuraEv> arr;
        if (auras == null || !auras.TryGetValue(id, out arr) || arr == null) return r;
        foreach (var ae in arr)
        {
            if (ae.T > t) continue;
            if (ae.Ev == "SPELL_AURA_APPLIED" || ae.Ev == "SPELL_AURA_APPLIED_DOSE" || ae.Ev == "SPELL_AURA_REFRESH")
                if (ae.T > r) r = ae.T;
        }
        return r;
    }

    static void ClearConsumedGS(Snap s, DateTime oldApply, DateTime prevStart)
    {
        if (s == null || s.GS <= 0 || oldApply == DateTime.MinValue || oldApply > prevStart) return;
        s.GS = 0;
        s.GSAgeMs = -1;
        s.GSSoon = false;
    }

    static Snap SimSnap(Cfg cfg, Dictionary<int, List<AuraEv>> auras, List<SimEv> evs, DateTime pullStart,
                        bool aoeMode, int aoeHits, DateTime t, HasteTimeline ht)
    {
        var sim = new CdSim(cfg, ht);
        DateTime cur = pullStart;
        foreach (var e in evs)
        {
            if (e.T > t) break;
            sim.Advance(cur, (e.T - cur).TotalSeconds);
            cur = e.T;
            sim.Apply(e);
        }
        sim.Advance(cur, (t - cur).TotalSeconds);
        Snap s = new Snap();
        s.Orb = sim.Orb; s.RayCh = sim.RayCh; s.RayMaxCh = cfg.RayMaxCharges > 0 ? cfg.RayMaxCharges : 1;
        s.RayT = sim.RayT; s.FlCh = sim.FlCh;
        s.FlT = sim.FlT / (sim.LastHaste > 0.01 ? sim.LastHaste : 1.0);   // 展示用：折算成当前急速下的剩余秒数
        s.GS = StackAt(auras, Ids.GSProc, t);
        s.Frz = FreezeStackAt(auras, t);
        s.BF = StackAt(auras, Ids.BrainFreeze, t);
        s.FoF = StackAt(auras, Ids.FingersOfFrost, t);
        s.GSAgeMs = ApplyAgeMs(auras, Ids.GSProc, t);
        s.BFAgeMs = ApplyAgeMs(auras, Ids.BrainFreeze, t);
        s.FoFAgeMs = ApplyAgeMs(auras, Ids.FingersOfFrost, t);
        s.GSSoon = s.GS == 0 && ApplySoon(auras, Ids.GSProc, t, 750);
        s.BFSoon = s.BF == 0 && ApplySoon(auras, Ids.BrainFreeze, t, 750);
        s.FoFSoon = s.FoF == 0 && ApplySoon(auras, Ids.FingersOfFrost, t, 300);
        s.TV = StackAt(auras, Ids.ThermalVoid, t);
        s.Ic = StackAt(auras, Ids.Icicles, t);
        s.Comet = StackAt(auras, Ids.CometProc, t);
        s.FR = StackAt(auras, Ids.FreezingRain, t);
        s.FFE = StackAt(auras, Ids.FrostfireEmpowerment, t);
        s.AE = aoeHits < 1 ? 1 : aoeHits;
        s.AoeMode = aoeMode;
        return s;
    }

    // 返回期望法术 key；usedOpen 里记录已经消耗掉的一次性起手行号
    static string Eval(Cfg cfg, Snap s, HashSet<int> used, out int line)
    {
        return Eval(cfg, s, used, out line, -1, -1, -1, -1, false, false);
    }

    static string Eval(Cfg cfg, Snap s, HashSet<int> used, out int line, bool suppressOrb)
    {
        return Eval(cfg, s, used, out line, -1, -1, -1, -1, suppressOrb, false, false);
    }

    static string Eval(Cfg cfg, Snap s, HashSet<int> used, out int line, bool suppressOrb, bool suppressGlacial)
    {
        return Eval(cfg, s, used, out line, -1, -1, -1, -1, suppressOrb, suppressGlacial, false);
    }

    static string Eval(Cfg cfg, Snap s, HashSet<int> used, out int line, bool suppressOrb, bool suppressGlacial, bool suppressFlurry)
    {
        return Eval(cfg, s, used, out line, -1, -1, -1, -1, suppressOrb, suppressGlacial, suppressFlurry);
    }

    // bfOv / gsOv / fofOv：-1 按实际状态，0 视为不存在，1 视为存在（用于 0.75/0.3 秒判断窗口）
    // frzOv：冻结层数覆盖值，-1 按实际层数（用于 0.75 秒冻结层数判断窗口）
    // suppressOrb / suppressGlacial / suppressFlurry：忽略对应条件（下一发就是该技能时改判其他条件）
    static string Eval(Cfg cfg, Snap s, HashSet<int> used, out int line, int bfOv, int gsOv, int fofOv, int frzOv, bool suppressOrb = false, bool suppressGlacial = false, bool suppressFlurry = false)
    {
        line = 0;
        int bf = bfOv >= 0 ? bfOv : s.BF;
        int gs = suppressGlacial ? 0 : (gsOv >= 0 ? gsOv : s.GS);
        int fof = fofOv >= 0 ? fofOv : s.FoF;
        int frz = frzOv >= 0 ? frzOv : s.Frz;
        bool rayCastable = s.RayCh > 0 && s.Comet == 0;
        bool orbCastable = !suppressOrb && s.Orb <= OrbJudgeWindow;
        bool flurryReady = !suppressFlurry && s.FlCh > 0;
        if (cfg.Spec == "spellslinger")
        {
            // actions.cds 起手一次性行
            if (!used.Contains(cfg.S_OrbOpen) && orbCastable) { line = cfg.S_OrbOpen; return "orb"; }
            if (!used.Contains(cfg.S_LanceOpen)) { line = cfg.S_LanceOpen; return "lance"; }
            if (!used.Contains(cfg.S_RayOpen) && rayCastable) { line = cfg.S_RayOpen; return "ray"; }
            // 通用 cds：射线带 charges=2 条件，只有 2 层充能天赋且当前 2 层才先打
            if (rayCastable && s.RayMaxCh >= 2 && s.RayCh >= 2) { line = cfg.RayCd; return "ray"; }
            // actions.spellslinger
            if (orbCastable && s.TV == 0) { line = cfg.S_Orb; return "orb"; }
            if (bf > 0 && s.TV == 0 && flurryReady) { line = cfg.S_FlurryBF; return "flurry"; }
            if (fof == 2) { line = cfg.S_Lance2; return "lance"; }
            if (gs > 0) { line = cfg.S_GS; return "glacial"; }
            if ((frz > 11 || fof > 0) && s.TV > 0) { line = cfg.S_LanceTV; return "lance"; }
            if ((frz > 5 || fof > 0) && s.TV == 0) { line = cfg.S_LanceDown; return "lance"; }
            if (flurryReady) { line = cfg.S_FlurryCD; return "flurry"; }
            if ((s.Ic <= 2 || s.AE >= 3) && s.Orb > 6.0 && rayCastable) { line = cfg.S_Ray; return "ray"; }
            line = cfg.S_Bolt; return "frostbolt";
        }
        else
        {
            // actions.cds 起手一次性行（霜火）
            if (!used.Contains(cfg.F_RayOpen) && rayCastable) { line = cfg.F_RayOpen; return "ray"; }
            if (!used.Contains(cfg.F_OrbOpen) && orbCastable) { line = cfg.F_OrbOpen; return "orb"; }
            if (rayCastable && s.RayMaxCh >= 2 && s.RayCh >= 2) { line = cfg.RayCd; return "ray"; }
            // actions.frostfire
            if (gs > 0) { line = cfg.F_GS; return "glacial"; }
            if (orbCastable && (s.TV == 0 || s.AE >= 5)) { line = cfg.F_Orb; return "orb"; }
            if (rayCastable && !(cfg.F_RayNoHof4 && cfg.HasHandOfFrost4)) { line = cfg.F_Ray; return "ray"; }
            if (s.Comet > 0) { line = cfg.F_Comet; return "comet"; }
            if (bf > 0 && s.TV == 0 && flurryReady) { line = cfg.F_FlurryBF; return "flurry"; }
            if (fof == 2) { line = cfg.F_Lance2; return "lance"; }
            if (fof > 0 && s.TV > 0) { line = cfg.F_LanceTV; return "lance"; }
            if (frz >= 11) { line = cfg.F_LanceFrz; return "lance"; }
            if (flurryReady) { line = cfg.F_FlurryCD; return "flurry"; }
            if (rayCastable && (s.AE <= 2 || s.FFE == 0)) { line = cfg.F_Ray2; return "ray"; }
            line = cfg.F_Bolt; return "frostfire";
        }
    }

    // 偏差分类：优先按「漏掉的更高优先级动作」区分，实际提前施放则单独归类
    static string DevTag(Cfg cfg, Snap s, string exp, string actual)
    {
        if (exp == actual) return "";
        if (exp == "orb") return "D2 寒冰宝珠可用却未先打";
        if (actual == "orb") return "D3 寒冰宝珠条件不符仍打";
        if (exp == "flurry") return "D4 冰风暴可用却未先打";
        if (actual == "flurry") return "D5 冰风暴条件不符或优先级不足仍打";
        if (exp == "glacial") return "D6 冰川尖刺可用却未先打";
        if (actual == "glacial") return "D7 冰川尖刺条件不符仍打";
        if (exp == "lance")
            return s.FoF >= 2 ? "D8 寒冰指2层未先打冰枪术" : "D9 冻结层数达标未先打冰枪术";
        if (actual == "lance") return "D10 冰枪术条件不符或优先级不足仍打";
        if (exp == "blizzard") return "D11 暴风雪可用却未先打";
        if (actual == "blizzard") return "D12 暴风雪条件不符或优先级不足仍打";
        if (exp == "ray") return "D13 冰霜射线可用却未先打";
        if (exp == "comet") return "D14 彗星风暴可用却未先打";
        if (actual == "comet") return "D15 彗星风暴条件不符仍打";
        if (exp == "frostbolt" || exp == "frostfire") return "D16 应打填充却打其他技能";
        return "D1 期望" + Ids.Cn[exp];
    }

    public static Res Analyze(List<Cast> casts, Dictionary<int, List<DateTime>> starts,
                              Dictionary<int, List<AuraEv>> auras,
                              Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg,
                              List<Pull> pulls, Cfg cfg)
    {
        List<ChgEv> chg;
        return AnalyzeFrom(casts, starts, auras, dmg, pulls, cfg, new List<ChgEv>());
    }

    public static Res AnalyzeFrom(List<Cast> casts, Dictionary<int, List<DateTime>> starts,
                                  Dictionary<int, List<AuraEv>> auras,
                                  Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg,
                                  List<Pull> pulls, Cfg cfg, List<ChgEv> chg)
    {
        Res res = new Res();
        DeathT.Clear();
        if (chg != null) foreach (var e in chg) if (e.Kind == 4) DeathT.Add(e.T);
        if (pulls == null) pulls = new List<Pull>();
        if (casts == null) casts = new List<Cast>();
        if (auras == null) auras = new Dictionary<int, List<AuraEv>>();
        if (dmg == null) dmg = new Dictionary<int, List<KeyValuePair<DateTime, string>>>();
        res.Casts = casts.Count;
        int ac = 0; foreach (var l in auras.Values) ac += l.Count; res.Auras = ac;
        int dc = 0; foreach (var l in dmg.Values) dc += l.Count; res.Dmg = dc;

        var usedStarts = new Dictionary<int, HashSet<DateTime>>();
        for (int pi = 0; pi < pulls.Count; pi++)
        {
            Pull p = pulls[pi];
            var pullCasts = new List<Cast>();
            foreach (var c in casts)
                if (c.T >= p.Start && c.T <= p.End) pullCasts.Add(c);
            pullCasts.Sort(delegate(Cast a, Cast b)
            { int k = a.T.CompareTo(b.T); return k != 0 ? k : a.Seq.CompareTo(b.Seq); });

            // 每个实际施法的起点（读条技能取最近一次 SPELL_CAST_START；瞬发取施法成功时刻）
            var rowStarts = new List<DateTime>();
            var localUsed = new HashSet<DateTime>();
            foreach (var c in pullCasts)
            {
                DateTime st = c.T;
                List<DateTime> lst;
                if (starts != null && starts.TryGetValue(c.Id, out lst))
                {
                    DateTime best = DateTime.MinValue;
                    foreach (var t in lst)
                    {
                        if (t <= c.T && t >= c.T.AddSeconds(-5) && !localUsed.Contains(t) && t > best) best = t;
                    }
                    if (best != DateTime.MinValue) { st = best; localUsed.Add(best); }
                }
                rowStarts.Add(st);
            }

            // 预计算每个冰枪术粉碎层数、Sim 事件
            // 冰枪伤害 228598：单体命中 1 个目标；有分裂冰（Splitting Ice）时同时命中副目标。
            // 每个被命中的目标分别计算冻结消耗，多目标时主目标 + 副目标全部计入冷却缩减。
            var evs = new List<SimEv>();
            var simByCast = new SimEv[pullCasts.Count];
            int seqTie = 0;
            List<KeyValuePair<DateTime, string>> lanceDmg = null;
            dmg.TryGetValue(228598, out lanceDmg);
            List<AuraEv> freezeAuras = LA(auras, Ids.Freezing);
            for (int ci = 0; ci < pullCasts.Count; ci++)
            {
                Cast c = pullCasts[ci];
                DateTime st = rowStarts[ci];
                SimEv ev = new SimEv { T = st, Kind = 0, CastIndex = ci };
                simByCast[ci] = ev;
                if (c.Sp == "orb") ev.Kind = 2;
                else if (c.Sp == "ray") ev.Kind = 3;
                else if (c.Sp == "flurry") ev.Kind = 4;
                else if (c.Sp == "lance")
                {
                    ev.Kind = 5;
                    int tv = StackAt(auras, Ids.ThermalVoid, st.AddMilliseconds(-5));
                    int fof = StackAt(auras, Ids.FingersOfFrost, st.AddMilliseconds(-5));
                    bool ss = cfg.Spec == "spellslinger";
                    double fofVal = ss ? cfg.LanceFoFSS
                                       : (tv > 0 ? cfg.LanceStacksTVFF : cfg.LanceFoFFF);
                    double cap = ss ? (tv > 0 ? cfg.LanceStacksTVSS : cfg.LanceStacksBaseSS)
                                    : (tv > 0 ? cfg.LanceStacksTVFF : cfg.LanceStacksBaseFF);
                    // 找出本次冰枪命中（含副目标）的伤害事件，按目标去重
                    var hitTargets = new List<string>();
                    var hitTimes = new List<DateTime>();
                    if (lanceDmg != null)
                    {
                        foreach (var kv in lanceDmg)
                        {
                            if (kv.Key < st) continue;
                            if (kv.Key > st.AddMilliseconds(650)) break;
                            if (hitTargets.Contains(kv.Value)) continue;
                            hitTargets.Add(kv.Value);
                            hitTimes.Add(kv.Key);
                        }
                    }
                    if (hitTargets.Count == 0)
                    {
                        // 旧日志缺少冰枪伤害事件时退回单目标口径
                        ev.Hits = 1;
                        int fr0 = FreezeStackAt(auras, st.AddMilliseconds(-5));
                        ev.Val = fof > 0 ? fofVal : Math.Min((double)fr0, cap);
                        ev.PrimaryConsume = fof > 0 ? 0 : Math.Min((double)fr0, cap);
                    }
                    else
                    {
                        ev.Hits = hitTargets.Count;
                        double total = 0;
                        for (int h = 0; h < hitTargets.Count; h++)
                        {
                            double take;
                            if (fof > 0)
                                take = fofVal;   // 寒冰指：每个命中目标视为粉碎固定层数，实际冻结层数不变
                            else
                            {
                                int fr = StackAtTarget(freezeAuras, hitTargets[h], hitTimes[h].AddMilliseconds(-1));
                                take = Math.Min((double)fr, cap);
                            }
                            if (h == 0) ev.PrimaryConsume = fof > 0 ? 0 : take;
                            total += take;
                        }
                        ev.Val = total;
                    }
                    if (ev.Val < 0) ev.Val = 0;
                }
                if (ev.Kind != 0) { seqTie++; evs.Add(ev); }
            }
            if (cfg.Spec == "spellslinger")
            {
                List<KeyValuePair<DateTime, string>> spl;
                if (dmg.TryGetValue(Ids.SplinterDmg, out spl))
                    foreach (var kv in spl)
                        if (kv.Key >= p.Start && kv.Key <= p.End)
                            evs.Add(new SimEv { T = kv.Key, Kind = 6 });
            }
            foreach (var ae in LA(auras, Ids.BrainFreeze))
            {
                if (ae.T < p.Start || ae.T > p.End) continue;
                if (ae.Ev == "SPELL_AURA_APPLIED" || ae.Ev == "SPELL_AURA_APPLIED_DOSE" || ae.Ev == "SPELL_AURA_REFRESH")
                    evs.Add(new SimEv { T = ae.T, Kind = 1 });
            }
            evs.Sort(delegate(SimEv a, SimEv b)
            { int k = a.T.CompareTo(b.T); return k != 0 ? k : a.Kind.CompareTo(b.Kind); });
            HasteTimeline ht = new HasteTimeline(cfg, auras, p.Start, p.End);

            // AOE / 单体模式（参考奥法验证器）：
            // 用寒冰宝珠 84721、暴风雪 190357 施法完成后 2 秒内命中的不同目标数判断，
            // 临界爆发符文 1325140、解离射线 418735、碎裂 1246949 每次触发按 0.5 秒内命中的不同目标数判断；
            // 这些都是同级判断选项，都走连续两次同向才切换的规则，不接管、不阻塞其他来源，也不自动回落。
            int aoeTh = cfg.AoeThreshold > 0 ? cfg.AoeThreshold : 2;
            var eventSamples = new List<KeyValuePair<DateTime, int>>();
            int[][] sampleIds = new int[][] { Ids.AoeRuneIds, Ids.AoeRayIds, Ids.AoeShatterIds };
            if (dmg != null)
            {
                foreach (int[] sids in sampleIds)
                {
                    List<KeyValuePair<DateTime, string>> raw;
                    if (!dmg.TryGetValue(sids[0], out raw) || raw == null || raw.Count == 0) continue;
                    var sorted = new List<KeyValuePair<DateTime, string>>(raw);
                    sorted.Sort(delegate(KeyValuePair<DateTime, string> a1, KeyValuePair<DateTime, string> b1)
                    { return a1.Key.CompareTo(b1.Key); });
                    DateTime lastP = DateTime.MinValue;
                    foreach (var kv in sorted)
                    {
                        if (kv.Key < p.Start || kv.Key > p.End) continue;
                        if (lastP != DateTime.MinValue && (kv.Key - lastP).TotalMilliseconds < 500) continue;
                        int n = AoeTargets(dmg, sids, kv.Key, kv.Key.AddMilliseconds(500));
                        eventSamples.Add(new KeyValuePair<DateTime, int>(kv.Key, n));
                        lastP = kv.Key;
                    }
                }
            }
            eventSamples.Sort(delegate(KeyValuePair<DateTime, int> a1, KeyValuePair<DateTime, int> b1)
            { return a1.Key.CompareTo(b1.Key); });
            bool[] rowAoe = new bool[pullCasts.Count];
            int[] rowHits = new int[pullCasts.Count];
            bool aoeMode = false;
            int aoeWant = -1, aoeCnt = 0, lastHits = 1, rIdx = 0;
            for (int i = 0; i < pullCasts.Count; i++)
            {
                Cast mc = pullCasts[i];
                DateTime mst = rowStarts[i];
                while (rIdx < eventSamples.Count && eventSamples[rIdx].Key <= mst)
                {
                    int rn = eventSamples[rIdx].Value;
                    rIdx++;
                    if (rn > 0)
                    {
                        lastHits = rn;
                        UpdateAoeMode(rn, aoeTh, ref aoeMode, ref aoeWant, ref aoeCnt);
                    }
                }
                if (mc.Sp == "orb" || mc.Sp == "blizzard")
                {
                    DateTime wEnd = mc.T.AddSeconds(2.0);
                    if (wEnd > p.End) wEnd = p.End;
                    int[] ids = mc.Sp == "orb" ? Ids.AoeOrbIds : Ids.AoeBlizzardIds;
                    int tg = AoeTargets(dmg, ids, mc.T, wEnd);
                    if (tg > 0)
                    {
                        lastHits = tg;
                        UpdateAoeMode(tg, aoeTh, ref aoeMode, ref aoeWant, ref aoeCnt);
                    }
                }
                rowAoe[i] = aoeMode;
                rowHits[i] = lastHits;
            }

            var orbGsStarts = new List<DateTime>();
            for (int i = 0; i < pullCasts.Count; i++)
                if (pullCasts[i].Sp == "orb" || pullCasts[i].Sp == "glacial")
                    orbGsStarts.Add(rowStarts[i]);

            var usedOpen = new HashSet<int>();
            for (int i = 0; i < pullCasts.Count; i++)
            {
                var c = pullCasts[i];
                DateTime st = rowStarts[i];
                DateTime tDec = st.AddMilliseconds(-LeadMs);
                Snap s0 = SimSnap(cfg, auras, evs, p.Start, rowAoe[i], rowHits[i], tDec, ht);
                // 上一发是冰川尖刺时，施放成功会消耗「冰川尖刺！」增益；
                // 日志移除光环的时间可能晚于下一发判定时点（如 76.9 秒冰川尖刺后立刻冰枪），按已消耗处理
                bool prevGlacial = i > 0 && pullCasts[i - 1].Sp == "glacial";
                DateTime gsOldApply = prevGlacial ? LastApplyTime(auras, Ids.GSProc, tDec) : DateTime.MinValue;
                if (prevGlacial) ClearConsumedGS(s0, gsOldApply, rowStarts[i - 1]);
                Row r = new Row { Pi = pi, Sp = c.Sp, Name = Ids.Cn[c.Sp], T = c.T, Start = st, Seq = c.Seq,
                    Prev = i > 0 ? pullCasts[i - 1].Sp : null, Aoe = rowAoe[i] };
                FillRow(r, s0);
                if (c.Sp == "lance" && simByCast[i] != null)
                {
                    int after = s0.Frz;
                    if (simByCast[i].PrimaryConsume > 0)
                        after = Math.Max(0, s0.Frz - (int)Math.Round(simByCast[i].PrimaryConsume));
                    r.FrzAfter = after;   // 状态列展示冰枪消耗冻结：冻结X→Y
                }

                if (i < 3 || c.Sp == "ray" || c.Sp == "blizzard")
                {
                    // 每场前 3 个法术属于起手；冰霜射线和暴风雪不参与判定
                    r.Exp = c.Sp; r.Grade = "init"; r.Tag = ""; r.AplLine = 0;
                }
                else
                {
                    int line0;
                    string exp0 = Eval(cfg, s0, usedOpen, out line0);
                    r.AplLine = line0;
                    bool nextIsOrb = i + 1 < pullCasts.Count && pullCasts[i + 1].Sp == "orb";
                    bool nextIsGlacial = i + 1 < pullCasts.Count && pullCasts[i + 1].Sp == "glacial";
                    bool nextIsFlurry = i + 1 < pullCasts.Count && pullCasts[i + 1].Sp == "flurry";
                    bool skipOrb = false, skipGlacial = false, skipFlurry = false;
                    if (exp0 == c.Sp)
                    {
                        r.Exp = c.Sp; r.Grade = "ok"; r.Tag = "";
                    }
                    else
                    {
                        // 被判 D2 的下一个技能就是寒冰宝珠：本发不判 D2，改按忽略宝珠后的条件重新验证
                        if (exp0 == "orb" && c.Sp != "orb" && nextIsOrb)
                        {
                            skipOrb = true;
                            exp0 = Eval(cfg, s0, usedOpen, out line0, true, false, false);
                            r.AplLine = line0;
                        }
                        // 被判 D6 的下一个技能就是冰川尖刺：本发不判 D6，改按忽略冰川尖刺后的条件重新验证
                        if (exp0 == "glacial" && c.Sp != "glacial" && nextIsGlacial)
                        {
                            skipGlacial = true;
                            exp0 = Eval(cfg, s0, usedOpen, out line0, skipOrb, true, false);
                            r.AplLine = line0;
                        }
                        // 被判 D4 的下一个技能就是冰风暴：本发不判 D4，改按忽略冰风暴后的条件重新验证
                        if (exp0 == "flurry" && c.Sp != "flurry" && nextIsFlurry)
                        {
                            skipFlurry = true;
                            exp0 = Eval(cfg, s0, usedOpen, out line0, skipOrb, skipGlacial, true);
                            r.AplLine = line0;
                        }
                        if (exp0 == c.Sp)
                        {
                            r.Exp = c.Sp; r.Grade = "ok"; r.Tag = "";
                            var skipWy = new List<string>();
                            if (skipOrb) skipWy.Add("下一发是寒冰宝珠，本发不判 D2，按跳过寒冰宝珠后的条件验证为一致");
                            if (skipGlacial) skipWy.Add("下一发是冰川尖刺，本发不判 D6，按跳过冰川尖刺后的条件验证为一致");
                            if (skipFlurry) skipWy.Add("下一发是冰风暴，本发不判 D4，按跳过冰风暴后的条件验证为一致");
                            r.Why = string.Join("；", skipWy.ToArray());
                        }
                        else
                        {
                        // 冰冷智慧 / 冰川尖刺：触发前后各 0.75 秒判断窗口；寒冰指：0.3 秒
                        bool bfDown = s0.BF > 0 && s0.BFAgeMs <= 750.0;
                        bool bfSoon = s0.BF == 0 && s0.BFSoon;
                        bool gsDown = s0.GS > 0 && s0.GSAgeMs <= 750.0;
                        bool gsSoon = s0.GS == 0 && s0.GSSoon;
                        bool fofDown = s0.FoF > 0 && s0.FoFAgeMs <= 300.0;
                        bool fofSoon = s0.FoF == 0 && s0.FoFSoon;
                        // 宝珠/冰川尖刺直接给的寒冰指不享受 0.3 秒判断窗口
                        if (fofDown && NearCast(LastApplyTime(auras, Ids.FingersOfFrost, tDec), orbGsStarts)) fofDown = false;
                        if (fofSoon && NearCast(NextApplyTime(auras, Ids.FingersOfFrost, tDec), orbGsStarts)) fofSoon = false;
                        int[] bfo = new int[] { -1, -1 };
                        int[] gso = new int[] { -1, -1 };
                        int[] fofo = new int[] { -1, -1 };
                        if (bfDown) bfo[0] = 0; else if (bfSoon) bfo[0] = 1;
                        if (gsDown) gso[0] = 0; else if (gsSoon) gso[0] = 1;
                        if (fofDown) fofo[0] = 0; else if (fofSoon) fofo[0] = 1;
                        // 冻结层数：判断时点前后 0.75 秒内出现过的层数状态都纳入判断窗口
                        var frzList = new List<int>();
                        frzList.Add(-1);
                        foreach (int fv in StackValuesInWindow(auras, Ids.Freezing, tDec, FrzJudgeWindowMs))
                            if (fv != s0.Frz) frzList.Add(fv);
                        int[] frzo = frzList.ToArray();
                        bool graceHit = false;
                        for (int ai = 0; ai < 2 && !graceHit; ai++)
                        {
                            for (int bi = 0; bi < 2 && !graceHit; bi++)
                            {
                                for (int ci = 0; ci < 2 && !graceHit; ci++)
                                {
                                    for (int fi = 0; fi < frzo.Length && !graceHit; fi++)
                                    {
                                        if (bfo[ai] < 0 && gso[bi] < 0 && fofo[ci] < 0 && frzo[fi] < 0) continue;
                                        int gl;
                                        string ge = Eval(cfg, s0, usedOpen, out gl, bfo[ai], gso[bi], fofo[ci], frzo[fi], skipOrb, skipGlacial, skipFlurry);
                                        if (ge != c.Sp) continue;
                                        var wy = new List<string>();
                                        if (bfo[ai] == 0) wy.Add("冰冷智慧刚触发（0.75秒判断窗口）");
                                        else if (bfo[ai] == 1) wy.Add("0.75秒内将触发冰冷智慧（预读窗口）");
                                        if (gso[bi] == 0) wy.Add("冰川尖刺刚触发（0.75秒判断窗口）");
                                        else if (gso[bi] == 1) wy.Add("0.75秒内将触发冰川尖刺（预读窗口）");
                                        if (fofo[ci] == 0) wy.Add("寒冰指刚触发（0.3秒判断窗口）");
                                        else if (fofo[ci] == 1) wy.Add("0.3秒内将触发寒冰指（预读窗口）");
                                        if (frzo[fi] >= 0) wy.Add("冻结层数处于0.75秒判断窗口（按" + frzo[fi] + "层判定）");
                                        r.Exp = c.Sp; r.Grade = "ok"; r.Tag = ""; r.AplLine = gl;
                                        r.Why = string.Join("、", wy.ToArray());
                                        graceHit = true;
                                    }
                                }
                            }
                        }
                        if (!graceHit)
                        {
                            Snap sEarly = SimSnap(cfg, auras, evs, p.Start, rowAoe[i], rowHits[i], tDec.AddMilliseconds(-cfg.TolMs), ht);
                            Snap sLate = SimSnap(cfg, auras, evs, p.Start, rowAoe[i], rowHits[i], tDec.AddMilliseconds(cfg.TolMs), ht);
                            if (prevGlacial)
                            {
                                ClearConsumedGS(sEarly, gsOldApply, rowStarts[i - 1]);
                                ClearConsumedGS(sLate, gsOldApply, rowStarts[i - 1]);
                            }
                            int dl, dr;
                            string eL = Eval(cfg, sEarly, usedOpen, out dl, skipOrb, skipGlacial, skipFlurry);
                            string eR = Eval(cfg, sLate, usedOpen, out dr, skipOrb, skipGlacial, skipFlurry);
                            if (eL == c.Sp || eR == c.Sp)
                            {
                                r.Exp = "border"; r.Grade = "border"; r.Tag = "B1 边界";
                            }
                            else
                            {
                                r.Exp = exp0; r.Grade = "bad"; r.Tag = DevTag(cfg, s0, exp0, c.Sp);
                                var skipBadWy = new List<string>();
                                if (skipOrb) skipBadWy.Add("下一发是寒冰宝珠，本发不判 D2，已按跳过寒冰宝珠后的条件验证");
                                if (skipGlacial) skipBadWy.Add("下一发是冰川尖刺，本发不判 D6，已按跳过冰川尖刺后的条件验证");
                                if (skipFlurry) skipBadWy.Add("下一发是冰风暴，本发不判 D4，已按跳过冰风暴后的条件验证");
                                if (skipBadWy.Count > 0) r.Why = string.Join("；", skipBadWy.ToArray());
                            }
                        }
                        }
                    }
                }

                // 实际施法会消耗对应的一次性起手行
                if (cfg.Spec == "spellslinger")
                {
                    if (c.Sp == "orb") usedOpen.Add(cfg.S_OrbOpen);
                    else if (c.Sp == "lance") usedOpen.Add(cfg.S_LanceOpen);
                    else if (c.Sp == "ray") usedOpen.Add(cfg.S_RayOpen);
                }
                else
                {
                    if (c.Sp == "ray") usedOpen.Add(cfg.F_RayOpen);
                    else if (c.Sp == "orb") usedOpen.Add(cfg.F_OrbOpen);
                }
                res.Rows.Add(r);
            }
        }

        // 统计
        var tagCnt = new Dictionary<string, int>();
        foreach (var r in res.Rows)
        {
            if (r.Grade == "ok") res.Ok++;
            if (r.Grade == "border") res.Border++;
            if (!string.IsNullOrEmpty(r.Tag))
            {
                string code = Verdict.Code(r);
                int n; tagCnt.TryGetValue(code, out n); tagCnt[code] = n + 1;
            }
        }
        foreach (var kv in tagCnt) res.Tags.Add(new KeyValuePair<string, int>(kv.Key, kv.Value));
        res.Tags.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return b.Value.CompareTo(a.Value); });
        int dec, ok, bad, skip;
        Verdict.Stat(res.Rows, null, out dec, out ok, out bad, out skip);
        res.Dec = dec; res.Ok = ok; res.Rate = Verdict.Rate(ok, dec);
        return res;
    }

    static void FillRow(Row r, Snap s)
    {
        r.GS = s.GS; r.Frz = s.Frz; r.BF = s.BF; r.FoF = s.FoF; r.TV = s.TV; r.Icicles = s.Ic;
        r.Comet = s.Comet; r.FreezingRain = s.FR; r.FFE = s.FFE;
        r.OrbRemain = s.Orb; r.RayCharges = s.RayCh; r.RayTimer = s.RayT;
        r.FlurryCharges = s.FlCh; r.FlurryTimer = s.FlT;
        r.OrbReady = s.Orb <= OrbJudgeWindow; r.RayReady = s.RayCh > 0; r.FlurryReady = s.FlCh > 0;
        r.Aoe = s.AoeMode;
        // 兼容字段
        r.Salvo = s.Frz; r.Clear = s.BF; r.ClearNow = s.BF;
        r.Soul = s.TV > 0; r.Proc = s.FoF > 0; r.TotmReady = r.OrbReady;
        r.Om = s.Comet > 0; r.OmNow = s.Comet > 0;
    }

    public static string Grade(Row r) { return r.Grade ?? ""; }

    public static string GradeTxt(Row r)
    {
        if (r == null) return "";
        if (r.Grade == "init") return "不参与判定";
        if (r.Grade == "border") return "边界";
        if (r.Grade == "bad")
        {
            string code = Verdict.Code(r);
            return string.IsNullOrEmpty(code) ? "偏差" : "偏差 " + code;
        }
        if (r.Grade == "ok") return "一致";
        return "";
    }

    public static string StateStr(Row r)
    {
        if (r == null) return "";
        if (r.Sp == "death") return "阵亡";
        var parts = new List<string>();
        if (r.GS > 0) parts.Add("冰川尖刺");
        if (r.Frz > 0 || (r.FrzAfter >= 0 && r.FrzAfter != r.Frz))
            parts.Add((r.FrzAfter >= 0 && r.FrzAfter != r.Frz)
                ? "冻结" + r.Frz + "→" + r.FrzAfter
                : "冻结" + r.Frz);
        if (r.BF > 0) parts.Add("冰冷智慧");
        if (r.FoF > 0) parts.Add("寒冰指" + r.FoF);
        if (r.TV > 0) parts.Add("热能真空");
        if (r.Comet > 0) parts.Add("彗星");
        if (r.FFE > 0) parts.Add("霜火赋能");
        if (r.FreezingRain > 0) parts.Add("冻雨");
        parts.Add(r.Aoe ? "AOE" : "单体");
        return string.Join(" · ", parts.ToArray());
    }
}

static class Verdict
{
    public static readonly string[] Codes = new string[] { "D1","D2","D3","D4","D5","D6","D7","D8","D9","D10","D11","D12","D13","D14","D15","D16","B1" };

    public static string SpecName(Cfg c)
    {
        if (c == null) return "霜火 Frostfire";
        return c.Spec == "spellslinger" ? "疾咒 Spellslinger" : "霜火 Frostfire";
    }

    public static string Code(Row r)
    {
        if (string.IsNullOrEmpty(r.Tag)) return "";
        int sp = r.Tag.IndexOf(' ');
        return sp > 0 ? r.Tag.Substring(0, sp) : r.Tag;
    }

    public static readonly HashSet<string> RowSet = new HashSet<string>();

    public static string RowKey(Row r)
    {
        return r.Pi + "|" + r.T.Ticks + "|" + (r.Sp ?? "") + "|" + (r.Exp ?? "");
    }

    public static bool Ignored(Row r, HashSet<string> ign)
    {
        if (RowSet.Count > 0 && RowSet.Contains(RowKey(r))) return true;
        return ign != null && ign.Count > 0 && ign.Contains(Code(r));
    }

    public static void Stat(List<Row> rows, HashSet<string> ign, out int dec, out int ok, out int bad, out int skip)
    {
        dec = 0; ok = 0; bad = 0; skip = 0;
        foreach (var r in rows)
        {
            if (r.Grade == "init") { skip++; continue; }
            if (!Ids.DecSp.Contains(r.Exp ?? "")) { if (r.Grade == "border") skip++; continue; }
            if (Ignored(r, ign)) { skip++; continue; }
            dec++;
            if (r.Exp == r.Sp) ok++; else bad++;
        }
    }

    public static double Rate(int ok, int dec) { return dec > 0 ? (double)ok / dec * 100 : 0; }
}

static class Program
{
    public const string AppName = "冰法循环验证器";
    public const string Ver = "S3";
    public static List<Pull> PullsStatic = new List<Pull>();
    public static string SnapPath = "";
    public static int SelAfter = -1;
    public static int ClickPull = -1;
    public static string SpellAuto = "";
    public static string DevAuto = "";
    public static string IgnoreInit = "";
    public static string WclAutoLink = "";
    public static string WclHistAdd = "";
    public static bool WclFocusProbe = false;
    public static string AplAutoFile = "";
    public static string SpecAuto = "";
    public static string IgnMenu = "";
    public static bool IgnMenuDone = false;
    public static string TlMenu = "";
    public static bool TlMenuDone = false;
    public static int TlScroll = -1;
    public static bool TlMenuTwice = false;
    public static string ClearAll = "";
    public static bool ClearAllDone = false;
    public static string ComboDrop = "";
    public static int HistRight = -1;
    public static string SpellCheck = "";
    public static string WSize = "";
    public static string FontInfoPath = "";
    public static string TlClass = "";
    public static bool TlClassDone = false;
    public static int TlSelFrom = -1;
    public static int TlSelCount = 0;
    public static bool TlSelDone = false;
    public static bool TlSelIgn = false;
    public static bool TlMenuSel = false;
    public static string JumpKind = "";
    public static bool JumpKindDone = false;
    public static bool JumpKindProbe = false;
    public static string DevWin = "";
    public static string CatMenu = "";
    public static int DevReload = -1;
    public static string RMenu = "";
    public static bool RMenuDone = false;
    public static bool DevReloadDone = false;
    public static bool CatMenuDone = false;
    public static string CatJump = "";
    public static string CatPick = "";
    public static bool SeqMode = false;
    public static bool SeqTwice = false;
    public static bool CatJumpDone = false;
    public static string SnapWin = "";
    public static string CredSnap = "";
    public static string DetailAt = "";
    public static string TlSec = "";
    public static bool NavTest = false;
    public static bool LocTest = false;
    public static int WclAutoActor = 0;
    public static int WclAutoFight = 0;
    public static int WclSwitch = -1;
    public static bool WclSwitchDone = false;

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main()
    {
        string[] argv = Environment.GetCommandLineArgs();
        if (argv.Length > 3 && argv[1] == "--wcl") { WclMain(argv); return; }
        if (argv.Length > 2 && argv[1] == "--dump") { DumpMain(argv); return; }
        try { SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string log = argv.Length > 1 ? argv[1] : "";
        string apl = argv.Length > 2 ? argv[2] : "";
        for (int i = 3; i < argv.Length; i++)
        {
            string a = argv[i];
            bool hasVal = i + 1 < argv.Length;
            if (a == "--snap" && hasVal) { SnapPath = argv[i + 1]; i++; }
            else if (a == "--sel" && hasVal) { SelAfter = int.Parse(argv[i + 1]); i++; }
            else if (a == "--click" && hasVal) { ClickPull = int.Parse(argv[i + 1]); i++; }
            else if (a == "--spell" && hasVal) { SpellAuto = argv[i + 1]; i++; }
            else if (a == "--devauto" && hasVal) { DevAuto = argv[i + 1]; i++; }
            else if (a == "--all") SelAfter = -2;
            else if (a == "--ign" && hasVal) { IgnoreInit = argv[i + 1]; i++; }
            else if (a == "--wclauto" && hasVal) { WclAutoLink = argv[i + 1]; i++; }
            else if (a == "--wclhistadd" && hasVal) { WclHistAdd = argv[i + 1]; i++; }
            else if (a == "--wclfocus") WclFocusProbe = true;
            else if (a == "--wclactor" && hasVal) { int.TryParse(argv[i + 1], out WclAutoActor); i++; }
            else if (a == "--wclfight" && hasVal) { int.TryParse(argv[i + 1], out WclAutoFight); i++; }
            else if (a == "--wclswitch" && hasVal) { int.TryParse(argv[i + 1], out WclSwitch); i++; }
            else if (a == "--aplfile" && hasVal) { AplAutoFile = argv[i + 1]; i++; }
            else if (a == "--spec" && hasVal) { SpecAuto = argv[i + 1]; i++; }
            else if (a == "--ignmenu" && hasVal) { IgnMenu = argv[i + 1]; i++; }
            else if (a == "--catmenu" && hasVal) { CatMenu = argv[i + 1]; i++; }
            else if (a == "--devreload" && hasVal) { int.TryParse(argv[i + 1], out DevReload); i++; }
            else if (a == "--rmenu" && hasVal) { RMenu = argv[i + 1]; i++; }
            else if (a == "--catjump" && hasVal) { CatJump = argv[i + 1]; i++; }
            else if (a == "--catpick" && hasVal) { CatPick = argv[i + 1]; i++; }
            else if (a == "--seq") { SeqMode = true; }
            else if (a == "--seq2") { SeqMode = true; SeqTwice = true; }
            else if (a == "--devwin" && hasVal) { DevWin = argv[i + 1]; i++; }
            else if (a == "--tlmenu" && hasVal) { TlMenu = argv[i + 1]; i++; }
            else if (a == "--tlscroll" && hasVal) { int.TryParse(argv[i + 1], out TlScroll); i++; }
            else if (a == "--tlmenu2") TlMenuTwice = true;
            else if (a == "--clearall" && hasVal) { ClearAll = argv[i + 1]; i++; }
            else if (a == "--combodrop" && hasVal) { ComboDrop = argv[i + 1]; i++; }
            else if (a == "--histright" && hasVal) { int hr0; if (int.TryParse(argv[i + 1], out hr0)) HistRight = hr0; i++; }
            else if (a == "--spellcheck" && hasVal) { SpellCheck = argv[i + 1]; i++; }
            else if (a == "--wsize" && hasVal) { WSize = argv[i + 1]; i++; }
            else if (a == "--fontinfo" && hasVal) { FontInfoPath = argv[i + 1]; i++; }
            else if (a == "--tlclass" && hasVal) { TlClass = argv[i + 1]; i++; }
            else if (a == "--jumpkind" && hasVal) { JumpKind = argv[i + 1]; i++; }
            else if (a == "--tlsel" && hasVal)
            {
                string[] p = argv[i + 1].Split(':');
                int.TryParse(p[0], out TlSelFrom);
                if (p.Length > 1) int.TryParse(p[1], out TlSelCount);
                i++;
            }
            else if (a == "--tlselign") TlSelIgn = true;
            else if (a == "--tlmenusel") TlMenuSel = true;
            else if (a == "--snapwin" && hasVal) { SnapWin = argv[i + 1]; i++; }
            else if (a == "--credwin" && hasVal) { CredSnap = argv[i + 1]; i++; }
            else if (a == "--detail" && hasVal) { DetailAt = argv[i + 1]; i++; }
            else if (a == "--tlsec" && hasVal) { TlSec = argv[i + 1]; i++; }
            else if (a == "--navtest") NavTest = true;
            else if (a == "--loctest") LocTest = true;
        }
        if (FontInfoPath != "")
        {
            try { File.WriteAllText(FontInfoPath, Theme.Describe(), new UTF8Encoding(false)); } catch { }
            return;
        }
        Application.Run(new MainForm(log, apl));
    }

    // 无界面 WCL 拉取：exe --wcl <报告链接> <out.txt> [--actor id] [--fight id] [--cache 目录]
    static void WclMain(string[] argv)
    {
        string link = argv[2], outp = argv[3];
        int actor = 0, fight = 0;
        string cache = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "s3_cache");
        for (int i = 4; i + 1 < argv.Length; i += 2)
        {
            if (argv[i] == "--actor") int.TryParse(argv[i + 1], out actor);
            else if (argv[i] == "--fight") int.TryParse(argv[i + 1], out fight);
            else if (argv[i] == "--cache") cache = argv[i + 1];
        }
        var sb = new StringBuilder();
        try
        {
            WclImport.LoadConfig(Path.GetDirectoryName(Application.ExecutablePath));
            var rep = WclImport.Fetch(link);
            sb.AppendLine("报告 " + rep.Code + " · " + rep.Title + " · " + rep.Fights.Count + " 场");
            var mages = WclImport.Mages(rep);
            if (actor > 0)
            {
                WclActor a = mages.FirstOrDefault(delegate(WclActor x) { return x.Id == actor; });
                if (a == null) { sb.AppendLine("没有该法师"); File.WriteAllText(outp, sb.ToString(), new UTF8Encoding(false)); return; }
                var fs = WclImport.FightsOf(rep, a);
                WclFight ff = fight > 0 ? fs.FirstOrDefault(delegate(WclFight x) { return x.Id == fight; }) : fs.OrderByDescending(delegate(WclFight x) { return x.Dur; }).FirstOrDefault();
                if (ff == null) { sb.AppendLine("没有该场次"); File.WriteAllText(outp, sb.ToString(), new UTF8Encoding(false)); return; }
                string fp = Path.Combine(cache, "wcl_" + rep.Code + "_f" + ff.Id + "_a" + a.Id + WclImport.CacheTag + ".txt");
                var log = new List<string>();
                int n = WclImport.BuildLog(rep, ff, a, fp, delegate(string m) { log.Add(m); });
                sb.AppendLine("合成日志 " + fp + " · " + n + " 条事件");
                foreach (var m in log) sb.AppendLine("  " + m);
            }
        }
        catch (Exception ex) { sb.AppendLine("失败: " + ex.Message); }
        File.WriteAllText(outp, sb.ToString(), new UTF8Encoding(false));
    }

    // 无界面 TSV：exe --dump <合成日志> <out.tsv> [--apl <apl文件>]
    static void DumpMain(string[] argv)
    {
        string log = argv[2], outTsv = argv[3], aplFile = "";
        for (int i = 4; i < argv.Length; i++)
            if (argv[i] == "--apl" && i + 1 < argv.Length) aplFile = argv[++i];
        string aplText = null;
        if (aplFile != "" && File.Exists(aplFile)) aplText = File.ReadAllText(aplFile, Encoding.UTF8);
        if (aplText == null) aplText = AplDoc.DefaultText;
        string spec = argv.Length > 2 ? LogParser.DetectSpec(log, "") : "";
        Cfg cfg;
        string err;
        cfg = AplParser.Parse(aplText, aplFile == "" ? "内置" : Path.GetFileName(aplFile), out err);
        if (spec != "") cfg.Spec = spec;
        List<EncEv> enc; Dictionary<string, int> cnt, fights; Dictionary<string, string> names;
        LogParser.ScanMeta(log, out enc, out cnt, out names, out fights);
        var pulls = Engine.BuildPulls(enc, 0.1);
        Program.PullsStatic = pulls;
        string guid = "";
        foreach (var kv in cnt) if (kv.Value > 0) { guid = kv.Key; break; }
        if (guid == "") { File.WriteAllText(outTsv, "ERR no player\n", Encoding.UTF8); return; }
        List<Cast> casts; Dictionary<int, List<DateTime>> starts; Dictionary<int, List<AuraEv>> auras;
        Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg; List<ChgEv> chg;
        LogParser.ScanEvents(log, guid, pulls, out casts, out starts, out auras, out dmg, out chg);
        LogParser.ScanTalents(log, cfg);
        string spec2 = LogParser.DetectSpec(log, guid);
        if (spec2 != "") cfg.Spec = spec2;
        Res res = Engine.AnalyzeFrom(casts, starts, auras, dmg, pulls, cfg, chg);
        var sb = new StringBuilder();
        sb.AppendLine("spec=" + cfg.Spec + " pulls=" + pulls.Count + " casts=" + res.Casts + " rate=" + res.Rate.ToString("F2") + " dec=" + res.Dec + " ok=" + res.Ok + " border=" + res.Border);
        sb.AppendLine("pi\tsec\tsp\texp\tgrade\ttag\tapl\tstate\torb\tray\tflurry");
        foreach (var r in res.Rows)
        {
            double sec = pulls.Count > r.Pi ? (r.T - pulls[r.Pi].Start).TotalSeconds : 0;
            sb.Append(r.Pi).Append('\t').Append(sec.ToString("F2")).Append('\t')
              .Append(r.Sp).Append('\t').Append(r.Exp).Append('\t').Append(r.Grade).Append('\t')
              .Append(r.Tag).Append('\t').Append(r.AplLine).Append('\t').Append(Engine.StateStr(r)).Append('\t')
              .Append(r.OrbRemain.ToString("F1")).Append('\t').Append(r.RayCharges).Append('/').Append(r.RayTimer.ToString("F1")).Append('\t')
              .Append(r.FlurryCharges).Append('/').Append(r.FlurryTimer.ToString("F1")).AppendLine();
        }
        File.WriteAllText(outTsv, sb.ToString(), new UTF8Encoding(false));
    }
}

class DarkPanel : Panel
{
    public System.Drawing.Color BorderColor = Theme.Line;
    public DarkPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Theme.Panel;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.Clear(Theme.Panel);
        using (var p = new Pen(BorderColor)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }
}

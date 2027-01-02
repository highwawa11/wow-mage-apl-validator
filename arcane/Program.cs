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

static class Ids
{
    public const int Missiles = 5143, MissilesDmg = 7268, Barrage = 44425, Blast = 30451, Prismatic = 1295924,
        PrismaticDmg = 1295939,
        Explosion = 1449, Pulse = 1241462, Orb = 153626, OrbDmg = 153640, Totm = 321507, SurgeSpell = 365350,
        SplinterDmg = 443763, Meteor = 449569, CritMassRune = 1325140, HighVoltageEnergize = 461524;   // 疾咒：奥术裂片（Arcane Splinter）直接伤害，每次命中使宝珠 CD -0.3 s；陨星 449569；临界爆发符文 1325140；高压回充 461524
    public const int Salvo = 1242974, Clear = 263725, Soul = 451038,
        SurgeBuff = 365362, Proc = 1295942, TotmDebuff = 210824, Overpowered = 1277009;

    public static readonly Dictionary<int, string> SpName = new Dictionary<int, string> {
        {Missiles, "missiles"}, {Barrage, "barrage"}, {Blast, "blast"},
        {Prismatic, "prismatic"}, {Explosion, "explosion"}, {Pulse, "pulse"}, {Orb, "orb"},
        {Totm, "totm"}, {SurgeSpell, "surge"}, {33702, "bloodfury"}, {1295885, "trinket"},
        {12051, "evocation"}};

    public static readonly Dictionary<string, string> Cn = new Dictionary<string, string> {
        {"missiles", "奥术飞弹"}, {"barrage", "奥术弹幕"}, {"blast", "奥术冲击"},
        {"prismatic", "棱彩飞弹"}, {"explosion", "魔爆术"}, {"pulse", "奥术脉冲"}, {"orb", "奥术宝珠"},
        {"totm", "大法师之触"}, {"surge", "奥术涌动"}, {"bloodfury", "血性狂怒"},
        {"trinket", "饰品"}, {"evocation", "唤醒"}};

    // 详情窗里「中文 English」用的英文名（wowhead 官方英文，APL 里保持 simc 拼写）
    public static readonly Dictionary<string, string> En = new Dictionary<string, string> {
        {"missiles", "Arcane Missiles"}, {"barrage", "Arcane Barrage"}, {"blast", "Arcane Blast"},
        {"prismatic", "Prismatic Bolt"}, {"explosion", "Arcane Explosion"}, {"pulse", "Arcane Pulse"},
        {"orb", "Arcane Orb"}, {"totm", "Touch of the Magi"}, {"surge", "Arcane Surge"},
        {"bloodfury", "Blood Fury"}, {"trinket", "Trinket"}, {"evocation", "Evocation"}};

    // 详情窗用的「中文 English」标签
    public static string Lab(string sp)
    {
        if (string.IsNullOrEmpty(sp)) return "";
        string en;
        En.TryGetValue(sp, out en);
        string cn;
        Cn.TryGetValue(sp, out cn);
        if (cn == null && en == null) return sp;
        return (cn ?? sp) + (en == null ? "" : " " + en);
    }

    public static readonly HashSet<int> Core = new HashSet<int> {Missiles, Barrage, Blast, Prismatic};
    public static readonly HashSet<string> GcdSp = new HashSet<string> {
        "missiles", "prismatic", "barrage", "blast", "explosion", "pulse", "orb", "surge"};
    public static readonly HashSet<string> DecSp = new HashSet<string> {
        "missiles", "prismatic", "barrage", "blast", "pulse", "orb"};
    public static readonly HashSet<int> DmgIds = new HashSet<int> {MissilesDmg, Missiles, Barrage, Explosion, Pulse, OrbDmg, Prismatic, PrismaticDmg, SurgeSpell, SplinterDmg, Meteor, CritMassRune};

    // AOE 模式判定看的伤害 id：奥术弹幕 44425、奥术宝珠 153640、奥术涌动 365350、奥术脉冲 1241462、棱彩飞弹 1295939
    // v11：棱彩飞弹（Prismatic Bolt）的施法/回能记在 1295924，实际命中伤害记在 1295939
    // （1295924 只有主目标那一条，用它会永远数成单体），AOE 判断改用 1295939 才数得到全部目标。
    public static readonly int[] AoeMissilesIds = new int[] {MissilesDmg};
    public static readonly int[] AoeBarrageIds = new int[] {Barrage};
    public static readonly int[] AoeOrbIds = new int[] {OrbDmg};
    public static readonly int[] AoeSurgeIds = new int[] {SurgeSpell};
    public static readonly int[] AoePulseIds = new int[] {Pulse};
    public static readonly int[] AoePrismaticIds = new int[] {PrismaticDmg};
    public static readonly int[] AoeMeteorIds = new int[] {Meteor};
    public static readonly int[] AoeRuneIds = new int[] {CritMassRune};
}

// simc APL（桌面 优先级.txt，43 行）里与单发 GCD 判定相关的行，供详情/导出引用
static class AplMap
{
    public static string Text(int line)
    {
        switch (line)
        {
            case 23: return "actions+=/arcane_barrage,if=fight_remains<gcd.max*2&buff.arcane_charge.stack=4";
            case 27: return "actions+=/arcane_barrage,if=talent.spellfire_spheres";
            case 36: return "actions.sunfury=arcane_missiles,if=buff.clearcasting.react&buff.arcane_salvo.stack<12&!buff.arcane_soul.up,chain=1";
            case 37: return "actions.sunfury+=/arcane_barrage,if=buff.arcane_salvo.react=25&prev_gcd.1.arcane_barrage";
            case 38: return "actions.sunfury+=/prismatic_bolt,if=buff.arcane_soul.down";
            case 39: return "actions.sunfury+=/arcane_barrage,if=(((buff.arcane_surge.up&buff.arcane_surge.last_used<15.4)|buff.arcane_surge.down)&(((((cooldown.arcane_orb.charges_fractional>0.95|cooldown.arcane_pulse.charges_fractional>0.95)&active_enemies>=variable.aoe_count)|buff.clearcasting.react)&buff.arcane_salvo.react>=12)|(buff.arcane_salvo.react=25)))|buff.arcane_soul.up|(buff.arcane_salvo.react>=8&cooldown.touch_of_the_magi.ready)";
            case 40: return "actions.sunfury+=/arcane_orb,if=buff.arcane_charge.stack<3";
            case 41: return "actions.sunfury+=/arcane_pulse,if=active_enemies>=(variable.aoe_count-1)|buff.arcane_charge.stack<1";
            case 42: return "actions.sunfury+=/arcane_blast";
        }
        return "";
    }

    // 行号 + 动作名，摘要用；太长就截断
    public static string Short(int line, int max)
    {
        string s = Text(line);
        if (s == "") return "";
        string head = "L" + line + " " + s;
        return head.Length <= max ? head : head.Substring(0, max) + "…";
    }
}

class EncEv
{
    public string Kind;      // ENCOUNTER_START / ENCOUNTER_END
    public DateTime T;
    public string[] F;
}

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
    public long Seq;      // 日志行序，用于同毫秒事件的稳定排序
}

class AuraEv
{
    public DateTime T;
    public string Ev;
    public int? Amt;
    public long Seq;
}

class State
{
    public DateTime T;       // v102：这一份状态快照对应的时刻（L39 的宝珠充能分数按它算）
    public int Salvo, Clear;
    public int ClearNow;     // 判定时点的实时节能层数（L39 弹幕条件用它；L36 飞弹条件用滞后值 Clear）
    public bool Soul, Proc, Om;
    public double? SoulRem;   // 奥术之魂剩余秒数（离线日志按下一条 SPELL_AURA_REMOVED 计算）
    public bool OmNow;       // S3：判定时点的实时过载飞弹状态（状态列展示用；判定用滞后 0.75 s 的 Om）
    public double? OmNowAge;
    public DateTime? SurgeT, ProcT, OmT;
    public double? SurgeAge, ProcAge, OmAge;
    public DateTime? SurgeEnd;   // v12：涌动的实际结束时刻（下一条 365362 REMOVED）；判「还剩 >2 s」用它而不是固定时长
    public int Charge = -1;  // v94：判定时点的奥术充能层数（-1=这份日志里没有 powerType 16 资源事件）
    public bool PulseReady = true;   // 奥术脉冲 CD（10 s）是否已好：CD 中 L108 的 arcane_pulse 不可用，跳过
}

// v94：奥术充能（Arcane Charge，36032）在这版客户端里不是一个光环，而是 powerType=16 的「战斗资源」：
// SPELL_ENERGIZE,…<法术id>,<法术名>,…,<实得>,<溢出>,16,4 —— 层数只按「实得」累加；溢出在满层时已经浪费，不能算进后续状态。
class ChgEv
{
    public DateTime T;
    public int Gain;     // Kind=0 时是这一次实际入账的层数（已扣除 waste）；Kind=1/2/3 时不参与累加
    public long Seq;     // 日志行序，用于同毫秒事件的稳定排序
    public int Kind;     // 0=充能入账 1=奥术弹幕清零 2=奥术之魂生效 3=奥术之魂消失 4=死亡清层
    public int SpellId;  // Kind=0 时的来源法术 id（区分宝珠施放自身给的 +1）
}

class Row
{
    public int Pi;
    public string Sp, Name, Exp, Tag, Prev, Grade;
    public DateTime T, Start;
    public long Seq;
    public int Salvo, Clear, ClearNow, Hits;   // Hits：这一发飞弹窗口内的 0.1 s 峰值命中数（仅展示用）
    // v30：飞弹在施法成功那一毫秒消耗 1 层节能施法；判定时点在施法前 40 ms，所以 Clear 是「消耗前」的层数。
    // ClearAfter 是「这一发打完之后剩下的层数」，纯展示用（状态列写成 2→1，跟下一行的读数对得上）。
    public int ClearAfter = -1;
    // v53：奥术冲击的 2 层齐射是在「落地那一刻」才写进光环日志，落在判定时点（施法前 40 ms）与施法起点之间。
    // SalvoAfter 是「这一发打完之后」的层数，纯展示用（状态列写成 13→15，跟下一行的读数对得上）。
    public int SalvoAfter = -1;
    // v59b：判定用的齐射层数（配对行是「奥冲收尾层数」，与展示左值不同），供「只拆 <25 配对」的口径使用。
    public int SalvoJudge = -1;
    // v94：奥术充能层数（判定时点）与「这一发打完之后的层数」，状态列写成「充能3」/「充能4→0」。
    public int Charge = -1;
    public int ChargeAfter = -2;   // -2=不加箭头（这一发不改层数或层数未知）
    public bool Aoe;         // v18/v19：判定时是否处于 AOE 模式（最近一次有效窗口峰值 >1 就置位）
    public bool Soul, Proc, TotmReady;
    public bool Chain;       // 飞弹链延续（上一 GCD 也是飞弹，chain=1 的同一段引导）
    public int AplLine;      // 期望对应的 APL 行号（36/37/38/39/40/41/42）
    public bool ShowCharge;  // S3-12.30：疾咒单体弹幕这一行在状态列显示奥术充能
    public double? ProcAge, SurgeAge, OmAge;
    public double? SurgeRem;   // 涌动还剩多少秒（按日志里下一条 365362 REMOVED 算；详情窗用）
    public bool Om;          // S3：判定时是否带过载飞弹（Overpowered Missiles，1277009，统一 0.75 s 判断窗口）
    public bool OmNow;       // 判定时点的实时过载飞弹状态（状态列展示用）
    public double? OmNowAge;
    public string Probe;   // 自检用：多档边界窗下的期望 + 窗内光环
    public double? CdDelay; // CD 技能：距"上次施放+CD"的延迟（秒），非 CD 技能为 null
    public string Why;      // v12：被降级成边界的额外原因（详情窗口里显示）
    public bool MaskedProc; // v62b：本发的期望是在「挡掉自己触发的 proc」之后才算出来的
    public double InPull { get { return (T - Program.PullsStatic[Pi].Start).TotalSeconds; } }
}

class Cfg
{
    public int MissileMax = 30, BarrageMin = 29;
    public int AoeCount = 5;       // APL 里 variable.aoe_count 的取值（日怒：2+3×spellfire_spheres，按点亮取 5）
    public int SpAoeCount = 2;     // 疾咒（Spellslinger）的 AOE 阈值：按 2 计
    public int AoeThreshold { get { return Spec == "spellslinger" ? SpAoeCount : AoeCount; } }
    public string Spec = "sunfury";    // S3：循环分支 "sunfury"（日怒 Sunfury）/ "spellslinger"（疾咒 Spellslinger）
    public int OrbMaxCharges = 2; public double OrbRechargeSec = 20.0;              // 日怒：宝珠 2 层 / 20 s 回充
    public int SpOrbMaxCharges = 2; public double SpOrbRechargeSec = 20.0;           // 疾咒：宝珠同样 2 层 / 20 s 回充
    public double SpOrbCdr = 0.30;                                                   // 疾咒：奥术裂片每次命中目标使宝珠 CD 减 0.3 s
    public int SpBarMin = 24, SpAoeBarMin = 20, SpAoeBarMin2 = 22, SpSurgeBarMin = 15, SpBlastMin = 16, SpMissileMax = 20;   // 疾咒分支阈值（SpAoeBarMin2=双目标弹幕门槛）
    public int SalvoGraceMs = 300;   // 疾咒齐射刚达到 24 层的反应窗口（ms），窗口内没改打弹幕不记偏差；0=关闭
        public int AoeMeteor = 0;        // 试算：改用陨星（449569）近 2 s 命中目标数判断 AOE 模式
    public int AoeRune = 1;          // 临界爆发符文（1325140）加入 AOE 判断（默认启用；--aoerune 0 可关闭）
    public int SPris = 86, SBarOm = 94, SBarSurge = 88, SBarSt = 88, SBarAoe = 90, SOrbAoe = 92,
               SBlastHi = 0, SMissiles = 96, SPris2 = 98, SOrb = 100, SBlast = 101;   // 疾咒分支行号
    public bool Aoe = true;
    public bool Chain = true;      // 飞弹 chain=1：连续引导按同一决策判定
    public double SurgeMaxAge = 15.4;   // v24：L39 的「buff.arcane_surge.last_used<15.4」代理：涌动前 15.4 s 内才把弹幕当期望
    // v30：L40 是「涌动后段允许溢出飞弹」那条 —— 涌动已持续超过 SurgeDumpMin（15.4 s）之后，弹幕门已关，
    // 但只要还有节能就允许读飞弹，齐射层数超过 12 也不算 D3（直到 buff 掉，实测 17.41 s）。
    public double SurgeDumpMin = 15.4;
    public double SurgeDur = 18.0;      // 只在日志没给 REMOVED（涌动还在身上、后面没纪录）时兜底；有 REMOVED 时用实际结束时刻（v12）
    public int LineMissilesDump = 0;    // L40 行号（APL 里第二条 arcane_missiles 行，0=没有这一行）
    public int ProcLag = 200;      // v24：弹幕后棱彩飞弹 proc 的获取判断延后（ms）
    public int SalvoNear = 2;      // v24：当前齐射层数与弹幕阈值的差距小于这个值时，改用补偿口径
    public int SalvoLag = 200;     // v25：奥术冲击的补偿改成读「判定时点再往前这么多 ms」的齐射层数
    public int TolUp = 0;          // v25：抖动是否向「施法开始」方向展开（0=只往按下之前看）
    public int Opt = 0;            // v24：三项减边界优化总开关（1=开，0=关，自检/对比用）
    public int SelfProcPass = 0;  // v59：10=只拆「齐射<25」的奥冲+弹幕配对（两条豁免都取消），齐射已满 25 的那批仍算一次决策；v73 起「按下时节能已有层、齐射仍<25」的这批不拆；9=全部拆开；7=v58 旧口径；0=v30 口径；1~8 为对比口径
    // v41：奥术弹幕不占 GCD —— 上一发是奥术冲击、且这发弹幕紧贴在它完成之后（≤50 ms）打出时，
    // 那 2 层齐射必然已经到位（本日志 42 条「冲击+弹幕」成对，弹幕只比奥冲晚 1~7 ms）。
    // 判定时点（施法前 40 ms）会退回奥冲完成之前，看到 23 层而不是 25 层，把合法的弹幕判成 D6。
    // 1=按「奥冲完成那一刻」单点判（默认），0=v40 旧口径。
    public int PairSalvo = 1;
    // v53：奥术冲击的 +2 层齐射落在「施法前 40 ms ~ 施法起点」这段预输入窗口里（本日志第 7 场 122.6~125 s
    // 三个连打的奥冲，施法成功 54.3838 / 55.5558 / 56.7258、加层也正好落在这三个毫秒，
    // 而下一发的施法起点是 54.3848 / 55.5568 —— 加层比下一发的起点早 1 ms）。
    // 这 40 ms 玩家来不及反应，且 GCD 真正开始时这 2 层已在身上（simc 也是在 GCD 起点判）。
    // 只对「这一发是奥术冲击」的行启用（弹幕那条另由 PairSalvo 的 lastT+1 夹点覆盖）：
    // 实测判定 dec 2727→2726 / 91.22%→91.09%，D7 133→137（多出的 4 条是连打奥冲时齐射其实已过 12 层、
    // 本该先弹幕的行），D2/D3/D6/D8/D9/D10 不变。0=v26 口径（只按按下前的层数判）。
    public int SalvoCatch = 1;
    // v96 试算：把「两端不一致」的边界行改按「浮动前」（抖动下限 stA，即判定时点 -40 ms）那一端的期望来判，
    // 不再记边界。1=开（仅对比用），0=保持边界（默认）。
    public int BorderPre = 0;
    // ===== S3：12.2 日怒（Sunfury）新 APL 的参数 =====
    public int SalvoCap = 30;          // 齐射（Arcane Salvo）上限 30（旧版 25）
    public int BlastMin = 20;          // L120 单体：齐射 ≥20 打奥术冲击
    public int AoeBarrageMin = 22;     // L118 AOE 弹幕阈值
    public int PulseMax = 25;          // L108 AOE 脉冲：齐射 <25
    public int PulseSalvoMax = 5;      // 奥术脉冲每命中 1 个目标 +1 层齐射，每次最多 5 层
    public int PrismSalvo = 30;        // L110：齐射 =30 先打棱彩飞弹
    public double TotmCd = 43.0;       // 大法师之触冷却（第 14 场实测相邻施放 42.85~45.50 s）
    public double PulseCd = 10.0;      // 奥术脉冲冷却（12.2 PTR 10 s，从施法开始起算）
    public int FightEndGcdMs = 2000;   // L72：fight_remains<gcd.max*2（按 2.0 s 代理）
    public int PrismFeed = 0;          // S3：不再给「棱彩→弹幕」补 +4 齐射 / +1 节能（12.2 口径直接读日志）
    public int Legacy = 0;             // S3：旧版专用豁免（v12/v14/v59d 等）默认全部关闭
    public int LinePrism2 = 126, LineBarrageSoul = 110, LineBarrageOm = 116, LineBarrageAoe = 120,
               LineBlastHi = 118, LinePulse = 104, LineBarrageEnd = 72, LineBarrageTotm = 110;
    public string Src = "(内置默认 12/12)";
    // v10：APL 文本可导入/编辑/恢复默认，行号随之变化，判定用这些行号做「APL 对应行」
    public string AplText = "";
    public int LineMissiles = 120, LineBarragePrev = 112, LinePrismatic = 108, LineBarrage = 114, LineOrb = 124, LineBlast = 125;
    public string Line(int n)
    {
        if (string.IsNullOrEmpty(AplText)) return AplMap.Text(n);
        var lines = AplText.Replace("\r", "").Split('\n');
        return n >= 1 && n <= lines.Length ? lines[n - 1].Trim() : "";
    }
}

class CdPull
{
    public int Pi, Count, Late;
    public double Sum, Max, Tail;
    public double Avg { get { return Count > 0 ? Sum / Count : 0; } }
}

class CdStat
{
    public string Name, SpId;
    public double Cd;                 // 冷却秒数
    public bool FromCastEnd;          // true = 冷却从"施法完成"起算（引导/读条技能：CD＝90s+施法时间）
    public int Count;                 // 施放次数
    public double Sum, Max;           // 延迟总和 / 最大延迟（秒）
    public int Late;                  // 延迟超过 1s 的次数
    public double Tail;               // 结束时 CD 已好但没用上的时间
    public double Avg { get { return Count > 0 ? Sum / Count : 0; } }
    public List<CdPull> Pulls = new List<CdPull>();
}

class Res
{
    public List<Row> Rows = new List<Row>();
    public List<KeyValuePair<string, int>> Tags = new List<KeyValuePair<string, int>>();
    public int Border, Casts, Auras, Dmg;
    public int Dec, Ok;
    public double Rate;
    public List<CdStat> Cds = new List<CdStat>();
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
        if (DateTime.TryParseExact(d + " " + t, TsFormat, CultureInfo.InvariantCulture,
                                   DateTimeStyles.None, out ts)) return true;
        return DateTime.TryParse(d + " " + t, CultureInfo.InvariantCulture,
                                 DateTimeStyles.None, out ts);
    }

    /// 取一行的事件名与时间；失败返回 null
    static string EventOf(string line, int commaPos, out DateTime ts)
    {
        ts = DateTime.MinValue;
        string pre = line.Substring(0, commaPos);
        string[] tk = pre.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (tk.Length < 3) return null;
        if (!TryTs(tk[0], tk[1], out ts)) return null;
        return tk[2];
    }

    // 自动识别专精：
    //   疾咒（Spellslinger）会打出奥术裂片（Arcane Splinter，443763）的直接伤害；
    //   日怒（Sunfury）会有奥术之魂（451038）、奥术脉冲（1241462）、流星（449569）这类日怒专属事件。
    // 两者都没出现时（例如这一场没召出裂片、也没吃到任何日怒专属 proc），只要玩家在打奥术系法术，
    // 就按疾咒判——日怒的循环里奥术脉冲/奥术之魂必然出现，缺了它们就不是日怒。
    // 带玩家 GUID 时只统计该玩家的行。返回 "spellslinger" / "sunfury" / ""（完全没有奥术施法）。
    public static string DetectSpec(string path, string guid)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
        bool sun = false, arcane = false;
        using (var sr = new StreamReader(path, Encoding.UTF8, false, 1 << 16))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                if (!string.IsNullOrEmpty(guid) && line.IndexOf(guid, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (line.IndexOf(",443763,", StringComparison.Ordinal) >= 0) return "spellslinger";
                if (line.IndexOf(",451038,", StringComparison.Ordinal) >= 0
                    || line.IndexOf(",1241462,", StringComparison.Ordinal) >= 0
                    || line.IndexOf(",449569,", StringComparison.Ordinal) >= 0) sun = true;
                if (line.IndexOf(",30451,", StringComparison.Ordinal) >= 0
                    || line.IndexOf(",44425,", StringComparison.Ordinal) >= 0
                    || line.IndexOf(",5143,", StringComparison.Ordinal) >= 0
                    || line.IndexOf(",1295924,", StringComparison.Ordinal) >= 0) arcane = true;
            }
        }
        if (sun) return "sunfury";
        return arcane ? "spellslinger" : "";
    }

    public static void ScanMeta(string path, out List<EncEv> enc,
                                out Dictionary<string, int> cnt,
                                out Dictionary<string, string> names)
    {
        Dictionary<string, int> fights;
        ScanMeta(path, out enc, out cnt, out names, out fights);
    }

    // v99：多回一个「每个角色参与了几个场次」——本地日志的角色下拉要与 WCL 那边同格式（名字 · 服务器 · N 场），
    // WCL 那边直接用报告里的 FightCount，这边只能按 ENCOUNTER_START..END 区间统计谁出过手。
    public static void ScanMeta(string path, out List<EncEv> enc,
                                out Dictionary<string, int> cnt,
                                out Dictionary<string, string> names,
                                out Dictionary<string, int> fights)
    {
        enc = new List<EncEv>();
        cnt = new Dictionary<string, int>();
        names = new Dictionary<string, string>();
        fights = new Dictionary<string, int>();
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
                    if (!(line.Contains("5143") || line.Contains("44425")
                          || line.Contains("30451") || line.Contains("1295924"))) continue;
                    var f = CsvFields(line, 12);
                    if (f.Length <= 9) continue;
                    int id;
                    if (!int.TryParse(f[9], out id)) continue;
                    if (!Ids.Core.Contains(id)) continue;
                    string g = f[1];
                    int n;
                    cnt.TryGetValue(g, out n);
                    cnt[g] = n + 1;
                    if (f.Length > 2) names[g] = f[2];
                    if (curPull >= 0 && curPull < pullGuids.Count) pullGuids[curPull].Add(g);
                }
            }
        }
        foreach (var set in pullGuids)
            foreach (var g in set)
            {
                int v;
                fights.TryGetValue(g, out v);
                fights[g] = v + 1;
            }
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
        chg = new List<ChgEv>();   // v94：奥术充能的资源事件
        var auraIds = new HashSet<int> {Ids.Salvo, Ids.Clear, Ids.Soul, Ids.SurgeBuff, Ids.Proc, Ids.Overpowered};
        long seq = 0;
        using (var sr = new StreamReader(path, Encoding.UTF8, false, 1 << 16))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                bool hasMe = line.IndexOf(guid, StringComparison.Ordinal) >= 0;
                int p = line.IndexOf(',');
                if (p < 12) continue;
                if (!hasMe) continue;   // v16：不再统计「场上敌方单位数」（判定只用飞弹命中数），跳过非本人行
                DateTime ts;
                string ev = EventOf(line, p, out ts);
                if (ev == null) continue;
                if (ev == "SPELL_CAST_SUCCESS" || ev == "SPELL_CAST_START")
                {
                    var f = CsvFields(line, 12);
                    if (f.Length <= 9 || f[1] != guid) continue;
                    int id;
                    if (!int.TryParse(f[9], out id)) continue;
                    if (!Ids.SpName.ContainsKey(id)) continue;   // 识别表之外的施法（饰品/药水/种族技等）不参与
                    if (ev == "SPELL_CAST_SUCCESS")
                        casts.Add(new Cast { Id = id, Sp = Ids.SpName[id], T = ts, Seq = seq++ });
                    else
                    {
                        List<DateTime> lst;
                        starts.TryGetValue(id, out lst);
                        if (lst == null) { lst = new List<DateTime>(); starts[id] = lst; }
                        lst.Add(ts);
                    }
                }
                else if (ev == "SPELL_AURA_APPLIED" || ev == "SPELL_AURA_REMOVED"
                      || ev == "SPELL_AURA_REFRESH" || ev == "SPELL_AURA_APPLIED_DOSE"
                      || ev == "SPELL_AURA_REMOVED_DOSE")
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
                    auras.TryGetValue(id, out lst);
                    if (lst == null) { lst = new List<AuraEv>(); auras[id] = lst; }
                    lst.Add(new AuraEv { T = ts, Ev = ev, Amt = amt, Seq = seq++ });
                }
                else if (ev == "SPELL_ENERGIZE")
                {
                    // v94：奥术充能只看 powerType=16 这一档；层数只取「实得」字段，溢出（waste）不能补回。
                    // 例：弹幕清零同毫秒的宝珠入账可能记为 amt=0,waste=1（实际在满层时已浪费），不能再加 1。
                    var f = CsvFields(line, 40);
                    if (f.Length < 20) continue;
                    if (f[f.Length - 2] != "16") continue;
                    if (f[5] != guid && f[1] != guid) continue;
                    double a;
                    if (!double.TryParse(f[f.Length - 4], NumberStyles.Float, CultureInfo.InvariantCulture, out a)) continue;
                    int gain = (int)Math.Round(a);
                    if (gain < 0) gain = 0;
                    int chgSpell = 0;
                    int.TryParse(f[9], out chgSpell);
                    chg.Add(new ChgEv { T = ts, Gain = gain, Seq = seq++, Kind = 0, SpellId = chgSpell });
                }
                else if (ev == "UNIT_DIED")
                {
                    // v105：死亡会清空奥术充能。这一行以前完全没接，于是「死后第一发」还带着死前的层数：
                    // 例如 WCL 报告 L3DR6hAGPVd4fa8g 第 2 场 29.03 s 死亡、36.027 s 复活后第一发奥冲，
                    // 真实层数 0（APL 第 41 行要宝珠），引擎却还记着死前的 4 层，判成「该打奥冲」→ 一致。
                    // UNIT_DIED,<srcGUID=0>,nil,<flags>,<raidFlags>,<destGUID>,<destName>,...
                    var f = CsvFields(line, 12);
                    if (f.Length > 5 && f[5] == guid)
                        chg.Add(new ChgEv { T = ts, Gain = 0, Seq = seq++, Kind = 4 });
                }
                else if (ev == "SPELL_DAMAGE" || ev == "SPELL_ABSORBED" || ev == "SWING_DAMAGE" || ev == "SWING_DAMAGE_LANDED"
                      || ev == "SPELL_PERIODIC_DAMAGE" || ev == "RANGE_DAMAGE" || ev == "SPELL_BUILDING_DAMAGE")
                {
                    var f = CsvFields(line, 16);
                    if (f.Length <= 9) continue;
                    // v21：被护盾完全吸收的命中不会再落 SPELL_DAMAGE（amount=0 一条都没有），
                    // 只落一条 SPELL_ABSORBED（攻击者=本人、被吸收者=目标、法术 id 是原伤害法术）。
                    // 这类"打到了但被打消"的仍算命中该目标，所以一并收进 dmg 表。
                    if (ev != "SPELL_DAMAGE" && ev != "SPELL_ABSORBED") continue;
                    if (f[1] != guid) continue;
                    if (f.Length <= 5 || string.IsNullOrEmpty(f[5]) || f[5] == guid) continue;  // 目标必须是对面的 GUID
                    int id;
                    if (!int.TryParse(f[9], out id) || !Ids.DmgIds.Contains(id)) continue;
                    List<KeyValuePair<DateTime, string>> lst;
                    dmg.TryGetValue(id, out lst);
                    if (lst == null) { lst = new List<KeyValuePair<DateTime, string>>(); dmg[id] = lst; }
                    lst.Add(new KeyValuePair<DateTime, string>(ts, f[5]));   // v21：目标一律按 GUID 计数，不用名字
                }
            }
        }
        foreach (var k in starts.Keys.ToList()) starts[k].Sort();
        foreach (var k in auras.Keys.ToList()) auras[k].Sort(delegate(AuraEv a, AuraEv b)
        {
            int c = a.T.CompareTo(b.T);
            return c != 0 ? c : a.Seq.CompareTo(b.Seq);
        });
        foreach (var k in dmg.Keys.ToList()) dmg[k].Sort(delegate(KeyValuePair<DateTime, string> a, KeyValuePair<DateTime, string> b) { return a.Key.CompareTo(b.Key); });
    }

    public static Cfg ReadApl(string path)
    {
        string e0 = "";
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return AplDoc.Parse(AplDoc.DefaultText, "内置默认（12.2 新循环）", out e0);
        string err = "";
        var cfg = AplDoc.Parse(File.ReadAllText(path, Encoding.UTF8), Path.GetFileName(path), out err);
        if (cfg == null)
        {
            Console.Error.WriteLine("APL 无法识别：" + err.Replace("\n", "  "));
            Environment.Exit(2);
        }
        return cfg;
    }
}

static class Engine
{
    public static int ToleranceMs = 40;  // 抖动半径：判定时点 ±N 毫秒上的状态若给出不同期望，记为边界、不计入分母
    public static int LeadMs = 40;       // 预输入提前量：判定时点取“施法开始前 N 毫秒”（模拟 GCD 结束前预先按键）
    public static int ClearLagMs = 500;  // 节能施法（Clearcasting）判断窗口：判定用的节能层数取更早 N 毫秒的状态
    public static int OmLagMs = 750;     // 过载飞弹（Overpowered Missiles）统一判断窗口：判定用的状态取更早 N 毫秒的值
    public static bool HighVoltage = false;   // 当前日志是否点出 talent.high_voltage（由奥术飞弹的高压回充 461524 判断）
    public static double GcdMaxSec = 1.0;     // buff.arcane_soul.remains<gcd.max 的代理值（与 L72 的 2 GCD=2.0 s 一致）
    // 当前专精的奥术齐射（Arcane Salvo）层数上限：日怒取 APL 的 salvo 上限（30），疾咒为 25
    public static int SalvoCapCur = 30;
    public static bool Probe = false;     // 自检：把多档放松下的期望记进 Row.Probe

    public static List<Pull> BuildPulls(List<EncEv> enc, double minDur)
    {
        var pulls = new List<Pull>();
        var s = enc.Where(delegate(EncEv e) { return e.Kind == "ENCOUNTER_START"; }).ToList();
        var e2 = enc.Where(delegate(EncEv e) { return e.Kind == "ENCOUNTER_END"; }).ToList();
        for (int i = 0; i < s.Count && i < e2.Count; i++)
        {
            double dur = (e2[i].T - s[i].T).TotalSeconds;
            if (dur < minDur) continue;
            pulls.Add(new Pull
            {
                Start = s[i].T, End = e2[i].T,
                Name = (s[i].F.Length > 2 ? s[i].F[2] : "?")
            });
        }
        return pulls;
    }

    static List<AuraEv> L(Dictionary<int, List<AuraEv>> a, int id)
    {
        List<AuraEv> l;
        return a.TryGetValue(id, out l) ? l : new List<AuraEv>();
    }

    // v94：奥术充能回放。把「资源入账 / 奥术弹幕清零 / 奥术之魂开关」三种事件按时间（同毫秒按行序）过一遍，
    // 得到一串 (时刻, 层数) 快照；判定与展示都从这串快照里按 `< t` 取值。
    // 魂期间弹幕不消耗充能（与 v57「魂期间弹幕不清齐射、反而 +5」同一套事实），所以 Kind=1 时先看魂在不在。
    public static List<DateTime> ChgT = new List<DateTime>();
    public static List<int> ChgV = new List<int>();
    public static bool ChgKnown = false;
    // v110：本份日志里的角色阵亡时刻（UNIT_DIED / WCL Deaths），升序，供统计卡与时间轴
    public static readonly List<DateTime> DeathT = new List<DateTime>();

    public static void BuildCharge(List<ChgEv> chg, List<Cast> casts, Dictionary<int, List<AuraEv>> auras)
    {
        ChgT.Clear(); ChgV.Clear();
        ChgKnown = chg.Exists(delegate(ChgEv e) { return e.Kind == 0; });   // v110：只有入账事件才算「读得到充能」，死亡/弹幕不算
        if (!ChgKnown) return;
        var evs = new List<ChgEv>();
        foreach (var e in chg) evs.Add(e);
        if (casts != null)
        {
            foreach (var c in casts) if (c.Id == Ids.Barrage)
                evs.Add(new ChgEv { T = c.T, Gain = 0, Seq = c.Seq, Kind = 1 });
            // 奥术宝珠施放本身也会给 1 层充能；WCL 的 Resources 时间可能比 CastSuccess 早 1 ms（如 #8 63.909 vs 63.910），
            // 对齐到施放时刻，避免判定“宝珠前充能”时把本发自己的 +1 算进前置状态。
            foreach (var c in casts) if (c.Id == Ids.Orb)
            {
                ChgEv best = null; double bestMs = 1e9;
                foreach (var e in chg)
                {
                    if (e.Kind != 0 || e.SpellId != Ids.Orb || e.Gain <= 0) continue;
                    double d = Math.Abs((e.T - c.T).TotalMilliseconds);
                    if (d <= 200 && d < bestMs) { bestMs = d; best = e; }
                }
                if (best != null) { best.T = c.T; best.Seq = c.Seq; }
            }
        }
        foreach (var a in L(auras, Ids.Soul))
            evs.Add(new ChgEv { T = a.T, Gain = 0, Seq = a.Seq, Kind = (a.Ev == "SPELL_AURA_REMOVED" ? 3 : 2) });
        evs.Sort(delegate(ChgEv x, ChgEv y)
        {
            int c = x.T.CompareTo(y.T);
            return c != 0 ? c : x.Seq.CompareTo(y.Seq);
        });
        int v = 0;
        bool soul = false;
        foreach (var e in evs)
        {
            if (e.Kind == 0) v = Math.Min(4, v + e.Gain);
            else if (e.Kind == 1) { if (!soul) v = 0; }
            else if (e.Kind == 4) v = 0;   // v105：死亡清层（不受奥术之魂豁免影响）
            else soul = (e.Kind == 2);
            ChgT.Add(e.T); ChgV.Add(v);
        }
    }

    public static int ChargeAt(DateTime t)    {
        if (!ChgKnown) return -1;
        int lo = 0, hi = ChgT.Count - 1, idx = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (ChgT[mid] < t) { idx = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return idx < 0 ? 0 : ChgV[idx];
    }

    // 奥术宝珠（Arcane Orb）的充能回放（cooldown.arcane_orb.charges_fractional）：2 层，单层 20 s 回充。
    // v102 原先按「两个槽位 readyAt」回放；S3 起统一改成「连续充能进度 c∈[0,M]」模型（无冷却缩减时与槽位模型等价），
    // 这样能直接吃「冷却缩减」事件：
    //   疾咒（Spellslinger）的奥术裂片（Arcane Splinter，443763）直接伤害每次命中目标，使奥术宝珠 CD 减 0.3 s
    //   （用户口径；按目标实例逐条计，日志里就是 DamageDone 的每一次裂片命中）。
    // 回放事件 = 宝珠施放（-1 层） + 裂片命中（进度 +CDR/R，满层时作废）。每个事件后记一条 (时刻, 进度) 快照，
    // 判定时二分找最后一条 T < t 的快照再按 (t-T)/R 补上自然回充，上限 M。
    public static int OrbMaxCharges = 2;
    public static double OrbRechargeSec = 20.0;
    public static double OrbCdrPerHit = 0.0;   // 日怒 0；疾咒 0.3 s/次命中
    public static int OrbIllegalCasts = 0;     // 回放里「一层都没有却打了宝珠」的次数（诊断用）
    public static readonly List<DateTime> OrbSnapT = new List<DateTime>();
    public static readonly List<double> OrbSnapC = new List<double>();
    // 宝珠充能“刷新回 ≥1 层可用”的时刻表（S3）：玩家看到宝珠刷好后需要一点反应时间，
    // 判定给 OrbGraceMs（默认 0.3 s）的判断窗口，窗口内没改打宝珠不算偏离。
    public static readonly List<DateTime> OrbRefreshT = new List<DateTime>();
    public static int OrbGraceMs = 300;
    // S3：当前这一发实际是奥术宝珠时，允许「宝珠 CD 在判断窗口内刚好刷好」也算有一层 ——
    // 回放本身有 30 ms 级误差（裂片 -0.3 s 的落地时机 + 判定时点在施法前 40 ms），
    // 精确的 0.999 门槛比误差还窄，会把「刚好刷好」的宝珠判成没层。只对实际打宝珠的行生效。
    public static bool OrbNearOk = false;                      // 作用范围由调用方设置，用完即复位

    public static void BuildOrbCd(List<Cast> casts, List<Pull> pulls, List<DateTime> cdrHits)
    {
        OrbSnapT.Clear(); OrbSnapC.Clear(); OrbRefreshT.Clear(); OrbIllegalCasts = 0;
        if (pulls == null || pulls.Count == 0) return;
        DateTime t0 = pulls[0].Start;
        var evs = new List<KeyValuePair<DateTime, int>>();   // value 1 = 施放宝珠（-1 层），0 = 裂片命中（减 CD）
        if (casts != null) foreach (var c in casts) if (c.Id == Ids.Orb && c.T >= t0) evs.Add(new KeyValuePair<DateTime, int>(c.T, 1));
        if (cdrHits != null) foreach (var h in cdrHits) if (h >= t0) evs.Add(new KeyValuePair<DateTime, int>(h, 0));
        // 同一毫秒：裂片命中排在施放之前（先减 CD 再吃层，让这次缩减能立刻用上）
        evs.Sort(delegate(KeyValuePair<DateTime, int> a, KeyValuePair<DateTime, int> b)
        {
            int k = a.Key.CompareTo(b.Key); if (k != 0) return k; return a.Value.CompareTo(b.Value);
        });
        double ch = OrbMaxCharges; DateTime last = t0;
        OrbSnapT.Add(t0); OrbSnapC.Add(ch);
        foreach (var e in evs)
        {
            double c0 = ch;
            ch = Math.Min(OrbMaxCharges, ch + (e.Key - last).TotalSeconds / OrbRechargeSec);
            if (c0 < 1.0 && ch >= 1.0)   // 自然回充跨过 1 层：算出精确的刷新时刻
                OrbRefreshT.Add(last.AddSeconds((1.0 - c0) * OrbRechargeSec));
            last = e.Key;
            if (e.Value == 0)
            {
                c0 = ch;
                ch = Math.Min(OrbMaxCharges, ch + OrbCdrPerHit / OrbRechargeSec);
                if (c0 < 1.0 && ch >= 1.0) OrbRefreshT.Add(e.Key);   // 裂片减 CD 把宝珠顶回可用
            }
            else if (ch >= 0.999) ch -= 1.0;
            else
            {
                // 回放还没到一层却打了宝珠（多为裂片 -0.3 s 落在判定时点之后的几十毫秒误差）。
                // 以前这里「不扣层」，导致这一刻的花费完全没记进时间线：后续回放一直以为还有一层，
                // 从这一发开始往后会连续期望宝珠（D14 / D13 / D15 / D8 串成一串）。
                // 现在按「实打的花费照扣、差额夹到 0」处理，回充时间线从这一发的施放时刻重新起算。
                OrbIllegalCasts++;
                ch = Math.Max(0.0, ch - 1.0);
            }
            OrbSnapT.Add(e.Key); OrbSnapC.Add(ch);
        }
    }

    public static double OrbFrac(DateTime t)
    {
        if (OrbSnapT.Count == 0) return OrbMaxCharges;
        int lo = 0, hi = OrbSnapT.Count - 1, idx = 0;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (OrbSnapT[mid] < t) { idx = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        double c = OrbSnapC[idx] + (t - OrbSnapT[idx]).TotalSeconds / OrbRechargeSec;
        return Math.Min((double)OrbMaxCharges, c);
    }
    // 判定时刻 t 是否落在「宝珠刚刷新（回到 ≥1 层可用）后的 OrbGraceMs 判断窗口」里
    public static bool OrbJustRefreshed(DateTime t)
    {
        if (OrbRefreshT.Count == 0) return false;
        int lo = 0, hi = OrbRefreshT.Count - 1, idx = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (OrbRefreshT[mid] <= t) { idx = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        if (idx < 0) return false;
        double age = (t - OrbRefreshT[idx]).TotalMilliseconds;
        return age >= 0 && age <= OrbGraceMs;
    }

    public static int ClearAt(Dictionary<int, List<AuraEv>> a, DateTime t)
    {
        int v = 0;
        foreach (var r in L(a, Ids.Clear))
        {
            if (r.T >= t) break;
            if (r.Ev == "SPELL_AURA_REMOVED") v = 0;
            else if (r.Amt.HasValue) v = r.Amt.Value;
            else if (r.Ev == "SPELL_AURA_REMOVED_DOSE") v = Math.Max(0, v - 1);
            else v = Math.Max(1, v);
        }
        return v;
    }

    // v12：最近一次「节能层数上升」（APPLIED / APPLIED_DOSE）的时间点（t 之前，没有则 MinValue）
    public static DateTime ClearProcAt(Dictionary<int, List<AuraEv>> a, DateTime t)
    {
        DateTime best = DateTime.MinValue;
        foreach (var r in L(a, Ids.Clear))
        {
            if (r.T >= t) break;
            if (r.Ev == "SPELL_AURA_REMOVED" || r.Ev == "SPELL_AURA_REMOVED_DOSE") continue;
            best = r.T;
        }
        return best;
    }

    // v31 试算：区间 [lo, hi] 内是否真的落过一层节能施法（APPLIED / APPLIED_DOSE / REFRESH）
    static bool ClearProcBetween(Dictionary<int, List<AuraEv>> a, DateTime lo, DateTime hi)
    {
        foreach (var r in L(a, Ids.Clear))
        {
            if (r.T < lo) continue;
            if (r.T > hi) break;
            if (r.Ev == "SPELL_AURA_REMOVED" || r.Ev == "SPELL_AURA_REMOVED_DOSE") continue;
            return true;
        }
        return false;
    }

    // v24：判定用的单点状态 —— 统一处理「节能 0.2 s 观察滞后」与「弹幕后棱彩 proc 延后 0.2 s」
    static State JudgeState(Dictionary<int, List<AuraEv>> a, DateTime t, bool prismLag, int procLag)
    {
        var st = StateAt(a, t);
        st.ClearNow = st.Clear;
        st.Clear = ClearAt(a, t.AddMilliseconds(-ClearLagMs));
        // 过载飞弹（Overpowered Missiles）统一 0.75 s 判断窗口：判定读更早 N 毫秒的状态
        st.OmNow = st.Om; st.OmNowAge = st.OmAge;
        var omPast = StateAt(a, t.AddMilliseconds(-OmLagMs));
        st.Om = omPast.Om; st.OmT = omPast.OmT; st.OmAge = omPast.OmAge;
        if (prismLag)
        {
            var p = StateAt(a, t.AddMilliseconds(procLag));
            st.Proc = p.Proc; st.ProcAge = p.ProcAge;
        }
        return st;
    }

    // v62：这一发**自己**触发的 proc 不能算进它自己的判定。
    // 实测（Oicpd 第 12 场 284.66 s）：奥术弹幕在「施法开始」同一毫秒把棱彩 proc 挂上（1295942 APPLIED），
    // 而 v41 的「奥冲+弹幕同瞬」把判定时点夹到奥冲完成之后（≈1 ms 之后就是弹幕开始），
    // 正好读到这条 APPLIED → 期望判成棱彩飞弹。玩家按下弹幕时这个 proc 还不存在，不可能提前打棱彩。
    // 处理：proc 的 APPLIED 时刻不早于本发施法开始 → 回退到「施法开始前 1 ms」的状态。
    static bool MaskOwnProc(State st, Dictionary<int, List<AuraEv>> a, DateTime castStart)
    {
        if (!st.Proc || !st.ProcT.HasValue) return false;
        if (st.ProcT.Value < castStart) return false;
        var pre = StateAt(a, castStart.AddMilliseconds(-1));
        st.Proc = pre.Proc; st.ProcT = pre.ProcT; st.ProcAge = pre.ProcAge;
        return true;
    }

    // 奥术脉冲命中不同目标数（同一场同一次脉冲最多计前 5 个目标；用于展示脉冲提供的齐射层数）。
    static int PulseHitCount(Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg, DateTime castSuccessT)
    {
        if (dmg == null) return 0;
        List<KeyValuePair<DateTime, string>> hits;
        if (!dmg.TryGetValue(Ids.Pulse, out hits) || hits == null || hits.Count == 0) return 0;
        var seen = new HashSet<string>();
        foreach (var kv in hits)
        {
            if (kv.Key < castSuccessT.AddMilliseconds(-50)) continue;
            if (kv.Key > castSuccessT.AddMilliseconds(500)) break;
            seen.Add(kv.Value ?? "");
        }
        return seen.Count;
    }

    // v53：区间 [lo, hi] 内最后一条非 REMOVED 的齐射加层值（-1 = 这段窗口里没落过加层）
    static int SalvoDoseIn(Dictionary<int, List<AuraEv>> a, DateTime lo, DateTime hi)
    {
        int val = -1;
        foreach (var r in L(a, Ids.Salvo))
        {
            if (r.T < lo) continue;
            if (r.T > hi) break;
            if (r.Ev == "SPELL_AURA_REMOVED") continue;
            if (r.Amt.HasValue) val = r.Amt.Value;
            // v59e：弹幕把齐射打空后，奥冲给的 2 层是以「新建 buff」的 SPELL_AURA_APPLIED 落地的，
            // 这条不带层数（Amt 为空），原来直接跳过，于是这 2 层整段丢失。按奥冲固定的 +2（封顶 25）补。
            else if (r.Ev == "SPELL_AURA_APPLIED")
                val = Math.Min(SalvoCapCur, StateAt(a, r.T.AddMilliseconds(-1)).Salvo + 2);
        }
        return val;
    }

    // v54：「这一发奥术冲击打完之后」的齐射层数（纯展示）。加层通常落在 T 同一毫秒或 +1 ms，
    // 所以不能用 T+1 ms 做单点（等号会被 StateAt 的 `<` 判排除），改成扫 T 之后 120 ms 内的第一条。
    // v59g：飞弹这一发「按下那一刻」的齐射层数（纯展示）。
    // 飞弹每跳给层数，而且本发头几跳的加层和「施放成功」同一毫秒（甚至早 1~3 ms 落进日志），
    // 判定时点（-40 ms）看到的是这些加层之前的旧值（第 4 场 201.140 判 2 层，按下去时已是 4 层）。
    // 做法：取「这一发自己第一条齐射事件」的前一刻层数 —— 事件从 T-15 ms 起往后扫。
    // -1 = 窗口里没有齐射事件（沿用判定值）。
    static int SalvoBeforeMissiles(Dictionary<int, List<AuraEv>> a, DateTime t)
    {
        foreach (var r in L(a, Ids.Salvo))
        {
            if (r.T < t.AddMilliseconds(-15)) continue;
            if (r.T > t.AddMilliseconds(400)) break;
            return StateAt(a, r.T.AddMilliseconds(-1)).Salvo;
        }
        return -1;
    }

    static int SalvoAfterBlast(Dictionary<int, List<AuraEv>> a, DateTime t)
    {
        int baseVal = StateAt(a, t).Salvo;
        foreach (var r in L(a, Ids.Salvo))
        {
            if (r.T < t) continue;
            if (r.T > t.AddMilliseconds(120)) break;
            // v59b：奥冲只会加层，不会清层；紧跟的弹幕在自己清层（REMOVED）不能算成「这一发奥冲的结果」，
            // 否则 25 层的奥冲会写成「齐射25→0」（第 1 场 238.7 就是这样）。
            if (r.Ev == "SPELL_AURA_REMOVED") continue;
            if (r.Amt.HasValue) return r.Amt.Value;
            // v59e：新建 buff（SPELL_AURA_APPLIED，不带层数）就是奥冲自己那 +2 ——
            // 弹幕清 0 之后的第一发奥冲全是这种形态，原来会被当成「没加层」，界面写成 0（无箭头）。
            if (r.Ev == "SPELL_AURA_APPLIED") return Math.Min(SalvoCapCur, baseVal + 2);
        }
        return baseVal;
    }

    // v57：奥术之魂（Arcane Soul）期间的弹幕不消耗齐射，反而给 +5（上限 25）。
    // 直接取「施法成功之后」的层数；T 之后 120 ms 内若真的落了加层就用日志值，否则按 +5 推算。
    static int SalvoAfterSoulBarrage(Dictionary<int, List<AuraEv>> a, DateTime t)
    {
        var t1 = t.AddMilliseconds(1);
        int baseVal = StateAt(a, t1).Salvo;
        foreach (var r in L(a, Ids.Salvo))
        {
            if (r.T < t1) continue;
            if (r.T > t.AddMilliseconds(120)) break;
            if (r.Ev == "SPELL_AURA_REMOVED") continue;
            if (r.Amt.HasValue) return Math.Min(SalvoCapCur, r.Amt.Value);
        }
        return Math.Min(SalvoCapCur, baseVal + 5);
    }

    // v58：飞弹这一发打完后剩多少层节能施法（纯展示）。
    // v30 原来用 StateAt(T+1 ms) 单点取，可这类消耗经常恰好落在 T+1 ms，被 StateAt 的 `<` 判排除，
    // 于是「节能3→2」丢箭头（第 1 场 149.8~189.1 的四发全是这样：成功 .0108、扣层 .0118）。
    // 改成：先看 T+1 ms 的值，再在 T 之后 120 ms 内找第一条「减少」事件（整条消失 / 层数减一）取小值；
    // 同一毫秒紧跟的 REFRESH（只刷新持续时间、不改层数）忽略。
    static int ClearAfterCast(Dictionary<int, List<AuraEv>> a, DateTime t)
    {
        int after = StateAt(a, t.AddMilliseconds(1)).Clear;
        foreach (var r in L(a, Ids.Clear))
        {
            if (r.T <= t) continue;
            if (r.T > t.AddMilliseconds(120)) break;
            if (r.Ev == "SPELL_AURA_REMOVED") return 0;
            if (r.Ev == "SPELL_AURA_REMOVED_DOSE")
                return Math.Min(after, r.Amt.HasValue ? r.Amt.Value : Math.Max(0, after - 1));
        }
        return after;
    }

    public static State StateAt(Dictionary<int, List<AuraEv>> a, DateTime t)    {        var st = new State();
        st.T = t;                  // v102：L39 的 cooldown.arcane_orb.charges_fractional 要按判定时点算
        st.Charge = ChargeAt(t);   // v94：奥术充能走资源事件回放，和光环无关
        var slv = L(a, Ids.Salvo);
        for (int si = 0; si < slv.Count; si++)
        {
            var r = slv[si];
            if (r.T >= t) break;
            if (r.Ev == "SPELL_AURA_REMOVED") st.Salvo = 0;
            else if (r.Amt.HasValue) st.Salvo = r.Amt.Value;
            // v103：新建 buff（SPELL_AURA_APPLIED）在游戏日志里不带层数，不能一律当 2 层。
            // 真正这次施加的层数在同一毫秒紧跟的 DOSE（applybuffstack）里：奥冲 2 层、棱彩 4 层；
            // 宝珠只给 1 层、后面不再跟 DOSE。原来一律 Math.Max(2, …) 会把宝珠的 1 层写成 2 层
            // （WCL 第 3 场 309.4 宝珠 → 311.8 奥冲就成了「0→2→3」，正确是「0→1→3」）。
            else if (r.Ev == "SPELL_AURA_APPLIED")
            {
                int ap = 1;
                for (int sj = si + 1; sj < slv.Count; sj++)
                {
                    if ((slv[sj].T - r.T).TotalMilliseconds > 5) break;
                    if (slv[sj].Amt.HasValue) { ap = slv[sj].Amt.Value; break; }
                }
                st.Salvo = ap;
            }
            else st.Salvo = Math.Max(1, st.Salvo);
        }
        foreach (var r in L(a, Ids.Clear))
        {
            if (r.T >= t) break;
            if (r.Ev == "SPELL_AURA_REMOVED") st.Clear = 0;
            else if (r.Amt.HasValue) st.Clear = r.Amt.Value;
            else if (r.Ev == "SPELL_AURA_REMOVED_DOSE") st.Clear = Math.Max(0, st.Clear - 1);
            else st.Clear = Math.Max(1, st.Clear);
        }
        foreach (var r in L(a, Ids.Soul))
        {
            if (r.T >= t) break;
            if (r.Ev == "SPELL_AURA_REMOVED") { st.Soul = false; st.SoulRem = null; }
            else
            {
                st.Soul = true;
                DateTime nextRem = DateTime.MinValue;
                foreach (var rr in L(a, Ids.Soul))
                {
                    if (rr.T < r.T) continue;
                    if (rr.Ev == "SPELL_AURA_REMOVED") { nextRem = rr.T; break; }
                }
                st.SoulRem = nextRem == DateTime.MinValue ? (double?)null : (nextRem - t).TotalSeconds;
            }
        }
        foreach (var r in L(a, Ids.SurgeBuff))
        {
            if (r.T >= t) break;
            if (r.Ev == "SPELL_AURA_REMOVED") st.SurgeT = null;
            else if (!st.SurgeT.HasValue) st.SurgeT = r.T;
        }
        // v12：涌动「还剩多少秒」直接用日志里下一条 REMOVED 算，不再拿固定 18 s 上界估。
        // 实测涌动持续 17.4 s（06:17:59.570 APPLIED → 06:18:16.965 REMOVED），
        // 用 18 s 会把「最后 2 秒」的起点推后 0.6 s，导致 17.3 那一发奥冲（涌动只剩 1.4 s）
        // 被当成「涌动还剩 >2 s」而错误期望弹幕。
        if (st.SurgeT.HasValue)
        {
            DateTime surgeEnd = DateTime.MinValue;
            foreach (var rr in L(a, Ids.SurgeBuff))
            {
                if (rr.T < st.SurgeT.Value) continue;
                if (rr.Ev == "SPELL_AURA_REMOVED") { surgeEnd = rr.T; break; }
            }
            if (surgeEnd != DateTime.MinValue) st.SurgeEnd = surgeEnd;
        }
        foreach (var r in L(a, Ids.Proc))
        {
            if (r.T >= t) break;
            if (r.Ev == "SPELL_AURA_REMOVED") { st.Proc = false; st.ProcT = null; }
            else
            {
                if (!st.Proc) st.ProcT = r.T;
                st.Proc = true;
            }
        }
        foreach (var r in L(a, Ids.Overpowered))
        {
            if (r.T >= t) break;
            if (r.Ev == "SPELL_AURA_REMOVED") { st.Om = false; st.OmT = null; }
            else { if (!st.Om) st.OmT = r.T; st.Om = true; }
        }
        if (st.SurgeT.HasValue) st.SurgeAge = (t - st.SurgeT.Value).TotalSeconds;
        if (st.ProcT.HasValue) st.ProcAge = (t - st.ProcT.Value).TotalSeconds;
        if (st.OmT.HasValue) st.OmAge = (t - st.OmT.Value).TotalSeconds;
        return st;
    }

    public static int LastLine;   // 最近一次 Expected 命中的 APL 行号（取自 Cfg 的行号映射）
    public static DateTime CurPullEnd = DateTime.MinValue;   // S3：当前行所在场次的结束时刻（L72 收尾弹幕要用 fight_remains）
    public static int CurTargets = 1;   // S3：当前判定行所在的 active_enemies 观察值（最近一次有效窗口峰值命中数）
    // S3：这一行自己打到的不同目标数（飞弹/弹幕/宝珠/涌动/脉冲/棱彩 的 2 s 窗口）。
    // 疾咒 L90 的「双目标 22 / 三目标以上 20」要用它兜底：CurTargets 记的是上一发有效窗口的峰值，
    // 棱彩打单目标时会被记成 1，紧接着的弹幕却打 5 个目标，只用 CurTargets 就会错按双目标档（要 22 层）。
    public static int RowHits = 1;

    // ===== S3：12.2 PTR 日怒（Sunfury）单体新 APL 的期望表（行号对应内置默认文本 12.2奥v1.txt）=====
    //   L72  arcane_barrage   if=fight_remains<gcd.max*2 & buff.arcane_charge.stack=4
    //   L104 arcane_pulse     if=active_enemies>=variable.aoe_count & buff.overpowered_missiles.down & buff.arcane_salvo.react<25
    //   L106 arcane_barrage   if=buff.arcane_soul.up
    //   L108 prismatic_bolt   if=prev_gcd.1.arcane_missiles|buff.arcane_salvo.react=30|prev_gcd.1.arcane_surge
    //   L110 arcane_barrage   if=buff.arcane_salvo.react>8 & cooldown.touch_of_the_magi.ready
    //   L112 arcane_barrage   if=(buff.arcane_surge.remains>2|buff.arcane_surge.down) & buff.overpowered_missiles.up & (prev: prismatic|pulse|blast)
    //   L114 arcane_barrage   if=(buff.arcane_surge.remains>2|buff.arcane_surge.down) & active_enemies<variable.aoe_count & buff.arcane_salvo.react>=29
    //   L116 arcane_barrage   if=active_enemies>=variable.aoe_count & buff.arcane_salvo.react>=22
    //   L118 arcane_blast     if=active_enemies<variable.aoe_count & buff.arcane_salvo.react>=20
    //   L120 arcane_missiles  if=buff.clearcasting.react,chain=1,...                        （节能层数用滞后 0.2 s 的观察值）
    //   L122 prismatic_bolt   （弹幕后身上什么都没有、棱彩飞弹可用时打）
    //   L124 arcane_orb       if=buff.arcane_charge.stack<3|active_enemies>=8
    //   L125 arcane_blast     （兜底）
    // 说明：simc 会跳过「不可用」的动作 —— 棱彩飞弹这一支同样要 proc（1295942 Prismatic Bolt!）在身上才算可用；
    //       上一发就是棱彩飞弹时那一层 proc 已被它吃掉（consumedProc），不再重复算。
    public static string Expected(State st, bool totmReady, string prev, Cfg cfg,
                                  bool consumedProc, bool aoeMode, bool suppressOrb = false, bool suppressSalvo24 = false, bool suppressPulse = false, bool suppressSalvoAoe = false, bool suppressPrismatic = false)
    {
        if (cfg.Spec == "spellslinger") return ExpectedSpellslinger(st, totmReady, prev, cfg, consumedProc, aoeMode, suppressOrb, suppressSalvo24, suppressPrismatic);
        bool proc = st.Proc && !consumedProc;
        bool surgeDown = !st.SurgeT.HasValue;
        bool surgeRemGt2 = !surgeDown && st.SurgeAge.HasValue
            && (st.SurgeEnd.HasValue ? (st.SurgeEnd.Value - st.T).TotalSeconds : cfg.SurgeDur - st.SurgeAge.Value) > 2.0;
        // L72 顶层收尾弹幕：战斗剩余时间 < 2 个 GCD 且奥术充能满 4 层
        if (CurPullEnd > DateTime.MinValue && st.Charge == 4
            && (CurPullEnd - st.T).TotalMilliseconds < cfg.FightEndGcdMs)
        { LastLine = cfg.LineBarrageEnd; return "barrage"; }
        if (aoeMode)
        {
            // L108 AOE：奥术之魂外、没有过载飞弹、齐射 <25、且奥术脉冲 CD 已好 → 奥术脉冲；CD 中跳过本行继续判后续动作
            if (!st.Soul && !st.Om && st.Salvo < cfg.PulseMax && st.PulseReady && !suppressPulse) { LastLine = cfg.LinePulse; return "pulse"; }
        }
        // L110 奥术之魂期间 → 弹幕
        if (st.Soul) { LastLine = cfg.LineBarrageSoul; return "barrage"; }
        // L112 棱彩飞弹：上一发是飞弹/涌动 或 齐射满 30
        if (!suppressPrismatic && (prev == "missiles" || prev == "surge" || st.Salvo >= cfg.PrismSalvo) && proc)
        { LastLine = cfg.LinePrismatic; return "prismatic"; }
        // L114 齐射 >8 且大法师之触可用 → 弹幕
        if (st.Salvo > 8 && totmReady) { LastLine = cfg.LineBarrageTotm; return "barrage"; }
        // L116 过载飞弹：涌动不在最后 2 秒里，且棱彩 / 脉冲 / 奥冲读条期间身上有过载飞弹 → 接弹幕清齐射
        if ((surgeRemGt2 || surgeDown) && st.Om && (prev == "prismatic" || prev == "pulse" || prev == "blast"))
        { LastLine = cfg.LineBarrageOm; return "barrage"; }
        // L118 单体弹幕：涌动不在最后 2 秒里，齐射 ≥29
        if (!aoeMode && (surgeRemGt2 || surgeDown) && st.Salvo >= cfg.BarrageMin)
        { LastLine = cfg.LineBarrage; return "barrage"; }
        // L120 AOE 弹幕：齐射 ≥22
        if (aoeMode && !suppressSalvoAoe && st.Salvo >= cfg.AoeBarrageMin) { LastLine = cfg.LineBarrageAoe; return "barrage"; }
        // L122 单体奥冲：齐射 ≥20
        if (!aoeMode && st.Salvo >= cfg.BlastMin) { LastLine = cfg.LineBlastHi; return "blast"; }
        // L124 飞弹：有节能施法（Clear 取滞后 0.2 s 的观察值）
        if (st.Clear > 0) { LastLine = cfg.LineMissiles; return "missiles"; }
        // L124 弹幕后身上什么都没有、棱彩飞弹可用 → 棱彩
        if (!suppressPrismatic && proc) { LastLine = cfg.LinePrism2; return "prismatic"; }
        // L126 充能 <3 或 命中目标 ≥8 且宝珠至少有一层 → 奥术宝珠
        if (!suppressOrb && OrbFrac(st.T) > 0.95
            && ((st.Charge >= 0 && st.Charge < 3) || CurTargets >= 8))
        { LastLine = cfg.LineOrb; return "orb"; }
        // L127 兜底奥冲
        LastLine = cfg.LineBlast; return "blast";
    }

    // 齐射层数最近一次跨到 >= threshold 的时刻距 t 多少毫秒（当前层数不足 threshold 返回 -1）
    static double SalvoThresholdAgeMs(Dictionary<int, List<AuraEv>> a, DateTime t, int threshold)
    {
        var slv = L(a, Ids.Salvo);
        int cur = 0;
        DateTime cross = DateTime.MinValue;
        for (int si = 0; si < slv.Count; si++)
        {
            var r = slv[si];
            if (r.T >= t) break;
            if (r.Ev == "SPELL_AURA_REMOVED") cur = 0;
            else if (r.Amt.HasValue) cur = r.Amt.Value;
            else if (r.Ev == "SPELL_AURA_APPLIED")
            {
                int ap = 1;
                for (int sj = si + 1; sj < slv.Count; sj++)
                {
                    if ((slv[sj].T - r.T).TotalMilliseconds > 5) break;
                    if (slv[sj].Amt.HasValue) { ap = slv[sj].Amt.Value; break; }
                }
                cur = ap;
            }
            else cur = Math.Max(1, cur);
            if (cur >= threshold) { if (cross == DateTime.MinValue) cross = r.T; }
            else cross = DateTime.MinValue;
        }
        if (cur < threshold || cross == DateTime.MinValue) return -1;
        return (t - cross).TotalMilliseconds;
    }

    // ===== S3：12.2 PTR 疾咒（Spellslinger）分支的期望表（行号对应 12.2奥v1.txt 的 actions.spellslinger）=====
    //   L86  prismatic_bolt   if=((prev_gcd.1.arcane_missiles|prev_gcd.1.arcane_orb)&buff.arcane_surge.down)|buff.arcane_surge.up
    //   L88  arcane_barrage   if=buff.arcane_charge.stack>1 & active_enemies<aoe_count & buff.arcane_salvo.react>=24
    //   L90  arcane_barrage   if=active_enemies=2&buff.arcane_salvo.react>=22 | active_enemies>aoe_count&buff.arcane_salvo.react>=20
    //   L92  arcane_orb       if=active_enemies>=aoe_count|(prev_gcd.1.arcane_missiles&buff.arcane_salvo.react>=15)
    //   L94  arcane_barrage   if=active_enemies>=aoe_count & buff.overpowered_missiles.up & (prev_gcd.1.prismatic_bolt|prev_gcd.1.arcane_orb)
    //   L96  arcane_missiles  if=buff.clearcasting.react & buff.arcane_salvo.react<20, chain=1, interrupt_if=tick_time>gcd.remains
    //   L98  prismatic_bolt   （兜底棱彩：弹幕后身上什么都没有又触发棱彩时打）
    //   L100 arcane_orb       if=buff.arcane_charge.stack<4
    //   L101 arcane_blast     （兜底）
    // 说明：talent.high_voltage 按当前日志是否出现高压回充（461524）自动判断；aoe_count 取 5。
    //       棱彩飞弹要 proc（1295942）在身上才算可用；上一发就是棱彩时那层已被吃掉。
    public static string ExpectedSpellslinger(State st, bool totmReady, string prev, Cfg cfg,
                                              bool consumedProc, bool aoeMode, bool suppressOrb = false, bool suppressSalvo24 = false, bool suppressPrismatic = false)
    {
        bool proc = st.Proc && !consumedProc;
        bool hv = HighVoltage;
        double frac = OrbFrac(st.T);
        // 宝珠可用：满一层；或（这一发实际打了宝珠时）在 OrbGraceMs 内就能回满一层
        double fracNeed = 0.999;
        bool orbReady = !suppressOrb && (frac >= fracNeed
                        || (OrbNearOk && frac + (OrbGraceMs / 1000.0) / OrbRechargeSec >= fracNeed));
        // L72 顶层收尾弹幕：战斗剩余时间 < 2 个 GCD 且奥术充能满 4 层
        if (CurPullEnd > DateTime.MinValue && st.Charge == 4
            && (CurPullEnd - st.T).TotalMilliseconds < cfg.FightEndGcdMs)
        { LastLine = cfg.LineBarrageEnd; return "barrage"; }
        // L86 棱彩飞弹：涌动内无条件打；涌动外要上一发是飞弹或宝珠
        bool surgeUp = st.SurgeT.HasValue;
        bool prismOk = surgeUp || prev == "missiles" || prev == "orb";
        if (!suppressPrismatic && proc && prismOk) { LastLine = cfg.SPris; return "prismatic"; }
        // L88 单体弹幕：充能 >1 且 齐射 ≥24
        if (!aoeMode && !suppressSalvo24 && (st.Charge < 0 || st.Charge > 1)
            && st.Salvo >= cfg.SpBarMin)
        { LastLine = cfg.SBarSt; return "barrage"; }
        // L90 AOE 齐射：双目标要 ≥22，>aoe_count 只要 ≥20（目标数取「上一发有效窗口峰值」与本行自身命中的较大值）
        int aoeBarMin = Math.Max(CurTargets, RowHits) <= 2 ? cfg.SpAoeBarMin2 : cfg.SpAoeBarMin;
        if (aoeMode && st.Salvo >= aoeBarMin) { LastLine = cfg.SBarAoe; return "barrage"; }
        // L92 AOE 宝珠；上一发是飞弹且齐射≥15 也打宝珠（有层才放得出）
        bool orbAoeOk = aoeMode || (prev == "missiles" && st.Salvo >= 15);
        if (orbAoeOk && orbReady) { LastLine = cfg.SOrbAoe; return "orb"; }
        // L94 AOE 下有过载飞弹且上一发是棱彩/宝珠 → 先弹幕
        if (aoeMode && st.Om && (prev == "prismatic" || prev == "orb")) { LastLine = cfg.SBarOm; return "barrage"; }
        // L96 齐射 <20 且有节能 → 飞弹（Clear 取滞后 0.2 s 的观察值）
        if (st.Clear > 0 && st.Salvo < cfg.SpMissileMax) { LastLine = cfg.SMissiles; return "missiles"; }
        // L98 兜底棱彩
        if (!suppressPrismatic && proc) { LastLine = cfg.SPris2; return "prismatic"; }
        // L100 充能 <4 才打宝珠（新版去掉「充能分数 ≥1.5」这条，只按充能层数判；有层才放得出）
        if (orbReady && st.Charge >= 0 && st.Charge < 4)
        { LastLine = cfg.SOrb; return "orb"; }
        // L101 兜底奥冲
        LastLine = cfg.SBlast; return "blast";
    }
    public static Res Analyze(string path, string guid, List<Pull> pulls, Cfg cfg)
    {
        List<Cast> castsRaw;
        Dictionary<int, List<DateTime>> cstarts;
        Dictionary<int, List<AuraEv>> auras;
        Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg;
        List<ChgEv> chg;
        LogParser.ScanEvents(path, guid, pulls, out castsRaw, out cstarts, out auras, out dmg, out chg);
        return AnalyzeFrom(castsRaw, cstarts, auras, dmg, pulls, cfg, chg);
    }

    // 用已解析好的事件做判定（换边界窗等口径时不必重扫日志）
    public static Res AnalyzeFrom(List<Cast> castsRaw, Dictionary<int, List<DateTime>> cstarts,
                                  Dictionary<int, List<AuraEv>> auras,
                                  Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg,
                                  List<Pull> pulls, Cfg cfg, List<ChgEv> chg = null)
    {
        BuildCharge(chg, castsRaw, auras);   // v94：先把奥术充能的资源事件回放成快照
        HighVoltage = false;
        if (chg != null)
            foreach (var ev in chg)
                if (ev.SpellId == Ids.HighVoltageEnergize) { HighVoltage = true; break; }
        bool spSpec = cfg.Spec == "spellslinger";
        SalvoCapCur = spSpec ? 25 : cfg.SalvoCap;
        OrbMaxCharges = spSpec ? cfg.SpOrbMaxCharges : cfg.OrbMaxCharges;
        OrbRechargeSec = spSpec ? cfg.SpOrbRechargeSec : cfg.OrbRechargeSec;
        OrbCdrPerHit = spSpec ? cfg.SpOrbCdr : 0.0;
        List<DateTime> splHits = null;
        if (spSpec && OrbCdrPerHit > 0 && dmg != null)
        {
            List<KeyValuePair<DateTime, string>> sl;
            if (dmg.TryGetValue(Ids.SplinterDmg, out sl) && sl != null && sl.Count > 0)
            {
                splHits = new List<DateTime>(sl.Count);
                foreach (var kv in sl) splHits.Add(kv.Key);
            }
        }
        BuildOrbCd(castsRaw, pulls, splHits);   // S3：宝珠充能回放（2 层/20 s；疾咒再吃奥术裂片每次命中 -0.3 s CD）
        // S3：起手预读奥术涌动（Arcane Surge）—— 施放在开怪之前，日志里没有 APPLIED、只有 17.4 s 的 REMOVED。
        // 某场开头没有涌动的 APPLIED 却在 30 s 内就有 REMOVED：给这一场补一条 APPLIED @ 开场，涌动按「开场就在身上」算。
        {
            var surgeL = L(auras, Ids.SurgeBuff);
            bool added = false;
            foreach (var pp in pulls)
            {
                bool hasApply = false, hasRem = false;
                foreach (var r in surgeL)
                {
                    if (r.T < pp.Start.AddSeconds(-1)) continue;
                    if (r.T > pp.Start.AddSeconds(30)) break;
                    if (r.Ev == "SPELL_AURA_REMOVED") hasRem = true;
                    else hasApply = true;
                }
                if (!hasApply && hasRem)
                {
                    surgeL.Add(new AuraEv { T = pp.Start, Ev = "SPELL_AURA_APPLIED", Seq = -1 });
                    added = true;
                }
            }
            if (added) surgeL.Sort(delegate(AuraEv x1, AuraEv x2)
            { int cc = x1.T.CompareTo(x2.T); return cc != 0 ? cc : x1.Seq.CompareTo(x2.Seq); });
        }
        // v110：死亡时刻单独留一份，供界面统计卡与时间轴的紫色「死亡」行使用
        DeathT.Clear();
        if (chg != null)
            foreach (var e in chg) if (e.Kind == 4) DeathT.Add(e.T);
        DeathT.Sort();
        var res = new Res();
        res.Casts = castsRaw.Count;
        res.Auras = auras.Values.Sum(delegate(List<AuraEv> l) { return l.Count; });
        res.Dmg = dmg.Values.Sum(delegate(List<KeyValuePair<DateTime, string>> l) { return l.Count; });
        var casts = new List<Row>();
        foreach (var c in castsRaw)
        {
            int pi = -1;
            for (int i = 0; i < pulls.Count; i++)
            {
                if (c.T >= pulls[i].Start && c.T <= pulls[i].End) { pi = i; break; }
            }
            if (pi < 0) continue;
            DateTime start = c.T;
            List<DateTime> lst;
            if (cstarts.TryGetValue(c.Id, out lst) && lst.Count > 0)
            {
                int idx = lst.Count - 1;
                while (idx >= 0 && lst[idx] >= c.T.AddMilliseconds(-1)) idx--;
                if (idx >= 0 && (c.T - lst[idx]).TotalSeconds <= 3.4) start = lst[idx];
            }
            casts.Add(new Row
            {
                Pi = pi, Sp = c.Sp, Name = Ids.Cn.ContainsKey(c.Sp) ? Ids.Cn[c.Sp] : c.Sp,
                T = c.T, Start = start, Seq = c.Seq
            });
        }
        casts.Sort(delegate(Row a, Row b)
        {
            int k = a.Start.CompareTo(b.Start);
            if (k != 0) return k;
            k = a.T.CompareTo(b.T);
            return k != 0 ? k : a.Seq.CompareTo(b.Seq);
        });

        Func<int, DateTime, DateTime, int> hitsOf = delegate(int spId, DateTime t0, DateTime t1)
        {
            List<KeyValuePair<DateTime, string>> arr;
            if (!dmg.TryGetValue(spId, out arr) || arr.Count == 0) return 0;
            var set = new HashSet<string>();
            foreach (var kv in arr)
            {
                if (kv.Key >= t0 && kv.Key <= t1) set.Add(kv.Value);
            }
            return set.Count;
        };

        var tagc = new Dictionary<string, int>();
        DateTime? lastTotm = null;
        DateTime? lastPulse = null;
        // 临界爆发符文（1325140）每次触发命中的不同目标数；每次触发作为同级候选进入 AOE/单体连续两次确认
        var runeProcs = new List<KeyValuePair<DateTime, int>>();
        if (cfg.AoeRune > 0 && dmg != null)
        {
            List<KeyValuePair<DateTime, string>> rv;
            if (dmg.TryGetValue(Ids.CritMassRune, out rv) && rv != null && rv.Count > 0)
            {
                var rvSorted = new List<KeyValuePair<DateTime, string>>(rv);
                rvSorted.Sort(delegate(KeyValuePair<DateTime, string> a1, KeyValuePair<DateTime, string> b1) { return a1.Key.CompareTo(b1.Key); });
                DateTime lastP = DateTime.MinValue;
                foreach (var kv in rvSorted)
                {
                    if (runeProcs.Count > 0 && (kv.Key - lastP).TotalMilliseconds < 500) continue;
                    int n = AoeTargets(dmg, Ids.AoeRuneIds, kv.Key, kv.Key.AddMilliseconds(500));
                    runeProcs.Add(new KeyValuePair<DateTime, int>(kv.Key, n));
                    lastP = kv.Key;
                }
            }
        }
        DateTime? runeApplied = null;
        DateTime? lastStart = null;
        int lastAfter = -1;      // v59g：上一行（法术）的「打完之后」齐射层数，给飞弹行当按下时的层数
    DateTime? lastT = null;      // v41：上一发**占 GCD** 法术的「施法成功」时刻（判断冲击+弹幕是否同瞬）
        string lastGcd = null;
        var dec = new List<Row>();
        int lastPi = -1;
        int pairBlastN = 0;   // v41：被「冲击+弹幕同瞬」规则改判的弹幕条数（自检用）
        string chainExp = null;   // 当前飞弹链链首的期望（chain=1：链内不再重新判定）
        int chainLine = 0;
        // v64：链首本身「不参与判定」（每场前 3 行、或判定时点节能 0 层）时，链内段也不该单独判 —— 否则
        // 链内第二段会拿「含这一段自己打出来的层数」去要求先弹幕，误记 D3（本报告第 11 场 2.564 s）。
        bool chainNoJudge = false;
        int lastPeak = 1;       // v19：最近一次有效窗口内的 0.1 s 峰值命中数（仅展示；本场还没窗口按 1）
        bool aoeMode = false;   // v19：当前是否 AOE 模式（最近一次有效窗口峰值 >1 就置位，==1 才回落单体）
        DateTime? lastModeT = null;  // v19：上一次参与模式判定的施法时刻（超过 12 s 就把模式回落成单体）
        int aoeWant = -1;       // v60：待切换的目标模式（1=AOE 0=单体 -1=无），与 aoeCnt 一起做「连续两次」确认
        int aoeCnt = 0;
        int rowInPull = 0;      // v60：本场第几行（用于「每场前 3 行不参与判定」）

        for (int ci = 0; ci < casts.Count; ci++)
        {
            var c = casts[ci];
            CurPullEnd = pulls[c.Pi].End;   // S3：L72 收尾弹幕要用 fight_remains
            if (c.T < pulls[c.Pi].Start) continue;
            if (c.Pi != lastPi) { lastStart = null; lastT = null; lastAfter = -1; lastPi = c.Pi; aoeMode = false; lastPeak = 1; lastModeT = null; aoeWant = -1; aoeCnt = 0; rowInPull = 0; lastPulse = null; runeApplied = null; foreach (var rp in runeProcs) { if (rp.Key < pulls[c.Pi].Start) runeApplied = rp.Key; else break; } }
            // 判定时点 = 施法开始前 LeadMs（玩家在 GCD 结束前就把下一发按进了队列，
            // 看到的是按下那一刻的状态；simc 则是在 GCD 就绪的瞬间做单点判定）。
            // 预输入不能跨过上一发开始，否则会把上一发自身消耗/生成的光环也提前算进来。
            DateTime tDec = c.Start.AddMilliseconds(-LeadMs);
            if (lastStart.HasValue && tDec <= lastStart.Value) tDec = lastStart.Value.AddMilliseconds(1);
            bool totmReady = !lastTotm.HasValue || (c.Start - lastTotm.Value).TotalSeconds >= cfg.TotmCd;
            bool pulseReady = !lastPulse.HasValue || (c.Start - lastPulse.Value).TotalSeconds >= cfg.PulseCd;
            string prev = lastGcd;
            // v41：奥术弹幕不占 GCD，玩家是在奥冲落地、看到齐射 +2 之后才按的弹幕 ——
            // 若上一发是奥术冲击且这发弹幕就在它完成后 ≤50 ms 内打出，判定时点夹到奥冲完成之后，
            // 并且和 v26 一样按「按下那一刻」单点判（不展开 ±40 ms）。
            bool pairBlast = cfg.PairSalvo > 0 && c.Sp == "barrage" && prev == "blast"
                && lastT.HasValue && (c.Start - lastT.Value).TotalMilliseconds >= 0
                && (c.Start - lastT.Value).TotalMilliseconds <= 50.0;
            if (pairBlast)
            {
                DateTime tPair = lastT.Value.AddMilliseconds(1);
                if (tPair > tDec) tDec = tPair;
            }
            // v24：弹幕之后的棱彩飞弹（Prismatic Bolt）proc 落地有延迟 —— 判定时点看日志往往还是「没有」，
            // 0.2 s 后才出现。三份状态（判定时点 / 抖动下限 / 抖动上限）统一改用 tDec+200 ms 的 proc 观测值：
            // 既补上这层延迟，也把 proc 维度上的 ±40 ms 边界一起消掉。
            bool prismLag = prev == "barrage" && cfg.Opt >= 1;
            var st = JudgeState(auras, tDec, prismLag, cfg.ProcLag);
            var stA = JudgeState(auras, tDec.AddMilliseconds(pairBlast ? 0 : -ToleranceMs), prismLag, cfg.ProcLag);   // 抖动下限
            // v25：抖动上限默认仍到「施法开始」（tDec+40ms）；`--tolup 0` 时收回到判定时点本身 ——
            // 本日志里 188/203 条边界都是「按下之后、GCD 转完之前」才落地的光环（棱彩 proc 落在施法前 4~7 ms、
            // 齐射加层落在 1~2 ms），这类事件玩家根本来不及反应，算进边界只会虚增。
            // v26：实际打的是**奥术弹幕**时，一律按「玩家的决策」（按下那一刻）判，不再把上端伸到施法开始。
            int tolUpMs = (cfg.TolUp > 0 && c.Sp != "barrage") ? ToleranceMs : 0;
            var stB = JudgeState(auras, tDec.AddMilliseconds(pairBlast ? 0 : tolUpMs), prismLag, cfg.ProcLag);    // 抖动上限
            st.PulseReady = stA.PulseReady = stB.PulseReady = pulseReady;
            // v62：三份状态都要挡掉「这一发自己给的 proc」（否则弹幕会被自己触发的棱彩 proc 判成该打棱彩）
            // v62b：只对「弹幕/飞弹」这一侧生效；奥冲一侧一旦被改到（同瞬时 proc 落在两发之间），
            // 这发奥冲仍按 v61 的老口径记账（见末尾「同瞬奥冲+弹幕合并成一次决策」，靠 MaskedProc 挡住合并）。
            bool ownProc = MaskOwnProc(st, auras, c.Start);
            ownProc |= MaskOwnProc(stA, auras, c.Start);
            ownProc |= MaskOwnProc(stB, auras, c.Start);
            c.MaskedProc = ownProc;
            // v59b：配对行判定要用「奥冲收尾层数」，但界面左值应保留按下时真实层数，写成「15→17」。
            int dispSalvoKeep = -1;
            // v53：上一发奥术冲击的 +2 层齐射落在「判定时点（施法前 40 ms）→ 施法起点」这段预输入窗口里，
            // 这 40 ms 玩家来不及反应，而 GCD 真正开始时这 2 层已经在身上（simc 也是按 GCD 起点判）。
            // 窗口里落过加层时，三份状态统一改用「施法起点」的层数，判定与状态列都不再少读一层。
            if (cfg.SalvoCatch > 0 && prev != "prismatic" && (c.Sp == "blast" || prev == "pulse"))
            {
                int catchVal = SalvoDoseIn(auras, c.Start.AddMilliseconds(-LeadMs), c.Start);
                if (catchVal >= 0)
                {
                    int atStart = StateAt(auras, c.Start).Salvo;
                    st.Salvo = stA.Salvo = stB.Salvo = Math.Max(catchVal, atStart);
                }
            }
            // 棱彩飞弹后的下一次齐射判定关闭延迟：棱彩的 +4 层齐射按立即生效算，不等日志里的延迟落地；
            // 判定时点若已经看到那条齐射加层就不再重复叠加。
            if (prev == "prismatic" && lastT.HasValue)
            {
                var tPrism = lastT.Value;
                if (SalvoDoseIn(auras, tPrism, tDec) < 0)
                    st.Salvo = Math.Min(SalvoCapCur, st.Salvo + 4);
                if (SalvoDoseIn(auras, tPrism, tDec.AddMilliseconds(pairBlast ? 0 : -ToleranceMs)) < 0)
                    stA.Salvo = Math.Min(SalvoCapCur, stA.Salvo + 4);
                if (SalvoDoseIn(auras, tPrism, tDec.AddMilliseconds(pairBlast ? 0 : tolUpMs)) < 0)
                    stB.Salvo = Math.Min(SalvoCapCur, stB.Salvo + 4);
            }
            // v59d：奥术冲击「起始齐射层数」——v53 回写之后、配对覆盖之前的值（就是按下去那一刻看到的层数）。
            int salvoStart = c.Sp == "blast" ? st.Salvo : -1;
            // v59：取消 v31 的「冲击+弹幕同瞬算一次决策」——那发奥冲该按自己的期望判。
            // 判定口径借 v55：这一发奥冲紧跟着就有弹幕（≤50 ms）时，用「奥冲打完之后」的齐射层数
            // （SalvoAfterBlast）去判它该不该先弹幕，而不是按下前 40 ms 的旧值（13/15 这种）。
            bool pairNext = c.Sp == "blast" && ci + 1 < casts.Count
                && casts[ci + 1].Sp == "barrage" && casts[ci + 1].Pi == c.Pi
                && (casts[ci + 1].T - c.T).TotalMilliseconds >= 0
                && (casts[ci + 1].T - c.T).TotalMilliseconds <= 50;
            if (pairNext && (cfg.SelfProcPass == 9 || cfg.SelfProcPass == 10) && cfg.SalvoCatch > 0)
            {
                int afterBlastSelf = SalvoAfterBlast(auras, c.T);
                if (afterBlastSelf > st.Salvo)
                {
                    dispSalvoKeep = st.Salvo;   // 界面左值保留「按下时」的真实层数（判定才用收尾层数）
                    st.Salvo = stA.Salvo = stB.Salvo = afterBlastSelf;
                }
            }
            // v55：冲击+弹幕同瞬（≤50 ms）时，奥冲自己那 +2 层在「施法成功之后 1 ms」才落地，
            // 而 pairBlast 把判定点夹在 lastT+1 ms，正好被 StateAt 的 `<` 判排除，弹幕只读到 23（应为 25）。
            // 取那一发奥冲「打完之后」的层数覆盖三份状态（与 v54 的 SalvoAfterBlast 同源）。
            if (pairBlast && cfg.SalvoCatch > 0)
            {
                int afterBlast = SalvoAfterBlast(auras, lastT.Value);
                if (afterBlast > st.Salvo)
                {
                    st.Salvo = stA.Salvo = stB.Salvo = afterBlast;
                }
            }
            // v106：奥术充能也改按「施法起点」这一时刻读（与 v53 的齐射同源）。
            // 判定时点是「施法前 40 ms」，而上一发落地给的层数经常正好落在这 40 ms 的预输入窗口里：
            // 例 WCL 报告 L3DR6hAGPVd4fa8g 第 2 场 39.016 奥冲（充能 2→3）、39.017 奥术宝珠（只晚 1 ms），
            // 宝珠按下时充能确实是 3 层，按 38.977 读就只剩 2 层，宝珠会被当成合法。
            // 上一发的 ENERGIZE 与它的施法成功同毫秒，`ChargeAt` 用严格 `<` 比较，所以本发自己给自己的层数不会被算进来。
            int chgAtStart = ChargeAt(c.Start);
            if (chgAtStart >= 0) { st.Charge = stA.Charge = stB.Charge = chgAtStart; }
            bool consumed = prev == "prismatic";            // v14：棱彩飞弹（Prismatic Bolt）给的节能落地有延迟 —— 本日志 300 次棱彩里 281 次在 1.2 s 内才看到
            // 节能加层，而「棱彩 → 弹幕」这种连打，弹幕的判定时点（施法前 40 ms）往往还没等到那一层，
            // 于是齐射已够阈值却因"没节能"把期望判成兜底冲击，实际打弹幕就被记 D6。
            // v16：棱彩飞弹同时也给 4 层奥术齐射（落地同样有延迟），所以判定时把 4 层固定补进齐射——
            // 这一发弹幕看到的层数按「当前层数 + 4」算（三份状态都补，抖动两端一致）。
            bool prismFeed = cfg.PrismFeed > 0 && c.Sp == "barrage" && prev == "prismatic";
            int oSalvo = st.Salvo, oSalvoA = stA.Salvo, oSalvoB = stB.Salvo;
            int oClear = st.Clear, oClearA = stA.Clear, oClearB = stB.Clear;
            int oClearNow = st.ClearNow, oClearNowA = stA.ClearNow, oClearNowB = stB.ClearNow;
            if (prismFeed)
            {
                st.Salvo += 4; stA.Salvo += 4; stB.Salvo += 4;
                st.Clear = Math.Max(1, st.Clear); st.ClearNow = Math.Max(1, st.ClearNow);
                stA.Clear = Math.Max(1, stA.Clear); stA.ClearNow = Math.Max(1, stA.ClearNow);
                stB.Clear = Math.Max(1, stB.Clear); stB.ClearNow = Math.Max(1, stB.ClearNow);
            }
            // v24：当前齐射层数与弹幕阈值相差 <2 时，判定端若本来就不一致（边界），改用补偿口径把结论定死。
            // 奥术冲击本身给 2 层齐射、上一发的层数又常在判定时点之后才落地，差这一层时两端常夹在 11/12 两侧。
            int dispSalvo = st.Salvo;
            bool salvoNear = cfg.SalvoNear > 0 && cfg.BarrageMin - st.Salvo < cfg.SalvoNear;
            // v18：不再用「上一次飞弹命中几个目标」当数字判据，改成二值的「AOE 模式」，
            // 后续 GCD 的 active_enemies 条件按"成立/不成立"处理。
            // v21：判定来源固定为 奥术飞弹 / 奥术弹幕 / 奥术宝珠 / 奥术涌动 四种（棱彩飞弹不再参与），
            // 窗口固定为「施法完成后 2 s」，直接数窗口内打到的不同目标 GUID：≥2 → AOE，==1 → 单体，
            // ==0 → 视为看不到、不改模式。被护盾完全吸收的命中（SPELL_ABSORBED）也算打到。
            // 距上一次有效判定超过 12 s 也回落成单体（长时间没有这四种施法，多半换目标/清场）。
            int hits = lastPeak;
            CurTargets = hits;
            // 临界爆发符文（1325140）加入 AOE 判断：每次触发命中 ≥AoeThreshold → AOE，1~阈值-1 → 单体。
            // 与飞弹/弹幕/宝珠/涌动/脉冲/棱彩同级：只作为一次候选，走同样的连续两次确认，不接管模式、不屏蔽其他技能判断。
            if (cfg.AoeRune > 0)
            {
                for (int ri = 0; ri < runeProcs.Count; ri++)
                {
                    var rp = runeProcs[ri];
                    if (rp.Key > c.Start) break;
                    if (runeApplied.HasValue && rp.Key <= runeApplied.Value) continue;
                    runeApplied = rp.Key;
                    int rpN = rp.Value;
                    hits = rpN;
                    lastModeT = c.Start;
                    int wantR = rpN >= cfg.AoeThreshold ? 1 : (rpN >= 1 ? 0 : -1);
                    if (wantR >= 0)
                    {
                        int cur = aoeMode ? 1 : 0;
                        if (wantR == cur) { aoeWant = -1; aoeCnt = 0; }
                        else
                        {
                            if (wantR == aoeWant) aoeCnt++; else { aoeWant = wantR; aoeCnt = 1; }
                            if (aoeCnt >= 2) { aoeMode = (wantR == 1); aoeWant = -1; aoeCnt = 0; }
                        }
                    }
                    if (rpN >= cfg.AoeThreshold) lastPeak = rpN;
                    else if (rpN >= 1) lastPeak = 1;
                }
            }
            if (cfg.AoeMeteor > 0)
            {
                int mtg = AoeTargets(dmg, Ids.AoeMeteorIds, c.Start.AddSeconds(-2.0), c.Start);
                hits = mtg;
                if (mtg >= cfg.AoeThreshold) lastPeak = mtg;
                else if (mtg >= 1) lastPeak = 1;
                int wantM = mtg >= cfg.AoeThreshold ? 1 : (mtg >= 1 ? 0 : -1);
                if (wantM >= 0)
                {
                    lastModeT = c.Start;
                    int cur = aoeMode ? 1 : 0;
                    if (wantM == cur) { aoeWant = -1; aoeCnt = 0; }
                    else
                    {
                        if (wantM == aoeWant) aoeCnt++; else { aoeWant = wantM; aoeCnt = 1; }
                        if (aoeCnt >= 2) { aoeMode = (wantM == 1); aoeWant = -1; aoeCnt = 0; }
                    }
                }
            }
            else if (c.Sp == "orb" || c.Sp == "barrage" || c.Sp == "surge" || c.Sp == "pulse" || c.Sp == "prismatic")
            {
                // 飞弹的链内段（chain=1）不重复判定，沿用链首的结论；其余三种每发都判。
                // 窗口从「施法完成」起算（读条技如奥术涌动，Start 比完成早一个读条，用 Start 会漏掉伤害）
                DateTime wEnd = c.T.AddSeconds(2.0);
                if (wEnd > pulls[c.Pi].End) wEnd = pulls[c.Pi].End;
                int[] ids = c.Sp == "orb" ? Ids.AoeOrbIds
                           : c.Sp == "barrage" ? Ids.AoeBarrageIds
                           : c.Sp == "pulse" ? Ids.AoePulseIds
                           : c.Sp == "prismatic" ? Ids.AoePrismaticIds : Ids.AoeSurgeIds;
                int tg = AoeTargets(dmg, ids, c.T, wEnd);
                hits = tg;
                if (tg > 0) lastModeT = c.Start;   // 只有窗口里真的看到命中，才算"有一次有效判定"
                // v60：模式不再「一发定生死」——同一目标模式连续两次才真正切换。
                // 例：AOE → 单体 → 单体，第一发单体只是候选，第二发单体才切回单体；
                // 中间只要出现相反结论（或回到当前模式），候选立即作废。
                // S3：AOE 阈值按 variable.aoe_count（=5）——窗口内不同目标 ≥AoeCount 才算 AOE，1~AoeCount-1 算单体
                int want = tg >= cfg.AoeThreshold ? 1 : (tg >= 1 ? 0 : -1);
                if (want >= 0)
                {
                    int cur = aoeMode ? 1 : 0;
                    if (want == cur) { aoeWant = -1; aoeCnt = 0; }
                    else
                    {
                        if (want == aoeWant) aoeCnt++; else { aoeWant = want; aoeCnt = 1; }
                        if (aoeCnt >= 2) { aoeMode = (want == 1); aoeWant = -1; aoeCnt = 0; }
                    }
                }
                if (tg >= cfg.AoeThreshold) lastPeak = tg;
                else if (tg >= 1) lastPeak = 1;
                // tg==0：看不到命中，模式保持不变
            }
            else if (c.Sp == "explosion") hits = hitsOf(Ids.Explosion, c.Start.AddMilliseconds(-150), c.Start.AddMilliseconds(600));
            RowHits = hits;   // 这一行自己观察到的目标数（给疾咒 L90 的双目标档兜底）

            string exp = null;
            string expPreFloat = null;   // v96 试算：浮动前（抖动下限 stA）那一端的期望
            int aplLine = 0;
            int tagSalvo = st.Salvo;
            bool chain = false;
            if (c.Sp == "missiles" && prev != "missiles") { chainExp = null; chainLine = 0; chainNoJudge = false; }  // 新的一段引导
            if (Ids.DecSp.Contains(c.Sp) && c.Sp != "orb")
            {
                string e1 = Expected(stA, totmReady, prev, cfg, consumed, aoeMode);
                int l1 = LastLine;
                string e2 = Expected(stB, totmReady, prev, cfg, consumed, aoeMode);
                exp = e1 == e2 ? e1 : "border";
                aplLine = l1;
                // v96 试算：记住浮动前（抖动下限 stA）那一端的期望，末尾按 --bpre 决定是否改用
                if (e1 != e2) expPreFloat = e1;
                // v24：只在「两端本来就不一致」且齐射贴近弹幕阈值时启用补偿口径 ——
                // 目的是把这几条边界定成唯一结论，本来就稳定的行不动。
                if (e1 != e2 && salvoNear && cfg.Opt >= 1)
                {
                    if (c.Sp == "blast")
                    {
                        // v25：奥术冲击不再按「自身 +2 层」补，而是取「判定时点再往前 0.2 s」的齐射层数 ——
                        // 上一发落地的那 2 层齐射（以及棱彩/宝珠给的层数）在日志里往往比真实时刻晚到，
                        // 判定时点看到的层数偏低；往前退 0.2 s 拿到的是「上一发还没落地时」的稳定值。
                        var stC = JudgeState(auras, tDec, prismLag, cfg.ProcLag);
                        MaskOwnProc(stC, auras, c.Start);
                        int salvoLagVal = StateAt(auras, tDec.AddMilliseconds(-cfg.SalvoLag)).Salvo;
                        stC.Salvo = salvoLagVal;
                        exp = Expected(stC, totmReady, prev, cfg, consumed, aoeMode);
                        aplLine = LastLine;
                        c.Why = "齐射 " + dispSalvo + " 层（判定时点）、再往前 " + cfg.SalvoLag + " ms 是 " + salvoLagVal
                            + " 层，距弹幕阈值（" + cfg.BarrageMin + " 层）不足 " + cfg.SalvoNear
                            + " 层、两端判定本来不一致：这一发奥术冲击按 t-" + cfg.SalvoLag + " ms 的 " + salvoLagVal + " 层定成单一结论";
                    }
                    else if (c.Sp == "missiles")
                    {
                        // v26：飞弹也按「玩家的决策」（判定时点）判，不再看施法开始那一刻 ——
                        // 原来按施法时刻判，会出现「显示齐射 11 层、却按 12 层判成 D3（已达阈值却没先弹幕）」，
                        // 层数是按下之后才加上去的，用 12 层去要求玩家先打弹幕并不成立。
                        var stS = JudgeState(auras, tDec, prismLag, cfg.ProcLag);
                        MaskOwnProc(stS, auras, c.Start);
                        exp = Expected(stS, totmReady, prev, cfg, consumed, aoeMode);
                        aplLine = LastLine;
                        tagSalvo = stS.Salvo;
                        c.Why = "齐射 " + dispSalvo + " 层、距弹幕阈值（" + cfg.BarrageMin + " 层）还差 "
                            + (cfg.BarrageMin - dispSalvo) + " 层（<" + cfg.SalvoNear
                            + "），两端判定本来不一致：飞弹按按下那一刻的单点状态判（此刻 " + stS.Salvo
                            + " 层），不比较 ±" + ToleranceMs + " ms 浮动";
                    }
                }
            }
            else if (c.Sp == "orb")
            {
                // 奥术宝珠参与判定。日怒 L126 `if=buff.arcane_charge.stack<3|active_enemies>=8`：采用「无更高优先级动作时宝珠合法」的宽松口径
                // （期望落到兜底 blast 时视为合规）。S3 疾咒 L96/L104 已把充能条件写全：落到兜底 blast 就是条件不满足。
                string e1, e2;
                int l1;
                if (cfg.Spec == "spellslinger")
                {
                    // 疾咒：这一发实际就是宝珠。宝珠充能回放有 30 ms 级误差，若宝珠在 OrbGraceMs 内就能刷好一层，
                    // 允许按「有一层」判 —— 只影响这一行，不改动其它动作的期望。
                    OrbNearOk = true;
                    try
                    {
                        e1 = Expected(stA, totmReady, prev, cfg, consumed, aoeMode);
                        l1 = LastLine;
                        e2 = Expected(stB, totmReady, prev, cfg, consumed, aoeMode);
                    }
                    finally { OrbNearOk = false; }
                }
                else
                {
                    e1 = Expected(stA, totmReady, prev, cfg, consumed, aoeMode);
                    l1 = LastLine;
                    e2 = Expected(stB, totmReady, prev, cfg, consumed, aoeMode);
                }
                int orbLine = cfg.Spec == "spellslinger" ? cfg.SOrb : cfg.LineOrb;
                if (e1 != e2) { exp = "border"; aplLine = orbLine; expPreFloat = e1; }   // v96：记下浮动前那一端
                else if (cfg.Spec == "spellslinger")
                {
                    if (e1 == "blast" && st.Charge < 0) { exp = "orb"; aplLine = orbLine; }   // 日志没有充能资源事件：仍按宽松口径
                    else { exp = e1; aplLine = l1; }
                }
                else if (e1 == "blast" && st.Charge >= 3 && CurTargets < 8)
                {
                    // v107：充能已经 ≥3 层时 APL 第 41 行本就不出宝珠，这里不能再套「落到兜底 blast 就算合规」的
                    // 老宽松口径（那会写成「期望宝珠 + 判 D11」，期望与判定自相矛盾）。
                    // 直接把期望留在兜底 blast，由 D11 标出「球前充能已≥3层」。
                    exp = e1; aplLine = l1;
                }
                else if (e1 == "blast") { exp = "orb"; aplLine = cfg.LineOrb; }
                else { exp = e1; aplLine = l1; }
            }
            else if (c.Sp == "explosion") { exp = null; aplLine = 0; }   // 魔爆术不参与判定（默认 APL 里也没有这一行）
            // 疾咒齐射刚达到阈值（默认 24）后 SalvoGraceMs 内的反应窗口（默认开启）—— 窗口内仍打次优先动作时按次优先判
            if (spSpec && cfg.SalvoGraceMs > 0 && exp == "barrage" && aplLine == cfg.SBarSt && c.Sp != "barrage")
            {
                double ageMs = SalvoThresholdAgeMs(auras, c.Start, cfg.SpBarMin);
                if (ageMs >= 0 && ageMs <= cfg.SalvoGraceMs)
                {
                    string eNoSalvo = Expected(st, totmReady, prev, cfg, consumed, aoeMode, false, true);
                    if (eNoSalvo == c.Sp)
                    {
                        exp = eNoSalvo; aplLine = LastLine;
                        c.Why = "齐射刚到 " + cfg.SpBarMin + " 层仅 " + ageMs.ToString("F0") + " ms（≤" + cfg.SalvoGraceMs + " ms 判断窗口），按未到阈值的次优先动作判";
                    }
                    else exp = "border";
                }
            }
            // 日怒 AOE 齐射刚达到 22 层弹幕阈值后的 0.3 s 判断窗口：窗口内仍打次优先动作时按次优先判，否则记边界
            if (!spSpec && cfg.SalvoGraceMs > 0 && exp == "barrage" && aplLine == cfg.LineBarrageAoe && c.Sp != "barrage")
            {
                double ageMs = SalvoThresholdAgeMs(auras, c.Start, cfg.AoeBarrageMin);
                if (ageMs >= 0 && ageMs <= cfg.SalvoGraceMs)
                {
                    string eNoSalvo = Expected(st, totmReady, prev, cfg, consumed, aoeMode, suppressSalvoAoe: true);
                    if (eNoSalvo == c.Sp)
                    {
                        exp = eNoSalvo; aplLine = LastLine;
                        c.Why = (string.IsNullOrEmpty(c.Why) ? "" : c.Why + "；")
                            + "AOE 齐射刚到 " + cfg.AoeBarrageMin + " 层仅 " + ageMs.ToString("F0") + " ms（≤" + cfg.SalvoGraceMs + " ms 判断窗口），按未到阈值的次优先动作判";
                    }
                    else exp = "border";
                }
            }
            // 奥术脉冲 CD 刚转好后的 0.3 s（与宝珠刷新同宽）判断窗口：玩家还没来得及改打脉冲，
            // 窗口内改按「脉冲不可用」时的次优先动作判；打的不是次优先动作则记边界。
            if (exp == "pulse" && c.Sp != "pulse" && lastPulse.HasValue)
            {
                double pAge = (c.Start - lastPulse.Value.AddSeconds(cfg.PulseCd)).TotalMilliseconds;
                if (pAge >= 0 && pAge <= Engine.OrbGraceMs)
                {
                    string eNoPulse = Expected(st, totmReady, prev, cfg, consumed, aoeMode, false, false, true);
                    if (eNoPulse == c.Sp)
                    {
                        exp = eNoPulse; aplLine = LastLine;
                        c.Why = (string.IsNullOrEmpty(c.Why) ? "" : c.Why + "；")
                            + "奥术脉冲 CD 刚转好 " + pAge.ToString("F0") + " ms（≤" + Engine.OrbGraceMs + " ms 判断窗口），按脉冲不可用时的次优先动作判";
                    }
                    else exp = "border";
                }
            }
            // S3：宝珠刷新后的 0.3 s（OrbGraceMs）判断窗口 —— 裂片减 CD 会把宝珠随时顶回可用，
            // 玩家在刷新刚发生的窗口内没来得及改打宝珠（还在按飞弹/弹幕/奥冲）不算偏离：
            // 改按「宝珠当作不可用」时的次优先动作判；若打的也不是那个次优先动作，就记边界。
            if (exp == "orb" && c.Sp != "orb" && OrbJustRefreshed(tDec))
            {
                string eNoOrb = Expected(st, totmReady, prev, cfg, consumed, aoeMode, true);
                if (eNoOrb == c.Sp) { exp = eNoOrb; aplLine = LastLine; }
                else exp = "border";
            }

            // 飞弹 chain=1：连续两段引导是同一个动作的延续，simc 只在链首做一次判定；
            // 而且齐射层数是引导每跳加的，链内第二段看到的层数已经含了这一段自己打出来的层数。
            if (cfg.Chain && c.Sp == "missiles" && prev == "missiles" && (chainExp != null || chainNoJudge))
            {
                string freshExp = exp; int freshLine = aplLine;   // S3：齐射未满时沿用链首结论；满了就用这一行刚算出的 exp
                chain = true;
                exp = chainExp;          // v64：链首未判定（null）时，链内沿用「不判定」
                aplLine = chainLine;
                // v59c：链内段虽然继承链首结论，但如果这一发自己判定时齐射已经满 25，它就是在白引导——
                // APL 在 salvo.react=25 时应先打弹幕（L40），这一发记 D2「齐射已满25仍读飞弹(溢出)」，
                // 不再靠链首的旧结论蒙混过去。
                if (st.Salvo >= (cfg.Spec == "spellslinger" ? cfg.SpMissileMax : cfg.SalvoCap))
                {
                    chain = false;   // S3：不继承链首结论，恢复这一行按当前状态自己算出的 exp
                    exp = freshExp; aplLine = freshLine;
                    tagSalvo = st.Salvo;
                    c.Why = "飞弹链内第二段：这一发自己判定时齐射已到 " + st.Salvo
                        + " 层（链首是按旧层数判的飞弹），按当刻状态重判这一发";
                }
            }

            // v10：原 D1（无节能仍读飞弹）整体取消 —— 判定时点看到的节能层数为 0 的飞弹行
            // 不再比较、不进分母，避免把「0.2 s 内刚落地的 proc」继续算成失误。
            // v28：棱彩飞弹（Prismatic Bolt）给的那层节能落地本来就晚，很多落在飞弹这条 200 ms 滞后窗里：
            // 滞后值读到 0、实时值却是 1，于是整行被上面这条 D1 规则判成「不参与判定」（本日志 14 行）。
            // 这一支按「节能已获得」判（棱彩→弹幕从 v14 起就是这么处理的，等比照到棱彩→飞弹）。
            if (cfg.Legacy > 0 && !chain && c.Sp == "missiles" && st.Clear == 0 && prev == "prismatic" && st.ClearNow > 0)
            {
                st.Clear = 1; st.ClearNow = 1; stA.Clear = 1; stB.Clear = 1;
                exp = Expected(st, totmReady, prev, cfg, consumed, aoeMode);
                aplLine = LastLine;
                c.Why = "棱彩飞弹给的那层节能落在飞弹的 " + ClearLagMs + " ms 滞后窗里（滞后值 0、实时值 1），按「节能已获得」判定";
            }
            if (cfg.Legacy > 0 && !chain && c.Sp == "missiles" && st.Clear == 0 && prev == "surge" && st.ClearNow > 0)
            {
                st.Clear = 1; st.ClearNow = 1; stA.Clear = 1; stB.Clear = 1;
                exp = Expected(st, totmReady, prev, cfg, consumed, aoeMode);
                aplLine = LastLine;
                c.Why = "涌动落地那一刻就确定会给一层节能施法（不是随机 proc，不用等 200 ms 观测），玩家在涌动读完的同一刻按下飞弹，滞后值读到 0、实时值已是 1，按「节能已获得」判定";
            }
            if (!chain && c.Sp == "missiles" && st.Clear == 0) { exp = null; aplLine = 0; }
            // v12：连续两发奥术冲击，这一层节能是「上一发奥冲开局之后」才落地的（往往是上一发命中结算给的），
            // 玩家按下这一发时可能还没在界面上看到它 —— 这种期望按"判断不了"记边界，不再算 D7。
            if (cfg.Legacy > 0 && c.Sp == "blast" && exp == "missiles" && prev == "blast" && lastStart.HasValue)
            {
                DateTime cp = ClearProcAt(auras, tDec);
                if (cp != DateTime.MinValue && cp > lastStart.Value)
                {
                    exp = "border";
                    aplLine = cfg.LineMissiles;
                    c.Why = "这一层节能是上一发奥术冲击之后 " + (cp - lastStart.Value).TotalSeconds.ToString("F2")
                        + " s 才落地的（判定时点在它之后 " + (tDec - cp).TotalSeconds.ToString("F2")
                        + " s），按下时未必看得到，按边界处理";
                }
            }
            // v31 试算（--procpass 1|2）：AOE 模式下、判定时点节能 0 的奥术冲击，如果这一发自己在命中结算
            // （施法成功 -50 ms ~ +200 ms）里产出了节能施法 —— 说明玩家是「先打一发奥冲把节能打出来」，
            // 这行「期望弹幕」的依据本来就不是节能，而是「宝珠/脉冲充能可用」这条日志看不到的代理，
            // 1 = 降级为边界（不参与判定），2 = 直接记一致（仅对比用）。
            bool selfForgive = cfg.SelfProcPass == 1 || cfg.SelfProcPass == 2 || cfg.SelfProcPass == 5
                || cfg.SelfProcPass == 6 || cfg.SelfProcPass == 7 || cfg.SelfProcPass == 8;
            // v59 收窄版（--procpass 10）：只对「后面 50 ms 内紧接弹幕」的这几种配对取消豁免，其余照 v58。
            if (cfg.SelfProcPass == 10 && pairNext && st.Salvo < 25) selfForgive = false;
            if (selfForgive
                && !chain && c.Sp == "blast" && exp == "barrage"
                && st.Clear == 0 && st.ClearNow == 0
                && ClearProcBetween(auras, c.T.AddMilliseconds(-50), c.T.AddMilliseconds(200)))
            {
                aplLine = cfg.LineBlast;
                if (cfg.SelfProcPass == 1 || cfg.SelfProcPass == 5 || cfg.SelfProcPass == 8)
                {
                    exp = "border";
                    c.Why = "这一发奥术冲击自己产出了节能施法（判定时点还是 0 层）；此处「该打弹幕」的依据是 AOE 模式这条代理"
                        + "（APL 原文要宝珠/脉冲充能可用，日志里看不到），按边界处理";
                }
                else
                {
                    exp = "blast";
                    c.Why = "这一发奥术冲击自己产出了节能施法（判定时点还是 0 层）；此处「该打弹幕」的依据是 AOE 模式这条代理"
                        + "（APL 原文要「宝珠/脉冲充能可用」，日志里看不到充能），这一发本身不吃亏，按一致处理";
                }
            }
            // v59d：上一发是奥术飞弹、这一发奥冲起始齐射 <14 层时，不再记 D7。
            // 飞弹（L36）是低层数引导，打完齐射往往只有 9~13 层；此时「该先打弹幕」靠的是 L40 里
            // 「宝珠/脉冲充能可用」（日志看不到）这条代理，起始层数不到 14 就要求玩家先弹幕并不成立。
            if (cfg.Legacy > 0 && !chain && c.Sp == "blast" && prev == "missiles" && exp == "barrage"
                && salvoStart >= 0 && salvoStart < 14)
            {
                aplLine = cfg.LineBlast;
                exp = "blast";
                c.Why = "上一发是奥术飞弹；这一发奥术冲击起始齐射只有 " + salvoStart
                    + " 层（<14），此处「该先打弹幕」依据的是 AOE 模式代理（APL 要宝珠/脉冲充能可用），按一致处理";
            }
            // v27：删掉 v16 的「奥术涌动刚落地 <2 s、期望是弹幕 → 这一发不参与判定」豁免。
            // 涌动给齐射层数确实有延迟，但那条豁免等于替玩家把一整发从分母里拿走，会让一致率虚高；
            // 现在一律按判定时点的状态判，看不清的部分交给边界（±40 ms 两端不一致）去表达。
            // v60：每场战斗的前 3 行固定不参与判定（起手开怪那段，玩家在跑位/上 buff，拿 APL 去要求没意义）
            rowInPull++;
            if (rowInPull <= 3)
            {
                exp = null; aplLine = 0; c.Why = null; c.AplLine = 0;
            }
            // v96 试算：--bpre 1 时，浮动窗口引起的边界（e1≠e2）改按「浮动前」的期望判，不再记边界
            if (!chain && exp == "border" && cfg.BorderPre > 0 && expPreFloat != null)
            {
                exp = expPreFloat;
                c.Why = (string.IsNullOrEmpty(c.Why) ? "" : c.Why + "；")
                    + "边界行：按浮动前（判定时点 -" + ToleranceMs + " ms）的期望判定";
                expPreFloat = null;
            }
            if (!chain && exp == "border") res.Border++;
            if (prismFeed)
                c.Why = (string.IsNullOrEmpty(c.Why) ? "" : c.Why + "；")
                    + "上一发是棱彩飞弹（Prismatic Bolt）：它给的 4 层奥术齐射与节能施法落地都有延迟——判定时点（施法前 "
                    + LeadMs + " ms）日志里只有 " + oSalvo + " 层齐射，判定按 " + (oSalvo + 4) + " 层（含棱彩那 4 层）且「节能已获得」，"
                    + (exp == "barrage" ? "期望=奥术弹幕（与实际一致）" : "期望=" + (exp ?? "不参与判定"));

            // 棱彩是奥术之魂结束前的最后一个技能：判定时点魂还在（所以期望判成魂内弹幕），
// 但该次棱彩施法开始后、下一发施法开始前魂就结束了（中间没有别的技能）——这一发棱彩按一致处理。
            if (!chain && c.Sp == "prismatic" && st.Soul && exp != null && exp != c.Sp && exp != "border")
            {
                DateTime? soulEnd = null;
                foreach (var se in L(auras, Ids.Soul))
                {
                    if (se.T > c.Start && se.Ev == "SPELL_AURA_REMOVED") { soulEnd = se.T; break; }
                }
                DateTime? nextCastStart = null;
                if (ci + 1 < casts.Count && casts[ci + 1].Pi == c.Pi) nextCastStart = casts[ci + 1].Start;
                if (soulEnd.HasValue && (!nextCastStart.HasValue || nextCastStart.Value >= soulEnd.Value))
                {
                    c.Why = (string.IsNullOrEmpty(c.Why) ? "" : c.Why + "；")
                        + "棱彩飞弹是奥术之魂结束前的最后一个技能（魂在本次施法期间结束，期间没有其他施法），按一致处理";
                    exp = c.Sp;
                    aplLine = 0;
                }
            }
            // 奥术涌动后的棱彩飞弹期望：保留 prev == "surge" 的棱彩分支；若实际没打棱彩，
// 不判 D8，而是跳过棱彩行按其余条件重新判期望（如回落兜底飞弹/弹幕等）。
            if (!chain && prev == "surge" && exp == "prismatic" && c.Sp != "prismatic")
            {
                exp = Expected(st, totmReady, prev, cfg, consumed, aoeMode, false, false, false, false, true);
                aplLine = LastLine;
                c.Why = (string.IsNullOrEmpty(c.Why) ? "" : c.Why + "；")
                    + "上一发是奥术涌动：跳过棱彩飞弹条件，按其余条件判期望=" + (exp ?? "不参与判定");
            }
            // 奥术飞弹后的奥术冲击：D13（该打宝珠仍读奥冲）不判定；跳过宝珠行，按其余条件重新判期望
            // （其余条件落到兜底奥冲则一致，仍指向更高优先级动作时按对应偏差判）。
            if (!chain && prev == "missiles" && c.Sp == "blast" && exp == "orb")
            {
                exp = Expected(st, totmReady, prev, cfg, consumed, aoeMode, true);
                aplLine = LastLine;
                c.Why = (string.IsNullOrEmpty(c.Why) ? "" : c.Why + "；")
                    + "上一发是奥术飞弹：跳过奥术宝珠条件，按其余条件判期望=" + (exp ?? "不参与判定");
            }
            string tag = "";
            if (!chain && exp != null && exp != "aoe" && exp != "border" && c.Sp != exp)
            {
                // D1（无节能读飞弹）在 v10 取消：这类行不再记偏差，按实际的期望判一致/其他码
                if (c.Sp == "missiles" && tagSalvo >= SalvoCapCur) tag = "D2 齐射已满" + SalvoCapCur + "仍读飞弹(溢出)";
                else if (c.Sp == "missiles" && tagSalvo >= (cfg.Spec == "spellslinger" ? cfg.SpMissileMax : cfg.MissileMax)) tag = "D3 齐射已达阈值仍未先弹幕";
                else if (c.Sp == "missiles" && st.Soul) tag = "D4 奥术之魂期间读飞弹";
                else if (c.Sp == "missiles")
                    tag = exp == "prismatic" ? "D8 有节能先打棱彩飞弹" : "D14 有更高优先级动作仍打奥术飞弹";
                else if (c.Sp == "prismatic" && st.Soul) tag = "D5 奥术之魂期间打棱彩飞弹";
                else if (c.Sp == "prismatic" && exp == "pulse") tag = "D16 有更高优先级仍读棱彩飞弹";
                else if (c.Sp == "barrage") tag = (exp == "orb" || exp == "missiles") ? "D15 有更高优先级动作仍打奥术弹幕" : "D6 弹幕条件未满足仍打弹幕";
                else if (c.Sp == "blast") tag = aplLine == cfg.LineBarrageOm ? "D12 有过载飞弹未接弹幕仍读奥术冲击"
                    : (exp == "orb" ? (cfg.Spec == "spellslinger" ? "D13 该打奥术宝珠仍读奥术冲击" : "D13 充能<3或目标≥8应打奥术宝珠仍读奥术冲击") : "D7 有更高优先级仍读奥术冲击");
                else if (c.Sp == "orb")
                {
                    if (cfg.Spec == "spellslinger")
                        tag = exp == "blast" ? "D11 宝珠条件未满足仍打奥术宝珠（充能已满4层且分数<1.5）"
                            : ((st.Proc && !st.Soul && !consumed) ? "D9 棱彩飞弹可用却先打奥术宝珠" : "D10 有更高优先级动作仍打奥术宝珠");
                    else
                        tag = st.Charge >= 3 ? "D11 宝珠前充能已≥3层"
                            : ((st.Proc && !st.Soul && !consumed) ? "D9 棱彩飞弹可用却先打奥术宝珠"
                                                                  : "D10 有更高优先级动作仍打奥术宝珠");
                }
                else if (c.Sp == "pulse") tag = "D7 有更高优先级仍读奥术脉冲";
                else tag = "D8 有节能先打棱彩飞弹";
                if (tag != "")
                {
                    int n;
                    tagc.TryGetValue(tag, out n);
                    tagc[tag] = n + 1;
                }
            }
            // v95：充能只在奥术宝珠这一行判定 —— 默认 APL 是 `arcane_orb,if=buff.arcane_charge.stack<3`，
            // 所以宝珠施放前充能已经 ≥3 层就是违纪；其余法术不拿充能做判定（弹幕 v94 的 D11 已撤销）。
            if (tag == "" && exp != null && exp != "border" && c.Sp != exp && c.Sp == "orb" && st.Charge >= 3)
            {
                tag = "D11 宝珠前充能已≥3层";
                int n;
                tagc.TryGetValue(tag, out n);
                tagc[tag] = n + 1;
            }
            if (Probe)
            {
                var pb = new StringBuilder();
                foreach (int w in new int[] { 0, 20, 40, 60, 80, 100, 120, 140, 160, 200, 250, 300 })
                    pb.Append(Expected(StateAt(auras, c.Start.AddMilliseconds(-w)), totmReady, prev, cfg, consumed, aoeMode))
                      .Append('|');
                pb.Append('\t');
                // 窗内（-300ms..0）六个关键光环的变化，按时间倒序
                DateTime lo = c.Start.AddMilliseconds(-300);
                foreach (int aid in new int[] { Ids.Salvo, Ids.Clear, Ids.Soul, Ids.SurgeBuff, Ids.Proc })
                {
                    var l = L(auras, aid);
                    for (int i = l.Count - 1; i >= 0; i--)
                    {
                        if (l[i].T >= c.Start) continue;
                        if (l[i].T < lo) break;
                        if (l[i].T >= c.Start) continue;
                        pb.Append(aid).Append(':').Append(l[i].Ev.Replace("SPELL_AURA_", ""))
                          .Append(':').Append(l[i].Amt.HasValue ? l[i].Amt.Value.ToString() : "-")
                          .Append(':').Append(((l[i].T - c.Start).TotalMilliseconds).ToString("F0"))
                          .Append(',');
                    }
                }
                c.Probe = pb.ToString();
            }

            // v16：展示用真实层数（棱彩补的 4 层齐射与 1 层节能只在判定里用，界面上仍显示日志里看到的真实值）
            // v16：棱彩补的 4 层齐射原本只在判定里用、界面仍显示日志里的真实值；
            // v56 既然棱彩行写成「12→16」，紧跟的弹幕就按判定值 16 显示，链条才对得上（写作「16→0」）。
            if (prismFeed)
            {
                c.Salvo = Math.Min(SalvoCapCur, st.Salvo); c.Clear = oClear; c.ClearNow = oClearNow;
            }
            else
            {
                c.Salvo = dispSalvoKeep >= 0 ? dispSalvoKeep : st.Salvo;
                c.Clear = st.Clear; c.ClearNow = st.ClearNow;
            }
            c.Soul = st.Soul;
            c.SalvoJudge = st.Salvo;
            c.Charge = st.Charge;   // v94：判定时点的充能层数（-1=这份日志没有资源事件）
            // v59g：飞弹的齐射层数单独按「上一发落地后的层数」显示。
            // 飞弹是紧接着上一发 GCD 按下去的，按下那一刻看到的就是上一发结算完的层数；
            // 判定时点（-40 ms）比上一发的加层还早，会读成旧值（第 4 场 201.140 判 2 层，实际按下去时 4 层）。
            // 只看展示，SalvoJudge 与 D2/D3 口径不动。
            if (c.Sp == "missiles" && !chain)
            {
                if (lastAfter >= 0 && lastAfter > c.Salvo) c.Salvo = Math.Min(SalvoCapCur, lastAfter);
            }
            // v30：飞弹这一发在施法成功那一毫秒就扣掉 1 层节能施法（日志同刻记 REMOVED_DOSE / REMOVED），
            // 判定时点比它早 40 ms、看到的是「消耗前」的层数（simc 也是在按下那一刻判有没有节能）。
            // 这里额外取施法后 1 ms 的层数，用来在界面上写成「2→1」，免得读者以为这一发没花掉那层。
            if (c.Sp == "missiles") c.ClearAfter = ClearAfterCast(auras, c.T);
            // v53：奥术冲击这一发自己给的 2 层齐射在「落地那一刻」才写进日志，界面写成「13→15」，
            // 免得读者以为这一发没加层（与上面「节能 2→1」同一套写法）。
            // v54：v53 用 T+1 ms 取「打完后的层数」，但加层可能落在 T+1 ms 正好等于该点（StateAt 用 `<` 判），
            // 有 1.1 s 施法时间的奥冲就会漏掉自己那 +2（第 5 场 88.1~91.5 的 14/16/18/20 就是这么来的）。
            // 改成：以 T 时的层数为底，取 T 之后 120 ms 内第一条加层值（只取第一条——个别发会连着两条 +2 与 +1）。
            if (c.Sp == "blast") c.SalvoAfter = SalvoAfterBlast(auras, c.T);
            // v56：同一套「打完之后的层数」推广到另两个法术——
            // 奥术弹幕（Arcane Barrage）打完会把齐射整条打空，写作「齐射25→0」；
            // v57：奥术之魂（Arcane Soul，451038）期间例外——弹幕不消耗齐射，反而补 5 层（上限 25），写作「齐射4→9」。
            // 棱彩飞弹（Prismatic Bolt）给 4 层齐射（上限 25），写作「齐射13→17」，与下一发弹幕判定时补的 +4 对得上。
            else if (c.Sp == "barrage")
            {
                var tPost = c.T.AddMilliseconds(1);
                var stPost = StateAt(auras, tPost);
                if (stPost.Soul)
                {
                    // 展示左侧也用「按下那一刻」的真实层数：判定时点比成功早几十毫秒，
                    // 期间可能刚落地一层，不修正会出现 9→15 这种 +6。
                    if (stPost.Salvo > c.Salvo) c.Salvo = Math.Min(SalvoCapCur, stPost.Salvo);
                    c.SalvoAfter = SalvoAfterSoulBarrage(auras, c.T);
                }
                else c.SalvoAfter = 0;
                // v94：弹幕清零充能（魂期间不消耗），状态列写成「充能4→0」
                if (c.Charge >= 0) c.ChargeAfter = stPost.Soul ? c.Charge : 0;
            }
            else if (c.Sp == "prismatic")
            {
                c.SalvoAfter = Math.Min(SalvoCapCur, c.Salvo + 4);
                if (c.Charge >= 0) c.ChargeAfter = Math.Min(4, c.Charge + 4);   // 棱彩飞弹直接给 4 层
            }
            // v103：奥术宝珠给 1 层齐射（日志里是一条不带层数的 APPLIED），状态列写成「齐射0→1」
            else if (c.Sp == "orb")
                c.SalvoAfter = Math.Min(SalvoCapCur, c.Salvo + 1);
            // 奥术脉冲：每命中 1 个不同目标 +1 层齐射，最多 +PulseSalvoMax（5），展示成「齐射18→23」
            else if (c.Sp == "pulse")
            {
                int hitCount = Math.Min(cfg.PulseSalvoMax, PulseHitCount(dmg, c.T));
                if (hitCount > 0) c.SalvoAfter = Math.Min(SalvoCapCur, c.Salvo + hitCount);
            }
            // v94：奥术冲击每发 +1 层充能（满 4 层不再涨，状态列写成「充能3→4」）
            else if (c.Sp == "blast" && c.Charge >= 0)
                c.ChargeAfter = Math.Min(4, c.Charge + 1);
            c.Proc = st.Proc; c.ProcAge = st.ProcAge; c.SurgeAge = st.SurgeAge;
            if (st.SurgeEnd.HasValue) c.SurgeRem = (st.SurgeEnd.Value - st.T).TotalSeconds;
            c.Om = st.Om; c.OmAge = st.OmAge;
            c.OmNow = st.OmNow; c.OmNowAge = st.OmNowAge;
            c.TotmReady = totmReady; c.Prev = prev;
            c.Exp = exp; c.Tag = tag; c.Hits = hits; c.Aoe = aoeMode; c.Chain = chain; c.AplLine = aplLine;
            // S3-12.30：疾咒 L88 单体弹幕要 buff.arcane_charge.stack>1，单体弹幕这一行状态列把奥术充能显示出来
            c.ShowCharge = cfg.Spec == "spellslinger" && c.Sp == "barrage" && !aoeMode;
            if (pairBlast)
            {
                pairBlastN++;
                if (string.IsNullOrEmpty(c.Why))
                    c.Why = "上一发奥术冲击 " + (c.Start - lastT.Value).TotalMilliseconds.ToString("F0")
                        + " ms 前才完成（那 2 层齐射这时已到位）：判定时点夹到奥冲完成之后，"
                        + "这一发弹幕按「按下那一刻」单点判（齐射 " + st.Salvo + " 层）";
            }
            c.Grade = Grade(c);
            res.Rows.Add(c);
            if (c.Sp == "missiles" && !chain)
            {
                // v64：链首的期望若为空（该行不参与判定），记下来让链内段一起不判，而不是清成「没有链首」
                chainExp = exp; chainLine = aplLine; chainNoJudge = exp == null;
            }
            lastAfter = c.SalvoAfter;
            lastStart = c.Start;
            if (c.Sp == "totm") lastTotm = c.Start;
            if (c.Sp == "pulse") lastPulse = c.Start;
            if (Ids.GcdSp.Contains(c.Sp)) { lastGcd = c.Sp; lastT = c.T; }
        }

        // v71：弹幕的下一发技能是大法师之触时，这发弹幕不参与判定（玩家是在给触做铺垫，不是漏了 APL 的优先级）
        int totmSkip = 0;
        for (int i = 0; i + 1 < res.Rows.Count; i++)
        {
            Row a = res.Rows[i], b = res.Rows[i + 1];
            if (a.Pi != b.Pi || a.Sp != "barrage" || b.Sp != "totm") continue;
            if (a.Exp == null) continue;                      // 本来就不判定的行不动
            if (a.Exp == "border") res.Border--;
            a.Exp = null; a.Tag = ""; a.Grade = "na";
            a.Why = (string.IsNullOrEmpty(a.Why) ? "" : a.Why + "；") + "下一发是大法师之触：这一发弹幕不参与判定";
            totmSkip++;
        }
        Console.WriteLine("totmskip=" + totmSkip);

        // 棱彩飞弹后的下一次齐射判定不做延迟处理：紧接棱彩的那发奥冲按判定时点的实时齐射层数参与判定
        int prismBlastSkip = 0;
        Console.WriteLine("prismblastskip=" + prismBlastSkip);

        res.Dec = res.Rows.Count(delegate(Row r) { return Ids.DecSp.Contains(r.Exp ?? ""); });
        res.Ok = res.Rows.Count(delegate(Row r) { return Ids.DecSp.Contains(r.Exp ?? "") && r.Exp == r.Sp; });
        Console.WriteLine("pairblast=" + pairBlastN);
        // v31 试算（--procpass 3|4|5|6）：奥术冲击与奥术弹幕在 50 ms 内成对打出时，后面那发弹幕
        // 自己在判定里是「一致」的 —— 说明玩家就是在同一瞬间把弹幕补上了（日志里弹幕只比奥冲晚 1~7 ms，
        // 弹幕不占 GCD，两者等于同一次按下）。这时不再把前面那发奥冲单独记成「该先打弹幕」的偏差。
        if ((cfg.SelfProcPass == 3 || cfg.SelfProcPass == 4 || cfg.SelfProcPass == 5
            || cfg.SelfProcPass == 6 || cfg.SelfProcPass == 7 || cfg.SelfProcPass == 8
            || cfg.SelfProcPass == 10)
            && res.Rows.Count > 1)
        {
            for (int i = 0; i + 1 < res.Rows.Count; i++)
            {
                Row a = res.Rows[i], b = res.Rows[i + 1];
                if (a.Pi != b.Pi || a.Sp != "blast" || b.Sp != "barrage") continue;
                if (string.IsNullOrEmpty(a.Tag) || !a.Tag.StartsWith("D7")) continue;
                if (!string.IsNullOrEmpty(b.Tag)) continue;
                // v62b：弹幕这条「一致」是屏蔽了它自己触发的棱彩 proc 才算出来的，属于弹幕侧的口径修正，
                // 不应该顺带把这发奥冲的 D7 也核销掉（奥冲仍按 v61 的老记账）。
                if (b.MaskedProc) continue;
                if ((b.T - a.T).TotalMilliseconds > 50) continue;
                // v59 收窄版：齐射已满 25 的那批（「25→0」前那一下）仍算一次决策，只有 <25 才拆开。
                int judged = a.SalvoJudge >= 0 ? a.SalvoJudge : a.Salvo;
                // v73：齐射 <25 但「按下瞬间节能已有层」的这批再放宽——这发奥冲按下去时玩家已经看得到节能，
                // 且弹幕紧随（≤50 ms）自己判一致，仍按一次决策处理；10.330 那种 68 ms 的仍拆开。
                bool pressedClear = a.ClearNow > 0;
                if (cfg.SelfProcPass == 10 && judged >= 25) { }
                else if (cfg.SelfProcPass == 10 && !pressedClear) continue;
                a.AplLine = cfg.LineBlast;
                if (cfg.SelfProcPass == 4 || cfg.SelfProcPass == 6 || cfg.SelfProcPass == 8)
                {
                    a.Exp = "border";
                    res.Border++;
                }
                else a.Exp = "blast";
                a.Why = "这一发奥术冲击与紧随其后的奥术弹幕只差 "
                    + ((b.T - a.T).TotalMilliseconds).ToString("F0") + " ms（弹幕不占 GCD，等于同一次按下），"
                    + "弹幕自己按 " + cfg.BarrageMin + " 层以上判为一致，这两发算一次决策，前面这发奥冲不再单独算偏差"
                    + (pressedClear ? "（按下时节能已有 " + a.ClearNow + " 层，齐射还不到 25）" : "");
                int n;
                if (tagc.TryGetValue(a.Tag, out n))
                {
                    if (n <= 1) tagc.Remove(a.Tag); else tagc[a.Tag] = n - 1;
                }
                a.Tag = "";
                a.Grade = Grade(a);
            }
        }
        res.Rate = res.Dec > 0 ? (double)res.Ok / res.Dec * 100 : 0;
        foreach (var kv in tagc.OrderByDescending(delegate(KeyValuePair<string, int> k) { return k.Value; }))
            res.Tags.Add(kv);

        // ---- CD 技能施放延迟：ready = 该场开怪时刻（或上次施放 + CD），实际施放晚于 ready 的时间即延迟 ----
        // 触 45 s、涌动 90 s 来自 simc 的 spell data（321507 / 365350 的 cooldown 字段）。
        string[] cdSp = { "totm", "surge" };
        string[] cdNm = { "大法师之触", "奥术涌动" };
        double[] cdSec = { 45.0, 90.0 };
        bool[] cdEnd = { false, true };   // 涌动要读条：CD 从施法完成起算（90 s + 施法时间）
        for (int k = 0; k < cdSp.Length; k++)
        {
            string spk = cdSp[k];
            var cs = new CdStat();
            cs.Name = cdNm[k]; cs.SpId = spk; cs.Cd = cdSec[k]; cs.FromCastEnd = cdEnd[k];
            for (int pi = 0; pi < pulls.Count; pi++)
            {
                var cp = new CdPull(); cp.Pi = pi;
                DateTime ready = pulls[pi].Start;
                DateTime end = pulls[pi].Start.AddSeconds(pulls[pi].Dur);
                // 开怪前可能刚用过（从全量施法里回看最近一次），CD 还没好时 ready 顺延
                Cast pre = null;
                foreach (var c0 in castsRaw)
                {
                    if (c0.Sp != spk || c0.T >= pulls[pi].Start) continue;
                    if (pre == null || c0.T > pre.T) pre = c0;
                }
                if (pre != null)
                {
                    DateTime rr = pre.T.AddSeconds(cs.Cd);
                    if (rr > ready) ready = rr;
                }
                foreach (var r in res.Rows)
                {
                    if (r.Pi != pi || r.Sp != spk) continue;
                    double delay = (r.Start - ready).TotalSeconds;
                    if (delay < 0) delay = 0;
                    r.CdDelay = delay;
                    cs.Count++; cs.Sum += delay;
                    if (delay > cs.Max) cs.Max = delay;
                    if (delay >= 1.0) cs.Late++;
                    cp.Count++; cp.Sum += delay;
                    if (delay > cp.Max) cp.Max = delay;
                    if (delay >= 1.0) cp.Late++;
                    DateTime next = cs.FromCastEnd ? r.T.AddSeconds(cs.Cd) : r.Start.AddSeconds(cs.Cd);
                    ready = next;
                }
                double tail = (end - ready).TotalSeconds;
                if (tail > 0) { cs.Tail += tail; cp.Tail = tail; }
                cs.Pulls.Add(cp);
            }
            res.Cds.Add(cs);
        }

        return res;
    }

    // v18：窗口 [t0,t1) 内，任意连续 0.1 s 里命中的不同目标数的最大值
    // v21：某种法术「施法完成后 2 s 内」打到过的不同目标 GUID 个数（0 / 1 / ≥2）
    //      不再按 0.1 s 分桶，直接看 2 s 窗口内有几个不同的目标被这件事打到过：
    //      ≥2 就切 AOE，==1 切单体，==0 视为看不到（不改模式）
    static int AoeTargets(Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg,
                          int[] spIds, DateTime t0, DateTime t1)
    {
        if (t1 <= t0) return 0;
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

    public static string Grade(Row r)
    {
        if (!string.IsNullOrEmpty(r.Tag)) return "bad";
        if (r.Exp == "border") return "border";
        if (r.Chain && r.Exp != r.Sp) return "chain";   // 链首本身是偏差：链延续不重复计分
        if (Ids.DecSp.Contains(r.Exp ?? "")) return "ok";
        return "na";
    }

    public static string GradeTxt(Row r)
    {
        if (!string.IsNullOrEmpty(r.Tag)) return "✗ " + r.Tag.Split(' ')[0];
        if (r.Exp == "border") return "边界";
        if (r.Chain && r.Exp != r.Sp) return "⤳ 链延续";
        if (Ids.DecSp.Contains(r.Exp ?? "")) return "✓";
        return "—";
    }

    public static string StateStr(Row r)
    {
        var parts = new List<string>();
        // v95：奥术充能只在奥术宝珠的行显示（其它行的充能不参与判定，也不再刷屏）
        if (r.Charge >= 0 && (r.Sp == "orb" || r.ShowCharge))
        {
            if (r.ShowCharge && r.ChargeAfter >= 0 && r.ChargeAfter != r.Charge) parts.Add("充能" + r.Charge + "→" + r.ChargeAfter);
            else parts.Add("充能" + r.Charge);
        }
        if (r.Salvo > 0 || (r.SalvoAfter >= 0 && r.SalvoAfter != r.Salvo))
            parts.Add((r.SalvoAfter >= 0 && r.SalvoAfter != r.Salvo)
                ? "齐射" + r.Salvo + "→" + r.SalvoAfter
                : "齐射" + r.Salvo);
        if (r.ClearNow > 0) parts.Add(r.ClearAfter >= 0 && r.ClearAfter < r.ClearNow
                                     ? "节能" + r.ClearNow + "→" + r.ClearAfter
                                     : "节能" + r.ClearNow);
        if (r.Soul) parts.Add("魂");
        if (r.Proc) parts.Add(r.ProcAge.HasValue ? "棱彩" + r.ProcAge.Value.ToString("F1", CultureInfo.InvariantCulture) + "s" : "棱彩");
        if (r.OmNow) parts.Add(r.OmNowAge.HasValue ? "过载" + r.OmNowAge.Value.ToString("F1", CultureInfo.InvariantCulture) + "s" : "过载");
        if (r.SurgeAge.HasValue) parts.Add("涌动" + r.SurgeAge.Value.ToString("F1", CultureInfo.InvariantCulture) + "s");
        if (r.TotmReady) parts.Add("触可读");
        parts.Add(r.Aoe ? "AOE" : "单体");   // v18：当前是 AOE 模式还是单体模式（判定时喂给 active_enemies 的输入）
        return parts.Count == 0 ? "—" : string.Join(" · ", parts.ToArray());
    }
}

static class Verdict
{
    // 可被"忽略"的偏差类别（v10：D1 取消、D10 纳入，界面上用右键菜单切换）
    public static readonly string[] Codes = new string[] { "D2", "D3", "D6", "D7", "D8", "D9", "D10", "D11", "D12", "D13", "D14", "D15" };

    public static string SpecName(Cfg c)
    {
        return c != null && c.Spec == "spellslinger" ? "疾咒 Spellslinger" : "日怒 Sunfury";
    }

    public static string Code(Row r)
    {
        if (string.IsNullOrEmpty(r.Tag)) return "";
        int sp = r.Tag.IndexOf(' ');
        return sp > 0 ? r.Tag.Substring(0, sp) : r.Tag;
    }

    // v45：单行忽略。按「场次 | 时刻 ticks | 实际法术 | 期望」做稳定键，重新分析同一份日志仍认得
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

    // dec=计入分母的条数（忽略项已剔除），ok=一致，bad=偏差，skip=被忽略
    public static void Stat(List<Row> rows, HashSet<string> ign, out int dec, out int ok, out int bad, out int skip)
    {
        dec = 0; ok = 0; bad = 0; skip = 0;
        foreach (var r in rows)
        {
            if (r.Grade == "chain") { skip++; continue; }
            if (!Ids.DecSp.Contains(r.Exp ?? "")) continue;
            if (Ignored(r, ign)) { skip++; continue; }
            dec++;
            // v94/v95：D11（宝珠前充能已≥3层）是「期望等于实际」的规则型偏差，也要计入偏差
            if (r.Exp == r.Sp && !(r.Tag != null && r.Tag.StartsWith("D11"))) ok++; else bad++;
        }
    }

    public static double Rate(int ok, int dec) { return dec > 0 ? (double)ok / dec * 100 : 0; }
}

static class Exporter
{
    static string F1(double v) { return v.ToString("F1", CultureInfo.InvariantCulture); }

    public static Dictionary<string, string> WriteAll(string logPath, string outdir, string pname,
        string guid, Cfg cfg, List<Pull> pulls, Res res, HashSet<string> ign, DateTime stamp)
    {
        Directory.CreateDirectory(outdir);
        string baseName = Path.Combine(outdir, "验证结果_" + stamp.ToString("yyyyMMdd_HHmm"));
        string md = baseName + ".md";
        string csv = baseName + "_偏差明细.csv";
        string tline = baseName + "_时间轴.md";
        string html = baseName + ".html";

        // ---- CSV ----
        var sb = new StringBuilder();
        sb.AppendLine("场次,时刻,本场内秒,施法,APL期望,齐射层数,充能层数,节能施法,奥术之魂,棱彩proc,proc已持有s,涌动已持续s,触就绪,上一GCD,模式(AOE/单体),偏差类型,节能消耗后");
        foreach (var r in res.Rows)
        {
            if (string.IsNullOrEmpty(r.Tag)) continue;
            sb.Append(r.Pi + 1).Append(',')
              .Append(r.T.ToString("HH:mm:ss")).Append(',')
              .Append(F1((r.T - pulls[r.Pi].Start).TotalSeconds)).Append(',')
              .Append(r.Name).Append(',').Append(r.Exp).Append(',')
              .Append(r.Salvo).Append(',').Append(r.Charge >= 0 ? r.Charge.ToString() : "").Append(',').Append(r.Clear).Append(',')
              .Append(r.Soul ? "1" : "0").Append(',').Append(r.Proc ? "1" : "0").Append(',')
              .Append(r.ProcAge.HasValue ? F1(r.ProcAge.Value) : "").Append(',')
              .Append(r.SurgeAge.HasValue ? F1(r.SurgeAge.Value) : "").Append(',')
              .Append(r.TotmReady ? "1" : "0").Append(',')
              .Append(r.Prev == null ? "-" : (Ids.Cn.ContainsKey(r.Prev) ? Ids.Cn[r.Prev] : r.Prev)).Append(',')
              .Append(r.Aoe ? "AOE" : "单体").Append(',')
              .AppendLine(r.Tag + "," + (r.ClearAfter >= 0 ? r.ClearAfter.ToString() : ""));
        }
        File.WriteAllText(csv, sb.ToString(), new UTF8Encoding(true));

        // ---- 逐场统计 ----
        var per = new List<string[]>();
        for (int pi = 0; pi < pulls.Count; pi++)
        {
            var x = res.Rows.Where(delegate(Row r) { return r.Pi == pi; }).ToList();
            int pd, po, pb, ps;
            Verdict.Stat(x, ign, out pd, out po, out pb, out ps);
            var badCount = new Dictionary<string, int>();
            foreach (var r in x)
            {
                if (string.IsNullOrEmpty(r.Tag)) continue;
                if (Verdict.Ignored(r, ign)) continue;
                string k = r.Tag.Split(' ')[0];
                int n; badCount.TryGetValue(k, out n); badCount[k] = n + 1;
            }
            string badTxt = badCount.Count == 0 ? "—" :
                string.Join(", ", badCount.OrderByDescending(delegate(KeyValuePair<string, int> k) { return k.Value; })
                    .Take(2).Select(delegate(KeyValuePair<string, int> k) { return k.Key + "×" + k.Value; }).ToArray());
            int cMiss = x.Count(delegate(Row r) { return r.Sp == "missiles"; });
            int cBar = x.Count(delegate(Row r) { return r.Sp == "barrage"; });
            int cBlast = x.Count(delegate(Row r) { return r.Sp == "blast"; });
            int cPris = x.Count(delegate(Row r) { return r.Sp == "prismatic"; });
            int cExp = x.Count(delegate(Row r) { return r.Sp == "explosion"; });
            per.Add(new string[] {
                (pi + 1).ToString(), ((int)pulls[pi].Dur).ToString(), pd.ToString(),
                (pd > 0 ? ((double)po / pd * 100).ToString("F1") : "0") + "%",
                cMiss.ToString(), cBar.ToString(), cBlast.ToString(), cPris.ToString(), cExp.ToString(), badTxt });
        }

        // ---- 报告 md ----
        var m = new StringBuilder();
        m.AppendLine("# APL 验证报告 — " + pname).AppendLine();
        m.AppendLine("- 日志：`" + logPath + "`");
        m.AppendLine("- 角色：" + pname + "（`" + guid + "`）");
        string ignTxt = ign == null || ign.Count == 0 ? "无" : string.Join(" / ", new List<string>(ign).ToArray());
        m.AppendLine("- APL：" + cfg.Src + "（循环：" + Verdict.SpecName(cfg) + "，飞弹阈值 <"
                   + (cfg.Spec == "spellslinger" ? cfg.SpMissileMax : cfg.MissileMax) + "，弹幕阈值 >="
                   + (cfg.Spec == "spellslinger" ? cfg.SpBarMin : cfg.BarrageMin)
                   + "，AoE 阈值 >=" + cfg.AoeThreshold + "，AoE 分支 " + (cfg.Aoe ? "启用" : "关闭") + "）");
        m.AppendLine("- 战斗：" + pulls.Count + " 场 / " + ((int)pulls.Sum(delegate(Pull p) { return p.Dur; })) + " 秒");
        m.AppendLine("- 忽略的偏差类别：" + ignTxt + "（不计入分母，也不计入一致）");
        m.AppendLine("- 判定口径：固定预输入 " + Engine.LeadMs + " ms（取施法前该时刻的状态，模拟 GCD 结束前预先按键）× 抖动 ±"
                   + Engine.ToleranceMs + " ms（该区间两端期望不同则记边界）；节能施法的 "
                   + Engine.ClearLagMs + " ms 观察滞后只作用于飞弹那一条（L36），弹幕条件用实时层数；飞弹 chain=1 合并判定已开启；奥术宝珠参与判定，魔爆术不参与；D1（无节能读飞弹）已取消（v28 起「棱彩飞弹 → 飞弹」、v29 起「奥术涌动 → 飞弹」这两支即使滞后节能读到 0 也按「节能已获得」判）；奥术涌动算一个 GCD 动作（1.88 s 读条，GCD 在读条中间就转完），会打断飞弹链；"
                   + "上一发是棱彩飞弹（Prismatic Bolt）后的下一次施法关闭齐射延迟：棱彩给的 4 层奥术齐射按判定时点立即计入（若日志在判定时点前已经落了该加层就不重复补）；接弹幕时节能同样按已获得判定；"
                   + "弹幕的 AoE 条件用「AOE 模式」代理：奥术弹幕（44425）、奥术宝珠（153640）、奥术涌动（365350）、奥术脉冲（1241462）、棱彩飞弹（1295939，命中伤害；施法/回能仍是 1295924）每次施法都看「施法完成后 2 s」窗口，"
                   + "数窗口里打到的不同目标（按目标 GUID 去重，被护盾完全吸收的命中也算）——≥" + cfg.AoeThreshold + " 个（active_enemies ≥ variable.aoe_count = " + cfg.AoeThreshold + "）就置 AOE，1~" + (cfg.AoeThreshold - 1) + " 个切单体，0 个视为看不到、不改模式"
                   + "（沿用 7268 修正、不再参考场上敌方单位数；不再做 12 s 自动回落成单体）；"
                   + "临界爆发符文（1325140）加入 AOE 判断：与飞弹/弹幕/宝珠/涌动/脉冲/棱彩同级，每次触发按 0.5 s 内命中的不同目标数，≥" + cfg.AoeThreshold + " 作为 AOE 候选、1~" + (cfg.AoeThreshold - 1) + " 作为单体候选，同样走连续两次确认，不接管模式、不屏蔽其他技能判断；"
                   + "奥术脉冲按 " + cfg.PulseCd.ToString("0.#", CultureInfo.InvariantCulture) + " s 冷却处理（从上次脉冲施法开始起算），CD 未好时 L108 跳过、继续判后续优先级；CD 刚转好后 " + Engine.OrbGraceMs + " ms 内按脉冲不可用时的次优先动作判（与宝珠刷新判断窗口一致）；"
                   + "奥术涌动刚落地不到 2 s 的豁免（v16~v26）在 v27 已删除，涌动期间一律按判定时点的状态判；"
                   + "v25 的减边界补偿只在「±" + Engine.ToleranceMs + " ms 两端期望本来就不一致」且齐射距弹幕阈值 <"
                   + cfg.SalvoNear + " 层时生效——奥术冲击按「判定时点再往前 " + cfg.SalvoLag + " ms」的齐射层数判、飞弹按「按下那一刻」的单点状态判（v26 起，不再看施法开始）；"
                   + "v26 起实际打奥术弹幕时抖动上端收到判定时点（按玩家的决策判，不再把上端伸到施法开始）；"
                   + "弹幕之后的棱彩飞弹 proc 改用施法前 " + Engine.LeadMs + "+" + cfg.ProcLag + " ms 的观测值（补落地延迟）"
                   + "；v31 起两类奥术冲击行不再单独记 D7 —— ① 与奥术弹幕在 50 ms 内成对打出（后面的弹幕自己判为一致，日志里弹幕只比奥冲晚 1~7 ms、弹幕不占 GCD，等于同一次按下）；"
                   + "② 判定时点节能 0、而这一发奥冲自己在 -50~+200 ms 内产出了节能施法（此时期望弹幕的依据是「宝珠/脉冲充能可用」这条日志里看不到的代理）"
                   + (cfg.PairSalvo > 0 ? "；v41 起「奥术冲击完成后的 0~50 ms 内打出弹幕」这一支（同一瞬间的双发，弹幕不占 GCD）判定时点夹到奥冲完成之后——"
                       + "那 2 层齐射必然已到位（本日志 101 条命中这条规则），这一发弹幕按「按下那一刻」单点判，不再因判定时点退回 40 ms 前而记 D6" : ""));
        m.AppendLine().AppendLine("## 结论").AppendLine();
        int adec, aok, abad, askip;
        Verdict.Stat(res.Rows, ign, out adec, out aok, out abad, out askip);
        m.AppendLine("**参与判定的施法 " + adec + " 次，一致 " + aok + " 次，偏差 " + abad + " 次，一致率 "
                   + Verdict.Rate(aok, adec).ToString("F2") + "%。** 边界跳过 " + res.Border
                   + " 次（判定时点＝施法前 " + Engine.LeadMs + " ms，±" + Engine.ToleranceMs
                   + " ms 内期望不同即记边界，不计入）；另有 " + askip + " 次属已忽略类别，未计入。"
                   + "（弹幕的 AoE 条件用「AOE 模式」判断）").AppendLine();
        m.AppendLine("| 偏差类型 | 次数 | 占施法次数 |").AppendLine("|---|---|---|");
        int tagTotal = 0;
        foreach (var kv in res.Tags)
        {
            tagTotal += kv.Value;
            m.AppendLine("| " + kv.Key + (ign != null && ign.Contains(kv.Key.Substring(0, 2)) ? "（已忽略）" : "") + " | " + kv.Value + " | "
                + (adec > 0 ? ((double)kv.Value / adec * 100).ToString("F1") : "0") + "% |");
        }
        m.AppendLine("| **合计** | **" + tagTotal + "** | — |");
        if (tagTotal != abad)
            m.AppendLine().AppendLine("注：合计 " + tagTotal + " 条标签，其中 " + (tagTotal - abad)
                + " 条不在参与判定的施法上（或不属偏差通用口径），因此上面的「偏差 " + abad + " 次」只含参与判定的偏差。");
        m.AppendLine().AppendLine("## 逐场").AppendLine()
         .AppendLine("| 场次 | 时长 | 可判定 | 一致率 | 飞弹 | 弹幕 | 冲击 | 棱彩 | 魔爆 | 主要偏差 |")
         .AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        foreach (var p in per)
            m.AppendLine("| " + string.Join(" | ", p) + " |");
        m.AppendLine().AppendLine("## 口径").AppendLine();
        m.AppendLine("- S3 副本：内置 APL 为 12.2 PTR 新循环，与桌面 12.2奥v1.txt 逐行一致（行号就是该文件的行号）；界面左上「日怒 Sunfury / 疾咒 Spellslinger」切换循环分支");
        m.AppendLine("- 状态取自光环事件：奥术齐射(1242974) / 节能施法(263725) / 奥术之魂(451038) / 奥术涌动(365362) / 棱彩飞弹！(1295942) / 过载飞弹(1277009)；大法师之触按冷却 " + cfg.TotmCd.ToString("F1", CultureInfo.InvariantCulture) + " s 判（实测相邻施放 42.85~45.50 s，日志没有 debuff 事件）");
        m.AppendLine("- 起手预读奥术涌动：开场没有 APPLIED、30 s 内先出现 REMOVED 时，按「开场就在身上」补一条 APPLIED");
        if (cfg.Spec == "spellslinger")
        {
            m.AppendLine("- 期望顺序（疾咒 Spellslinger）：L72 收尾弹幕 → L86 棱彩飞弹（涌动内无条件打；涌动外要上一发是飞弹/宝珠，且 proc 在身上）→ L88 单体充能>1 且齐射≥" + cfg.SpBarMin + " 弹幕 → L90 AOE 齐射≥" + cfg.SpAoeBarMin2 + "（双目标）/≥" + cfg.SpAoeBarMin + "（3 目标及以上）弹幕 → L92 AOE 宝珠 / 飞弹后齐射≥15 也打宝珠 → L94 AOE 下有过载飞弹且上一发是棱彩/宝珠 → 弹幕 → L96 节能且齐射<" + cfg.SpMissileMax + " 飞弹 → L98 棱彩兜底 → L100 充能<4 宝珠 → L101 奥冲");
            m.AppendLine("- 疾咒分支里奥术宝珠参与判定（L96 / L104 的条件按日志里的充能层数回放判定，没层放不出来）；奥术宝珠充能按 " + cfg.SpOrbMaxCharges + " 层 / " + cfg.SpOrbRechargeSec.ToString("F1", CultureInfo.InvariantCulture) + " s 回充回放，并计入「奥术裂片（Arcane Splinter）每次直接伤害命中目标使宝珠 CD 减 " + cfg.SpOrbCdr.ToString("0.##", CultureInfo.InvariantCulture) + " s」的冷却缩减（按日志里 443763 的每一次命中逐条累加，满层时作废）。奥术脉冲不在疾咒循环里");
                m.AppendLine("- 宝珠刷新（充能回到 ≥1 层可用）后的 " + Engine.OrbGraceMs + " ms 视为玩家反应窗口：窗口内本应打宝珠却仍在打次优先动作（飞弹/弹幕/奥冲）时，按「把宝珠当作不可用」的次优先动作判一致，打的不是次优先动作则记边界");
            m.AppendLine("- 疾咒齐射阈值反应窗口：齐射刚达到 " + cfg.SpBarMin + " 层后的 " + cfg.SalvoGraceMs + " ms 内仍按未达到阈值的次优先动作判定（默认开启；CLI `--salgrace 0` 关闭）");

        }
        else
        {
            m.AppendLine("- 期望顺序（日怒 Sunfury）：L72 收尾弹幕 → L106 魂内弹幕 → L108 棱彩飞弹（要 proc 在身上；上一发就是棱彩时这层已被吃掉）→ L110 触前齐射>8 弹幕 → L112 过载飞弹接弹幕 → L114 齐射≥" + cfg.BarrageMin + " 弹幕 → L116 AOE 弹幕（≥" + cfg.AoeBarrageMin + "）→ L118 齐射≥" + cfg.BlastMin + " 奥冲 → L120 节能飞弹（0.5 s 滞后）→ L122 棱彩兜底 → L124 充能<3 或命中目标≥8 宝珠 → L125 奥冲");
            m.AppendLine("- 奥术宝珠（L126）参与判定（充能 <3 或当前命中目标 ≥8，且宝珠有层才该打），魔爆术不参与；弹幕后紧跟大法师之触的弹幕不判（v71）");
        }
        m.AppendLine("- 齐射上限：日怒 " + cfg.SalvoCap + " 层，疾咒 25 层；AOE 用「AOE 模式」代理 active_enemies：飞弹/弹幕/宝珠/涌动施法后 2 s 内打到的不同目标数 ≥" + cfg.AoeThreshold + "（日怒 variable.aoe_count = 2+3×spellfire_spheres 取 5；疾咒按 " + cfg.SpAoeCount + "）为 AOE、1~" + (cfg.AoeThreshold - 1) + " 为单体");
        m.AppendLine("- 奥术飞弹 chain=1：链内段沿用链首结论；链内段自己判定时齐射已到 " + (cfg.Spec == "spellslinger" ? cfg.SpMissileMax + " 层（L96 要求 <" + cfg.SpMissileMax + "）" : cfg.SalvoCap + " 层") + " 则按当刻状态重判");
        m.AppendLine("- 节能施法判断窗口 " + Engine.ClearLagMs + " ms、过载飞弹判断窗口 " + Engine.OmLagMs + " ms：判定取判定时点往前对应毫秒的状态；只判断「是否与 APL 字面一致」，不模拟伤害");
        m.AppendLine().AppendLine("## 产出").AppendLine();
        m.AppendLine("`" + Path.GetFileName(csv) + "`（偏差明细）、`" + Path.GetFileName(tline)
                   + "`（逐场时间轴）、`" + Path.GetFileName(html) + "`（可视化）");
        File.WriteAllText(md, m.ToString(), new UTF8Encoding(false));

        // ---- 时间轴 md ----
        var t = new StringBuilder();
        t.AppendLine("# 逐场时间轴 — " + pname).AppendLine();
        t.AppendLine("状态列：齐射层数 / 节能施法层数 / 魂=奥术之魂 / 棱彩+已持有时长 / 过载+已持有时长（过载飞弹 Overpowered Missiles）/ 涌动已持续 / 触可读=CD 已好（不再看 debuff 是否在线）。").AppendLine();
        t.AppendLine("判定：✓=与 APL 首选项一致，✗D?=偏差，边界=施法前 " + Engine.LeadMs + "ms（±" + Engine.ToleranceMs + "ms）内的状态会给出不同期望（不计入），忽略=该类别已被忽略，—=不参与判定。").AppendLine();        for (int pi = 0; pi < pulls.Count; pi++)
        {
            var x = res.Rows.Where(delegate(Row r) { return r.Pi == pi; }).ToList();
            int pd, po, pb, ps;
            Verdict.Stat(x, ign, out pd, out po, out pb, out ps);
            t.AppendLine("## 第 " + (pi + 1) + " 场（" + ((int)pulls[pi].Dur) + " s，一致率 "
                + (pd > 0 ? ((double)po / pd * 100).ToString("F1") : "0") + "%）").AppendLine();
            t.AppendLine("| 秒 | 施法 | 状态 | APL 期望 | 判定 |").AppendLine("|---|---|---|---|---|");
            foreach (var r in x)
            {
                string exp = r.Exp == "border" ? "?" :
                    (Ids.DecSp.Contains(r.Exp ?? "") ? Ids.Cn[r.Exp] : "—");
                string g = Verdict.Ignored(r, ign) ? "忽略" : Engine.GradeTxt(r);
                t.AppendLine("| " + F1((r.T - pulls[pi].Start).TotalSeconds) + " | " + r.Name + " | "
                    + Engine.StateStr(r) + " | " + exp + " | " + g + " |");
            }
            t.AppendLine();
        }
        File.WriteAllText(tline, t.ToString(), new UTF8Encoding(false));

        // ---- 可视化 html ----
        var h = new StringBuilder(HtmlTemplate.Head.Replace("__TITLE__", "APL 验证 · " + pname));
        var j = new StringBuilder();
        j.Append("{\"player\":" + JsonStr(pname) + ",\"guid\":" + JsonStr(guid)
                 + ",\"apl\":" + JsonStr("内置默认 " + (cfg.Spec == "spellslinger" ? "疾咒 " + cfg.SpMissileMax + "/" + cfg.SpBarMin : "日怒 " + cfg.MissileMax + "/" + cfg.BarrageMin) + (cfg.Aoe ? " +AoE" : ""))
                 + ",\"dur\":" + ((int)pulls.Sum(delegate(Pull p) { return p.Dur; }))
                 + ",\"rate\":" + Verdict.Rate(aok, adec).ToString("R", CultureInfo.InvariantCulture)
                 + ",\"dec\":" + adec + ",\"ok\":" + aok + ",\"bad\":" + abad + ",\"ign\":" + askip
                 + ",\"border\":" + res.Border);
        j.Append(",\"cats\":[");
        for (int i = 0; i < res.Tags.Count; i++)
        {
            if (i > 0) j.Append(',');
            j.Append("{\"k\":" + JsonStr(res.Tags[i].Key) + ",\"n\":" + res.Tags[i].Value + "}");
        }
        j.Append("],\"cds\":[");
        for (int i = 0; i < res.Cds.Count; i++)
        {
            var cs = res.Cds[i];
            if (i > 0) j.Append(',');
            j.Append("{\"k\":" + JsonStr(cs.Name) + ",\"cd\":" + ((int)cs.Cd)
                     + ",\"n\":" + cs.Count
                     + ",\"sum\":" + cs.Sum.ToString("R", CultureInfo.InvariantCulture)
                     + ",\"avg\":" + cs.Avg.ToString("R", CultureInfo.InvariantCulture)
                     + ",\"max\":" + cs.Max.ToString("R", CultureInfo.InvariantCulture)
                     + ",\"late\":" + cs.Late
                     + ",\"tail\":" + cs.Tail.ToString("R", CultureInfo.InvariantCulture) + "}");
        }
        j.Append("],\"pulls\":[");
        for (int pi = 0; pi < pulls.Count; pi++)
        {
            var x = res.Rows.Where(delegate(Row r) { return r.Pi == pi; }).ToList();
            int pd, po, pb, ps;
            Verdict.Stat(x, ign, out pd, out po, out pb, out ps);
            if (pi > 0) j.Append(',');
            var cda = pi < res.Cds[0].Pulls.Count ? res.Cds[0].Pulls[pi] : new CdPull();
            var cdb = pi < res.Cds[1].Pulls.Count ? res.Cds[1].Pulls[pi] : new CdPull();
            j.Append("{\"i\":" + (pi + 1) + ",\"dur\":" + ((int)pulls[pi].Dur) + ",\"dec\":" + pd
                     + ",\"rate\":" + Verdict.Rate(po, pd).ToString("R", CultureInfo.InvariantCulture)
                     + ",\"t0\":" + cda.Count + ",\"t0s\":" + cda.Sum.ToString("R", CultureInfo.InvariantCulture)
                     + ",\"t0m\":" + cda.Max.ToString("R", CultureInfo.InvariantCulture)
                     + ",\"t1\":" + cdb.Count + ",\"t1s\":" + cdb.Sum.ToString("R", CultureInfo.InvariantCulture)
                     + ",\"t1m\":" + cdb.Max.ToString("R", CultureInfo.InvariantCulture) + "}");
        }
        j.Append("],\"rows\":[");
        for (int i = 0; i < res.Rows.Count; i++)
        {
            var r = res.Rows[i];
            if (i > 0) j.Append(',');
            string g = Verdict.Ignored(r, ign) ? "ign" : r.Grade;
            j.Append("{\"p\":" + (r.Pi + 1)
                     + ",\"t\":" + Math.Round((r.T - pulls[r.Pi].Start).TotalSeconds, 1).ToString("R", CultureInfo.InvariantCulture)
                     + ",\"n\":" + JsonStr(r.Name)
                     + ",\"g\":" + JsonStr(g)
                     + ",\"tag\":" + JsonStr(r.Tag)
                     + ",\"e\":" + JsonStr(r.Exp ?? "")
                     + ",\"ap\":" + r.AplLine
                     + ",\"ch\":" + (r.Chain ? 1 : 0)
                     + ",\"s\":" + r.Salvo + ",\"c\":" + r.Clear
                     + ",\"so\":" + (r.Soul ? 1 : 0) + ",\"pb\":" + (r.Proc ? 1 : 0)
                     + ",\"pba\":" + (r.ProcAge.HasValue ? Math.Round(r.ProcAge.Value, 1).ToString("R", CultureInfo.InvariantCulture) : "null")
                     + ",\"sa\":" + (r.SurgeAge.HasValue ? Math.Round(r.SurgeAge.Value, 1).ToString("R", CultureInfo.InvariantCulture) : "null")
                     + ",\"tr\":" + (r.TotmReady ? 1 : 0)
                     + ",\"ao\":" + (r.Aoe ? 1 : 0) + ",\"tg\":" + r.Hits + "}");
        }
        j.Append("]}");
        h.Append("<script id='d' type='application/json'>").Append(j.ToString().Replace("</", "<\\/")).Append("</script>");
        h.Append(HtmlTemplate.Tail);
        File.WriteAllText(html, h.ToString(), new UTF8Encoding(false));

        return new Dictionary<string, string> { {"md", md}, {"csv", csv}, {"timeline", tline}, {"html", html} };
    }

    static string JsonStr(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s ?? "")
        {
            if (c == '"') sb.Append("\\\"");
            else if (c == '\\') sb.Append("\\\\");
            else if (c == '\n') sb.Append("\\n");
            else if (c == '\r') sb.Append("\\r");
            else if (c < ' ') sb.Append("\\u" + ((int)c).ToString("x4"));
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }
}

static class HtmlTemplate
{
    static string _head, _tail;

    public static string Head { get { Ensure(); return _head; } }
    public static string Tail { get { Ensure(); return _tail; } }

    static void Ensure()
    {
        if (_head != null) return;
        _head = ReadRes("html_head.txt");
        _tail = ReadRes("html_tail.txt");
    }

    // 模板以资源形式编进 exe；找不到资源时回退到同目录文件
    static string ReadRes(string name)
    {
        try
        {
            var asm = System.Reflection.Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream(name))
            {
                if (s != null)
                    using (var r = new StreamReader(s, Encoding.UTF8))
                        return r.ReadToEnd();
            }
        }
        catch { }
        var local = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), name);
        if (File.Exists(local)) return File.ReadAllText(local, Encoding.UTF8);
        return "";
    }
}


static class Program
{
    // v108：程序更名（奥法 APL 验证器 → 奥法循环验证器），并加版本号标识。
    // 版本号只在这一处定义，标题栏和窗口内的小标签都读它。
    public const string AppName = "奥法循环验证器";
    public const string Ver = "S3";   // S3 副本：12.2 新循环（日怒 Sunfury）验证专用
    public static List<Pull> PullsStatic = new List<Pull>();
    public static string SnapPath = "";   // --snap <png>：分析完成后把整窗渲染成图片（自检用）
    public static int SelAfter = -1;      // --sel <n>：分析完成后模拟点选第 n 场（自检用）
    public static int ClickPull = -1;     // --click <n>：分析完成后向场次表发送真实鼠标点击（自检用）
    public static string SpellAuto = "";  // --spell <key>：分析完成后自动切到某个法术筛选（自检用）
    public static string DevAuto = "";     // --devauto <D?>：分析完成后模拟「偏差明细双击」跳到时间轴（自检用）
    public static string IgnoreInit = ""; // --ign D2,D3：启动时预先勾选要忽略的偏差类别
    public static string WclAutoLink = "";  // --wclauto <链接>：启动后自动走一次 WCL 导入（自检用）
    public static string WclHistAdd = "";   // v63 自检：--wclhistadd <链接> 启动时直接写一条历史（不联网）
    public static bool WclFocusProbe = false; // v63b 自检：--wclfocus 截图前把焦点给 WCL 输入框，验证说明文字消失
    public static string AplAutoFile = ""; // --aplfile <path>：启动时用该文件替换 APL（自检用）
    public static string SpecAuto = "";    // --spec sunfury|spellslinger：启动时选中日怒/疾咒循环（图形界面自检用）
    public static string IgnMenu = "";    // --ignmenu D6：渲染后自动点一次分类行的右键菜单项（自检用）
    public static bool IgnMenuDone = false;
    public static string TlMenu = "";     // --tlmenu D6：渲染后自动点一次时间轴行的右键菜单项（自检用）
    public static bool TlMenuDone = false;
    public static int TlScroll = -1;   // --tlscroll <n>：点右键前先把时间轴滚到第 n 行（自检 v48 视口回位）
    public static bool TlMenuTwice = false; // --tlmenu2：第一次点完再对同一行右键，验证「取消忽略」
    public static string ClearAll = "";     // --clearall D6：在右键菜单里点「取消全部忽略」（自检用）
    public static bool ClearAllDone = false;
    public static string ComboDrop = "";   // --combodrop spell/char/fight：展开下拉并截屏（自检用）
    public static int HistRight = -1;      // --histright <n>：历史菜单第 n 项右键删单条（自检用）
    public static string SpellCheck = "";   // --spellcheck a,b：法术浮层里勾选（自检用）
    public static string WSize = "";        // --wsize 1520x920：改窗口尺寸后截图（自检用）
    public static string FontInfoPath = ""; // v126：--fontinfo <txt> 打印实际字体族/行高/DPI 后退出
    public static string TlClass = "";    // --tlclass D6：点右键菜单里的「忽略整类」那一项（自检用）
    public static bool TlClassDone = false;
    public static int TlSelFrom = -1;      // --tlsel <起始行:条数>：选中时间轴的一段（自检多选/批量忽略）
    public static int TlSelCount = 0;
    public static bool TlSelDone = false;
    public static bool TlSelIgn = false;   // --tlselign：把选中的这段一起忽略
    public static bool TlMenuSel = false;  // --tlmenusel：在选中段落的最后一行（一致行）上取右键菜单（自检）
    public static string JumpKind = "";    // --jumpkind dev|border：模拟双击「偏差 / 边界」统计卡三次（自检用）
    public static bool JumpKindDone = false;
    public static bool JumpKindProbe = false;
    public static string DevWin = "";      // --devwin D6：渲染后自动打开「偏差明细」窗口（自检用）
    public static string CatMenu = "";     // --catmenu D6：自动点分类行右键菜单里的「查看这一类偏差明细」（自检用）
    public static int DevReload = -1;      // --devreload N：明细窗打开后再切到第 N 场，验证实时刷新（自检用）
    public static string RMenu = "";       // --rmenu D6：连续弹两次分类右键菜单，量首次耗时（自检用）
    public static bool RMenuDone = false;
    public static bool DevReloadDone = false;
    public static bool CatMenuDone = false;
    public static string CatJump = "";     // --catjump D6：模拟双击分类行 → 时间轴按「下一条」定位（自检用）
    public static string CatPick = "";     // --catpick D7：选中分类表里这一类所在行（自检选中边框用）
    public static bool SeqMode = false;   // --seq：启动后直接切到「只看序列」模式（自检用）
    public static bool SeqTwice = false;  // --seq2：切进去再切回来（自检恢复原样）
    public static bool CatJumpDone = false;
    public static string SnapWin = "";     // --snapwin <png>：把「偏差明细」窗口抓成图片再关掉（自检用）
    public static string CredSnap = "";    // --credwin <png>：把「WCL 凭据」窗口抓成图片再关掉（自检用）
    public static string DetailAt = "";      // --detail <场:秒>：分析完后自动打开某一发的详情窗口（自检用）
    public static string TlSec = "";         // --tlsec <场:秒>：分析完后把时间轴滚到那一发并选中（自检截图用，不弹窗）
    public static bool NavTest = false;     // --navtest：连跳两次偏差行 → 倒退 → 前进（自检 v75 的历史按钮）
    public static bool LocTest = false;     // --loctest：在法术筛选下点右键「定位到该法术」（自检 v75）
    public static int WclAutoActor = 0;     // --wclactor <id>
    public static int WclAutoFight = 0;     // --wclfight <id>（0=全部）
    public static int WclSwitch = -1;       // --wclswitch <n>：WCL 拉完后改选场次下拉第 n 项再拉一次（自检 v51）
    public static bool WclSwitchDone = false;

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main()
    {
        string[] argv = Environment.GetCommandLineArgs();
        if (argv.Length > 3 && argv[1] == "--wcl") { WclMain(argv); return; }
        if (argv.Length > 2 && argv[1] == "--dump") { DumpMain(argv); return; }
        try { SetProcessDPIAware(); }
        catch { }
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
            else if (a == "--all") SelAfter = -2;   // 自检：选中全场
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
        else if (a == "--navtest") { NavTest = true; }
        else if (a == "--loctest") { LocTest = true; }
        }
        // v126 自检：--fontinfo <txt> 把实际字体族 / 行高 / 屏幕 DPI 写文件后退出（不开窗、不分析）
        if (FontInfoPath != "")
        {
            try { File.WriteAllText(FontInfoPath, Theme.Describe(), new UTF8Encoding(false)); } catch { }
            return;
        }
        Application.Run(new MainForm(log, apl));
    }

    // 无界面 WCL 自检：exe --wcl <报告链接> <out.txt> [--actor id] [--fight id] [--cache 目录]
    static void WclMain(string[] argv)
    {
        string link = argv[2], outp = argv[3];
        int actor = 0, fight = 0;
        string cache = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "wcl_cache");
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
            sb.AppendLine("报告 " + rep.Code + " · " + rep.Title + " · " + rep.Zone
                          + " · " + rep.Fights.Count + " 场 · " + rep.Actors.Count + " 角色");
            var mages = WclImport.Mages(rep);
            sb.AppendLine("法师 " + mages.Count + " 人：");
            foreach (var m in mages)
                sb.AppendLine("  id=" + m.Id + " " + m.Name + "-" + m.Server + " · " + m.Fights + " 场");

            if (actor > 0)
            {
                WclActor a = mages.FirstOrDefault(delegate(WclActor x) { return x.Id == actor; });
                if (a == null) { sb.AppendLine("没有该法师"); File.WriteAllText(outp, sb.ToString(), new UTF8Encoding(false)); return; }
                var fs = WclImport.FightsOf(rep, a);
                sb.AppendLine("该角色参战 " + fs.Count + " 场：");
                foreach (var f in fs)
                    sb.AppendLine("  #" + f.Id + " " + f.Name + " · " + ((int)f.Dur) + "s · kill=" + f.Kill);
                WclFight ff = fight > 0
                    ? fs.FirstOrDefault(delegate(WclFight x) { return x.Id == fight; })
                    : fs.OrderByDescending(delegate(WclFight x) { return x.Dur; }).FirstOrDefault();
                if (ff == null) { sb.AppendLine("没有该场次"); File.WriteAllText(outp, sb.ToString(), new UTF8Encoding(false)); return; }
                string fp = Path.Combine(cache, "wcl_" + rep.Code + "_f" + ff.Id + "_a" + a.Id + WclImport.CacheTag + ".txt");
                var log = new List<string>();
                int n = WclImport.BuildLog(rep, ff, a, fp, delegate(string m) { log.Add(m); });
                sb.AppendLine("合成日志 " + fp + " · " + n + " 条事件 · " + new FileInfo(fp).Length + " B");
                foreach (var m in log) sb.AppendLine("  " + m);

                List<EncEv> enc; Dictionary<string, int> cnt; Dictionary<string, string> names;
                LogParser.ScanMeta(fp, out enc, out cnt, out names);
                var pulls = Engine.BuildPulls(enc, 1);
                string ce0 = "";
                var cfg = AplDoc.Parse(AplDoc.DefaultText, "内置默认（12.2 新循环）", out ce0) ?? new Cfg();
                string guid = cnt.Count > 0 ? cnt.OrderByDescending(delegate(KeyValuePair<string, int> kv) { return kv.Value; }).First().Key : "";
                sb.AppendLine("识别角色 guid=" + guid + " 场次=" + pulls.Count
                              + " 时长=" + (pulls.Count > 0 ? ((int)pulls.Sum(delegate(Pull p) { return p.Dur; })).ToString() : "0") + "s");
                if (guid != "")
                {
                    string sd = LogParser.DetectSpec(fp, guid);
                    sb.AppendLine("自动识别专精=" + (sd == "" ? "(未识别)" : sd));
                    if (sd != "") cfg.Spec = sd;
                    var res = Engine.Analyze(fp, guid, pulls, cfg);
                    int d2, o2, b2, s2;
                    Verdict.Stat(res.Rows, new HashSet<string>(), out d2, out o2, out b2, out s2);
                    sb.AppendLine("判定 rows=" + res.Rows.Count + " dec=" + d2 + " ok=" + o2
                                  + " bad=" + b2 + " border=" + res.Border + " rate=" + Verdict.Rate(o2, d2).ToString("F2") + "%");
                    foreach (var kv in res.Tags) sb.AppendLine("  " + kv.Key + " " + kv.Value);
                    sb.AppendLine("前 12 行：");
                    for (int i = 0; i < res.Rows.Count && i < 12; i++)
                    {
                        Row r = res.Rows[i];
                        sb.AppendLine("  " + (r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F2") + "s "
                                      + r.Sp + " exp=" + (r.Exp ?? "-") + " " + Engine.StateStr(r)
                                      + (string.IsNullOrEmpty(r.Tag) ? "" : "  " + r.Tag));
                    }
                }
            }
        }
        catch (Exception ex) { sb.AppendLine("失败: " + ex.Message); WclFail = true; }
        File.WriteAllText(outp, sb.ToString(), new UTF8Encoding(false));
        if (WclFail) Environment.ExitCode = 4;   // v114：无界面拉取失败给非零退出码，方便脚本判断
    }

    static bool WclFail;

    // 无界面自检：apl.exe --dump <log> <out.txt> [--apl x] [--player guid] [--min 30]
    static void DumpMain(string[] argv)
    {
        string log = argv[2], outp = argv.Length > 3 ? argv[3] : "dump.txt";
        string apl = "", player = "", aurasOut = "", outDir = "", ignoreTxt = "", probeOut = "", devTag = "", chainTxt = "", surgeTxt = "", specTxt = "", orbTxt = "";
        int SalGraceTxt = -1;
        int OptTxt = -1;   // v24：--opt 0/1 覆盖三项减边界优化总开关
        int NearTxt = -1, ProcTxt = -1, SalvoLagTxt = -1, TolUpTxt = -1, SelfProcTxt = -1, PairSalvoTxt = -1, SalvoCatchTxt = -1, BpreTxt = -1, AoeMeteorTxt = -1, AoeRuneTxt = -1;
        double minDur = 30;
        for (int i = 4; i + 1 < argv.Length; i += 2)
        {
            if (argv[i] == "--apl") apl = argv[i + 1];
            else if (argv[i] == "--player") player = argv[i + 1];
            else if (argv[i] == "--min") double.TryParse(argv[i + 1], out minDur);
            else if (argv[i] == "--auras") aurasOut = argv[i + 1];
            else if (argv[i] == "--out") outDir = argv[i + 1];
            else if (argv[i] == "--ignore") ignoreTxt = argv[i + 1];
            else if (argv[i] == "--jit") int.TryParse(argv[i + 1], out Engine.ToleranceMs);
            else if (argv[i] == "--lead") int.TryParse(argv[i + 1], out Engine.LeadMs);
            else if (argv[i] == "--probe") { probeOut = argv[i + 1]; Engine.Probe = true; }
            else if (argv[i] == "--devlist") devTag = argv[i + 1];
            else if (argv[i] == "--chain") chainTxt = argv[i + 1];
            else if (argv[i] == "--surge") surgeTxt = argv[i + 1];
            else if (argv[i] == "--spec") specTxt = argv[i + 1];
            else if (argv[i] == "--orb") orbTxt = argv[i + 1];   // 疾咒宝珠充能模型：层数,回充秒数[,每次命中减CD秒]（默认 2,20；CD 缩减默认 0.3）
            else if (argv[i] == "--salgrace") int.TryParse(argv[i + 1], out SalGraceTxt);   // 试算：疾咒齐射到达 24 层的判断窗口（ms）
            else if (argv[i] == "--opt") { int ov; if (int.TryParse(argv[i + 1], out ov)) OptTxt = ov; }
            else if (argv[i] == "--near") { int nv; if (int.TryParse(argv[i + 1], out nv)) NearTxt = nv; }
            else if (argv[i] == "--proclag") { int pv; if (int.TryParse(argv[i + 1], out pv)) ProcTxt = pv; }
            else if (argv[i] == "--salvolag") { int svl; if (int.TryParse(argv[i + 1], out svl)) SalvoLagTxt = svl; }
            else if (argv[i] == "--tolup") { int tu; if (int.TryParse(argv[i + 1], out tu)) TolUpTxt = tu; }
            else if (argv[i] == "--procpass") { int pp; if (int.TryParse(argv[i + 1], out pp)) SelfProcTxt = pp; }
            else if (argv[i] == "--pairsalvo") { int ps; if (int.TryParse(argv[i + 1], out ps)) PairSalvoTxt = ps; }
            else if (argv[i] == "--salvocatch") { int sc; if (int.TryParse(argv[i + 1], out sc)) SalvoCatchTxt = sc; }
            else if (argv[i] == "--bpre") { int bp; if (int.TryParse(argv[i + 1], out bp)) BpreTxt = bp; }
            else if (argv[i] == "--aoemeteor") { int am; if (int.TryParse(argv[i + 1], out am)) AoeMeteorTxt = am; }
            else if (argv[i] == "--aoerune") { int ar; if (int.TryParse(argv[i + 1], out ar)) AoeRuneTxt = ar; }
        }
        // v113：发布前补的入参校验 —— 日志/APL 不存在时给一行人话，别把 .NET 未处理异常的堆栈甩给用户
        if (!System.IO.File.Exists(log))
        {
            Console.Error.WriteLine("找不到日志文件：" + log);
            Environment.ExitCode = 2;
            return;
        }
        if (apl != "" && !System.IO.File.Exists(apl))
        {
            Console.Error.WriteLine("找不到 APL 文件：" + apl);
            Environment.ExitCode = 3;
            return;
        }
        var cfg = LogParser.ReadApl(apl);
        if (specTxt == "spellslinger" || specTxt == "疾咒" || specTxt == "疾咒奥") cfg.Spec = "spellslinger";
        else if (specTxt != "") cfg.Spec = "sunfury";
        if (orbTxt != "") { var op = orbTxt.Split(','); int om; double orr; if (op.Length >= 2 && int.TryParse(op[0], out om) && double.TryParse(op[1], NumberStyles.Float, CultureInfo.InvariantCulture, out orr)) { cfg.SpOrbMaxCharges = om; cfg.SpOrbRechargeSec = orr; double oc; if (op.Length >= 3 && double.TryParse(op[2], NumberStyles.Float, CultureInfo.InvariantCulture, out oc)) cfg.SpOrbCdr = oc; } }
        if (chainTxt != "") cfg.Chain = chainTxt != "0";
        if (OptTxt >= 0) cfg.Opt = OptTxt;
        if (NearTxt >= 0) cfg.SalvoNear = NearTxt;
        if (ProcTxt >= 0) cfg.ProcLag = ProcTxt;
        if (SalvoLagTxt >= 0) cfg.SalvoLag = SalvoLagTxt;
        if (TolUpTxt >= 0) cfg.TolUp = TolUpTxt;
        if (SelfProcTxt >= 0) cfg.SelfProcPass = SelfProcTxt;
        if (PairSalvoTxt >= 0) cfg.PairSalvo = PairSalvoTxt;
        if (SalvoCatchTxt >= 0) cfg.SalvoCatch = SalvoCatchTxt;
        if (BpreTxt >= 0) cfg.BorderPre = BpreTxt;
        if (SalGraceTxt >= 0) cfg.SalvoGraceMs = SalGraceTxt;
        if (AoeMeteorTxt >= 0) cfg.AoeMeteor = AoeMeteorTxt;
        if (AoeRuneTxt >= 0) cfg.AoeRune = AoeRuneTxt;
        double sv;
        if (surgeTxt != "" && double.TryParse(surgeTxt, System.Globalization.NumberStyles.Float, CultureInfo.InvariantCulture, out sv))
            cfg.SurgeMaxAge = sv;
        List<EncEv> enc; Dictionary<string, int> cnt; Dictionary<string, string> names;
        LogParser.ScanMeta(log, out enc, out cnt, out names);
        string guid = player;
        if (guid == "")
            guid = cnt.OrderByDescending(delegate(KeyValuePair<string, int> kv) { return kv.Value; })
                      .First().Key;
        if (specTxt == "")   // 未显式指定 --spec 时从日志自动识别
        {
            string sd = LogParser.DetectSpec(log, guid);
            if (sd != "") cfg.Spec = sd;
        }
        var pulls = Engine.BuildPulls(enc, minDur);
        PullsStatic = pulls;
        var res = Engine.Analyze(log, guid, pulls, cfg);
        var ign = new HashSet<string>();
        if (ignoreTxt != "")
            foreach (var s in ignoreTxt.Split(new char[] { ',', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries))
                ign.Add(s.Trim().ToUpperInvariant());
        var sb = new StringBuilder();
        sb.AppendLine("pi\tstart\tsec\tsp\texp\ttag\tsalvo\tclear\tclearn\tclearafter\tsoul\tproc\tprocage\tsurgeage\ttotm\tprev\taoe\tpeak\tsalvoafter\tom\tomage\tstate");
        foreach (var r in res.Rows)
        {
            sb.Append(r.Pi).Append('\t')
              .Append(r.Start.ToString("MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append('\t')
              .Append((r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F3", CultureInfo.InvariantCulture)).Append('\t')
              .Append(r.Sp).Append('\t').Append(r.Exp ?? "null").Append('\t')
              .Append(string.IsNullOrEmpty(r.Tag) ? "-" : r.Tag).Append('\t')
              .Append(r.Salvo).Append('\t').Append(r.Clear).Append('\t').Append(r.ClearNow).Append('\t').Append(r.ClearAfter).Append('\t')
              .Append(r.Soul ? 1 : 0).Append('\t').Append(r.Proc ? 1 : 0).Append('\t')
              .Append(r.ProcAge.HasValue ? r.ProcAge.Value.ToString("F2", CultureInfo.InvariantCulture) : "-").Append('\t')
              .Append(r.SurgeAge.HasValue ? r.SurgeAge.Value.ToString("F2", CultureInfo.InvariantCulture) : "-").Append('\t')
              .Append(r.TotmReady ? 1 : 0).Append('\t')
              .Append(r.Prev ?? "-").Append('\t').Append(r.Aoe ? 1 : 0).Append('\t').Append(r.Hits).Append('\t').Append(r.SalvoAfter)
              .Append('\t').Append(r.Om ? 1 : 0).Append('\t')
              .Append(r.OmAge.HasValue ? r.OmAge.Value.ToString("F2", CultureInfo.InvariantCulture) : "-").Append('\t')
              .Append(Engine.StateStr(r)).AppendLine();
        }
        File.WriteAllText(outp, sb.ToString(), new UTF8Encoding(false));
        if (probeOut != "")
        {
            var pb = new StringBuilder("pi\tsec\tsp\texp\tn0\tn20\tn40\tn60\tn80\tn100\tn120\tn140\tn160\tn200\tn250\tn300\tauras\r\n");
            foreach (var r in res.Rows)
            {
                pb.Append(r.Pi).Append('\t')
                  .Append((r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F3", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.Sp).Append('\t').Append(r.Exp ?? "null").Append('\t');
                string[] parts = (r.Probe ?? "").Split('\t');
                string[] exps = parts[0].Split('|');
                for (int i = 0; i < 12; i++)
                    pb.Append(i < exps.Length ? exps[i] : "").Append('\t');
                pb.Append(parts.Length > 1 ? parts[1] : "").Append("\r\n");
            }
            File.WriteAllText(probeOut, pb.ToString(), new UTF8Encoding(false));
        }
        if (aurasOut != "")
        {
            List<Cast> cc; Dictionary<int, List<DateTime>> ss;
            Dictionary<int, List<AuraEv>> aa; Dictionary<int, List<KeyValuePair<DateTime, string>>> dd;
            List<ChgEv> cg;
            LogParser.ScanEvents(log, guid, pulls, out cc, out ss, out aa, out dd, out cg);
            var ab = new StringBuilder();
            ab.AppendLine("id\twhen\tev\tamt");
            foreach (var kv in aa)
            {
                foreach (var e in kv.Value)
                {
                    ab.Append(kv.Key).Append('\t')
                      .Append(e.T.ToString("MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append('\t')
                      .Append(e.Ev).Append('\t').AppendLine(e.Amt.HasValue ? e.Amt.Value.ToString() : "-");
                }
            }
            File.WriteAllText(aurasOut, ab.ToString(), new UTF8Encoding(false));
            foreach (var kv in aa)
                Console.WriteLine("aura {0} = {1}", kv.Key, kv.Value.Count);
        }
        Console.WriteLine("角色 {0}\n战斗 {1} 场 / {2:F0} 秒", names.ContainsKey(guid) ? names[guid] : guid,
            pulls.Count, pulls.Sum(delegate(Pull p) { return p.Dur; }));
        int d2, o2, b2, s2;
        Verdict.Stat(res.Rows, ign, out d2, out o2, out b2, out s2);
        Console.WriteLine("rows={0} dec={1} ok={2} bad={3} ignore={4} rate={5:F2}%",
            res.Rows.Count, d2, o2, b2, s2, Verdict.Rate(o2, d2));
        foreach (var kv in res.Tags)
            Console.WriteLine("  {0,-34} {1}", kv.Key, kv.Value);
        if (devTag != "")
        {
            int dn = 0;
            foreach (var r in res.Rows)
            {
                string dc = Verdict.Code(r);
                if (dc == "" || !dc.StartsWith(devTag)) continue;
                dn++;
                Console.WriteLine("  f{0} {1,7:F2}s {2,-10} exp={3,-10} {4} | {5}",
                    r.Pi, (r.T - PullsStatic[r.Pi].Start).TotalSeconds, r.Sp, r.Exp ?? "-", Engine.StateStr(r), dc);
            }
            Console.WriteLine("devlist {0} n={1}", devTag, dn);
        }
        if (outDir != "")
        {
            var files = Exporter.WriteAll(log, outDir, names.ContainsKey(guid) ? names[guid] : guid,
                guid, cfg, pulls, res, ign, DateTime.Now);
            foreach (var kv in files)
                Console.WriteLine("  {0}: {1}", kv.Key, kv.Value);
        }
    }
}

class DarkPanel : Panel
    {
        public System.Drawing.Color BorderColor = Theme.Line;   // v86：卡片描边可与按钮同色
        public DarkPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Theme.Panel;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.Clear(Theme.Panel);
            using (var p = new Pen(BorderColor))
                e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }



















// 主窗口
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// v44：弹窗（法术列表 / 施法详情）也用同一张天蓝渐变；Form 本身不支持透明背景，用重绘实现
class SkyForm : Form
{
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var r = ClientRectangle;
        if (r.Width <= 0 || r.Height <= 0) { base.OnPaintBackground(e); return; }
        using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(
            new Rectangle(0, 0, r.Width, r.Height), Theme.Sky1, Theme.Sky2,
            System.Drawing.Drawing2D.LinearGradientMode.Vertical))
            e.Graphics.FillRectangle(br, r);
    }
}

class MainForm : Form
{
    // 数据
    string logPath, autoSpecKey = "", aplPath = "";
    Cfg cfg = new Cfg();
    List<EncEv> enc;
    Dictionary<string, int> cnt = new Dictionary<string, int>();
    Dictionary<string, string> names = new Dictionary<string, string>();
    List<string> guids = new List<string>();
    List<Pull> pulls = new List<Pull>();
    Res res;
    string resGuid, resPname = "";
    // 已解析的事件缓存：改边界抖动窗/重算时不必重扫日志
    List<Cast> pcCasts; Dictionary<int, List<DateTime>> pcStarts;
    Dictionary<int, List<AuraEv>> pcAuras;
    Dictionary<int, List<KeyValuePair<DateTime, string>>> pcDmg;
    List<ChgEv> pcChg;   // v94：奥术充能的资源事件缓存（重算判定时一起带上）
    string pcGuid = "", pcPath = "";
    List<Row> viewRows = new List<Row>();
    bool busy, loadingCombo, rendering, seltestPending;
    int lastRenderTick = -100000;   // 自检用：最近一次渲染结束的时刻（TickCount），保证截图抓在渲染之后

    // 控件
    Button btnLog, btnAll;
    Label lblLog, lblStatus, lblVerdict, lblPullHint, lblHint;
    HashSet<string> ignoreSet = new HashSet<string>();
    ComboBox cmb;
    ComboBox cmbSpec;   // S3：循环分支选择（日怒 Sunfury / 疾咒 Spellslinger）
    NumericUpDown numDur;
    SpellCombo cmbSpell;
    string spellFilter = "";
    List<string> spellSel = new List<string>();   // v124：法术筛选多选（空＝全部法术）；spellFilter 只是它的逗号拼串，供日志/导航用
    Form spellPop;                                 // v124：法术多选浮层（CheckedListBox，可连续勾选，不随点击收起）
    CheckedListBox spellList;
    bool spellSync;                                // 浮层里程序改勾选时屏蔽 ItemCheck 回调
    DateTime spellPopShown;
    bool loadingSpell;
    string[] catTagKeys = new string[8];
    string catHead = "偏差分类";   // v66：分类表头第一列的文字（含当前场次范围）
    static readonly string[] SpellKeys = new string[]
    {
        "", "missiles", "prismatic", "barrage", "blast", "pulse", "explosion", "orb", "totm", "surge"
    };
    static readonly string[] SpellLabels = new string[]
    {
        "全部法术", "奥术飞弹", "弹幕", "奥术冲击", "棱彩飞弹", "魔爆术", "奥术宝珠", "大法师之触", "奥术涌动"
    };
    CheckBox chkOnly;
    Label lblPullStat, lblPullCd;
    // v48：右键忽略后保持时间轴视口位置
    int keepScrollIdx = -1;
    int keepScrollUntil = 0;
    Panel cardHost;
    Panel statsBlock;
    TableLayoutPanel leftCol;
    RowStyle catSlot;
    System.Windows.Forms.Timer renderDelay;
    ProgressBar pb;
    DataGridView gridPulls, gridTl;
    DarkPanel catPanel;
    DataGridView gridCat;          // v65：偏差分类改成表格行（可选 / Ctrl 多选 / 右键批量）
    ContextMenuStrip catMenu;      // v65：分类表的右键菜单（每次弹出按当前选中重建）
    int catMenuT0;                 // v91：量右键菜单从重建到弹出的耗时
    int catMouseT0;                // v91：量右键按下到菜单真正画出来的耗时
    bool catPaintLogged;
    Label cardRate, cardDec, cardOk, cardBad, cardBorder, cardPull, cardDeath;
    // v70：只看序列模式（只列场次与时间轴，不显示任何判定结果）
    bool seqOnly;
    Button btnSeq;
    // v75：时间轴定位的「倒退 / 前进」（记录跳到哪一行之前的视图状态）
    Button btnBack, btnFwd;
    List<NavState> navBack = new List<NavState>();
    List<NavState> navFwd = new List<NavState>();
    bool navRestoring;
    string devCtxTag;   // v87：从「偏差明细」窗双击跳转时记下分类，供倒退重开窗用
    Form devForm;       // v88：当前打开着的偏差明细窗（非模态）
    DataGridView devGrid;   // v89：明细窗里的表格，刷新时只换数据不重建窗口
    Label devFoot;          // v89：明细窗底部说明
    string devTag;          // v89：明细窗当前显示的分类 tag
    string devTagOpen;      // v89：当前开着的明细分类（关闭后清空），导航栈据此决定要不要重开
    List<Row> devRows = new List<Row>();   // v89：明细窗当前的行集
    bool devReloading;      // v89：防止刷新时递归触发

    class NavState
    {
        public List<int> Pulls = new List<int>();
        public string Filter = "";
        public bool Only;
        public int Row = -1;
        public int Scroll = -1;
        public string Dev = null;        // v87：这一步是从「偏差明细」窗跳过来的，退回这一步时把窗重新打开
    }

    // WCL 导入
    WclReport wclRep;
    List<WclActor> wclMages = new List<WclActor>();
    List<WclFight> wclFights = new List<WclFight>();
    TextBox txtWcl;    // v63：链接历史走「历史」按钮的下拉菜单
    Panel wclBox;      // v63b：输入框外框（高度跟下面的场次/角色下拉对齐）
    Label lblWclHint;  // v63b：框内灰色说明文字（Label 不可选中，点击即消失）
    bool wclHintClicked;   // v63b：用户已经点进过输入框（说明文字藏起来，清空并离开后再出现）
    Button btnWclHist;
    Button btnWclGet, btnWclRun;
    ComboBox cmbWclFight;
    List<string> wclHist = new List<string>();   // v63：WCL 链接历史（最新在前，最多 30 条）
    string wclLastLink = "";                     // v63：本次正在读的链接，读成功后写进历史
    bool wclMode;      // v33：角色下拉框当前装的是 WCL 报告里的法师（选中即触发场次列表刷新）
    bool wclSynth;     // v51：当前日志是「拉取并分析」拼出来的合成日志（扫描完不要切回本地模式）
    string wclGuid = "";  // v51：合成日志里那个法师的 GUID（WCL 模式下分析直接用它）
    bool wclAuto;


    static readonly object LogLock = new object();

    // v43：整幅窗口背景画成天蓝渐变（控件 BackColor 置透明后就会透出这层）
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var r = ClientRectangle;
        if (r.Width <= 0 || r.Height <= 0) { base.OnPaintBackground(e); return; }
        using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(
            new Rectangle(0, 0, r.Width, r.Height), Theme.Sky1, Theme.Sky2,
            System.Drawing.Drawing2D.LinearGradientMode.Vertical))
            e.Graphics.FillRectangle(br, r);
    }

    public static void Dbg(string msg)
    {
        try
        {
            lock (LogLock)
            {
                string p = Path.Combine(Path.GetTempPath(), "apl_gui.log");
                File.AppendAllText(p, DateTime.Now.ToString("HH:mm:ss.fff") + " [" +
                    Thread.CurrentThread.ManagedThreadId + "] " + msg + "\r\n", Encoding.UTF8);
            }
        }
        catch { }
    }

    public MainForm(string log, string apl)
    {
        try { File.Delete(Path.Combine(Path.GetTempPath(), "apl_gui.log")); } catch { }
        Dbg("ctor log=" + log);
        var swDbg = Stopwatch.StartNew();
        Dbg("dbgprobe1"); Dbg("dbgprobe2"); Dbg("dbgprobe3");
        Dbg("dbg cost avg=" + (swDbg.ElapsedMilliseconds / 3));
        logPath = log;
        // v10：APL 默认文本（43 行）也走一次解析，保证界面显示的阈值与判定用的是同一份
        string aplErr = "";
        cfg = AplDoc.Parse(AplDoc.DefaultText, "内置默认（12.2 新循环）", out aplErr) ?? new Cfg();
        aplPath = "内置默认（12.2 新循环）";
        BuildUi();
        // v115：启动时先读一次 ini，右键「WCL 密钥…」打开的窗才有预填
        WclImport.LoadConfig(Path.GetDirectoryName(Application.ExecutablePath));
        if (!string.IsNullOrEmpty(Program.AplAutoFile) && File.Exists(Program.AplAutoFile))
        {
            string ae = "";
            Cfg ac = AplDoc.Parse(File.ReadAllText(Program.AplAutoFile, Encoding.UTF8), Path.GetFileName(Program.AplAutoFile), out ae);
            if (ac != null) { cfg = ac; Dbg("aplfile ok " + cfg.Src); }
            else Dbg("aplfile fail " + ae.Replace("\n", "  "));
        }
        // --spec：自检时启动就切到疾咒（默认日怒）
        if (Program.SpecAuto != "")
        {
            string sa = Program.SpecAuto.ToLowerInvariant();
            bool spl = sa == "spellslinger" || sa == "spl" || sa == "疾咒";
            loadingCombo = true;
            cmbSpec.SelectedIndex = spl ? 1 : 0;
            loadingCombo = false;
            cfg.Spec = spl ? "spellslinger" : "sunfury";
        }
        if (!string.IsNullOrEmpty(logPath) && File.Exists(logPath)) SetLog(logPath, true);
        if (Program.WclHistAdd != "")
        {
            AddWclHistory(Program.WclHistAdd);
            Dbg("wclhistadd probe " + txtWcl.Text + " items=" + wclHist.Count);
        }
        if (Program.WclAutoLink != "")
        {
            wclAuto = true;
            txtWcl.Text = Program.WclAutoLink;
            Shown += delegate { WclFetch(); };
        }
        // v115 自检：--credwin <png> 直接开凭据窗抓图（不走网络）
        if (Program.CredSnap != "")
            Shown += delegate { BeginInvoke((MethodInvoker)delegate { AskCred(); }); };
    }

    void BuildUi()
    {        Text = Program.AppName + " " + Program.Ver + " · 图形界面";
        BackColor = Theme.Sky1;
        ForeColor = Theme.Fg;
        Font = Theme.Ui;
        ClientSize = new Size(1240, 800);
            MinimumSize = new Size(1260, 700);   // v113：再窄顶部按钮、卡片、偏差分类会互相压字/截断，抬高下限
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;

        // ---------- 顶部 ----------
        // ---------- 顶部（v38：header 统一承载「五行控件」+「整幅统计」，避免两块 Dock=Top 叠序出错） ----------
        var header = new Panel { Dock = DockStyle.Top, Height = 268, BackColor = Color.Transparent };
        header.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Theme.Line))
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };   // v42：功能区与表格之间一条细灰线
        Controls.Add(header);
        var top = new Panel
        {
            Location = new Point(0, 0), Size = new Size(1240, 160), BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        header.Controls.Add(top);

        lblStatus = new Label
        {
            Text = "就绪", ForeColor = Theme.Dim, BackColor = Color.Transparent, Font = Theme.Ui,
            TextAlign = ContentAlignment.MiddleRight, AutoSize = false,
            Size = new Size(520, 20), Location = new Point(700, 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        top.Controls.Add(lblStatus);

        // v37：导入按钮改叫「导入本地日志」；v118：搬到「历史」下边（第二行右侧，与历史同列）
        btnLog = MkButton(top, "导入本地日志", 398, 54, 120, true);   // v92：与「历史」互换位置   // v82：宽度=单个统计卡
        btnLog.Click += delegate { PickLog(); };
        btnWclHist = MkButton(top, "历史", 398, 18, 120, true);          // v92：与「导入本地日志」互换位置   // v82：宽度=单个统计卡   // v63b：同色
        btnWclHist.Click += delegate { ShowWclHistMenu(false); };
        lblLog = new Label
        {
            Text = "未选择日志", ForeColor = Theme.Dim, BackColor = Color.Transparent, Font = Theme.Ui,
            AutoEllipsis = true, AutoSize = false, Size = new Size(520, 20),
            Location = new Point(120, 24), Visible = false
        };

        // v33：APL 只留「导出」按钮，不再显示飞弹/弹幕阈值那串说明；「忽略偏差」与「判定口径」两段说明也一并去掉
        if (Program.IgnoreInit != "")
        {
            var parts = Program.IgnoreInit.ToUpperInvariant().Split(new char[] { ',', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var p in parts) ignoreSet.Add(p);   // 自检/命令行传入的初始忽略项
        }

        // ---------- 分段选择（v38：按钮等宽 96；v39：行首「操作」标签已去掉；v72：导出APL 已移除） ----------
        // v49：两个按钮左移到 x=14 / 114（现在只剩 全选分段 / 只看序列）
        btnAll = MkButton(top, "全选分段", 14, 126, 120, false);   // v81：与「一致率」卡同宽
        btnAll.Click += delegate
        {
            gridPulls.ClearSelection();
            foreach (DataGridViewRow r in gridPulls.Rows) r.Selected = true;
            RenderTimeline();
        };
        // v43：去掉「打开可视化」与「导出报告」；v72：再去掉「导出APL」，这一排只剩 全选分段 / 只看序列（同尺寸 96×26）
        // v70：只看序列 —— 只列场次与时间轴，不做偏差判断（现在紧跟全选分段）
        btnSeq = MkButton(top, "只看序列", 142, 126, 120, false);  // v81：与「施法次数」卡同宽
        btnSeq.Click += delegate { ToggleSeqOnly(); };
        // v75：倒退 / 前进 —— 把时间轴的定位（含场次选择、法术筛选、滚动位置）退回到上一次跳转之前
        // v77：文字改成左右箭头，两键右边缘与上一行「角色」下拉框（x=14、宽 296）的右边缘对齐
        btnBack = MkButton(top, "←", 270, 126, 56, false);       // v81：两箭头落在「一致」卡范围内
        btnBack.Click += delegate { NavGo(-1); };
        btnFwd = MkButton(top, "→", 334, 126, 56, false);
        btnFwd.Click += delegate { NavGo(1); };
        StyleNavBtns();

        // 判定口径固定为 Engine 里的常量（施法前 40 ms ±40 ms 抖动、飞弹 chain=1 合并、节能 0.2 s 滞后），
        // 界面不再提供「预输入 / 抖动 / chain」开关，避免同一次分析出现多套口径。

        // 法术筛选：只看某一类施法的判定结果（v47 搬到「角色」右侧；v48 去掉旁边的「法术」二字；v49 整行左移到 x=314）
        cmbSpell = new SpellCombo
        {
            DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2, ForeColor = Theme.Fg, Font = Theme.Ui,
            Location = new Point(270, 90), Size = new Size(248, 24)
        };
        StyleCombo(cmbSpell);
        UpdateSpellCombo();
        cmbSpell.PopupClick += delegate { ToggleSpellPop(); };
        top.Controls.Add(cmbSpell);

        // v49：去掉「角色」标签，框左移到 x=14，下拉里第一项「角色」作为默认占位
        cmb = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2, ForeColor = Theme.Fg, Font = Theme.Ui,
            Location = new Point(14, 90), Size = new Size(248, 24)
        };
        StyleCombo(cmb);
        cmb.Items.Add("角色");
        cmb.SelectedIndex = 0;
        // v33：角色只有一个下拉框——本地日志与 WCL 报告共用，读报告后箱内换成报告里的法师
        cmb.SelectedIndexChanged += delegate
        {
            if (loadingCombo) return;
            if (wclMode) { WclCharChanged(); return; }
            StartAnalyze(true);
        };
        top.Controls.Add(cmb);

        // v37：去掉「最短场次(s)」选项（内部仍按 30 s 过滤，WCL 导入时自动置 1）
        numDur = new NumericUpDown
        {
            Minimum = 1, Maximum = 900, Value = 30, Increment = 5,
            BackColor = Theme.Panel2, ForeColor = Theme.Fg, Font = Theme.Ui, BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(396, 90), Size = new Size(58, 24), Visible = false
        };
        numDur.ValueChanged += delegate { if (enc != null && !busy) RebuildPulls(); };

        // v47：删掉「开始分析」——导入本地日志后 ScanDone 已经自动分析（StartAnalyze(false)），
        // 这个按钮只剩重复触发的作用。角色下拉切换仍会重新分析。

        chkOnly = new CheckBox
        {
            Text = "只看偏差 ±3 GCD", ForeColor = Theme.Dim, BackColor = Color.Transparent,
            Font = Theme.Ui, AutoSize = true, Location = new Point(526, 92),
            FlatStyle = FlatStyle.Flat
        };
        chkOnly.CheckedChanged += delegate { RenderTimeline(); };
        top.Controls.Add(chkOnly);

        // S3：循环分支选择 —— 日怒（actions.sunfury）/ 疾咒（actions.spellslinger），切换后按新分支重新判定
        cmbSpec = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2, ForeColor = Theme.Fg, Font = Theme.Ui,
            Location = new Point(688, 90), Size = new Size(168, 24)
        };
        StyleCombo(cmbSpec);
        cmbSpec.Items.Add("日怒 Sunfury");
        cmbSpec.Items.Add("疾咒 Spellslinger");
        cmbSpec.SelectedIndex = 0;
        cmbSpec.SelectedIndexChanged += delegate
        {
            if (loadingCombo) return;
            // 手动切换后记住当前日志/角色已选分支，避免自动识别再改回来
            autoSpecKey = logPath + "|" + (wclMode ? wclGuid : (cmb.SelectedIndex >= 1 && cmb.SelectedIndex - 1 < guids.Count ? guids[cmb.SelectedIndex - 1] : ""));
            string sp = cmbSpec.SelectedIndex == 1 ? "spellslinger" : "sunfury";
            if (cfg.Spec == sp) return;
            cfg.Spec = sp;
            Reanalyze();
        };
        top.Controls.Add(cmbSpec);

        // ---------- 第一行：WCL 导入（v37 标签「WCL」；v49 去掉标签，输入框左移到 x=14，按钮 314 / 462） ----------
        // v63：链接输入框默认为空，里面放一段灰色说明文字（Label，不可选中）；点框体就消失。
        // v63b：「历史」按钮移到「导入本地日志」右侧，和前面两个按钮同色；输入框高度对齐下面的场次/角色下拉。
        wclBox = new Panel
        {
            Location = new Point(14, 18), Size = new Size(248, 24),
            BackColor = Theme.Panel2, BorderStyle = BorderStyle.FixedSingle
        };
        txtWcl = new TextBox
        {
            BackColor = Theme.Panel2, ForeColor = Theme.Fg, Font = Theme.Ui, BorderStyle = BorderStyle.None,
            Location = new Point(5, 4), Size = new Size(236, 18)
        };
        lblWclHint = new Label
        {
            Text = "粘贴WCL链接", ForeColor = Theme.Dim, BackColor = Theme.Panel2,
            Font = Theme.Ui, AutoSize = false, Location = new Point(6, 4), Size = new Size(236, 17),
            TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.IBeam
        };
        lblWclHint.Click += delegate { ClickWclBox(); };
        txtWcl.TextChanged += delegate { ShowWclHint(); };
        txtWcl.LostFocus += delegate
        {
            if (txtWcl.Text.Trim() == "") wclHintClicked = false;   // 清空后离开 → 说明文字回来
            ShowWclHint();
        };
        txtWcl.MouseDown += delegate { ClickWclBox(); };
        wclBox.MouseDown += delegate { ClickWclBox(); };
        wclBox.Controls.Add(txtWcl);
        wclBox.Controls.Add(lblWclHint);
        top.Controls.Add(wclBox);
        LoadWclHistory();
        ShowWclHint();
        // 回车直接读，右键可删单条 / 清空
        txtWcl.KeyDown += delegate(object s, KeyEventArgs ke)
        {
            if (ke.KeyCode == Keys.Enter) { ke.SuppressKeyPress = true; if (btnWclGet != null && btnWclGet.Enabled) WclFetch(); }
        };
        txtWcl.MouseUp += delegate(object s, MouseEventArgs me)
        {
            if (me.Button == MouseButtons.Right) ShowWclHistMenu(true);
        };

        btnWclGet = MkButton(top, "读取报告", 270, 18, 120, true);   // v38：与导入本地日志/拉取并分析/开始分析同色
        btnWclGet.Click += delegate { WclFetch(); };
        // v115：右键「读取报告」= 打开凭据窗改/清密钥（没密钥时左键点一次就会自动弹，这个入口是给已配置的人用的）
        var wclMenu = new ContextMenuStrip();
        var miCred = new ToolStripMenuItem("WCL 密钥…");
        miCred.Click += delegate
        {
            string link0 = txtWcl.Text.Trim();
            if (AskCred() == CredResult.Updated && link0.Length >= 8 && !link0.EndsWith("/reports/")) WclFetch();
        };
        wclMenu.Items.Add(miCred);
        btnWclGet.ContextMenuStrip = wclMenu;

        // v37：场次与「拉取并分析」单独一行；v49 去掉「场次」标签，框左移到 x=14，下拉首项「场次」作默认占位
        cmbWclFight = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2, ForeColor = Theme.Fg, Font = Theme.Ui,
            Location = new Point(14, 54), Size = new Size(248, 24)
        };
        StyleCombo(cmbWclFight);
        cmbWclFight.Items.Add("场次");
        cmbWclFight.SelectedIndex = 0;
        top.Controls.Add(cmbWclFight);

        btnWclRun = MkButton(top, "拉取并分析", 270, 54, 120, true);
        btnWclRun.Click += delegate { WclRun(); };

        pb = new ProgressBar
        {
            Dock = DockStyle.Top, Height = 3, Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 26, BackColor = Theme.Panel2, ForeColor = Theme.Acc
        };
        // v43：底部那行「双击时间轴…」说明取消，26 px 高度还给表格
        lblHint = new Label { Text = "", Visible = false, AutoSize = false };
        Controls.Add(pb);
        pb.Visible = false;

        // ---------- 整体统计（v38：卡片 + 统计说明 横跨整幅，放在场次表与时间轴上方） ----------
        statsBlock = new Panel
        {
            Location = new Point(0, 160), Size = new Size(1240, 100), BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        header.Controls.Add(statsBlock);

        // ---------- 主体 ----------
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Vertical,
            SplitterWidth = 8, BackColor = Theme.Bg, BorderStyle = BorderStyle.None,
            // v125：左右两栏宽度固定 —— 左栏 262 对应「场次 + 死亡」两张卡，右栏 270 对应「施法次数」卡左缘，
            // 分隔条不许拖（拖了就对不上上面的卡片），窗口变大只让右栏变宽。
            IsSplitterFixed = true, FixedPanel = FixedPanel.Panel1
        };
        Controls.Add(split);
        split.BringToFront();

        // 左：场次表（占满上部）+ 偏差分类（贴在左下，高度自适应）
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.Transparent, ColumnCount = 1, RowCount = 2 };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        catSlot = new RowStyle(SizeType.Absolute, 220);
        left.RowStyles.Add(catSlot);                                // 偏差分类（高度自适应，贴底）
        leftCol = left;
        split.Panel1.Controls.Add(left);
        lblPullHint = new Label { Text = "", Visible = false, AutoSize = false };   // v35 起标题行取消，仅保留字段供统计命名

        gridPulls = new DataGridView
        {
            Dock = DockStyle.Fill, BackgroundColor = Theme.Panel, BorderStyle = BorderStyle.None,
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, RowHeadersVisible = false,
            MultiSelect = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ScrollBars = ScrollBars.None, ShowCellToolTips = false,
            EnableHeadersVisualStyles = false, ColumnHeadersHeight = 28, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            GridColor = Theme.Line, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal
        };
        gridPulls.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 3, 4, 3);   // v83：表头不继承单元格上下留白
gridPulls.ColumnHeadersDefaultCellStyle.BackColor = Theme.HeadBg;
        gridPulls.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Fg;
        gridPulls.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.HeadBg;
        gridPulls.ColumnHeadersDefaultCellStyle.Font = Theme.UiB;
        gridPulls.DefaultCellStyle.BackColor = Theme.Panel;
        gridPulls.DefaultCellStyle.ForeColor = Theme.Fg;
        gridPulls.DefaultCellStyle.SelectionBackColor = Theme.SelBg;
        gridPulls.DefaultCellStyle.SelectionForeColor = Theme.Fg;
        gridPulls.DefaultCellStyle.Font = Theme.Ui;
        gridPulls.DefaultCellStyle.Padding = new Padding(4, 4, 4, 4);   // v83：上下留白与左右相同
        gridPulls.RowTemplate.Height = 26;
        AddCol(gridPulls, "no", "场", 34, DataGridViewAutoSizeColumnMode.None);
        AddCol(gridPulls, "dur", "时长", 56, DataGridViewAutoSizeColumnMode.None);
        AddCol(gridPulls, "dec", "施法次数", 72, DataGridViewAutoSizeColumnMode.None);
        AddCol(gridPulls, "rate", "一致率", 66, DataGridViewAutoSizeColumnMode.Fill);   // v34：去掉「主要偏差」列
        AlignCol(gridPulls, "no", DataGridViewContentAlignment.MiddleCenter);      // v86：表头与表内同对齐
        AlignCol(gridPulls, "dur", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(gridPulls, "dec", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(gridPulls, "rate", DataGridViewContentAlignment.MiddleCenter);   // v87：一致率列改居中
        gridPulls.CellPainting += PaintHdr;
        foreach (DataGridViewColumn c in gridPulls.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
        gridPulls.SelectionChanged += delegate
        {
            Dbg("pullsel n=" + gridPulls.SelectedRows.Count
                + (gridPulls.SelectedRows.Count > 0 ? " first=" + gridPulls.SelectedRows[0].Index : ""));
            DelayRender();
        };
        gridPulls.CellFormatting += PullCellFormat;
        DoubleBuffer(gridPulls);
        gridPulls.CellPainting += PaintSelBorder;   // v68：选中行加粗边框
        // v85：不再画选中描边，改成字体加粗
        gridPulls.Margin = new Padding(14, 0, 0, 3);   // v84：顶边与 CD 行间距 8   // v81：右缘贴到 310   // v39：左缘与上方标签列 x=14 对齐，顶边与时间轴表头同为 y=3
        left.Controls.Add(gridPulls, 0, 0);
        // v38：ScrollBars=None 时滚轮失效，这里自己滚
        gridPulls.MouseWheel += delegate(object s, MouseEventArgs e)
        {
            if (gridPulls.RowCount <= 1) return;
            int cur = Math.Max(0, gridPulls.FirstDisplayedScrollingRowIndex);
            int vis = Math.Max(1, (gridPulls.ClientSize.Height - gridPulls.ColumnHeadersHeight) / Math.Max(1, gridPulls.RowTemplate.Height));
            int maxFirst = Math.Max(0, gridPulls.RowCount - vis - 1);
            int step = e.Delta > 0 ? -3 : 3;
            int n = Math.Max(0, Math.Min(maxFirst, cur + step));
            if (n != cur) gridPulls.FirstDisplayedScrollingRowIndex = n;
            Dbg("wheel pulls " + cur + "->" + n + " vis=" + vis + " rows=" + gridPulls.RowCount);
        };

        // 选择变化后合并刷新：连续点选/框选时只渲染一次，避免每行都重建时间轴
        renderDelay = new System.Windows.Forms.Timer { Interval = 40 };
        renderDelay.Tick += delegate
        {
            renderDelay.Stop();
            RenderTimeline();
        };

        catPanel = new DarkPanel { Dock = DockStyle.Fill, Margin = new Padding(14, 0, 3, 3) };
        // v66：不再单独画标题行 —— 场次范围直接写进表头第一列「偏差分类（全部 24 场）」，省掉一整行高度
        // v65：偏差分类改成和场次表 / 时间轴同一套「表格行」——左键整行选中、Ctrl 多选、双击定位、右键批量操作
        gridCat = new DataGridView
        {
            Dock = DockStyle.Fill, BackgroundColor = Theme.Panel, BorderStyle = BorderStyle.None,
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, RowHeadersVisible = false,
            MultiSelect = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ScrollBars = ScrollBars.None, ShowCellToolTips = false,   // v66：和场次表一样不要滚动条，滚轮自己滚（见下面 MouseWheel）
            EnableHeadersVisualStyles = false, ColumnHeadersHeight = 26,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            GridColor = Theme.Line, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal
        };
        gridCat.ColumnHeadersDefaultCellStyle.Padding = new Padding(3, 2, 3, 2);   // v86：次数/占比列变窄后表头不再被裁
gridCat.ColumnHeadersDefaultCellStyle.BackColor = Theme.HeadBg;
        gridCat.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Fg;
        gridCat.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.HeadBg;
        gridCat.ColumnHeadersDefaultCellStyle.Font = Theme.Small;   // v86：窄列表头用 8pt，两个字完整显示
        gridCat.DefaultCellStyle.BackColor = Theme.Panel;
        gridCat.DefaultCellStyle.ForeColor = Theme.Fg;
        gridCat.DefaultCellStyle.SelectionBackColor = Theme.SelBg;
        gridCat.DefaultCellStyle.SelectionForeColor = Theme.Fg;
        gridCat.DefaultCellStyle.Font = Theme.Small;
        gridCat.DefaultCellStyle.Padding = new Padding(4, 4, 4, 4);     // v83：上下留白与左右相同
        gridCat.RowTemplate.Height = 24;
        // v66：分类列固定 162 px（= 场次表 场34 + 时长56 + 施法次数72），这样「次数」左侧的竖线正好落在场次表「一致率」的分界上
        AddCol(gridCat, "cat", "偏差分类", 162, DataGridViewAutoSizeColumnMode.None);   // v86：= 场次表 场+时长+施法次数
        AddCol(gridCat, "n", "次数", 43, DataGridViewAutoSizeColumnMode.None);   // v86：与占比等分一致率列
        AddCol(gridCat, "pct", "占比", 43, DataGridViewAutoSizeColumnMode.Fill);
        gridCat.CellPainting += PaintHdr;
        foreach (DataGridViewColumn c in gridCat.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
        AlignCol(gridCat, "cat", DataGridViewContentAlignment.MiddleLeft);     // v86：分类左对齐
        AlignCol(gridCat, "n", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(gridCat, "pct", DataGridViewContentAlignment.MiddleCenter);
        catMenu = new ContextMenuStrip();
        catMenu.ShowImageMargin = false;
        catMenu.Opening += delegate { BuildCatMenu(); };
        // v91：右键不改选中行，导致菜单按「已选中」重建时是空的（第一次点像卡住/没反应）→ 右键先把鼠标下的行选中
        gridCat.CellMouseDown += delegate(object s, DataGridViewCellMouseEventArgs ce)
        {
            if (ce.Button != MouseButtons.Right || ce.RowIndex < 0 || ce.RowIndex >= gridCat.Rows.Count) return;
            if (!gridCat.Rows[ce.RowIndex].Selected)
            {
                gridCat.ClearSelection();
                gridCat.Rows[ce.RowIndex].Selected = true;
                int col = Math.Max(0, Math.Min(ce.ColumnIndex, gridCat.Columns.Count - 1));
                try { gridCat.CurrentCell = gridCat.Rows[ce.RowIndex].Cells[col]; } catch { }
            }
        };
        gridCat.MouseDown += delegate(object s, MouseEventArgs me) { if (me.Button == MouseButtons.Right) catMouseT0 = Environment.TickCount; };
        catMenu.Opened += delegate { Dbg("catmenu opened build=" + (Environment.TickCount - catMenuT0) + " ms click=" + (Environment.TickCount - catMouseT0) + " ms"); };
        catMenu.Paint += delegate { if (catPaintLogged) return; catPaintLogged = true; Dbg("catmenu paint build=" + (Environment.TickCount - catMenuT0) + " ms"); };
        gridCat.ContextMenuStrip = catMenu;
        gridCat.CellFormatting += CatCellFormat;
        // v66：双击某一类 → 时间轴定位（v67 起和统计卡双击同一口径：当前行往后找「下一条」，末尾回卷）
        gridCat.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs ce)
        {
            if (ce.RowIndex < 0) return;
            string tag = Convert.ToString(gridCat.Rows[ce.RowIndex].Tag);
            JumpNextCode(CatCode(tag));   // v67：和统计卡双击一样，找下一条
        };
        // v66：ScrollBars=None 时滚轮同样失效，照场次表的做法自己滚
        gridCat.MouseWheel += delegate(object s, MouseEventArgs me)
        {
            if (gridCat.RowCount <= 1) return;
            int cur = Math.Max(0, gridCat.FirstDisplayedScrollingRowIndex);
            int vis = Math.Max(1, gridCat.ClientSize.Height / Math.Max(1, gridCat.RowTemplate.Height));
            int maxFirst = Math.Max(0, gridCat.RowCount - vis);
            int step = me.Delta > 0 ? -2 : 2;
            int n = Math.Max(0, Math.Min(maxFirst, cur + step));
            if (n != cur) gridCat.FirstDisplayedScrollingRowIndex = n;
        };
        DoubleBuffer(gridCat);
        gridCat.CellPainting += PaintSelBorder;     // v68：选中行加粗边框
        // v85：不再画选中描边，改成字体加粗
        catPanel.Padding = new Padding(0, 0, 0, 0);   // v85：表头加高后不再留底部空白，保证最后一行完整
        catPanel.Controls.Add(gridCat);
        // 左栏：场次表 / 偏差分类（标题已在框内）
        left.Controls.Add(catPanel, 0, 1);
        // 右：摘要 + 时间轴（用 TableLayoutPanel 保证缩放后仍然分三行排布）
        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Color.Transparent, ColumnCount = 1, RowCount = 1
        };
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        split.Panel2.Controls.Add(right);

        // v38：卡片与统计说明移到 statsBlock（两栏上方，横跨整幅）
        var cards = new Panel
        {
            Location = new Point(0, 0), Size = new Size(ClientSize.Width, 72), BackColor = Color.Transparent,   // v119：卡片加高 4 px，给大号数字留出字高
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        cardHost = cards;
        statsBlock.Controls.Add(cards);
        // v110：卡片顺序改为 已选场次 / 死亡 / 施法次数 / 一致 / 偏差 / 边界 / 一致率（七张，120 宽、8 间距）
        cardPull = MkCard(cards, "已选场次", Theme.Fg, 14, 120);
        cardDeath = MkCard(cards, "死亡", Theme.DeathFg, 142, 120);
        cardDec = MkCard(cards, "施法次数", Theme.Fg, 270, 120);
        cardOk = MkCard(cards, "一致", Theme.OkC, 398, 120);
        cardBad = MkCard(cards, "偏差", Theme.Bad, 526, 120);
        cardBorder = MkCard(cards, "边界", Theme.Warn, 654, 120);
        cardRate = MkCard(cards, "一致率", Theme.Acc, 782, 120);
        // v59h：双击「偏差 / 边界」统计卡 → 时间轴定位到下一行该类（走到末尾回到第一条）
        // v111：死亡卡同一套交互（0=偏差 1=边界 2=死亡）
        foreach (Control cardBox in new Control[] { cardBad.Parent, cardBorder.Parent, cardDeath.Parent })
        {
            int kindIdx = cardBox == cardBorder.Parent ? 1 : (cardBox == cardDeath.Parent ? 2 : 0);
            cardBox.Cursor = Cursors.Hand;
            cardBox.DoubleClick += delegate { JumpNextKindAt(kindIdx); };
            foreach (Control cc in cardBox.Controls)
            {
                cc.Cursor = Cursors.Hand;
                cc.DoubleClick += delegate { JumpNextKindAt(kindIdx); };
            }
        }

        lblVerdict = new Label
        {
            Location = new Point(14, 94), Size = new Size(ClientSize.Width - 22, 24), ForeColor = Theme.Dim, BackColor = Color.Transparent,
            Font = Theme.Ui, TextAlign = ContentAlignment.MiddleLeft, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Padding = new Padding(0, 0, 0, 0), Visible = false   // v42：这行说明文字去掉，高度让给表格
        };
        statsBlock.Controls.Add(lblVerdict);
        // 选中单场时的统计：CD 延迟一行（v9 起单独一行）
        lblPullCd = new Label
        {
            Location = new Point(14, 74), Size = new Size(ClientSize.Width - 22, 26), ForeColor = Theme.Dim, BackColor = Color.Transparent,
            Font = Theme.Small, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 0, 0, 0), Visible = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        statsBlock.Controls.Add(lblPullCd);
        lblPullStat = lblPullCd;

        gridTl = new DataGridView
        {
            Dock = DockStyle.Fill, BackgroundColor = Theme.Panel, BorderStyle = BorderStyle.None,
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, RowHeadersVisible = false,
            MultiSelect = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EnableHeadersVisualStyles = false, ColumnHeadersHeight = 28, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            GridColor = Theme.Line, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, ShowCellToolTips = false
        };
        gridTl.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 4, 6, 4);   // v83：表头不继承单元格上下留白
gridTl.ColumnHeadersDefaultCellStyle.BackColor = Theme.HeadBg;
        gridTl.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Fg;
        gridTl.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.HeadBg;
        gridTl.ColumnHeadersDefaultCellStyle.Font = Theme.UiB;
        gridTl.DefaultCellStyle.BackColor = Theme.Panel;
        gridTl.DefaultCellStyle.ForeColor = Theme.Fg;
        gridTl.DefaultCellStyle.SelectionBackColor = Theme.SelBg;
        gridTl.DefaultCellStyle.SelectionForeColor = Theme.Fg;
        gridTl.DefaultCellStyle.Font = Theme.Ui;
        gridTl.DefaultCellStyle.Padding = new Padding(6, 6, 6, 6);       // v83：上下留白与左右相同
        gridTl.RowTemplate.Height = 30;
        AddCol(gridTl, "pull", "场", 40, DataGridViewAutoSizeColumnMode.None);
        AddCol(gridTl, "sec", "秒", 62, DataGridViewAutoSizeColumnMode.None);
        AddCol(gridTl, "cast", "施法", 100, DataGridViewAutoSizeColumnMode.None);
        AddCol(gridTl, "state", "状态", 420, DataGridViewAutoSizeColumnMode.Fill);   // v38：去掉括号里的取值说明
        AddCol(gridTl, "exp", "APL 期望", 110, DataGridViewAutoSizeColumnMode.None);
        AddCol(gridTl, "grade", "判定", 108, DataGridViewAutoSizeColumnMode.None);
        AlignCol(gridTl, "pull", DataGridViewContentAlignment.MiddleCenter);      // v86：表头与表内同对齐
        AlignCol(gridTl, "sec", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(gridTl, "cast", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(gridTl, "state", DataGridViewContentAlignment.MiddleLeft);
        AlignCol(gridTl, "exp", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(gridTl, "grade", DataGridViewContentAlignment.MiddleCenter);
        gridTl.CellPainting += PaintHdr;
        foreach (DataGridViewColumn c in gridTl.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
        gridTl.CellFormatting += TlCellFormat;
        gridTl.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e) { if (e.RowIndex >= 0) ShowDetail(e.RowIndex); };
        // v44：时间轴行右键 → 忽略 / 取消忽略这一类（与左下「偏差分类」共用同一套 ignoreSet）
        gridTl.CellMouseDown += delegate(object s, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.RowIndex >= viewRows.Count) return;
            if (viewRows[e.RowIndex].Sp == "death") return;   // v110：死亡行没有「忽略/取消忽略」这类操作
            Row anchor; int devN;
            var mnu = BuildTlMenuFor(e.RowIndex, out anchor, out devN);
            Dbg("tlmenu open " + Verdict.Code(anchor) + " row=" + e.RowIndex + " dev=" + devN
                + " sel=" + gridTl.SelectedRows.Count + " first=" + mnu.Items[0].Text);
            mnu.Show(gridTl, gridTl.PointToClient(Cursor.Position));
        };
        DoubleBuffer(gridTl);
        gridTl.CellPainting += PaintSelBorder;      // v68：选中行加粗边框
        // v85：不再画选中描边，改成字体加粗
        gridTl.Margin = new Padding(0, 0, 3, 3);       // v84：顶边与 CD 行间距 8      // v81：左缘 314 = 一致卡左缘
        right.Controls.Add(gridTl, 0, 0);

        split.SplitterDistance = 262;   // v84：左栏右缘 262 = 施法次数卡右缘，右栏起点 270 = 一致卡左缘
        split.Panel1MinSize = 240;
        split.Panel2MinSize = 420;
        // v125：任何尺寸变化后再钉一次，防止 SplitContainer 自己按比例微调导致两栏错位
        split.SizeChanged += delegate
        {
            try
            {
                if (split.SplitterDistance != 262 && split.Width > 262 + 420 + split.SplitterWidth)
                    split.SplitterDistance = 262;
            }
            catch { }
        };
    }

    // v59h：统计卡的「偏差 / 边界」双击 → 时间轴从当前行往后找下一条同类，走到末尾回到开场
    // v111：0=偏差 1=边界 2=死亡（时间轴里的紫色阵亡行）
    void JumpNextKindAt(int kind)
    {
        if (viewRows.Count == 0 || gridTl.RowCount == 0) return;
        NavRecord();
        int start = -1;
        try { if (gridTl.CurrentRow != null) start = gridTl.CurrentRow.Index; } catch { }
        int idx = -1;
        for (int k = 1; k <= viewRows.Count; k++)
        {
            int i = (start + k + viewRows.Count) % viewRows.Count;
            var rr = viewRows[i];
            bool hit = kind == 2 ? (rr.Sp == "death")
                : (kind == 1 ? (rr.Exp == "border") : !string.IsNullOrEmpty(Verdict.Code(rr)));
            if (hit) { idx = i; break; }
        }
        if (idx < 0 || idx >= gridTl.RowCount) return;
        // 单场模式下「场」列是隐藏的，CurrentCell 不能落在隐藏列上（否则设置静默失败、光标留在第 0 行）
        int col = 0;
        foreach (DataGridViewColumn dc in gridTl.Columns) { if (dc.Visible) { col = dc.Index; break; } }
        try
        {
            gridTl.CurrentCell = gridTl.Rows[idx].Cells[col];
            gridTl.ClearSelection();
            gridTl.Rows[idx].Selected = true;
            int vis = Math.Max(1, gridTl.DisplayedRowCount(false));
            int first = Math.Max(0, idx - vis / 3);
            first = Math.Min(first, Math.Max(0, gridTl.RowCount - vis));
            gridTl.FirstDisplayedScrollingRowIndex = first;
        }
        catch { }
        gridTl.Focus();
        Dbg("jumpkind kind=" + kind + " from=" + start + " to=" + idx);
    }

    // v61：时间轴右键菜单（多选时对整片偏差行生效）。右键点在已选中的行上 → 保留这片选择；
    // 点中的行本身是「一致」行时，锚点改成这片里的第一条偏差行，否则会只报「没有偏差可忽略」。
    ContextMenuStrip BuildTlMenuFor(int rowIndex, out Row anchor, out int devCount)
    {
        var rr = viewRows[rowIndex];
        var batch = new List<Row>();
        bool clickedSelected = gridTl.Rows[rowIndex].Selected;
        foreach (DataGridViewRow g in gridTl.SelectedRows)
            if (g.Index >= 0 && g.Index < viewRows.Count && Verdict.Code(viewRows[g.Index]) != "")
                batch.Add(viewRows[g.Index]);
        if (!clickedSelected)
        {
            gridTl.ClearSelection();
            gridTl.Rows[rowIndex].Selected = true;
            batch.Clear();
            if (Verdict.Code(rr) != "") batch.Add(rr);
        }
        batch.Sort(delegate(Row a, Row b) { return a.Pi != b.Pi ? a.Pi - b.Pi : a.T.CompareTo(b.T); });
        anchor = Verdict.Code(rr) != "" ? rr : (batch.Count > 0 ? batch[0] : rr);
        devCount = batch.Count;
        var mnu = BuildIgnoreMenu(anchor, "", batch.Count > 1 ? batch : null);
        // v75：正筛着单独一种法术时，右键多一项「定位到该法术（全部法术时间轴）」
        if (!string.IsNullOrEmpty(spellFilter) && rowIndex >= 0 && rowIndex < viewRows.Count)
        {
            var locRow = viewRows[rowIndex];
            var it = new ToolStripMenuItem("定位到该法术（全部法术时间轴）");
            it.Click += delegate { LocateInAllSpells(locRow); };
            mnu.Items.Insert(0, new ToolStripSeparator());
            mnu.Items.Insert(0, it);
        }
        return mnu;
    }

    // 自检用：向场次表某一行发真实鼠标点击（不改前台窗口，只往窗口投递消息）
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    void ClickPullRow(int n)
    {
        var rect = gridPulls.GetCellDisplayRectangle(0, n, false);
        int x = rect.Left + 20, y = rect.Top + rect.Height / 2;
        IntPtr lp = (IntPtr)((y << 16) | (x & 0xFFFF));
        SendMessage(gridPulls.Handle, 0x0201, (IntPtr)1, lp);   // WM_LBUTTONDOWN
        SendMessage(gridPulls.Handle, 0x0202, IntPtr.Zero, lp); // WM_LBUTTONUP
    }

    static Button MkButton(Control parent, string text, int x, int y, int w, bool accent)
    {
        var b = new Button
        {
            Text = text, FlatStyle = FlatStyle.Flat, Location = new Point(x, y),
            Size = new Size(w, 26), Font = Theme.Ui,
            BackColor = accent ? Theme.Acc : Theme.Panel,
            ForeColor = accent ? Color.White : Theme.Fg,
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderColor = accent ? Theme.AccDark : Theme.CtrlLine;
        b.FlatAppearance.MouseOverBackColor = accent ? Theme.AccHover : Theme.HoverBg;
        b.FlatAppearance.MouseDownBackColor = accent ? Theme.AccDark : Theme.DownBg;
        parent.Controls.Add(b);
        return b;
    }

    // v43：下拉框改成自绘（白底 + 1 px 灰边 + 右侧小三角），与 WCL 输入框一个样子
    // v47：自绘必须按 e.Bounds 画——原来固定画在 (0,0) 整块，展开的列表每项都画到顶上，只剩第一项可见
    static void StyleCombo(ComboBox c)
    {
        c.FlatStyle = FlatStyle.Flat;
        c.DrawMode = DrawMode.OwnerDrawFixed;
        c.ItemHeight = 22;
        c.BackColor = Theme.Panel;
        c.DrawItem += ComboDraw;
    }

    static void ComboDraw(object sender, DrawItemEventArgs e)
    {
        var c = (ComboBox)sender;
        var g = e.Graphics;
        bool closed = !c.DroppedDown;   // 未展开时画整块（含边框与三角），展开时只画自己的那一行
        Rectangle r = closed ? new Rectangle(0, 0, c.Width, c.Height) : e.Bounds;
        // v48：展开时鼠标所在（或当前选中）的那一项填蓝，其余仍是白底
        bool hot = !closed && (e.State & (DrawItemState.Selected | DrawItemState.HotLight | DrawItemState.Focus)) != 0;
        using (var b = new SolidBrush(hot ? Theme.ComboHi : Theme.Panel))
            g.FillRectangle(b, r);
        if (closed)
        {
            using (var pen = new Pen(Color.FromArgb(0xa0, 0xa0, 0xa0)))
                g.DrawRectangle(pen, 0, 0, c.Width - 1, c.Height - 1);
        }
        string txt = e.Index >= 0 && e.Index < c.Items.Count ? c.GetItemText(c.Items[e.Index]) : c.Text;
        TextRenderer.DrawText(g, txt, c.Font, new Rectangle(r.Left + 6, r.Top, r.Width - 12, r.Height),
            hot ? Theme.ComboHiFg : Theme.Fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        if (closed)
        {
            int ax = c.Width - 17, ay = c.Height / 2;
            using (var pen = new Pen(Theme.Dim))
            {
                for (int i = 0; i < 4; i++) g.DrawLine(pen, ax + i, ay - 3 + i, ax + 8 - i, ay - 3 + i);
            }
        }
    }

    static Label MkCard(Control parent, string title, Color color, int x, int w)
    {
        var p = new DarkPanel { Location = new Point(x, 0), Size = new Size(w, 72), BorderColor = Theme.CtrlLine };   // v86：描边与「全选分段」按钮同色
        parent.Controls.Add(p);
        // v47：卡片内文字居中；v119：第二行字号 17 pt 行高约 30 px，框加高到 31 px 并把标题上移，避免数字上下被裁
        p.Controls.Add(new Label
        {
            Text = title, ForeColor = Theme.Fg, BackColor = Theme.Panel, Font = Theme.Ui,   // v86：标题与按钮同字号
            AutoSize = false, Size = new Size(w - 2, 19), Location = new Point(1, 6),   // v87：左右各留 1 px，别盖住描边
            TextAlign = ContentAlignment.MiddleCenter
        });
        var v = new Label
        {
            Text = "—", ForeColor = color, BackColor = Theme.Panel, Font = Theme.Big,   // v87：第二行改回上一版大号数字
            AutoSize = false, Size = new Size(w - 2, 34), Location = new Point(1, 25),
            TextAlign = ContentAlignment.MiddleCenter
        };
        p.Controls.Add(v);
        return v;
    }

    static void AddCol(DataGridView g, string name, string header, int w, DataGridViewAutoSizeColumnMode mode)
    {
        g.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = name, HeaderText = header, Width = w, AutoSizeMode = mode,
            MinimumWidth = name == "pull" ? 2 : 30, ReadOnly = true, Resizable = (mode == DataGridViewAutoSizeColumnMode.Fill) ? DataGridViewTriState.True : DataGridViewTriState.False
        });
    }

    static readonly Dictionary<DataGridView, Dictionary<string, DataGridViewContentAlignment>> HdrMap =
        new Dictionary<DataGridView, Dictionary<string, DataGridViewContentAlignment>>();

    static void PaintHdr(object s, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex != -1 || e.ColumnIndex < 0) return;
        var g = (DataGridView)s;
        DataGridViewContentAlignment a = DataGridViewContentAlignment.MiddleLeft;
        Dictionary<string, DataGridViewContentAlignment> m;
        if (HdrMap.TryGetValue(g, out m))
        {
            DataGridViewContentAlignment v;
            if (m.TryGetValue(g.Columns[e.ColumnIndex].Name, out v)) a = v;
        }
        e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border
                             | DataGridViewPaintParts.SelectionBackground);
        Rectangle r = e.CellBounds;
        Padding pd = e.CellStyle.Padding;
        r = new Rectangle(r.X + pd.Left, r.Y + pd.Top, r.Width - pd.Horizontal, r.Height - pd.Vertical);
        var sf = new StringFormat(StringFormatFlags.NoWrap);
        sf.Alignment = a == DataGridViewContentAlignment.MiddleRight ? StringAlignment.Far
                     : (a == DataGridViewContentAlignment.MiddleCenter ? StringAlignment.Center : StringAlignment.Near);
        sf.LineAlignment = StringAlignment.Center;
        sf.Trimming = StringTrimming.EllipsisCharacter;
        using (var br = new SolidBrush(e.CellStyle.ForeColor))
            e.Graphics.DrawString(g.Columns[e.ColumnIndex].HeaderText, e.CellStyle.Font, br, r, sf);
        sf.Dispose();
        e.Handled = true;
    }

    static void AlignCol(DataGridView g, string name, DataGridViewContentAlignment a)
    {
        var c = g.Columns[name];
        if (c == null) return;
        c.DefaultCellStyle.Alignment = a;
        if (!HdrMap.ContainsKey(g)) HdrMap[g] = new Dictionary<string, DataGridViewContentAlignment>();
        HdrMap[g][name] = a;   // v86：表头文字由 PaintHdr 自绘（HeaderCell 的 Style.Alignment 在本程序里不生效）
    }

    static void DoubleBuffer(DataGridView g)
    {
        try
        {
            typeof(DataGridView).GetProperty("DoubleBuffered",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(g, true, null);
        }
        catch { }
    }

    // ---------------- 文件 ----------------
    void PickLog()
    {
        var dir = @"D:\World of Warcraft\_retail_\Logs";
        using (var d = new OpenFileDialog
        {
            Title = "选择战斗日志",
            Filter = "WoW 战斗日志|WoWCombatLog*.txt|文本文件|*.txt|所有文件|*.*",
            InitialDirectory = Directory.Exists(dir) ? dir : ""
        })
        {
            if (d.ShowDialog(this) == DialogResult.OK)
            {
                wclSynth = false;   // v51：手动选本地日志 → 退出 WCL 合成日志语境
                wclGuid = "";
                SetLog(d.FileName, true);
            }
        }
    }

    // ---------------- WCL 导入 ----------------
    // v63：读过的报告链接存到 exe 同目录的 wcl_history.txt（一行一条，最新在前，最多 30 条）。
    // 下次打开程序，输入框下拉里就是这些链接，点一条即填进输入框，右键可删单条或清空。
    string WclHistPath
    {
        get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "wcl_history.txt"); }
    }

    static string NormWclLink(string s)
    {
        s = (s ?? "").Trim();
        int k = s.IndexOf("/reports/", StringComparison.OrdinalIgnoreCase);
        if (k >= 0)
        {
            string code = s.Substring(k + 9).Trim('/');
            int q = code.IndexOfAny(new char[] { '?', '#', '&' });
            if (q >= 0) code = code.Substring(0, q);
            if (code != "") return "https://www.warcraftlogs.com/reports/" + code;
        }
        return s;
    }

    void LoadWclHistory()
    {
        wclHist.Clear();
        try
        {
            if (!File.Exists(WclHistPath)) return;
            foreach (string l in File.ReadAllLines(WclHistPath))
            {
                string s = NormWclLink(l);
                if (s != "" && s != "https://www.warcraftlogs.com/reports/" && !wclHist.Contains(s)) wclHist.Add(s);
            }
        }
        catch (Exception ex) { Dbg("wclhist load fail " + ex.Message); }
    }

    void SaveWclHistory()
    {
        try { File.WriteAllLines(WclHistPath, wclHist.ToArray(), new UTF8Encoding(false)); }
        catch (Exception ex) { Dbg("wclhist save fail " + ex.Message); }
    }

    void FillWclHistory()
    {
        // v63：历史不再塞进输入框，改由「历史」按钮的下拉菜单呈现，这里只做一次自检日志
        Dbg("wclhist loaded n=" + wclHist.Count);
    }

    // v63b：输入框为空且用户还没点进来时，显示灰色说明文字；鼠标一点进来就藏起来，清空并离开后重新出现
    void ShowWclHint()
    {
        if (lblWclHint == null || txtWcl == null) return;
        bool show = txtWcl.Text.Trim() == "" && !wclHintClicked;
        lblWclHint.Visible = show;
        lblWclHint.BackColor = Theme.Panel2;
        if (show) lblWclHint.BringToFront();
    }

    // 用户点了输入框（或点说明文字）→ 说明文字消失，光标落到输入框里
    void ClickWclBox()
    {
        wclHintClicked = true;
        ShowWclHint();
        if (!txtWcl.Focused) txtWcl.Focus();
    }

    // v63：点「历史」（或在输入框右键）弹出链接列表：点一条即填进输入框，末尾可清空
    ContextMenuStrip ShowWclHistMenu(bool fromRightClick)
    {
        var menu = new ContextMenuStrip();
        menu.ShowImageMargin = false;
        if (wclHist.Count == 0)
        {
            var empty = new ToolStripMenuItem("（还没有读到过的报告链接）");
            empty.Enabled = false;
            menu.Items.Add(empty);
        }
        else
        {
            foreach (string s in wclHist)
            {
                string link = s;
                var mi = new ToolStripMenuItem(link);
                mi.Tag = link;
                mi.ToolTipText = "左键填入输入框；右键直接删除这一条";
                mi.Click += delegate { txtWcl.Text = link; WclStatus("已填入历史链接，点「读取报告」"); };
                // v123：右键就地删这一条。系统菜单在右键按下时会自行收起，所以不做二级菜单，
                // 直接把动作做在这个 MouseDown 里 —— 收起菜单 + 删掉点中的那条，一次完成。
                mi.MouseDown += delegate(object s3, MouseEventArgs me)
                {
                    if (me.Button != MouseButtons.Right) return;
                    Dbg("histright 右键，删除 " + link);
                    DeleteWclHistory(link);
                };
                menu.Items.Add(mi);
            }
            menu.Items.Add(new ToolStripSeparator());
            var hint = new ToolStripMenuItem("（在任意一条上点右键＝删除这一条）");
            hint.Enabled = false;
            menu.Items.Add(hint);
        }
        if (fromRightClick)
        {
            string cur = NormWclLink(txtWcl.Text);
            var del = new ToolStripMenuItem("删除这一条链接");
            del.Enabled = wclHist.Contains(cur);
            del.Click += delegate
            {
                wclHist.RemoveAll(delegate(string x) { return x == cur; });
                SaveWclHistory();
                txtWcl.Text = "";
                WclStatus("已删除这条链接的历史记录（剩 " + wclHist.Count + " 条）");
            };
            menu.Items.Add(del);
        }
        var clr = new ToolStripMenuItem("清空历史记录");
        clr.Enabled = wclHist.Count > 0;
        clr.Click += delegate
        {
            wclHist.Clear();
            SaveWclHistory();
            WclStatus("WCL 链接历史已清空");
        };
        menu.Items.Add(clr);
        if (fromRightClick) menu.Show(txtWcl, new Point(0, txtWcl.Height));
        else menu.Show(btnWclHist, new Point(0, btnWclHist.Height));
        return menu;
    }

    // 链接 → 「报告 XXXXXX」短名（只用于状态栏提示，不参与比较）
    string HistShort(string link)
    {
        string s = NormWclLink(link).TrimEnd('/');
        int k = s.LastIndexOf('/');
        string code = k >= 0 ? s.Substring(k + 1) : s;
        if (code.Length > 10) code = code.Substring(0, 10);
        return "报告 " + code;
    }

    // v122：从历史里精确删掉一条（链接归一化后比较），并同步输入框与状态栏
    void DeleteWclHistory(string link)
    {
        string s = NormWclLink(link);
        if (s == "") return;
        int n0 = wclHist.Count;
        wclHist.RemoveAll(delegate(string x) { return NormWclLink(x) == s; });
        SaveWclHistory();
        if (NormWclLink(txtWcl.Text) == s) txtWcl.Text = "";
        WclStatus("已删除 " + HistShort(s) + "（剩 " + wclHist.Count + " 条）");
        Dbg("wclhist del " + s + " " + n0 + "->" + wclHist.Count);
    }

    // v123 自检：--histright <n> 展开历史菜单 → 真发右键消息给第 n 项（就地删）→ 重开菜单截图 → 核对剩余条数
    void StartHistRightTest(string snap, int idx)
    {
        if (wclHist.Count == 0)
        {
            Dbg("histright 无历史可测");
            if (snap != "") { Program.SnapPath = snap; DoSnap(); }
            return;
        }
        var menu = ShowWclHistMenu(false);
        int step = 0;
        var t = new System.Windows.Forms.Timer { Interval = 400 };
        t.Tick += delegate
        {
            try
            {
                if (step == 0)
                {
                    step = 1;
                    int i = Math.Max(0, Math.Min(idx, menu.Items.Count - 1));
                    var it = menu.Items[i] as ToolStripMenuItem;
                    if (it == null || !(it.Tag is string)) { Dbg("histright 第 " + i + " 项不是历史项"); return; }
                    var center = menu.PointToScreen(new Point(it.Bounds.Left + it.Width / 2, it.Bounds.Top + Math.Max(1, it.Bounds.Height / 2)));
                    var cp = menu.PointToClient(center);
                    var lp = (IntPtr)((cp.Y << 16) | (cp.X & 0xFFFF));
                    Dbg("histright 右键 i=" + i + " text=" + it.Text + " cli=" + cp + " 菜单开=" + menu.Visible + " n0=" + wclHist.Count);
                    SendMessage(menu.Handle, 0x0204, (IntPtr)2, lp);   // WM_RBUTTONDOWN
                    Application.DoEvents();
                    SendMessage(menu.Handle, 0x0205, IntPtr.Zero, lp); // WM_RBUTTONUP
                    Application.DoEvents();
                    Dbg("histright 右键后 菜单开=" + menu.Visible + " n=" + wclHist.Count
                        + " 首项=" + (wclHist.Count > 0 ? wclHist[0] : "(空)"));
                    return;
                }
                if (step == 1)
                {
                    step = 2;
                    // 重开菜单，看那条是否真的没了（也给截图留证）
                    menu = ShowWclHistMenu(false);
                    menu.Focus();
                    var it2 = menu.Items.Count > 0 ? menu.Items[0].Text : "";
                    Dbg("histright 重开菜单 items=" + menu.Items.Count + " 首项=" + it2);
                    return;
                }
                if (step == 2)
                {
                    step = 3;
                    if (menu.Visible)
                    {
                        var rc = menu.Bounds; rc.Inflate(8, 8);
                        bool tm = TopMost; TopMost = true; Activate(); Application.DoEvents();
                        using (var b = new Bitmap(rc.Width, rc.Height))
                        {
                            using (var g = Graphics.FromImage(b)) g.CopyFromScreen(rc.Location, Point.Empty, rc.Size);
                            b.Save(snap.Replace(".png", "_histright.png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        TopMost = tm;
                        Dbg("histright 截图 ok 菜单开=" + menu.Visible);
                    }
                    return;
                }
                t.Stop(); t.Dispose();
                try { menu.Close(); } catch { }
                if (snap != "") { Program.SnapPath = snap; DoSnap(); }
            }
            catch (Exception ex) { Dbg("histright fail " + ex.Message); t.Stop(); t.Dispose(); }
        };
        t.Start();
    }

    void AddWclHistory(string link)
    {
        string s = NormWclLink(link);
        if (s == "" || s == "https://www.warcraftlogs.com/reports/") return;
        wclHist.RemoveAll(delegate(string x) { return x == s; });
        wclHist.Insert(0, s);
        while (wclHist.Count > 30) wclHist.RemoveAt(wclHist.Count - 1);
        SaveWclHistory();
        FillWclHistory();
        txtWcl.Text = s;
        Dbg("wclhist add " + s + " n=" + wclHist.Count);
    }

    void WclStatus(string msg)
    {
        Dbg("wcl: " + msg);
        // v34：WCL 行下面那行说明删掉了，WCL 的进度/提示改走右上角那行状态
        if (lblStatus == null) return;
        lblStatus.Text = msg;
        lblStatus.ForeColor = Theme.Dim;
    }

    // v114：WCL 限流退避时，把「等待 N 秒」写到状态栏，避免用户以为卡死
    void HookWclWait()
    {
        WclImport.OnWait = delegate(int s)
        {
            try { Invoke((MethodInvoker)delegate { WclStatus("WCL 限流，等待 " + s + " 秒后重试…"); }); }
            catch { }
        };
    }

    void WclFetch()
    {
        if (busy) return;
        string link = txtWcl.Text.Trim();
        if (link.Length < 8 || link.EndsWith("/reports/"))
        {
            WclStatus("请先粘贴报告链接或报告代码");
            return;
        }
        // v115：缺凭据不再只弹说明，直接在弹窗里填，填完就地写盘继续读
        WclImport.LoadConfig(Path.GetDirectoryName(Application.ExecutablePath));
        if (!WclImport.HasCred)
        {
            CredResult cr = AskCred();
            if (cr != CredResult.Updated)
            {
                WclStatus("未配置 WCL 凭据：无法读取报告");
                return;
            }
            WclImport.LoadConfig(Path.GetDirectoryName(Application.ExecutablePath));
            if (!WclImport.HasCred)
            {
                WclStatus("密钥没能保存下来：请检查程序所在目录是否可写（被系统保护时换个目录）");
                return;
            }
        }
        SetBusy(true, "读取 WCL 报告…");
        wclLastLink = NormWclLink(link);   // v63：读成功后用它写历史
        new Thread(delegate()
        {
            try
            {
                HookWclWait();
                WclImport.LoadConfig(Path.GetDirectoryName(Application.ExecutablePath));
                var rep = WclImport.Fetch(link);
                Invoke((MethodInvoker)delegate { WclLoaded(rep); });
            }
            catch (Exception ex)
            {
                string m = ex.Message;
                Invoke((MethodInvoker)delegate
                {
                    SetBusy(false, "WCL 读取失败");
                    WclStatus(m);
                    // v115/v117：密钥失效（401 拒权、403 无权限）时直接把凭据窗摆出来，改完接着读
                    if ((m.IndexOf("401") >= 0 || m.IndexOf("403") >= 0 || m.IndexOf("拒权") >= 0)
                        && AskCred() == CredResult.Updated) WclFetch();
                });
            }
        }) { IsBackground = true }.Start();
    }

    // v115：「读取报告」发现没有密钥时弹出的凭据窗：可现场填 Client ID / Secret，
    // 「更新密钥」写进 ini 并继续读报告。
    // v116：去掉「清除当前密钥」按钮（要清就手工改 ini），说明改成分步操作。
    // v117：说明按实际文字量量高度、窗口跟着长，绝不压住 / 截断；固定像素布局不跟随 DPI 缩放。
    enum CredResult { Cancel, Updated }

    CredResult AskCred()
    {
        const int padL = 16, fieldX = 112, fieldW = 392, boxW = 488;
        string tipText =
            "① 登录 warcraftlogs.com（要有 WCL 账号，注册免费）\r\n"
          + "② 打开 warcraftlogs.com/api/clients（头像菜单 → Settings → API Clients 也能进）\r\n"
          + "③ 名称随便填，点 Create Client\r\n"
          + "④ 复制 Client ID 和 Client Secret（Secret 只在建好时显示一次，关掉页面就只能重建 client）\r\n"
          + "⑤ 粘贴到下面两项 → 点「更新密钥」，以后读报告直接用，不用再填\r\n"
          + "只分析本地日志不需要凭据；密钥只写进本机 ini，不会随程序外发。";

        var f = new SkyForm
        {
            Text = "WCL 凭据", ClientSize = new Size(520, 320),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedSingle,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            Font = Theme.Ui, Padding = new Padding(0),
            AutoScaleMode = AutoScaleMode.None
        };

        // 按真实字体量一遍，高度取实测值，窗口总高再随内容算——文字不会被下一条控件压住
        Size szTitle = TextRenderer.MeasureText("读取 WCL 报告需要你自己的 API 凭据", Theme.UiB,
                                                new Size(boxW, 0), TextFormatFlags.WordBreak);
        Size szTip = TextRenderer.MeasureText(tipText, Theme.Small,
                                              new Size(boxW, 0), TextFormatFlags.WordBreak);

        var lblTitle = new Label
        {
            Text = "读取 WCL 报告需要你自己的 API 凭据", Location = new Point(padL, 14),
            Size = new Size(boxW, szTitle.Height),
            Font = Theme.UiB, ForeColor = Theme.Fg, BackColor = Color.Transparent
        };
        int yTip = 14 + szTitle.Height + 8;
        var lblTip = new Label
        {
            Text = tipText, Location = new Point(padL, yTip),
            Size = new Size(boxW, szTip.Height + 4),
            Font = Theme.Small, ForeColor = Theme.Dim, BackColor = Color.Transparent
        };
        int y = yTip + szTip.Height + 16;

        var lblId = new Label { Text = "Client ID", Location = new Point(padL, y + 4), AutoSize = true, BackColor = Color.Transparent, ForeColor = Theme.Fg };
        var txtId = new TextBox { Location = new Point(fieldX, y), Size = new Size(fieldW, 24), Font = Theme.Mono, Text = WclImport.ClientId ?? "" };
        y += 36;
        var lblSec = new Label { Text = "Client Secret", Location = new Point(padL, y + 4), AutoSize = true, BackColor = Color.Transparent, ForeColor = Theme.Fg };
        var txtSec = new TextBox { Location = new Point(fieldX, y), Size = new Size(fieldW, 24), Font = Theme.Mono, Text = WclImport.ClientSecret ?? "", UseSystemPasswordChar = true };
        y += 30;
        var chkShow = new CheckBox { Text = "显示密钥", Location = new Point(fieldX, y), AutoSize = true, BackColor = Color.Transparent, ForeColor = Theme.Dim };
        y += 28;

        string iniNow = WclImport.IniPath;
        if (iniNow.Length == 0) iniNow = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "wcl_config.ini");
        var lblPath = new Label
        {
            Text = "写入位置：" + iniNow, Location = new Point(padL, y), Size = new Size(boxW, 18),
            Font = Theme.Small, ForeColor = Theme.Dim, BackColor = Color.Transparent,
            AutoEllipsis = true
        };
        y += 26;

        int btnY = y;
        f.Controls.Add(lblTitle); f.Controls.Add(lblTip);
        f.Controls.Add(lblId); f.Controls.Add(txtId);
        f.Controls.Add(lblSec); f.Controls.Add(txtSec);
        f.Controls.Add(chkShow); f.Controls.Add(lblPath);

        var btnSave = MkButton(f, "更新密钥", 380, btnY, 124, true);
        var btnCancel = MkButton(f, "取消", 300, btnY, 68, false);
        f.ClientSize = new Size(520, btnY + 26 + 16);

        CredResult res = CredResult.Cancel;
        chkShow.CheckedChanged += delegate { txtSec.UseSystemPasswordChar = !chkShow.Checked; };

        btnSave.Click += delegate
        {
            string id = txtId.Text.Trim(), sec = txtSec.Text.Trim();
            if (id.Length == 0 || sec.Length == 0)
            {
                MessageBox.Show(f, "Client ID 和 Client Secret 都要填。", "还差一项", MessageBoxButtons.OK, MessageBoxIcon.Information);
                (id.Length == 0 ? txtId : txtSec).Focus();
                return;
            }
            if (id.IndexOf(' ') >= 0 || sec.IndexOf(' ') >= 0)
            {
                MessageBox.Show(f, "密钥里不该有空格，请检查是否多复制了一段。", "格式看起来不对", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                string p = WclImport.SaveCred(id, sec);
                res = CredResult.Updated;
                WclStatus("密钥已写入 " + p);
                f.DialogResult = DialogResult.OK;
                f.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(f, "写不进 ini：" + ex.Message + "\r\n可以换个目录放程序，或手工新建 wcl_config.ini。", "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        btnCancel.Click += delegate { res = CredResult.Cancel; f.DialogResult = DialogResult.Cancel; f.Close(); };

        f.AcceptButton = btnSave;
        f.CancelButton = btnCancel;
        f.Shown += delegate { if (txtId.Text.Length == 0) txtId.Focus(); else txtSec.Focus(); };

        // 自检：--credwin <png> 时自己抓图后关掉，方便回归截图
        if (Program.CredSnap != "")
        {
            f.Shown += delegate
            {
                var t = new System.Windows.Forms.Timer { Interval = 450 };
                t.Tick += delegate
                {
                    t.Stop();
                    try
                    {
                        using (var bmp = new Bitmap(f.Width, f.Height))
                        {
                            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                            bmp.Save(Program.CredSnap, System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    catch { }
                    f.Close();
                };
                t.Start();
            };
        }

        f.ShowDialog(this);
        return res;
    }

    void WclLoaded(WclReport rep)
    {
        if (wclLastLink != "") { AddWclHistory(wclLastLink); wclLastLink = ""; }
        wclRep = rep;
        wclMages = WclImport.Mages(rep);
        wclFights = new List<WclFight>();
        // v33：报告读取后，顶部那个「角色」下拉框换成报告里的法师
        loadingCombo = true;
        wclMode = true;
        wclSynth = false;   // v51：换报告 → 之前的合成日志语境作废
        wclGuid = "";
        cmb.Items.Clear();
        cmbWclFight.Items.Clear();
        cmb.Items.Add("角色");   // v49：占位项，索引 0
        foreach (var a in wclMages)
            cmb.Items.Add(a.Name + " · " + a.Server + " · " + a.Fights + " 场");
        loadingCombo = false;
        SetBusy(false, "WCL 报告已读取：" + rep.Title + "（" + rep.Fights.Count + " 场 / "
                       + wclMages.Count + " 名法师）");
        if (wclMages.Count == 0)
        {
            cmb.SelectedIndex = 0;
            WclStatus("这份报告里没有法师角色");
            return;
        }
        cmb.SelectedIndex = 1;   // 触发 WclCharChanged（0 是「角色」占位）

        if (wclAuto)
        {
            int ai = Program.WclAutoActor;
            for (int i = 0; i < wclMages.Count; i++)
                if (wclMages[i].Id == ai) { loadingCombo = true; cmb.SelectedIndex = i + 1; loadingCombo = false; WclCharChanged(); break; }
            int fi = 1;   // 0=「场次」占位，1=全部
            if (Program.WclAutoFight > 0)
                for (int i = 0; i < wclFights.Count; i++)
                    if (wclFights[i].Id == Program.WclAutoFight) { fi = i + 2; break; }
            loadingCombo = true; cmbWclFight.SelectedIndex = fi; loadingCombo = false;
            WclRun();
        }
    }

    void WclCharChanged()
    {
        if (!wclMode) return;
        int i = cmb.SelectedIndex - 1;   // v49：索引 0 是「角色」占位
        if (wclRep == null || i < 0 || i >= wclMages.Count) return;
        var a = wclMages[i];
        wclFights = WclImport.FightsOf(wclRep, a);
        cmbWclFight.Items.Clear();
        cmbWclFight.Items.Add("场次");   // v49：占位项，索引 0
        cmbWclFight.Items.Add("全部 " + wclFights.Count + " 场（合并比对）");
        foreach (var f in wclFights)
            cmbWclFight.Items.Add("#" + f.Id + "  " + f.Name + " · " + ((int)f.Dur) + "s"
                                  + (f.Kill ? " · 击杀" : ""));
        // 场次少就默认合并全部，场次多则先选第一场，避免一次拉几十场
        if (wclFights.Count > 30 && cmbWclFight.Items.Count > 2) cmbWclFight.SelectedIndex = 2;
        else cmbWclFight.SelectedIndex = 1;
        WclStatus("已选 " + a.Name + "（" + a.Server + "）：" + wclFights.Count + " 场可分析");
    }

    void WclRun()
    {
        if (busy) return;
        int ci = wclMode ? cmb.SelectedIndex - 1 : -1;   // v49：减掉占位项
        if (wclRep == null || ci < 0 || ci >= wclMages.Count)
        {
            WclStatus("先点「读取报告」并选好角色");
            return;
        }
        var a = wclMages[ci];
        int fi = cmbWclFight.SelectedIndex - 1;   // v49：-1=占位，0=全部，1..=第 n 场
        List<WclFight> sel;
        if (fi < 0) { WclStatus("先在「场次」下拉里选全部或某一战斗"); return; }
        if (fi == 0) sel = wclFights;
        else if (fi - 1 < wclFights.Count) sel = new List<WclFight> { wclFights[fi - 1] };
        else sel = new List<WclFight>();
        if (sel.Count == 0) { WclStatus("没有可分析的场次"); return; }
        if (sel.Count > 20)
        {
            int miss = 0;
            string cache0 = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "wcl_cache");
            foreach (var f in sel)
                if (!WclImport.CacheValid(Path.Combine(cache0, "wcl_" + wclRep.Code + "_f" + f.Id + "_a" + a.Id + WclImport.CacheTag + ".txt"))) miss++;
            if (miss > 20 &&
                MessageBox.Show(this, "要拉取 " + sel.Count + " 场（其中 " + miss + " 场还没缓存，"
                                        + "约 " + (miss * 4) + " 次 API 请求），可能触发 WCL 速率限制并耗时数分钟。\n继续？",
                                "场次较多", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                WclStatus("已取消：建议先选单场，或分几次拉取");
                return;
            }
        }

        SetBusy(true, "拉取 WCL 事件（首次需要下载）…");
        var rep = wclRep;
        var mages = a;
        new Thread(delegate()
        {
            try
            {
                HookWclWait();
                string cache = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "wcl_cache");
                Directory.CreateDirectory(cache);
                var parts = new List<string>();
                int n = sel.Count;
                for (int i = 0; i < n; i++)
                {
                    var f = sel[i];
                    string fp = Path.Combine(cache, "wcl_" + rep.Code + "_f" + f.Id + "_a" + mages.Id + WclImport.CacheTag + ".txt");
                    string tag = "拉取 " + (i + 1) + "/" + n + " · #" + f.Id + " " + f.Name + "…";
                    Invoke((MethodInvoker)delegate { SetBusy(true, tag); });
                    if (!WclImport.CacheValid(fp))
                        WclImport.BuildLog(rep, f, mages, fp, null);
                    parts.Add(fp);
                }
                string shortTag = sel.Count == 1 ? "_f" + sel[0].Id : "_all";
                string outPath = Path.Combine(cache, "wcl_" + rep.Code + "_a" + mages.Id + shortTag + ".txt");
                using (var w = new StreamWriter(outPath, false, new UTF8Encoding(false)))
                {
                    foreach (string p in parts)
                        using (var r = new StreamReader(p, Encoding.UTF8))
                            w.Write(r.ReadToEnd());
                }
                string label = "WCL " + rep.Title + " · " + mages.Name + " · "
                             + (sel.Count == 1 ? "#" + sel[0].Id + " " + sel[0].Name + " " + ((int)sel[0].Dur) + "s"
                                               : "全部 " + sel.Count + " 场");
                // 核心法术计数：非奥术专精时提示，避免界面空白让人困惑
                int core = 0;
                using (var r = new StreamReader(outPath, Encoding.UTF8))
                {
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        if (line.IndexOf("SPELL_CAST_SUCCESS,", StringComparison.Ordinal) < 0) continue;
                        if (line.IndexOf(",5143,", StringComparison.Ordinal) >= 0
                            || line.IndexOf(",44425,", StringComparison.Ordinal) >= 0
                            || line.IndexOf(",30451,", StringComparison.Ordinal) >= 0
                            || line.IndexOf(",1295924,", StringComparison.Ordinal) >= 0) core++;
                    }
                }
                if (core == 0)
                {
                    string msg = "该角色在这几场里没有奥法核心施法（5143/44425/30451/1295924），可能是其他专精或没进入战斗";
                    Invoke((MethodInvoker)delegate { SetBusy(false, "WCL 无可分析施法"); WclStatus(msg); });
                    return;
                }
                Invoke((MethodInvoker)delegate
                {
                    SetBusy(false, "");
                    numDur.Value = 1;
                    wclSynth = true;   // v51：这份日志是 WCL 拼出来的，扫完仍留在 WCL 模式
                    wclGuid = "";
                    SetLog(outPath, true);
                    lblLog.Text = label;
                    lblLog.ForeColor = Theme.Fg;
                });
            }
            catch (Exception ex)
            {
                string m = ex.Message;
                Invoke((MethodInvoker)delegate { SetBusy(false, "WCL 拉取失败"); WclStatus(m); });
            }
        }) { IsBackground = true }.Start();
    }

    void SetLog(string p, bool doScan)
    {
        logPath = p;
        autoSpecKey = "";   // 换日志重新自动识别专精
        pcPath = ""; pcGuid = ""; pcCasts = null; pcChg = null;   // 换日志后旧的事件缓存失效
        lblLog.Text = p;
        lblLog.ForeColor = Theme.Fg;
        res = null;
        viewRows.Clear();
        gridPulls.Rows.Clear();
        gridTl.Rows.Clear();
        FillCats();
        lblVerdict.Text = "";
        cardRate.Text = "—"; cardDec.Text = "—"; cardOk.Text = "—";
        cardBad.Text = "—"; cardBorder.Text = "—"; cardPull.Text = "—";
        if (doScan) BeginScan();
    }

    // ---------------- 扫描 ----------------
    void BeginScan()
    {
        if (busy) return;
        if (!File.Exists(logPath))
        {
            MessageBox.Show(this, "日志文件不存在：\n" + logPath, "找不到日志");
            return;
        }
        Dbg("BeginScan");
        SetBusy(true, "扫描战斗分段与角色…");
        string path = logPath;
        new Thread(delegate()
        {
            try
            {
                var sw = Stopwatch.StartNew();
                List<EncEv> e; Dictionary<string, int> c; Dictionary<string, string> n; Dictionary<string, int> fg;
                LogParser.ScanMeta(path, out e, out c, out n, out fg);
                sw.Stop();
                Invoke((MethodInvoker)delegate { ScanDone(e, c, n, fg, sw.Elapsed.TotalSeconds); });
            }
            catch (Exception ex) { Invoke((MethodInvoker)delegate { Fail(ex.ToString()); }); }
        }) { IsBackground = true }.Start();
    }

    // v99：本地日志的角色下拉改成 WCL 那边的写法「名字 · 服务器 · N 场」。
    // 日志里的名字字段是「寒风法陆-贫瘠之地-CN」，第一个 - 之前是角色名，之后是服务器。
    static string CharLabel(string g, Dictionary<string, string> names, Dictionary<string, int> fights)
    {
        string nm = names.ContainsKey(g) ? names[g] : g;
        string who = nm, srv = "";
        int cut = nm.IndexOf('-');
        if (cut > 0) { who = nm.Substring(0, cut); srv = nm.Substring(cut + 1); }
        int fcn;
        fights.TryGetValue(g, out fcn);
        return srv == "" ? who + " · " + fcn + " 场" : who + " · " + srv + " · " + fcn + " 场";
    }

    void AutoSpec(string guid)
    {
        string key = logPath + "|" + guid;
        if (key == autoSpecKey) return;
        autoSpecKey = key;
        string det = LogParser.DetectSpec(logPath, guid);
        Dbg("autospec " + det + " guid=" + guid);
        if (det == "") return;
        loadingCombo = true;
        cmbSpec.SelectedIndex = det == "spellslinger" ? 1 : 0;
        loadingCombo = false;
        cfg.Spec = det;
    }

    void ScanDone(List<EncEv> e, Dictionary<string, int> c, Dictionary<string, string> n, Dictionary<string, int> fg, double secs)
    {
        Dbg("ScanDone enc=" + e.Count + " chars=" + c.Count);
        enc = e; cnt = c; names = n;
        guids = c.OrderByDescending(delegate(KeyValuePair<string, int> kv) { return kv.Value; })
                 .Select(delegate(KeyValuePair<string, int> kv) { return kv.Key; }).ToList();
        int nStart = e.Count(delegate(EncEv x) { return x.Kind == "ENCOUNTER_START"; });
        // v51：WCL 合成日志扫描完不切回「本地日志」模式——否则角色框换成合成日志里的角色，
        // 场次下拉仍指向报告里的战斗，再点「拉取并分析」就会被当成没读过报告（要求重新读取）。
        if (wclSynth)
        {
            wclGuid = guids.Count > 0 ? guids[0] : "";
            AutoSpec(wclGuid);
            SetBusy(false, "扫描完成（" + secs.ToString("F1") + "s）：" + nStart + " 场战斗记录");
            Dbg("ScanDone wcl synth guid=" + wclGuid + " keep wclMode");
            RebuildPulls();
            StartAnalyze(false);
            // v51 自检：--wclswitch <n> 拉完第一场后自动改选场次下拉第 n 项并再次拉取
            if (Program.WclSwitch >= 0 && !Program.WclSwitchDone)
            {
                Program.WclSwitchDone = true;
                var t = new System.Windows.Forms.Timer { Interval = 600 };
                t.Tick += delegate
                {
                    t.Stop(); t.Dispose();
                    loadingCombo = true;
                    cmbWclFight.SelectedIndex = Math.Min(Program.WclSwitch, cmbWclFight.Items.Count - 1);
                    loadingCombo = false;
                    Dbg("wclswitch fi=" + cmbWclFight.SelectedIndex + " wclMode=" + wclMode);
                    WclRun();
                };
                t.Start();
            }
            return;
        }
        loadingCombo = true;
        wclMode = false;   // 扫描本地日志后，角色框回到"本地日志"模式
        cmb.Items.Clear();
        cmb.Items.Add("角色");   // v49：占位项，索引 0
        foreach (var g in guids)
        {
            cmb.Items.Add(CharLabel(g, names, fg));
        }
        if (cmb.Items.Count > 1) cmb.SelectedIndex = 1;
        else cmb.SelectedIndex = 0;
        loadingCombo = false;
        SetBusy(false, "扫描完成（" + secs.ToString("F1") + "s）：" + nStart + " 场战斗记录，"
                       + (cmb.Items.Count - 1) + " 个奥法角色");
        RebuildPulls();
        if (cmb.Items.Count > 1)
        {
            AutoSpec(guids[0]);
            StartAnalyze(false);
        }
    }

    void RebuildPulls()
    {
        if (enc == null) return;
        Dbg("RebuildPulls minDur=" + numDur.Value);
        pulls = Engine.BuildPulls(enc, (double)numDur.Value);
        Program.PullsStatic = pulls;
        gridPulls.Rows.Clear();
        gridTl.Rows.Clear();
        foreach (var p in pulls)
        {
            gridPulls.Rows.Add((gridPulls.Rows.Count + 1).ToString(),
                ((int)p.Dur).ToString() + "s", "—", "—");
        }
        lblPullHint.Text = pulls.Count > 0
            ? "共 " + pulls.Count + " 场 / " + ((int)pulls.Sum(delegate(Pull p) { return p.Dur; })) + " 秒"
            : "没有满足时长要求的场次";
        if (pulls.Count > 0) SelectPulls(new List<int>());   // v69：读日志后场次表也一行都不选（全部场次视图）
        res = null;
    }

    // ---------------- 分析 ----------------
    void StartAnalyze(bool fromButton)
    {
        if (busy) return;
        string guid;
        if (wclMode)
        {
            // v51：WCL 合成日志扫描完仍留在 WCL 模式，角色下拉指向报告里的法师、场次下拉指向报告里的战斗；
            // 合成日志里只有一个角色（wclGuid），分析直接用它就是
            if (wclGuid == "")
            {
                WclStatus("当前角色列表来自 WCL 报告：请点「拉取并分析」，或先「导入日志…」换回本地日志");
                return;
            }
            guid = wclGuid;
        }
        else
        {
            int idx = cmb.SelectedIndex - 1;   // v49：索引 0 是「角色」占位
            if (idx < 0 || idx >= guids.Count) return;
            guid = guids[idx];
        }
        if (pulls.Count == 0)
        {
            SetBusy(true, "没有战斗分段，按整段分析…");
            string lp = logPath;
            new Thread(delegate()
            {
                try
                {
                    List<Cast> casts; Dictionary<int, List<DateTime>> st;
                    Dictionary<int, List<AuraEv>> au; Dictionary<int, List<KeyValuePair<DateTime, string>>> dg;
                    List<ChgEv> cg;
                    var ps0 = new List<Pull> { new Pull { Start = DateTime.MinValue, End = DateTime.MaxValue, Name = "整段" } };
                    LogParser.ScanEvents(lp, guid, ps0, out casts, out st, out au, out dg, out cg);
                    if (casts.Count == 0) { Invoke((MethodInvoker)delegate { Fail("这个角色没有可用施法记录"); }); return; }
                    var ps = new List<Pull> { new Pull { Start = casts[0].T, End = casts[casts.Count - 1].T, Name = "整段" } };
                    Invoke((MethodInvoker)delegate
                    {
                        pulls = ps; Program.PullsStatic = pulls;
                        gridPulls.Rows.Clear();
                        gridPulls.Rows.Add("1", ((int)ps[0].Dur).ToString() + "s", "—", "—");
                        lblPullHint.Text = "整段 " + ((int)ps[0].Dur) + " 秒";
                        SetBusy(false, "");
                        StartAnalyze(false);
                    });
                }
                catch (Exception ex) { Invoke((MethodInvoker)delegate { Fail(ex.ToString()); }); }
            }) { IsBackground = true }.Start();
            return;
        }

        Dbg("StartAnalyze guid=" + guid + " pulls=" + pulls.Count + " busy=" + busy + " jit=" + Engine.ToleranceMs);
        bool hitCache = pcPath == logPath && pcGuid == guid && pcCasts != null;
        SetBusy(true, hitCache ? "按当前口径重算判定…" : "解析施法 / 光环 / 逐 GCD 判定…");
        var pullsCopy = pulls;
        var cfgCopy = cfg;
        string path = logPath;
        var sw = Stopwatch.StartNew();
        new Thread(delegate()
        {
            try
            {
                Res r;
                if (hitCache)
                {
                    r = Engine.AnalyzeFrom(pcCasts, pcStarts, pcAuras, pcDmg, pullsCopy, cfgCopy, pcChg);
                }
                else
                {
                    List<Cast> casts; Dictionary<int, List<DateTime>> st;
                    Dictionary<int, List<AuraEv>> au; Dictionary<int, List<KeyValuePair<DateTime, string>>> dg;
                    List<ChgEv> cg;
                    LogParser.ScanEvents(path, guid, pullsCopy, out casts, out st, out au, out dg, out cg);
                    r = Engine.AnalyzeFrom(casts, st, au, dg, pullsCopy, cfgCopy, cg);
                    Invoke((MethodInvoker)delegate
                    {
                        pcCasts = casts; pcStarts = st; pcAuras = au; pcDmg = dg; pcChg = cg;
                        pcGuid = guid; pcPath = path;
                    });
                }
                sw.Stop();
                Invoke((MethodInvoker)delegate { AnalyzeDone(r, guid, sw.Elapsed.TotalSeconds); });
            }
            catch (Exception ex) { Invoke((MethodInvoker)delegate { Fail(ex.ToString()); }); }
        }) { IsBackground = true }.Start();
    }

    void AnalyzeDone(Res r, string guid, double secs)
    {
        Dbg("AnalyzeDone rows=" + r.Rows.Count + " dec=" + r.Dec);
        res = r;
        resGuid = guid;
        resPname = names.ContainsKey(guid) ? names[guid] : guid;
        SetBusy(false, "分析完成：" + r.Rows.Count + " 条记录，用时 " + secs.ToString("F1") + "s");
        // v75：换了日志 / 重新分析后，旧的定位历史已对不上新行号
        navBack.Clear();
        navFwd.Clear();
        StyleNavBtns();

        // 填场次表
        var sel = RawSelectedPulls();
        FillPullTable();
        SelectPulls(sel);   // v69：默认一行都不选 → 时间轴按「全部场次」显示，但场次表不高亮
        RenderTimeline();
        FillCats();
        Dbg("verdict=" + lblVerdict.Text + " tlRows=" + gridTl.Rows.Count);
        // 自检：--seq 分析完直接切到「只看序列」
        if (Program.SeqMode)
        {
            Program.SeqMode = false;
            ToggleSeqOnly();
            if (Program.SeqTwice) { Program.SeqTwice = false; ToggleSeqOnly(); }   // --seq2：再切回来验证恢复
            Dbg("seq snap rows=" + gridTl.Rows.Count + " catVis=" + (catPanel != null && catPanel.Visible));
        }

        if (Program.SelAfter != -1 || Program.ClickPull >= 0)
        {
            seltestPending = true;
            int sn = Program.SelAfter, cn = Program.ClickPull;
            Program.SelAfter = -1; Program.ClickPull = -1;
            var t = new System.Windows.Forms.Timer { Interval = 400 };
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                Dbg("seltest start sel=" + sn + " click=" + cn + " rows=" + gridPulls.Rows.Count);
                var swt = Stopwatch.StartNew();
                try
                {
                    if (cn >= 0 && cn < gridPulls.Rows.Count) ClickPullRow(cn);
                    else if (sn == -2)
                    {
                        gridPulls.ClearSelection();
                        foreach (DataGridViewRow grow in gridPulls.Rows) grow.Selected = true;
                    }
                    else if (sn >= 0 && sn < gridPulls.Rows.Count)
                    {
                        gridPulls.ClearSelection();
                        gridPulls.Rows[sn].Selected = true;
                    }
                }
                catch (Exception ex) { Dbg("seltest fail " + ex.Message); }
                Dbg("seltest done ms=" + swt.ElapsedMilliseconds + " tl=" + gridTl.Rows.Count);
                if (Program.SnapPath != "")
                {
                    // 自检：等"最后一次渲染结束 1.2 s"再抓图（--all 会逐行选中触发多次渲染，别抓在半路）
                    int waited = 0;
                    var t2 = new System.Windows.Forms.Timer { Interval = 250 };
                    t2.Tick += delegate
                    {
                        waited += 250;
                        if (Environment.TickCount - lastRenderTick < 1200 && waited < 40000) return;
                        t2.Stop(); t2.Dispose();
                        Dbg("snap wait=" + waited);
                        DoSnap();
                    };
                    t2.Start();
                }
            };
            t.Start();
        }

        if (Program.DevAuto != "")
        {
            string dcode = Program.DevAuto;
            Program.DevAuto = "";
            var drows = res.Rows.Where(delegate(Row dr) { return Verdict.Code(dr) == dcode; })
                                .OrderBy(delegate(Row dr) { return dr.Pi; })
                                .ThenBy(delegate(Row dr) { return dr.T; }).ToList();
            Dbg("devauto code=" + dcode + " n=" + drows.Count);
            if (drows.Count > 0)
            {
                var tgt = drows[Math.Min(10, drows.Count - 1)];
                GotoRow(tgt);
                Dbg("devauto goto pi=" + (tgt.Pi + 1) + " sp=" + tgt.Sp + " idx=" + viewRows.IndexOf(tgt));
            }
        }

        if (Program.SpellAuto != "")
        {
            SetSpellSel(Program.SpellAuto.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            RecomputeAll();
            Dbg("spellauto=" + Program.SpellAuto);
        }
        // v124 自检：--spellcheck 走浮层勾选这条真实路径（SetItemChecked → ItemCheck → ApplySpellChecks）
        if (Program.SpellCheck != "")
        {
            string[] keys0 = Program.SpellCheck.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            Program.SpellCheck = "";
            ShowSpellPop();
            foreach (string k in keys0)
            {
                int ki = Array.IndexOf(SpellKeys, k.Trim());
                if (ki > 0) spellList.SetItemChecked(ki, true);
                Application.DoEvents();
            }
            for (int di = 0; di < 4; di++) Application.DoEvents();
            Dbg("spellcheck 框内=" + cmbSpell.Text + " 筛选=" + spellFilter + " checked=" + spellList.CheckedItems.Count
                + " 行=" + viewRows.Count + " 卡=" + cardRate.Text);
            HideSpellPop();
        }
        if (Program.WclFocusProbe)
        {
            Program.WclFocusProbe = false;
            ClickWclBox();   // 等价于用户点了输入框
            Dbg("wclfocus hintVisible=" + lblWclHint.Visible + " focused=" + txtWcl.Focused);
        }
        // 自检：--tlsec <场:秒[:法术]> 把时间轴滚到那一发并选中（截图用，必须在 DoSnap 之前同步做完）
        if (Program.TlSec != "")
        {
            string ts = Program.TlSec;
            Program.TlSec = "";
            string[] tp = ts.Split(':');
            int tpi; double tsec;
            if (tp.Length >= 2 && int.TryParse(tp[0], out tpi) && double.TryParse(tp[1], out tsec))
            {
                tpi -= 1;
                if (tpi >= 0 && tpi < pulls.Count)
                {
                    SelectPulls(new List<int> { tpi });
                    if (renderDelay != null) renderDelay.Stop();
                    RenderTimeline();
                    string tsp = tp.Length > 2 ? tp[2] : "";
                    int ti = -1;
                    for (int i = 0; i < viewRows.Count; i++)
                    {
                        var vr = viewRows[i];
                        if (vr.Pi != tpi) continue;
                        if (tsp.Length > 0 && vr.Sp != tsp) continue;
                        if (Math.Abs((vr.T - pulls[vr.Pi].Start).TotalSeconds - tsec) < 0.25) { ti = i; break; }
                    }
                    Dbg("tlsec pi=" + (tpi + 1) + " sec=" + tsec + " sp=" + tsp + " idx=" + ti);
                    if (ti >= 0) GotoRow(viewRows[ti]);
                }
            }
        }

        // 自检 v75：连跳两次偏差行 → 倒退一次 → 前进一次（验证历史栈与按钮可用性）
        if (Program.NavTest)
        {
            Program.NavTest = false;
            int n0 = gridTl.CurrentRow != null ? gridTl.CurrentRow.Index : -1;
            JumpNextKindAt(0);
            int n1 = gridTl.CurrentRow != null ? gridTl.CurrentRow.Index : -1;
            JumpNextKindAt(0);
            int n2 = gridTl.CurrentRow != null ? gridTl.CurrentRow.Index : -1;
            btnBack.PerformClick();
            int nb = gridTl.CurrentRow != null ? gridTl.CurrentRow.Index : -1;
            Dbg("navtest jump " + n0 + "->" + n1 + "->" + n2 + " back->" + nb + " backEn=" + btnBack.Enabled + " fwdEn=" + btnFwd.Enabled);
            btnFwd.PerformClick();
            int nf = gridTl.CurrentRow != null ? gridTl.CurrentRow.Index : -1;
            Dbg("navtest fwd->" + nf + " backEn=" + btnBack.Enabled + " fwdEn=" + btnFwd.Enabled);
        }
        // 自检 v75：法术筛选下点时间轴右键的「定位到该法术」，应切回全部法术并仍选中这一发
        if (Program.LocTest)
        {
            Program.LocTest = false;
            if (viewRows.Count > 0)
            {
                Row anc; int devN;
                var mnu = BuildTlMenuFor(0, out anc, out devN);
                for (int mi = 0; mi < mnu.Items.Count; mi++)
                {
                    var it = mnu.Items[mi] as ToolStripMenuItem;
                    if (it == null || !it.Text.StartsWith("定位到该法术")) continue;
                    Dbg("loctest click item=" + mi);
                    it.PerformClick();
                    break;
                }
                Dbg("loctest after filter=" + (spellFilter == "" ? "(全部)" : spellFilter)
                    + " rows=" + viewRows.Count + " cur=" + (gridTl.CurrentRow != null ? gridTl.CurrentRow.Index : -1)
                    + " backEn=" + btnBack.Enabled + " fwdEn=" + btnFwd.Enabled);
            }
        }

        // v122 自检：历史菜单某项上右键 → 「删除这条记录」→ 只删这一条
        if (Program.HistRight >= 0)
        {
            int hn = Program.HistRight;
            Program.HistRight = -1;
            string sp2 = Program.SnapPath;
            Program.SnapPath = "";
            StartHistRightTest(sp2, hn);
            return;
        }

        // v125 自检：--wsize 1520x920 改完窗口尺寸再截图，核对两栏与统计卡是否还对齐
        if (Program.WSize != "")
        {
            string wz = Program.WSize;
            Program.WSize = "";
            string[] wh = wz.Split('x', 'X');
            int ww, hh;
            if (wh.Length == 2 && int.TryParse(wh[0], out ww) && int.TryParse(wh[1], out hh))
            {
                ClientSize = new Size(ww, hh);
                Application.DoEvents();
                Dbg("wsize client=" + ClientSize.Width + "x" + ClientSize.Height
                    + " pulls=" + gridPulls.Left + "," + gridPulls.Top + "+" + gridPulls.Width + "x" + gridPulls.Height
                    + " tl=" + gridTl.Left + "," + gridTl.Top + "+" + gridTl.Width + "x" + gridTl.Height
                    + " cat=" + gridCat.Left + "+" + gridCat.Width);
            }
        }

        if (Program.SnapPath != "" && !seltestPending)
        {
            DoSnap();
        }

        if (Program.DevWin != "")
        {
            string dw = Program.DevWin;
            Program.DevWin = "";
            var t3 = new System.Windows.Forms.Timer { Interval = 1000 };
            t3.Tick += delegate { t3.Stop(); t3.Dispose(); Dbg("devwin open " + dw); ShowDevList(dw); };
            t3.Start();
        }

        if (Program.DetailAt != "")
        {
            string da = Program.DetailAt;
            Program.DetailAt = "";
            var t6 = new System.Windows.Forms.Timer { Interval = 1000 };
            t6.Tick += delegate
            {
                t6.Stop(); t6.Dispose();
                string[] parts = da.Split(':');
                int dpi; double dsec;
                if (parts.Length < 2 || !int.TryParse(parts[0], out dpi) || !double.TryParse(parts[1], out dsec))
                { Dbg("detail bad arg " + da); return; }
                string dsp = parts.Length > 2 ? parts[2] : "";   // 可选：第 3 段限定法术，用于同秒两发（棱彩→弹幕）
                dpi -= 1;   // 命令行里用界面上的场次号（1 基）
                if (dpi < 0 || dpi >= pulls.Count) { Dbg("detail bad pull " + dpi); return; }
                SelectPulls(new List<int> { dpi });
                RenderTimeline();
                int idx = -1;
                for (int i = 0; i < viewRows.Count; i++)
                {
                    var vr = viewRows[i];
                    if (vr.Pi != dpi) continue;
                    if (!string.IsNullOrEmpty(dsp) && vr.Sp != dsp) continue;
                    double s = (vr.T - pulls[vr.Pi].Start).TotalSeconds;
                    if (Math.Abs(s - dsec) < 0.25) { idx = i; break; }
                }
                Dbg("detail open pi=" + (dpi + 1) + " sec=" + dsec + " sp=" + dsp + " idx=" + idx);
                if (idx >= 0) ShowDetail(idx);
            };
            t6.Start();
        }
    }

    string R(Control c)
    {
        if (c == null) return "-";
        Point p = PointToClient(c.PointToScreen(Point.Empty));
        return p.X + "," + p.Y + "+" + c.Width + "x" + c.Height;
    }

    void DoSnap()
    {
        if (Program.SnapPath == "") return;
        string sp = Program.SnapPath;
        Program.SnapPath = "";
        // 自检：--tlsel 的选中是在定时器里做的，截图前先同步落一次，保证截图里能看到多选描边
        if (Program.TlSelFrom >= 0 && gridTl != null && gridTl.RowCount > 0)
        {
            int n = Math.Min(Program.TlSelCount <= 0 ? 1 : Program.TlSelCount,
                            Math.Max(0, gridTl.RowCount - Program.TlSelFrom));
            gridTl.ClearSelection();
            for (int i = 0; i < n; i++) gridTl.Rows[Program.TlSelFrom + i].Selected = true;
            gridTl.FirstDisplayedScrollingRowIndex = Math.Max(0, Program.TlSelFrom - 6);
            Dbg("tlsel snap n=" + n + " sel=" + gridTl.SelectedRows.Count);
        }
        try
        {
            Dbg("geom client=" + ClientSize.Width + "x" + ClientSize.Height
                + " stats=" + statsBlock.Height
                + " gridPulls=" + gridPulls.Top + ".." + (gridPulls.Top + gridPulls.Height)
                + " cat=" + catPanel.Top + ".." + (catPanel.Top + catPanel.Height)
                + " gridTl=" + gridTl.Top + ".." + (gridTl.Top + gridTl.Height));
            Dbg("lay fight=" + R(cmbWclFight) + " cmb=" + R(cmb) + " spell=" + R(cmbSpell) + " wcl=" + R(wclBox)
                + " all=" + R(btnAll) + " seq=" + R(btnSeq) + " back=" + R(btnBack) + " fwd=" + R(btnFwd)
                + " cd=" + R(lblPullCd) + " cards=" + R(cardRate.Parent.Parent)
                + " card1=" + R(cardRate.Parent) + " card6=" + R(cardPull.Parent)
                + " pulls=" + R(gridPulls) + " tl=" + R(gridTl) + " cat=" + R(catPanel));
            Dbg("catgeo gTop=" + gridCat.Top + " panelH=" + catPanel.Height + " pad=" + catPanel.Padding.Top + " h=" + gridCat.Height + " hdr=" + gridCat.ColumnHeadersHeight + " rows=" + gridCat.Rows.Count
                + (gridCat.RowCount > 0 ? " r0=" + gridCat.GetRowDisplayRectangle(0, false).Top + ".." + gridCat.GetRowDisplayRectangle(0, false).Bottom : "")
                + (gridCat.RowCount > 1 ? " rlast=" + gridCat.GetRowDisplayRectangle(gridCat.RowCount - 1, false).Top + ".." + gridCat.GetRowDisplayRectangle(gridCat.RowCount - 1, false).Bottom : ""));
            Dbg("geomx cardsL=" + cardRate.Left + " verdictL=" + lblVerdict.Left + " pullsL=" + gridPulls.Left + " catL=" + catPanel.Left + " spellL=" + cmbSpell.Left + "/" + cmbSpell.Width + " btnAllL=" + btnAll.Left
                + " navR=" + (btnFwd.Left + btnFwd.Width) + " charR=" + (cmb.Left + cmb.Width));
            // 自检：向场次表投递一次 WM_MOUSEWHEEL，验证 ScrollBars=None 下滚轮是否真的滚动，随后复位到首行
            SendMessage(gridPulls.Handle, 0x020A, (IntPtr)(-120 << 16), (IntPtr)((400 << 16) | 500));
            Dbg("wheelrow=" + gridPulls.FirstDisplayedScrollingRowIndex);
            gridPulls.FirstDisplayedScrollingRowIndex = 0;
            var bmp = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
            DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            bmp.Save(sp, System.Drawing.Imaging.ImageFormat.Png);
            Dbg("snap ok " + sp);
            // v63b：同时抓一张真屏截图 —— DrawToBitmap 画不出叠在原生控件上的兄弟控件（例如输入框里的灰色说明文字）
            try
            {
                // 先把窗口顶到最前，避免别名窗口/游戏盖在上面导致截到别人的画面
                bool tm = TopMost;
                TopMost = true;
                Activate();
                Application.DoEvents();
                Thread.Sleep(250);
                var wr = Bounds;
                using (var lb = new Bitmap(wr.Width, wr.Height))
                {
                    using (var lg = Graphics.FromImage(lb)) lg.CopyFromScreen(wr.Location, Point.Empty, wr.Size);
                    lb.Save(sp.Replace(".png", "_live.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                TopMost = tm;
                Dbg("snap live ok");
            }
            catch (Exception lx) { Dbg("snap live fail " + lx.Message); }
            // v47 自检：展开某个下拉（spell/char/fight）并截屏，验证自绘列表每一项都能画出来
            // v63 自检：`--combodrop wcl` 截「历史」按钮的链接菜单
            if (Program.ComboDrop != "")
            {
                string cd0 = Program.ComboDrop;
                Program.ComboDrop = "";
                if (cd0 == "wcl")
                {
                    ShowWclHistMenu(false);
                    var hdrag = new System.Windows.Forms.Timer { Interval = 400 };
                    hdrag.Tick += delegate
                    {
                        hdrag.Stop(); hdrag.Dispose();
                        try
                        {
                            bool htm = TopMost; TopMost = true; Activate(); Application.DoEvents();
                            var hrc = new Rectangle(btnWclHist.PointToScreen(new Point(14, 26)), new Size(430, 220));
                            using (var hb = new Bitmap(hrc.Width, hrc.Height))
                            {
                                using (var hg = Graphics.FromImage(hb)) hg.CopyFromScreen(hrc.Location, Point.Empty, hrc.Size);
                                hb.Save(sp.Replace(".png", "_drop.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            Dbg("wclhistmenu ok n=" + wclHist.Count);
                            TopMost = htm;
                        }
                        catch (Exception hx) { Dbg("wclhistmenu fail " + hx.Message); }
                        foreach (Form f in Application.OpenForms) { }
                        SendKeys.SendWait("{ESC}");
                    };
                    hdrag.Start();
                    return;
                }
                // v124：法术框弹的是多选浮层，单独截它的范围（走真实路径：往框上发一次左键，观察是否被接管）
                if (cd0 == "spell")
                {
                    var lpz = (IntPtr)((12 << 16) | 40);
                    SendMessage(cmbSpell.Handle, 0x0201, (IntPtr)1, lpz);   // WM_LBUTTONDOWN
                    SendMessage(cmbSpell.Handle, 0x0202, IntPtr.Zero, lpz); // WM_LBUTTONUP
                    var spt = new System.Windows.Forms.Timer { Interval = 700 };
                    spt.Tick += delegate
                    {
                        spt.Stop(); spt.Dispose();
                        try
                        {
                            if (spellPop == null || !spellPop.Visible) { Dbg("combodrop spell 浮层没开"); return; }
                            var src2 = spellPop.Bounds; src2.Inflate(6, 6);
                            using (var bmp3 = new Bitmap(src2.Width, src2.Height))
                            {
                                using (var g3 = Graphics.FromImage(bmp3)) g3.CopyFromScreen(src2.Location, Point.Empty, src2.Size);
                                bmp3.Save(sp.Replace(".png", "_drop.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            Dbg("combodrop spell ok items=" + spellList.Items.Count + " checked=" + spellList.CheckedItems.Count);
                        }
                        catch (Exception ex3) { Dbg("combodrop spell fail " + ex3.Message); }
                        HideSpellPop();
                    };
                    spt.Start();
                    return;
                }
                ComboBox cc = cd0 == "spell" ? cmbSpell : (cd0 == "char" ? cmb : cmbWclFight);
                if (!cc.Visible || cc.Items.Count == 0) Dbg("combodrop skip " + cd0);
                else
                {
                    cc.DroppedDown = true;
                    var drag = new System.Windows.Forms.Timer { Interval = 400 };
                    drag.Tick += delegate
                    {
                        drag.Stop(); drag.Dispose();
                        try
                        {
                            var rc = new Rectangle(cc.PointToScreen(Point.Empty), new Size(cc.Width, 260));
                            using (var bmp2 = new Bitmap(rc.Width, rc.Height))
                            {
                                using (var g2 = Graphics.FromImage(bmp2))
                                    g2.CopyFromScreen(rc.Location, Point.Empty, rc.Size);
                                bmp2.Save(sp.Replace(".png", "_drop.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            Dbg("combodrop ok " + cd0 + " items=" + cc.Items.Count);
                        }
                        catch (Exception ex2) { Dbg("combodrop fail " + ex2.Message); }
                        cc.DroppedDown = false;
                    };
                    drag.Start();
                }
            }
        }
        catch (Exception ex) { Dbg("snap fail " + ex.Message); }
    }

    void SetBusy(bool b, string msg)
    {
        busy = b;

        numDur.Enabled = !b;
        cmb.Enabled = !b;
        pb.Visible = b;
        if (b) pb.Style = ProgressBarStyle.Marquee;
        if (msg != null) { lblStatus.Text = msg; lblStatus.ForeColor = b ? Theme.Acc : Theme.Dim; }
    }

    void Fail(string tb)
    {
        Dbg("Fail: " + tb.Replace("\n", " | ").Replace("\r", ""));
        SetBusy(false, "出错");
        lblStatus.ForeColor = Theme.Bad;
        MessageBox.Show(this, tb.Length > 1600 ? tb.Substring(tb.Length - 1600) : tb, "出错了");
    }

    // ---------------- 选择 / 渲染 ----------------
    // 真正被选中的行（不含「空选 = 全部」的兜底），重建表格前用来记住用户的选择
    List<int> RawSelectedPulls()
    {
        var list = new List<int>();
        if (gridPulls.Rows.Count == 0) return list;
        foreach (DataGridViewRow r in gridPulls.SelectedRows) list.Add(r.Index);
        list.Sort();
        return list;
    }

    List<int> SelectedPulls()
    {
        var list = RawSelectedPulls();
        // v69：场次表默认不选中任何一行 —— 没有选中就按「全部场次」处理（时间轴/卡片/分类都按全场算）
        if (list.Count == 0)
            for (int i = 0; i < gridPulls.Rows.Count; i++) list.Add(i);
        return list;
    }

    void SelectPulls(List<int> idx)
    {
        gridPulls.ClearSelection();
        foreach (var i in idx)
            if (i >= 0 && i < gridPulls.Rows.Count) gridPulls.Rows[i].Selected = true;
        // v69：没有要选的行时把当前单元格也清掉，别留第一行的焦点框
        if (idx.Count == 0 && gridPulls.Rows.Count > 0) { try { gridPulls.CurrentCell = null; } catch { } }
    }

    void PullCellFormat(object s, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || res == null) return;
        if (gridPulls.Rows[e.RowIndex].Selected) { e.CellStyle.Font = Theme.UiB; return; }   // v85：选中行只用加粗字体，不描边
        var st = e.CellStyle;                               // 只改本次绘制的样式对象
        st.BackColor = Theme.Panel;
        st.ForeColor = Theme.Fg;
        if (seqOnly) { if (e.ColumnIndex == 3) st.ForeColor = Theme.Dim; return; }   // v70：只看序列时一致率「—」褪色
        if (e.ColumnIndex == 3 && e.Value != null)
        {
            double v;
            string t = e.Value.ToString().TrimEnd('%');
            if (double.TryParse(t, out v))
                st.ForeColor = v < 85 ? Theme.Bad : (v < 92 ? Theme.Warn : Theme.OkC);
        }
    }

    void TlCellFormat(object s, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= viewRows.Count || e.ColumnIndex < 0) return;
        bool sel = gridTl.Rows[e.RowIndex].Selected;
        var r = viewRows[e.RowIndex];
        var st = e.CellStyle;                            // 只改本次绘制的样式对象，绝不能去改 cell.Style
        st.BackColor = Theme.Panel;
        st.ForeColor = Theme.Fg;
        if (sel) st.Font = Theme.UiB;
        if (r.Sp == "death")   // v110：死亡行整体紫色填充
        {
            st.BackColor = Theme.DeathBg;
            // v112：期望 / 判定两列的「—」用正文深色，别跟紫底混在一起看不出字
            st.ForeColor = e.ColumnIndex >= 4 ? Theme.Fg : Theme.DeathFg;
            if (sel) { st.SelectionBackColor = st.BackColor; st.SelectionForeColor = st.ForeColor; }
            if (e.ColumnIndex == 0) st.Font = Theme.UiB;
            return;
        }
        if (Verdict.Ignored(r, ignoreSet))
        {
            st.ForeColor = Theme.NaFg;
            if (sel) st.SelectionForeColor = Theme.NaFg;
            if (e.ColumnIndex == 0) st.Font = Theme.UiB;
            return;
        }
        // v93：只看序列（不做判定）时，时间轴不再按判定着色，保留忽略置灰与选中加粗
        if (seqOnly) { if (e.ColumnIndex == 0) st.Font = Theme.UiB; return; }
        if (r.Grade == "bad")
        {
            st.BackColor = Theme.BadBg;
            st.ForeColor = e.ColumnIndex == 0 ? Theme.Bad : Theme.BadFg;
            if (sel) { st.SelectionBackColor = st.BackColor; st.SelectionForeColor = st.ForeColor; }
        }
        else if (r.Grade == "border")
        {
            st.BackColor = Theme.BorderBg;
            st.ForeColor = Theme.BorderFg;
            if (sel) { st.SelectionBackColor = st.BackColor; st.SelectionForeColor = st.ForeColor; }
        }
        else if (r.Grade == "chain")
        {
            st.ForeColor = Theme.NaFg;   // 链延续：不重复计分，压暗显示
            if (sel) st.SelectionForeColor = Theme.NaFg;
        }
        else if (r.Grade == "na")
        {
            st.ForeColor = Theme.NaFg;
            if (sel) st.SelectionForeColor = Theme.NaFg;
        }
        if (e.ColumnIndex == 0) st.Font = Theme.UiB;
    }

    // ---------------- 忽略 / 统计 ----------------
    // v44：右键「忽略」菜单（时间轴与双击分类后的法术列表共用；note 用来补一句作用范围）
    // v45：菜单改成两条——只忽略这一行（默认，分母只减 1）/ 忽略整类（与左下分类同一套 ignoreSet）
    // v48：已忽略的行直接显示「取消忽略」，另加「取消全部忽略」
    ContextMenuStrip BuildIgnoreMenu(Row r, string note)
    {
        return BuildIgnoreMenu(r, note, null);
    }

    // v61：多选版 —— batch 里是当前时间轴选中的同一批偏差行，忽略/取消忽略对整批生效
    ContextMenuStrip BuildIgnoreMenu(Row r, string note, List<Row> batch)
    {
        var mnu = new ContextMenuStrip();
        string code = Verdict.Code(r);
        string key = Verdict.RowKey(r);
        bool ignRow = Verdict.RowSet.Contains(key);
        bool ignCls = code != "" && ignoreSet.Contains(code);
        bool many = batch != null && batch.Count > 1;
        bool allIgn = many;
        if (many)
        {
            foreach (Row x in batch) if (!Verdict.RowSet.Contains(Verdict.RowKey(x))) { allIgn = false; break; }
        }
        if (code == "")
        {
            var mi0 = new ToolStripMenuItem("该行判定为「" + Engine.GradeTxt(r) + "」，没有偏差可忽略");
            mi0.Enabled = false;
            mnu.Items.Add(mi0);
            AddClearAllItem(mnu);
            return mnu;
        }
        double sec = (r.T - pulls[r.Pi].Start).TotalSeconds;
        string where = "（第 " + (r.Pi + 1) + " 场 " + sec.ToString("F1") + "s）" + note;
        var miRow = many
            ? new ToolStripMenuItem((allIgn ? "取消忽略所选的 " : "忽略所选的 ") + batch.Count + " 行" + where)
            : (ignRow ? new ToolStripMenuItem("取消忽略这一行" + where)
                      : new ToolStripMenuItem("忽略这一行" + where));
        if (many)
        {
            miRow.Click += delegate { ToggleIgnoreRows(batch); };
        }
        else if (ignCls && !ignRow)
        {
            miRow.Text = "本类已整类忽略（先取消整类再单行忽略）";
            miRow.Enabled = false;
        }
        else miRow.Click += delegate { ToggleIgnoreRow(r); };
        mnu.Items.Add(miRow);

        int n = 0;
        for (int i = 0; i < res.Rows.Count; i++) if (Verdict.Code(res.Rows[i]) == code) n++;
        var miCls = new ToolStripMenuItem((ignCls ? "取消忽略整类 " : "忽略整类 ") + code + "（共 " + n + " 次）");
        if (ignRow && !ignCls) { miCls.Text = "忽略整类 " + code + "（共 " + n + " 次，含已忽略的单行）"; }
        miCls.Click += delegate { ToggleIgnore(code); };
        mnu.Items.Add(miCls);
        AddClearAllItem(mnu);
        return mnu;
    }

    // v48：「取消全部忽略」——整类与单行一起清掉；没有任何忽略时不出这一条
    void AddClearAllItem(ContextMenuStrip mnu)
    {
        if (ignoreSet.Count == 0 && Verdict.RowSet.Count == 0) return;
        var m = new ToolStripMenuItem("取消全部忽略（" + ignoreSet.Count + " 类 · "
            + Verdict.RowSet.Count + " 行）");
        m.Click += delegate { ClearAllIgnores(); };
        mnu.Items.Add(new ToolStripSeparator());
        mnu.Items.Add(m);
    }

    void ClearAllIgnores()
    {
        ignoreSet.Clear();
        Verdict.RowSet.Clear();
        Dbg("ignore clear all");
        RecomputeAll();
    }

    // v45：只忽略这一行（按 场次+时刻+法术+期望 记，重新导入同一份日志仍认得）
    void ToggleIgnoreRow(Row r)
    {
        string k = Verdict.RowKey(r);
        bool on;
        if (Verdict.RowSet.Contains(k)) { Verdict.RowSet.Remove(k); on = false; }
        else { Verdict.RowSet.Add(k); on = true; }
        Dbg("ignore row " + Verdict.Code(r) + " " + k + " -> " + (on ? "on" : "off")
            + " rows=" + Verdict.RowSet.Count);
        RecomputeAll();
    }

    // v61：一整批选中行一起忽略 / 取消忽略（全都没忽略时一起加，否则一起撤）
    void ToggleIgnoreRows(List<Row> rows)
    {
        if (rows == null || rows.Count == 0) return;
        bool anyOff = false;
        foreach (Row x in rows) if (!Verdict.RowSet.Contains(Verdict.RowKey(x))) { anyOff = true; break; }
        foreach (Row x in rows)
        {
            string k = Verdict.RowKey(x);
            if (anyOff) Verdict.RowSet.Add(k); else Verdict.RowSet.Remove(k);
        }
        Dbg("ignore rows n=" + rows.Count + " on=" + (anyOff ? 1 : 0) + " total=" + Verdict.RowSet.Count);
        RecomputeAll();
    }

    // v10：忽略集合直接由 ignoreSet 维护（右键菜单增删），不再从勾选框同步
    void SyncIgnore() { }

    void ToggleIgnore(string code)
    {
        if (string.IsNullOrEmpty(code)) return;
        if (ignoreSet.Contains(code)) ignoreSet.Remove(code); else ignoreSet.Add(code);
        Dbg("ignore toggle " + code + " -> " + (ignoreSet.Contains(code) ? "on" : "off"));
        RecomputeAll();
    }

    // v40：卡片只统计「已选场次」，不再给全日志合计
    // v70：只看序列开关
    void ToggleSeqOnly()
    {
        seqOnly = !seqOnly;
        StyleSeqBtn();
        if (res != null)
        {
            var sel = RawSelectedPulls();   // v70：切模式时保持原来的选场，别退回默认第一场
            FillPullTable();
            SelectPulls(sel);
            RenderTimeline();
            FillCats();
        }
        Dbg("seqonly=" + seqOnly);
    }

    void StyleSeqBtn()
    {
        if (btnSeq == null) return;
        btnSeq.BackColor = seqOnly ? Theme.Acc : Theme.Panel;
        btnSeq.ForeColor = seqOnly ? Color.White : Theme.Fg;
        btnSeq.FlatAppearance.BorderColor = seqOnly ? Theme.AccDark : Theme.CtrlLine;
        btnSeq.FlatAppearance.MouseOverBackColor = seqOnly ? Theme.AccHover : Theme.HoverBg;
    }

    void FillCards(List<int> sel)
    {
        if (res == null) return;
        SyncIgnore();
        if (sel == null || sel.Count == 0)
        {
            cardRate.Text = "—"; cardDec.Text = "—"; cardOk.Text = "—";
            cardBad.Text = "—"; cardBorder.Text = "—"; cardPull.Text = "—"; cardDeath.Text = "—";
            Text = Program.AppName + " " + Program.Ver;
            return;
        }
        var rows = ApplySpell(res.Rows.Where(delegate(Row r) { return sel.Contains(r.Pi); }).ToList());
        // v110：所选场次里的角色阵亡次数（只数落在场次时间窗内的）
        int deaths = 0;
        foreach (int pi in sel) deaths += DeathsInPull(pi);
        cardDeath.Text = deaths.ToString();
        int dec, ok, bad, skip;
        Verdict.Stat(rows, ignoreSet, out dec, out ok, out bad, out skip);
        int bor = rows.Count(delegate(Row r) { return r.Exp == "border"; });
        if (seqOnly)
        {
            // v70：只看序列 —— 只留施法次数与已选场次，判定类数字全部显示「—」并褪色
            cardDec.Text = dec.ToString();
            cardRate.Text = "—"; cardOk.Text = "—"; cardBad.Text = "—"; cardBorder.Text = "—";
            cardRate.ForeColor = Theme.Dim; cardOk.ForeColor = Theme.Dim;
            cardBad.ForeColor = Theme.Dim; cardBorder.ForeColor = Theme.Dim;
            Text = Program.AppName + " " + Program.Ver + " · 只看序列";
            return;
        }
        cardRate.ForeColor = Theme.Acc; cardOk.ForeColor = Theme.OkC;
        cardBad.ForeColor = Theme.Bad; cardBorder.ForeColor = Theme.Warn;
        cardRate.Text = Verdict.Rate(ok, dec).ToString("F2") + "%";
        cardDec.Text = dec.ToString();
        cardOk.Text = ok.ToString();
        cardBad.Text = bad.ToString();
        cardBorder.Text = bor.ToString();
        Text = Program.AppName + " " + Program.Ver + " · " + cardRate.Text + " · " + ok + "/" + dec;
    }

    List<Row> ApplySpell(List<Row> src)
    {
        if (spellSel.Count == 0) return src;
        return src.Where(delegate(Row r) { return spellSel.Contains(r.Sp); }).ToList();
    }

    // ===== v124：法术多选 =====
    string SpellLabelOf(string key)
    {
        int i = Array.IndexOf(SpellKeys, key);
        return i > 0 && i < SpellLabels.Length ? SpellLabels[i] : key;
    }

    string SpellSelText()
    {
        if (spellSel.Count == 0) return "全部法术";
        if (spellSel.Count == 1) return SpellLabelOf(spellSel[0]);
        string a = SpellLabelOf(spellSel[0]), b = SpellLabelOf(spellSel[1]);
        return spellSel.Count == 2 ? a + "、" + b : a + "、" + b + " 等 " + spellSel.Count + " 种";
    }

    // 下拉框本身只显示一行摘要（"全部法术" / "奥术飞弹" / "奥术飞弹、奥术弹幕" / "… 等 N 种"）
    void UpdateSpellCombo()
    {
        loadingSpell = true;
        cmbSpell.Items.Clear();
        cmbSpell.Items.Add(SpellSelText());
        cmbSpell.SelectedIndex = 0;
        loadingSpell = false;
        SyncSpellList();
    }

    // 唯一入口：改筛选集合（空＝全部），顺手刷新框里的文字与浮层勾选
    void SetSpellSel(IEnumerable<string> keys)
    {
        var list = new List<string>();
        if (keys != null)
            foreach (string k in keys)
            {
                string kk = (k ?? "").Trim();
                if (kk == "" || Array.IndexOf(SpellKeys, kk) <= 0 || list.Contains(kk)) continue;
                list.Add(kk);
            }
        spellSel = list;
        spellFilter = string.Join(",", spellSel.ToArray());
        UpdateSpellCombo();
        Dbg("spellFilter=" + (spellFilter == "" ? "(全部)" : spellFilter));
    }

    // 点一下法术框（透明层接的点击）：已开着就收起，没开就弹出来
    void ToggleSpellPop()
    {
        if (spellPop != null && spellPop.Visible) { HideSpellPop(); return; }
        var tm = new System.Windows.Forms.Timer { Interval = 10 };
        tm.Tick += delegate { tm.Stop(); tm.Dispose(); ShowSpellPop(); };
        tm.Start();
    }

    void EnsureSpellPop()
    {
        if (spellPop != null) return;
        spellPop = new Form
        {
            FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual, BackColor = Theme.Panel2,
            Font = Theme.Ui, Size = new Size(cmbSpell.Width, 240), Padding = new Padding(1)
        };
        spellList = new CheckedListBox
        {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, CheckOnClick = true,
            BackColor = Theme.Panel2, ForeColor = Theme.Fg, Font = Theme.Ui, IntegralHeight = false
        };
        spellList.Items.Add("全部法术");
        for (int i = 1; i < SpellLabels.Length; i++) spellList.Items.Add(SpellLabels[i]);
        spellList.ItemCheck += delegate(object s, ItemCheckEventArgs e)
        {
            if (spellSync) return;
            int idx = e.Index;
            BeginInvoke(new Action(delegate { ApplySpellChecks(idx); }));
        };
        spellPop.Controls.Add(spellList);
        spellPop.Deactivate += delegate
        {
            if ((DateTime.Now - spellPopShown).TotalMilliseconds < 220) return;   // 刚弹出那一下别自己关掉
            HideSpellPop();
        };
        spellPop.KeyPreview = true;
        spellPop.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) HideSpellPop(); };
    }

    // 勾选变化：勾了某个法术→取消「全部法术」；一个都没勾→自动回到「全部法术」
    void ApplySpellChecks(int changed)
    {
        if (spellList == null) return;
        spellSync = true;
        if (changed == 0 && spellList.GetItemChecked(0))
        {
            for (int i = 1; i < spellList.Items.Count; i++) spellList.SetItemChecked(i, false);
        }
        else if (changed > 0 && spellList.GetItemChecked(changed))
        {
            spellList.SetItemChecked(0, false);
        }
        var list = new List<string>();
        for (int i = 1; i < spellList.Items.Count; i++)
            if (spellList.GetItemChecked(i)) list.Add(SpellKeys[i]);
        if (list.Count == 0) spellList.SetItemChecked(0, true);
        spellSync = false;
        SetSpellSel(list);
        RecomputeAll();
        Dbg("spellpop check changed=" + changed + " n=" + list.Count + " text=" + SpellSelText());
    }

    void SyncSpellList()
    {
        if (spellList == null) return;
        spellSync = true;
        spellList.SetItemChecked(0, spellSel.Count == 0);
        for (int i = 1; i < spellList.Items.Count; i++)
            spellList.SetItemChecked(i, spellSel.Contains(SpellKeys[i]));
        spellSync = false;
    }

    void ShowSpellPop()
    {
        EnsureSpellPop();
        SyncSpellList();
        int h = 25 * spellList.Items.Count + 8;
        spellPop.Size = new Size(cmbSpell.Width, h);
        spellPop.Location = cmbSpell.PointToScreen(new Point(0, cmbSpell.Height + 2));
        spellPopShown = DateTime.Now;
        spellPop.Show(this);
        spellPop.Activate();
        spellList.Focus();
        Dbg("spellpop show sel=" + spellSel.Count + " h=" + h + " at " + spellPop.Location);
    }

    void HideSpellPop()
    {
        if (spellPop == null || !spellPop.Visible) return;
        spellPop.Hide();
        Dbg("spellpop hide");
    }
     // v110：某一场内发生了几次角色阵亡（只数落在场次时间窗里的）
    int DeathsInPull(int pi)
    {
        int n = 0;
        foreach (DateTime t in Engine.DeathT)
            if (t >= pulls[pi].Start && t <= pulls[pi].End) n++;
        return n;
    }

    // v14：CD 延迟不再做全日志合计（只看单场，见卡片下方的「本场 CD 延迟」一行）
    string CdText()
    {
        return "";
    }

    void FillPullTable()
    {
        if (res == null) return;
        SyncIgnore();
        gridPulls.Rows.Clear();
        for (int pi = 0; pi < pulls.Count; pi++)
        {
            var x = ApplySpell(res.Rows.Where(delegate(Row r) { return r.Pi == pi; }).ToList());
            int pd, po, pb, ps;
            Verdict.Stat(x, ignoreSet, out pd, out po, out pb, out ps);
            gridPulls.Rows.Add((pi + 1).ToString(), ((int)pulls[pi].Dur).ToString() + "s",
                               pd.ToString(), seqOnly ? "—" : Verdict.Rate(po, pd).ToString("F1") + "%");
            if (seqOnly) gridPulls.Rows[gridPulls.Rows.Count - 1].Cells[3].Style.ForeColor = Theme.Dim;   // v70：只看序列时一致率褪色
        }
    }

    void RecomputeAll()
    {
        if (res == null) return;
        // v48：记下时间轴当前视口，重算后原样还原（右键忽略时不要跳回表头）
        try { keepScrollIdx = gridTl.FirstDisplayedScrollingRowIndex; } catch { keepScrollIdx = 0; }
        keepScrollUntil = Environment.TickCount + 300;
        var sel = RawSelectedPulls();
        FillPullTable();
        SelectPulls(sel);   // v69：原本就没选中行时保持「不选中」
        RenderTimeline();
        FillCats();
        Dbg("recompute rate=" + cardRate.Text + " dec=" + cardDec.Text + " bad=" + cardBad.Text
            + " ignore=" + string.Join(",", new List<string>(ignoreSet).ToArray())
            + " rowign=" + Verdict.RowSet.Count);
    }

    void DelayRender()
    {        if (res == null) return;
        if (renderDelay == null) { RenderTimeline(); return; }
        renderDelay.Stop();
        renderDelay.Start();
    }

    void RenderTimeline()
    {
        if (res == null) return;
        if (rendering) { Dbg("RenderTimeline 重入，跳过"); return; }
        rendering = true;
        var swr = Stopwatch.StartNew();
        try
        {
            RenderTimelineCore();
            Dbg("render ok rows=" + viewRows.Count + " ms=" + swr.ElapsedMilliseconds);
            lastRenderTick = Environment.TickCount;
            if (!devReloading && devForm != null && !devForm.IsDisposed) ReloadDevList();   // v89：明细窗跟着主窗口的选择实时刷新
        }
        catch (Exception ex) { Dbg("render fail " + ex.Message); }
        finally { rendering = false; }
    }

    void RenderTimelineCore()
    {
        var sel = SelectedPulls();
        FillCards(sel);   // v40：卡片跟着所选场次重算
        if (sel.Count == 0) { gridTl.Rows.Clear(); viewRows.Clear(); lblVerdict.Text = ""; lblPullCd.Text = ""; lblPullCd.Visible = false; return; }
        var rows = res.Rows.Where(delegate(Row r) { return sel.Contains(r.Pi); }).ToList();
        rows = ApplySpell(rows);
        if (chkOnly.Checked)
        {
            var keep = new HashSet<int>();
            for (int i = 0; i < rows.Count; i++)
                if (!string.IsNullOrEmpty(rows[i].Tag))
                    for (int k = Math.Max(0, i - 3); k <= Math.Min(rows.Count - 1, i + 3); k++) keep.Add(k);
            rows = rows.Where(delegate(Row r) { return keep.Contains(rows.IndexOf(r)); }).ToList();
        }
        // v110：角色阵亡也进时间轴 —— 按时间点插一行（紫色填充），只做标记、不参与判定
        var deadRows = new List<Row>();
        foreach (int pi2 in sel)
            foreach (DateTime dt in Engine.DeathT)
                if (dt >= pulls[pi2].Start && dt <= pulls[pi2].End)
                    deadRows.Add(new Row { Pi = pi2, Sp = "death", Name = "角色阵亡", T = dt });
        if (deadRows.Count > 0)
        {
            rows.AddRange(deadRows);
            rows.Sort(delegate(Row a, Row b)
            {
                int c = a.T.CompareTo(b.T);
                return c != 0 ? c : a.Pi - b.Pi;
            });
        }
        viewRows = rows;
        if (gridCat != null) SetCatHead("偏差分类");   // v85：去掉表头括号里的场次范围
        bool multi = sel.Count > 1;
        gridTl.Columns["pull"].Visible = multi;
        // v70：只看序列 —— 隐藏「APL 期望」「判定」两列，只留 场 / 秒 / 施法 / 状态
        gridTl.Columns["exp"].Visible = !seqOnly;
        gridTl.Columns["grade"].Visible = !seqOnly;
        gridTl.SuspendLayout();
        gridTl.Rows.Clear();
        if (rows.Count > 0) gridTl.Rows.Add(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            string exp = r.Exp == "border" ? "?" :
                (Ids.DecSp.Contains(r.Exp ?? "") ? Ids.Cn[r.Exp] : "—");
            var cells = gridTl.Rows[i].Cells;
            if (r.Sp == "death")   // v110：死亡行只填时间与后果
            {
                cells[0].Value = (r.Pi + 1).ToString();
                cells[1].Value = (r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F1");
                cells[2].Value = "角色阵亡";
                cells[3].Value = "";   // v111：死亡行不写状态列
                cells[4].Value = "—";
                cells[5].Value = "—";
                continue;
            }
            cells[0].Value = (r.Pi + 1).ToString();
            cells[1].Value = (r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F1");
            cells[2].Value = r.Name;
            cells[3].Value = Engine.StateStr(r);
            cells[4].Value = exp;
            cells[5].Value = Verdict.Ignored(r, ignoreSet) ? "忽略" : Engine.GradeTxt(r);
        }
        gridTl.ResumeLayout();
        // v69：重建后默认不选中任何一行（原来 DataGridView 会自动把第一行设成当前行并选中）
        if (gridTl.Rows.Count > 0) { try { gridTl.ClearSelection(); gridTl.CurrentCell = null; } catch { } }
        // v48：右键忽略后重算会重建行、默认跳回表头；这里在 300 ms 内把视口回原位
        if (keepScrollIdx > 0 && Environment.TickCount <= keepScrollUntil)
        {
            try
            {
                int mx = Math.Max(0, gridTl.RowCount - 1);
                gridTl.FirstDisplayedScrollingRowIndex = Math.Min(keepScrollIdx, mx);
            }
            catch { }
        }

        // v44 自检：--tlmenu D6 时，渲染后自动在时间轴里建一次右键菜单并点它
        if (!Program.TlMenuDone && Program.TlMenu != "" && viewRows.Count > 0)
        {
            int ti = viewRows.FindIndex(delegate(Row r) { return Verdict.Code(r) == Program.TlMenu; });
            Dbg("tlmenu hit=" + ti + " code=" + Program.TlMenu + " rows=" + viewRows.Count
                + " tagged=" + viewRows.Count(delegate(Row r) { return !string.IsNullOrEmpty(r.Tag); }));
            if (ti >= 0)
            {
                Program.TlMenuDone = true;
                var mnu = BuildIgnoreMenu(viewRows[ti], "");
                Dbg("tlmenu items=" + mnu.Items.Count + " text=" + ((ToolStripMenuItem)mnu.Items[0]).Text);
                var tm = new System.Windows.Forms.Timer { Interval = 60 };
                tm.Tick += delegate
                {
                    tm.Stop(); tm.Dispose();
                    mnu.Close();
                    if (Program.TlScroll > 0)
                    {
                        try { gridTl.FirstDisplayedScrollingRowIndex = Math.Min(Program.TlScroll, gridTl.RowCount - 1); } catch { }
                        Dbg("tlscroll set=" + gridTl.FirstDisplayedScrollingRowIndex);
                    }
                    ((ToolStripMenuItem)mnu.Items[0]).PerformClick();
                    if (Program.TlScroll > 0)
                    {
                        var t2 = new System.Windows.Forms.Timer { Interval = 450 };
                        t2.Tick += delegate
                        {
                            t2.Stop(); t2.Dispose();
                            Dbg("tlscroll after=" + gridTl.FirstDisplayedScrollingRowIndex);
                            // v48 自检第二段：同一行再右键，菜单应变成「取消忽略这一行」，点它就恢复
                            if (Program.TlMenuTwice && viewRows.Count > ti)
                            {
                                var row2 = viewRows[ti];
                                var mnu2 = BuildIgnoreMenu(row2, "");
                                string t0 = mnu2.Items.Count > 0 ? ((ToolStripMenuItem)mnu2.Items[0]).Text : "(空)";
                                int en = 0; for (int q = 0; q < mnu2.Items.Count; q++) if (mnu2.Items[q].Enabled) en++;
                                Dbg("tlmenu2 items=" + mnu2.Items.Count + " enabled=" + en + " text0=" + t0);
                                if (mnu2.Items.Count > 0 && mnu2.Items[0].Enabled)
                                {
                                    mnu2.Close();
                                    ((ToolStripMenuItem)mnu2.Items[0]).PerformClick();
                                    var t3 = new System.Windows.Forms.Timer { Interval = 450 };
                                    t3.Tick += delegate
                                    {
                                        t3.Stop(); t3.Dispose();
                                        Dbg("tlmenu2 rowon=" + (Verdict.RowSet.Contains(Verdict.RowKey(row2)) ? 1 : 0));
                                    };
                                    t3.Start();
                                }
                                else mnu2.Close();
                            }
                        };
                        t2.Start();
                    }
                };
                tm.Start();
            }
        }

        // v45 自检：--tlclass D6 时点「忽略整类」那一项（items[1]）
        if (!Program.TlClassDone && Program.TlClass != "" && viewRows.Count > 0)
        {
            int ti = viewRows.FindIndex(delegate(Row r) { return Verdict.Code(r) == Program.TlClass; });
            if (ti >= 0)
            {
                Program.TlClassDone = true;
                var mnu = BuildIgnoreMenu(viewRows[ti], "");
                if (mnu.Items.Count > 1)
                {
                    Dbg("tlclass items=" + mnu.Items.Count + " text=" + ((ToolStripMenuItem)mnu.Items[1]).Text);
                    var tm = new System.Windows.Forms.Timer { Interval = 60 };
                    tm.Tick += delegate
                    {
                        tm.Stop(); tm.Dispose();
                        mnu.Close();
                        ((ToolStripMenuItem)mnu.Items[1]).PerformClick();
                    };
                    tm.Start();
                }
            }
        }

        // v61 自检：--tlsel <起始行:条数> 选中时间轴的一段（配合 --tlselign 验证批量忽略）
        if (!Program.TlSelDone && Program.TlSelFrom >= 0 && viewRows.Count > 0)
        {
            Program.TlSelDone = true;
            var tmS = new System.Windows.Forms.Timer { Interval = 900 };
            tmS.Tick += delegate
            {
                tmS.Stop(); tmS.Dispose();
                int n = Math.Min(Program.TlSelCount <= 0 ? 1 : Program.TlSelCount,
                                Math.Max(0, gridTl.RowCount - Program.TlSelFrom));
                gridTl.ClearSelection();
                for (int i = 0; i < n; i++) gridTl.Rows[Program.TlSelFrom + i].Selected = true;
                gridTl.FirstDisplayedScrollingRowIndex = Math.Max(0, Program.TlSelFrom - 6);
                Dbg("tlsel n=" + n + " sel=" + gridTl.SelectedRows.Count);
                if (Program.TlMenuSel && n > 0)
                {
                    Row anc; int devN;
                    var m = BuildTlMenuFor(Program.TlSelFrom + n - 1, out anc, out devN);
                    string t0 = m.Items.Count > 0 ? m.Items[0].Text : "";
                    bool en0 = m.Items.Count > 0 && m.Items[0].Enabled;
                    Dbg("tlmenusel anchor=" + Verdict.Code(anc) + " dev=" + devN + " text=" + t0 + " enabled=" + en0
                        + " sel=" + gridTl.SelectedRows.Count);
                    if (Program.TlSelIgn && en0) m.Items[0].PerformClick();
                }
                else if (Program.TlSelIgn)
                {
                    var selRows = new List<Row>();
                    foreach (DataGridViewRow g in gridTl.SelectedRows)
                        if (g.Index >= 0 && g.Index < viewRows.Count) selRows.Add(viewRows[g.Index]);
                    ToggleIgnoreRows(selRows);
                }
            };
            tmS.Start();
        }

        // v59h 自检：--jumpkind dev|border 时模拟双击统计卡三次，验证「下一个同类行」的定位
        if (!Program.JumpKindDone && !Program.JumpKindProbe && Program.JumpKind != "" && viewRows.Count > 0)
        {
            Program.JumpKindProbe = true;
            bool bd = Program.JumpKind == "border";
            var tmJ = new System.Windows.Forms.Timer { Interval = 900 };
            tmJ.Tick += delegate
            {
                tmJ.Stop(); tmJ.Dispose();
                Program.JumpKindDone = true;
                string sb2 = "";
                for (int k = 1; k <= 3; k++)
                {
                    JumpNextKindAt(bd ? 1 : 0);
                    int ci = gridTl.CurrentRow != null ? gridTl.CurrentRow.Index : -1;
                    sb2 += " #" + k + " row=" + ci + " vals=" + (ci >= 0 ? gridTl.Rows[ci].Cells[0].Value + "/" + gridTl.Rows[ci].Cells[1].Value : "-");
                }
                Dbg("jumpkind test rows=" + viewRows.Count + sb2);
            };
            tmJ.Start();
        }

        // v48 自检：--clearall D6 时，右键菜单里点「取消全部忽略」那一项（配合 --ign 预置若干忽略）
        if (!Program.ClearAllDone && Program.ClearAll != "" && viewRows.Count > 0)
        {
            int ti = viewRows.FindIndex(delegate(Row r) { return Verdict.Code(r) == Program.ClearAll; });
            if (ti >= 0)
            {
                Program.ClearAllDone = true;
                var mnu = BuildIgnoreMenu(viewRows[ti], "");
                var sb = new System.Text.StringBuilder();
                for (int q = 0; q < mnu.Items.Count; q++)
                    sb.Append("|").Append(mnu.Items[q] is ToolStripMenuItem ? ((ToolStripMenuItem)mnu.Items[q]).Text : "(分隔)");
                Dbg("clearall menu=" + mnu.Items.Count + sb.ToString());
                int ci = -1;
                for (int q = 0; q < mnu.Items.Count; q++)
                    if (mnu.Items[q] is ToolStripMenuItem && ((ToolStripMenuItem)mnu.Items[q]).Text.StartsWith("取消全部忽略")) ci = q;
                Dbg("clearall idx=" + ci);
                if (ci >= 0)
                {
                    var tm = new System.Windows.Forms.Timer { Interval = 60 };
                    tm.Tick += delegate
                    {
                        tm.Stop(); tm.Dispose();
                        mnu.Close();
                        ((ToolStripMenuItem)mnu.Items[ci]).PerformClick();
                        var t3 = new System.Windows.Forms.Timer { Interval = 450 };
                        t3.Tick += delegate
                        {
                            t3.Stop(); t3.Dispose();
                            Dbg("clearall left=" + (ignoreSet.Count + Verdict.RowSet.Count));
                        };
                        t3.Start();
                    };
                    tm.Start();
                }
                else mnu.Close();
            }
        }

        // 摘要跟随选择（v40：卡片已按所选场次统计，这里只标「已选几场」）
        if (sel.Count == 1 && sel[0] < pulls.Count)
            cardPull.Text = "第 " + (sel[0] + 1) + " 场";
        else cardPull.Text = sel.Count + " 场";

        // 卡片下方不再显示 CD 延迟统计（用户要求去掉 CD 延迟判断）
        lblVerdict.Text = "";
        lblPullCd.Text = "";
        lblPullCd.Visible = false;
        FillCats();   // 选择变化后分类列表必须跟着重算（v9：分类按当前选中场统计）
    }

    void PaintCats(object s, PaintEventArgs e)
    {
        FillCats();
    }

    // v66：分类表头 = 「偏差分类（全部 24 场）」这种，原来这行是单独一个 Label，占 24 px
    void SetCatHead(string text)
    {
        catHead = text;
        if (gridCat != null && gridCat.Columns.Count > 0) gridCat.Columns[0].HeaderText = text;
    }

    // v67：双击分类 → 与统计卡双击同一口径：从时间轴当前行往后找这一类「下一条」，走到末尾回到最前
    void JumpNextCode(string code)
    {
        if (string.IsNullOrEmpty(code) || viewRows.Count == 0 || gridTl.RowCount == 0) return;
        NavRecord();
        int start = -1;
        try { if (gridTl.CurrentRow != null) start = gridTl.CurrentRow.Index; } catch { }
        int idx = -1;
        for (int k = 1; k <= viewRows.Count; k++)
        {
            int i = (start + k + viewRows.Count) % viewRows.Count;
            if (Verdict.Code(viewRows[i]) == code) { idx = i; break; }
        }
        if (idx < 0 || idx >= gridTl.RowCount) { Dbg("catjump miss " + code + " rows=" + gridTl.RowCount); return; }
        int col = 0;
        foreach (DataGridViewColumn dc in gridTl.Columns) { if (dc.Visible) { col = dc.Index; break; } }
        try
        {
            gridTl.CurrentCell = gridTl.Rows[idx].Cells[col];
            gridTl.ClearSelection();
            gridTl.Rows[idx].Selected = true;
            int vis = Math.Max(1, gridTl.DisplayedRowCount(false));
            int first = Math.Max(0, idx - vis / 3);
            first = Math.Min(first, Math.Max(0, gridTl.RowCount - vis));
            gridTl.FirstDisplayedScrollingRowIndex = first;
        }
        catch { }
        gridTl.Focus();
        Dbg("catjump code=" + code + " from=" + start + " to=" + idx);
    }

    // v68：选中的行除了变底色，再描一圈 2 px 加粗边框（场次表 / 偏差分类 / 时间轴共用这一套）
    void PaintSelBorder(object sender, DataGridViewCellPaintingEventArgs e)
    {
        var g = sender as DataGridView;
        if (g == null || e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null) return;
        if (!g.Rows[e.RowIndex].Selected) return;
        e.PaintBackground(e.ClipBounds, true);
        e.PaintContent(e.ClipBounds);
        // v80：描边不再按单元格画（逐格画会在列边界留 1 px 缝，行高被 DPI 缩放后同一行粗细就不一样），
        // 改到 RowPostPaint 里整行一次画完：每条横向线一笔贯通，厚度恒定 2 px。
        e.Handled = true;
    }

    // v80：以整行为单位描 2 px 深绿边框，横向线一笔贯通（跨列不留缝），竖向线每行整格通画连成一条
    void PaintSelRow(object sender, DataGridViewRowPostPaintEventArgs e)
    {
        var g = sender as DataGridView;
        if (g == null || e.RowIndex < 0 || e.Graphics == null) return;
        if (!g.Rows[e.RowIndex].Selected) return;
        if (g.SelectedRows.Count != 1) return;   // v83：只有单选一行时才描边，多选一律不画
        int firstCol = -1, lastCol = -1;
        foreach (DataGridViewColumn dc in g.Columns)
        {
            if (!dc.Visible) continue;
            if (firstCol < 0) firstCol = dc.Index;
            lastCol = dc.Index;
        }
        if (firstCol < 0 || lastCol < 0) return;
        Rectangle c0, c1;
        try
        {
            c0 = g.GetCellDisplayRectangle(firstCol, e.RowIndex, false);
            c1 = g.GetCellDisplayRectangle(lastCol, e.RowIndex, false);
        }
        catch { return; }
        if (c0.Width <= 0 || c1.Width <= 0) return;
        int left = c0.Left, right = c1.Right;          // 右边界为不含端
        Rectangle rb = e.RowBounds;
        bool prevSel = e.RowIndex > 0 && g.Rows[e.RowIndex - 1].Selected;
        bool nextSel = e.RowIndex + 1 < g.Rows.Count && g.Rows[e.RowIndex + 1].Selected;
        var gs = e.Graphics;
        var oldUnit = gs.PageUnit;
        var oldSmooth = gs.SmoothingMode;
        try
        {
            gs.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            gs.PageUnit = GraphicsUnit.Pixel;          // 抵消 DPI 缩放，线宽按真实像素算，不会被缩成 1/3 px
            using (var pen = new Pen(Theme.AccDark, 1))
            {
                // v81：只画整片选区的外框 —— 上边只给选区第一行，下边只给最后一行，行与行之间不再描粗线
                if (!prevSel)
                {
                    gs.DrawLine(pen, left, rb.Top, right - 1, rb.Top);
                    gs.DrawLine(pen, left, rb.Top + 1, right - 1, rb.Top + 1);
                }
                if (!nextSel)
                {
                    gs.DrawLine(pen, left, rb.Bottom - 1, right - 1, rb.Bottom - 1);
                    gs.DrawLine(pen, left, rb.Bottom - 2, right - 1, rb.Bottom - 2);
                }
                // 左右竖边：每行从本行顶画到本行底，行与行首尾相接自然连成竖线
                gs.DrawLine(pen, left + 1, rb.Top, left + 1, rb.Bottom - 1);
                gs.DrawLine(pen, left + 2, rb.Top, left + 2, rb.Bottom - 1);
                gs.DrawLine(pen, right - 1, rb.Top, right - 1, rb.Bottom - 1);
                gs.DrawLine(pen, right - 2, rb.Top, right - 2, rb.Bottom - 1);
            }
        }
        finally
        {
            gs.PageUnit = oldUnit;                     // 还原，别影响后面的单元格文字
            gs.SmoothingMode = oldSmooth;
        }
    }

    // v37：偏差分类框高度 = 表头 20 + 每类 20 + 底边，刚好露出最后一行
    void FitCat(int n)
    {
        if (catSlot == null) return;
        int h = 62 + Math.Min(8, Math.Max(1, n)) * 24;   // v85：表头 26 + 每行 24 + 余量，最多露 8 行（更多的靠滚轮）
        if (Math.Abs(catSlot.Height - h) < 0.5f) return;
        catSlot.Height = h;
        Dbg("fitcat n=" + n + " h=" + h + " slot=" + catSlot.Height + " rows=" + (gridCat == null ? -1 : gridCat.Rows.Count)
            + " panel=" + catPanel.Top + ".." + catPanel.Height);
        if (leftCol != null) leftCol.PerformLayout();
        catPanel.Invalidate();
    }

    // v65：分类代码要「D6」「D10」这种完整码（按第一个空格切；按前两位切会把 D10 变成 D1）
    static string CatCode(string tag)
    {
        if (string.IsNullOrEmpty(tag)) return "";
        int sp = tag.IndexOf(' ');
        return sp > 0 ? tag.Substring(0, sp) : tag;
    }

    List<string> SelectedCatTags()
    {
        var list = new List<string>();
        if (gridCat == null) return list;
        foreach (DataGridViewRow r in gridCat.SelectedRows)
        {
            string t = r.Tag as string;
            if (!string.IsNullOrEmpty(t) && !list.Contains(t)) list.Add(t);
        }
        return list;
    }

    // v65：对「选中的这几类」一次性置为忽略 / 取消忽略（和右键单类忽略共用 ignoreSet）
    void SetIgnoreCodes(List<string> codes, bool on)
    {
        if (codes == null || codes.Count == 0) return;
        foreach (string c in codes)
        {
            if (string.IsNullOrEmpty(c)) continue;
            if (on) ignoreSet.Add(c); else ignoreSet.Remove(c);
        }
        Dbg("ignore batch n=" + codes.Count + " on=" + (on ? 1 : 0) + " total=" + ignoreSet.Count);
        RecomputeAll();
    }

    void CatCellFormat(object sender, DataGridViewCellFormattingEventArgs e)
    {
        if (gridCat == null || e.RowIndex < 0 || e.RowIndex >= gridCat.Rows.Count) return;
        string tag = gridCat.Rows[e.RowIndex].Tag as string;
        if (string.IsNullOrEmpty(tag)) return;
        bool ign = ignoreSet.Contains(CatCode(tag));
        e.CellStyle.ForeColor = ign ? Theme.NaFg : (e.ColumnIndex == 0 ? Theme.BadFg : Theme.Fg);
        if (ign && e.ColumnIndex == 0)
        {
            string v = Convert.ToString(e.Value);
            if (!v.StartsWith("⊘")) e.Value = "⊘ " + v;
        }
    }

    // v65：右键菜单按当前选中的分类现算 —— 一类时给「查看明细」，多类时给「批量忽略 / 取消忽略」
    void BuildCatMenu()
    {
        if (catMenu == null) return;
        catMenuT0 = Environment.TickCount;
        var swB = Stopwatch.StartNew();
        catMenu.Items.Clear();
        var tags = SelectedCatTags();
        if (tags.Count == 1)
        {
            string t1 = tags[0];
            var miView = new ToolStripMenuItem("查看这一类偏差明细");
            miView.Click += delegate { ShowDevList(t1); };
            catMenu.Items.Add(miView);
        }
        var codes = new List<string>();
        foreach (string t in tags)
        {
            string c = CatCode(t);
            if (c != "" && !codes.Contains(c)) codes.Add(c);
        }
        if (codes.Count > 0)
        {
            if (catMenu.Items.Count > 0) catMenu.Items.Add(new ToolStripSeparator());
            var miOn = new ToolStripMenuItem("忽略选中的 " + codes.Count + " 类（" + string.Join("、", codes.ToArray()) + "）");
            miOn.Click += delegate { SetIgnoreCodes(codes, true); };
            catMenu.Items.Add(miOn);
            var miOff = new ToolStripMenuItem("取消忽略选中的 " + codes.Count + " 类");
            miOff.Click += delegate { SetIgnoreCodes(codes, false); };
            catMenu.Items.Add(miOff);
        }
        AddClearAllItem(catMenu);   // v48：分类框右键也能一次取消全部
        Dbg("catmenu build ms=" + swB.ElapsedMilliseconds + " items=" + catMenu.Items.Count);
    }

    void FillCats()
    {
        if (gridCat == null) return;
        if (seqOnly)
        {
            // v70：只看序列不做判定 → 分类表整块收起（场次表顺势占满左栏）
            gridCat.Rows.Clear();
            if (catPanel != null) catPanel.Visible = false;
            if (catSlot != null) catSlot.Height = 0;
            return;
        }
        if (catPanel != null) catPanel.Visible = true;
        SetCatHead(catHead);   // v66：表头文字跟着当前场次范围走
        // 偏差分类跟随当前选中的战斗分段（v9）：只选一场时就是这一场的分类
        var sel = res == null ? new List<int>() : SelectedPulls();
        var src = (res == null) ? new List<Row>()
                : ((sel.Count == 0 || sel.Count >= pulls.Count) ? res.Rows
                                 : res.Rows.Where(delegate(Row r) { return sel.Contains(r.Pi); }).ToList());
        var rows = ApplySpell(src);
        var cnt = new Dictionary<string, int>();
        foreach (var r in rows)
        {
            if (string.IsNullOrEmpty(r.Tag)) continue;
            if (Verdict.RowSet.Count > 0 && Verdict.RowSet.Contains(Verdict.RowKey(r))) continue;  // v45：单行忽略的不再计数
            int n; cnt.TryGetValue(r.Tag, out n); cnt[r.Tag] = n + 1;
        }
        var tags = cnt.OrderByDescending(delegate(KeyValuePair<string, int> kv) { return kv.Value; })
                      .Take(16).ToList();
        // 重建前记住选中的分类，重建后按 tag 恢复，免得忽略一下就丢失选中
        var keep = SelectedCatTags();
        gridCat.Rows.Clear();
        for (int i = 0; i < catTagKeys.Length; i++) catTagKeys[i] = null;
        if (rows.Count == 0 || tags.Count == 0)
        {
            FitCat(0);
            return;
        }
        int adec, aok, abad, askip;
        Verdict.Stat(rows, ignoreSet, out adec, out aok, out abad, out askip);
        int dec = Math.Max(1, adec);
        for (int i = 0; i < tags.Count; i++)
        {
            var kv = tags[i];
            string code = CatCode(kv.Key);
            string pct = ((double)kv.Value / dec * 100).ToString("F1") + "%";
            int idx = gridCat.Rows.Add(kv.Key, kv.Value.ToString(), pct);
            gridCat.Rows[idx].Tag = kv.Key;
            if (i < catTagKeys.Length) catTagKeys[i] = kv.Key;
            if (keep.Contains(kv.Key)) gridCat.Rows[idx].Selected = true;
        }
        FitCat(tags.Count);
        bool picked = false;
        // 自检：--catpick D7 选中这一类所在行（验证选中行的加粗边框）
        if (Program.CatPick.Length > 0)
        {
            string want = Program.CatPick;
            foreach (DataGridViewRow r in gridCat.Rows)
            {
                if (CatCode(Convert.ToString(r.Tag)) != want) continue;
                Program.CatPick = "";
                r.Selected = true;
                picked = true;
                Dbg("catpick " + want + " row=" + r.Index);
                break;
            }
        }
        // v69：默认不选中任何分类行（原来第一行会被自动设成当前行并选中）；重建前选中的行按 tag 重新选中
        if (!picked)
        {
            try { gridCat.ClearSelection(); gridCat.CurrentCell = null; } catch { }
            if (keep.Count > 0)
                foreach (DataGridViewRow r in gridCat.Rows)
                    if (keep.Contains(Convert.ToString(r.Tag))) r.Selected = true;
        }
        // 自检：--catmenu D7 自动打开该类的明细（验证右键入口整条链路）
        if (!Program.CatMenuDone && Program.CatMenu.Length > 0)
        {
            string want = Program.CatMenu;
            DataGridViewRow hit = null;
            foreach (DataGridViewRow r in gridCat.Rows)
                if (CatCode(Convert.ToString(r.Tag)) == want) { hit = r; break; }
            if (hit != null)
            {
                Program.CatMenuDone = true;
                var tmv = new System.Windows.Forms.Timer(); tmv.Interval = 60;
                tmv.Tick += delegate
                {
                    tmv.Stop(); tmv.Dispose();
                    if (Program.CatMenu.Length == 0) return;
                    string tag = Convert.ToString(hit.Tag);
                    Program.CatMenu = "";
                    Dbg("catmenu view " + want);
                    ShowDevList(tag);
                    if (Program.DevReload >= 0 && !Program.DevReloadDone)
                    {
                        Program.DevReloadDone = true;
                        int wantPull = Program.DevReload;
                        int step = 0;
                        var tr = new System.Windows.Forms.Timer(); tr.Interval = 500;
                        tr.Tick += delegate
                        {
                            step++;
                            if (step == 1)
                            {
                                Dbg("devreload probe pull=" + wantPull);
                                SelectPulls(new List<int> { wantPull });
                                if (renderDelay != null) renderDelay.Stop();
                                RenderTimeline();
                            }
                            else if (step == 2)
                            {
                                if (devForm != null && !devForm.IsDisposed) { try { devForm.Close(); } catch { } }
                                navBack.Add(CaptureNav());
                                ShowDevList("D6");
                            }
                            else if (step == 3) { Dbg("navprobe back"); NavGo(-1); }
                            else if (step == 4)
                            {
                                Dbg("navprobe after back devopen=" + (devForm != null && !devForm.IsDisposed));
                                Dbg("navprobe fwd"); NavGo(1);
                            }
                            else if (step == 5) { Dbg("navprobe after fwd devopen=" + (devForm != null && !devForm.IsDisposed) + " tag=" + (devTagOpen ?? "(null)")); tr.Stop(); tr.Dispose(); }
                        };
                        tr.Start();
                    }
                };
                tmv.Start();
            }
        }
        // 自检：--rmenu D6 连续弹两次分类右键菜单，量首次/第二次的耗时（第一次卡顿排查用）
        if (!Program.RMenuDone && Program.RMenu.Length > 0)
        {
            string wantR = Program.RMenu;
            Dbg("rmenu enter rows=" + gridCat.Rows.Count + " want=" + wantR + " tags=" + string.Join("/", System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(System.Linq.Enumerable.Select(gridCat.Rows.Cast<DataGridViewRow>(), delegate(DataGridViewRow r) { return CatCode(Convert.ToString(r.Tag)); }), 8))));
            DataGridViewRow hitR = null;
            foreach (DataGridViewRow r in gridCat.Rows)
                if (CatCode(Convert.ToString(r.Tag)) == wantR) { hitR = r; break; }
            Dbg("rmenu hit=" + (hitR != null));
            if (hitR != null)
            {
                Program.RMenuDone = true;
                var trm = new System.Windows.Forms.Timer(); trm.Interval = 80;
                trm.Tick += delegate
                {
                    trm.Stop(); trm.Dispose();
                    Program.RMenu = "";
                    DataGridViewRow cur = null;
                    foreach (DataGridViewRow r in gridCat.Rows) if (CatCode(Convert.ToString(r.Tag)) == wantR) { cur = r; break; }
                    if (cur == null) { Dbg("rmenu skip: row gone"); return; }
                    Dbg("rmenu tick ok");
                    gridCat.ClearSelection(); cur.Selected = true;
                    var sw1 = Stopwatch.StartNew();
                    catMenu.Show(gridCat, new Point(60, 40));
                    Dbg("rmenu show1 ms=" + sw1.ElapsedMilliseconds + " items=" + catMenu.Items.Count);
                    var tm2 = new System.Windows.Forms.Timer(); tm2.Interval = 400;
                    tm2.Tick += delegate
                    {
                        tm2.Stop(); tm2.Dispose();
                        catMenu.Close();
                        var sw2 = Stopwatch.StartNew();
                        catMenu.Show(gridCat, new Point(60, 40));
                        Dbg("rmenu show2 ms=" + sw2.ElapsedMilliseconds + " items=" + catMenu.Items.Count);
                    };
                    tm2.Start();
                };
                trm.Start();
            }
        }        // 自检：--ignmenu D6 自动点一次「忽略这一类」（验证右键→忽略→重算整条链路）
        if (!Program.IgnMenuDone && Program.IgnMenu.Length > 0)
        {
            string want = Program.IgnMenu;
            foreach (DataGridViewRow r in gridCat.Rows)
            {
                if (CatCode(Convert.ToString(r.Tag)) != want) continue;
                Program.IgnMenuDone = true;
                var tm = new System.Windows.Forms.Timer(); tm.Interval = 60;
                tm.Tick += delegate
                {
                    tm.Stop(); tm.Dispose();
                    if (Program.IgnMenu.Length == 0) return;   // 保险：只允许触发一次
                    Program.IgnMenu = "";
                    ToggleIgnore(want);
                };
                tm.Start();
                break;
            }
        }
        // 自检：--catjump D6 模拟双击分类行两次 → 第一次落在第一条、第二次落到下一条（验证「下一条」口径）
        if (!Program.CatJumpDone && Program.CatJump.Length > 0)
        {
            Program.CatJumpDone = true;
            string code = Program.CatJump;
            var tj = new System.Windows.Forms.Timer(); tj.Interval = 700;
            tj.Tick += delegate
            {
                tj.Stop(); tj.Dispose();
                Program.CatJump = "";
                Dbg("catjump probe " + code);
                JumpNextCode(code);
                var tj2 = new System.Windows.Forms.Timer(); tj2.Interval = 400;
                tj2.Tick += delegate
                {
                    tj2.Stop(); tj2.Dispose();
                    Dbg("catjump probe2 " + code);
                    JumpNextCode(code);
                };
                tj2.Start();
            };
            tj.Start();
        }
    }


    // 双击左下“偏差分类”某一行：列出这一类的全部施法（v11：跟着当前选择的场次走）
    // v89：明细窗一次建窗、之后只刷数据 —— 主窗口换场次 / 换法术筛选时能跟着实时刷新
    List<Row> DevRows(string tag)
    {
        if (res == null || string.IsNullOrEmpty(tag)) return new List<Row>();
        string code = CatCode(tag);
        var sel = SelectedPulls();
        bool onePull = sel.Count == 1;
        return res.Rows.Where(delegate(Row r)
        {
            if (Verdict.Code(r) != code) return false;
            return !onePull || r.Pi == sel[0];
        })
        .OrderBy(delegate(Row r) { return r.Pi; })
        .ThenBy(delegate(Row r) { return r.T; }).ToList();
    }

    string DevScope()
    {
        var sel = SelectedPulls();
        return sel.Count == 1 ? "第 " + (sel[0] + 1) + " 场" : ("全部 " + pulls.Count + " 场");
    }

    void FillDevGrid(List<Row> rows)
    {
        if (devGrid == null) return;
        devGrid.Rows.Clear();
        devGrid.Rows.Add(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var cells = devGrid.Rows[i].Cells;
            cells[0].Value = (r.Pi + 1).ToString();
            cells[1].Value = (r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F1");
            cells[2].Value = r.Name;
            cells[3].Value = r.Exp == "border" ? "?" :
                (Ids.DecSp.Contains(r.Exp ?? "") ? Ids.Cn[r.Exp] : "—");
            cells[4].Value = Engine.StateStr(r);
            cells[5].Value = Verdict.Ignored(r, ignoreSet) ? "已忽略" : r.Tag;
        }
    }

    void SyncDevHeader()
    {
        if (devForm == null || devForm.IsDisposed) return;
        string tg = devTag ?? "";
        string code = CatCode(tg);
        string scope = DevScope();
        devForm.Text = code + " · " + tg.Substring(Math.Min(tg.Length, 3)) + " · " + scope + " 共 " + devRows.Count + " 次";
        if (devFoot != null)
            devFoot.Text = "共 " + devRows.Count + " 次 · " + code + " · " + scope
                + "（按场次与时间排序）· 双击任意一行回到时间轴定位";
    }

    // 主窗口换了场次 / 法术筛选 → 明细窗按同一口径重算（窗口不重建、位置不跳）
    void ReloadDevList()
    {
        if (devForm == null || devForm.IsDisposed || devGrid == null || string.IsNullOrEmpty(devTag)) return;
        devReloading = true;
        try
        {
            devRows = DevRows(devTag);
            FillDevGrid(devRows);
            SyncDevHeader();
        }
        catch (Exception ex) { Dbg("devlist reload fail " + ex.Message); }
        devReloading = false;
        Dbg("devlist reload " + CatCode(devTag) + " rows=" + devRows.Count + " scope=" + DevScope());
    }

    void ShowDevList(string tag)
    {
        if (res == null || string.IsNullOrEmpty(tag)) return;
        string code = CatCode(tag);
        devTag = tag;
        devRows = DevRows(tag);
        string scope = DevScope();
        Dbg("devlist enter " + code + " rows=" + devRows.Count + " scope=" + scope);
        var f = new SkyForm
        {
            Text = code + " · " + tag.Substring(Math.Min(tag.Length, 3)) + " · " + scope + " 共 " + devRows.Count + " 次",
            ClientSize = new Size(920, 460),
            StartPosition = FormStartPosition.CenterParent, Font = Theme.Ui
        };
        var g = new DataGridView
        {
            Dock = DockStyle.Fill, BackgroundColor = Theme.Panel, BorderStyle = BorderStyle.None,
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, RowHeadersVisible = false,
            MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EnableHeadersVisualStyles = false, ColumnHeadersHeight = 28,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            GridColor = Theme.Line, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal
        };
        g.ColumnHeadersDefaultCellStyle.BackColor = Theme.HeadBg;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Fg;
        g.DefaultCellStyle.BackColor = Theme.Panel;
        g.DefaultCellStyle.ForeColor = Theme.Fg;
        g.DefaultCellStyle.SelectionBackColor = Theme.SelBg;
        g.DefaultCellStyle.SelectionForeColor = Theme.Fg;
        g.DefaultCellStyle.Font = Theme.Ui;
        g.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
        g.ColumnHeadersDefaultCellStyle.Font = Theme.UiB;   // v88：表头与主界面一致
        AddCol(g, "pull", "场", 44, DataGridViewAutoSizeColumnMode.None);
        AddCol(g, "sec", "秒", 66, DataGridViewAutoSizeColumnMode.None);
        AddCol(g, "cast", "施法", 110, DataGridViewAutoSizeColumnMode.None);
        AddCol(g, "exp", "APL 期望", 110, DataGridViewAutoSizeColumnMode.None);
        AddCol(g, "state", "当时状态", 420, DataGridViewAutoSizeColumnMode.Fill);   // v88：去掉括号里的说明
        AddCol(g, "note", "备注", 180, DataGridViewAutoSizeColumnMode.None);        // v88：去掉括号里的说明
        g.CellPainting += PaintHdr;   // v88：表头自绘，才能按列对齐
        AlignCol(g, "pull", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(g, "sec", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(g, "cast", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(g, "exp", DataGridViewContentAlignment.MiddleCenter);
        AlignCol(g, "state", DataGridViewContentAlignment.MiddleLeft);
        AlignCol(g, "note", DataGridViewContentAlignment.MiddleCenter);
        DoubleBuffer(g);
        devGrid = g;
        FillDevGrid(devRows);
        f.Controls.Add(g);
        // v44：本列表里右键任意一行 → 忽略（v45 起分「这一行」与「整类」两条）
        g.CellMouseDown += delegate(object s2, DataGridViewCellMouseEventArgs e2)
        {
            if (e2.Button != MouseButtons.Right || e2.RowIndex < 0 || e2.RowIndex >= devRows.Count) return;
            var rr = devRows[e2.RowIndex];
            string code0 = Verdict.Code(rr);
            var mnu = BuildIgnoreMenu(rr, "（本列表 " + devRows.Count + " 次同类偏差一起变）");
            for (int q = 0; q < mnu.Items.Count; q++)
            {
                var mi = mnu.Items[q] as ToolStripMenuItem;
                if (mi == null || !mi.Enabled) continue;
                int which = q;   // 0=这一行 1=整类 3=取消全部
                mi.Click += delegate
                {
                    for (int k = 0; k < devRows.Count && k < devGrid.Rows.Count; k++)
                        devGrid.Rows[k].Cells[5].Value = Verdict.Ignored(devRows[k], ignoreSet) ? "已忽略" : devRows[k].Tag;
                    Dbg("devlist ignore " + code0 + " kind=" + which
                        + " rowon=" + (Verdict.RowSet.Contains(Verdict.RowKey(rr)) ? 1 : 0)
                        + " clson=" + (ignoreSet.Contains(code0) ? 1 : 0)
                        + " all=" + (ignoreSet.Count + Verdict.RowSet.Count));
                };
            }
            g.ClearSelection();
            g.Rows[e2.RowIndex].Selected = true;
            mnu.Show(g, g.PointToClient(Cursor.Position));
        };
        // 双击某一行 → 关掉本窗口，回到主界面定位到这一发（场次 + 时间轴行）
        g.CellDoubleClick += delegate(object s2, DataGridViewCellEventArgs e2)
        {
            if (e2.RowIndex < 0 || e2.RowIndex >= devRows.Count) return;
            var target = devRows[e2.RowIndex];
            devCtxTag = tag;   // v87：让 NavRecord 记住这一步是从明细窗跳出来的
            f.Close();
            GotoRow(target);
            devCtxTag = null;
            Dbg("devlist goto pi=" + (target.Pi + 1) + " sp=" + target.Sp);
        };
        var foot = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Color.Transparent };
        var lbl = new Label
        {
            Dock = DockStyle.Fill, Text = "共 " + devRows.Count + " 次 · " + code + " · " + scope
                + "（按场次与时间排序）· 双击任意一行回到时间轴定位", ForeColor = Theme.Dim, BackColor = Color.Transparent,
            Font = Theme.Small, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0)
        };
        foot.Controls.Add(lbl);
        f.Controls.Add(foot);
        devFoot = lbl;
        if (Program.SnapWin != "")
        {
            // 自检：非模态显示 → 强制绘制 → 抓图 → 关掉（模态 ShowDialog 里抓图会卡住消息循环）
            string sp = Program.SnapWin;
            Program.SnapWin = "";
            try
            {
                f.Show();
                Application.DoEvents();
                var bmp = new Bitmap(Math.Max(1, f.Width), Math.Max(1, f.Height));
                f.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                bmp.Save(sp, System.Drawing.Imaging.ImageFormat.Png);
                Dbg("snapwin ok " + sp);
            }
            catch (Exception ex) { Dbg("snapwin fail " + ex.Message); }
            f.Close();
            Dbg("devlist " + code + " rows=" + devRows.Count);
            return;
        }
        // v88：改成非模态（Show）——模态时主窗口被禁用，前进/倒退按钮点不动；同一次只留一个明细窗
        if (devForm != null && !devForm.IsDisposed) { try { devForm.Close(); } catch { } }
        devForm = f;
        f.FormClosed += delegate
        {
            if (devForm == f) { devForm = null; devGrid = null; devFoot = null; devTagOpen = null; }
        };
        devTagOpen = tag;   // v89：记住现在开着哪一类，导航栈据此判断要不要重开
        // v90：固定弹出位置——水平居中于主窗口，顶部与时间轴表头对齐（不随上次位置跳动）
        try
        {
            f.StartPosition = FormStartPosition.Manual;
            int hdrTop = gridTl.PointToScreen(new Point(0, 0)).Y;   // DataGridView 的表头在客户区内，客户区顶边即表头顶边
            var wa = Screen.FromControl(this).WorkingArea;
            int x = Left + (Width - f.Width) / 2;
            int y = hdrTop;
            if (y + f.Height > wa.Bottom) y = Math.Max(wa.Top, wa.Bottom - f.Height);
            if (x < wa.Left) x = wa.Left;
            if (x + f.Width > wa.Right) x = wa.Right - f.Width;
            f.Location = new Point(x, y);
            Dbg("devpos hdrTop=" + hdrTop + " loc=" + x + "," + y + " size=" + f.Width + "x" + f.Height);
        }
        catch (Exception ex) { Dbg("devpos fail " + ex.Message); }        f.Show(this);
        Dbg("devlist " + code + " rows=" + devRows.Count);
    }
    // v75：把当前时间轴视图（场次选择 + 法术筛选 + 当前行 + 滚动位置）记下来，供「倒退 / 前进」用
    NavState CaptureNav()
    {
        var s = new NavState();
        s.Pulls = RawSelectedPulls();
        s.Filter = spellFilter;
        s.Only = chkOnly.Checked;
        try { if (gridTl.CurrentRow != null) s.Row = gridTl.CurrentRow.Index; } catch { }
        try { s.Scroll = gridTl.FirstDisplayedScrollingRowIndex; } catch { }
        s.Dev = devTagOpen != null ? devTagOpen : devCtxTag;   // v89：窗开着就记它显示的分类；从明细跳转则记跳转前那一类
        return s;
    }

    void NavRecord()
    {
        if (navRestoring) return;
        navBack.Add(CaptureNav());
        if (navBack.Count > 60) navBack.RemoveAt(0);
        navFwd.Clear();
        StyleNavBtns();
    }

    void NavApply(NavState s)
    {
        navRestoring = true;
        try
        {
            SetSpellSel((s.Filter ?? "").Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            if (chkOnly.Checked != s.Only) chkOnly.Checked = s.Only;
            SelectPulls(s.Pulls);
            if (renderDelay != null) renderDelay.Stop();
            RenderTimeline();
            if (s.Row >= 0 && s.Row < gridTl.RowCount)
            {
                int col = 0;
                foreach (DataGridViewColumn dc in gridTl.Columns) { if (dc.Visible) { col = dc.Index; break; } }
                gridTl.ClearSelection();
                gridTl.Rows[s.Row].Selected = true;
                gridTl.CurrentCell = gridTl.Rows[s.Row].Cells[col];
                int sc = s.Scroll >= 0 ? s.Scroll : Math.Max(0, s.Row - 6);
                sc = Math.Max(0, Math.Min(sc, gridTl.RowCount - 1));
                gridTl.FirstDisplayedScrollingRowIndex = sc;
            }
        }
        catch (Exception ex) { Dbg("nav apply fail " + ex.Message); }
        navRestoring = false;
        if (devForm != null && !devForm.IsDisposed) { try { devForm.Close(); } catch { } }   // v88：导航换了视图，旧的明细快照会过期，先关掉
        if (!string.IsNullOrEmpty(s.Dev) && Program.SnapWin == "")
        {
            string dt = s.Dev;
            BeginInvoke(new MethodInvoker(delegate { ShowDevList(dt); }));   // v87：退回「明细跳转前」那一步时把明细窗重新打开
        }
        Dbg("nav apply row=" + s.Row + " filter=" + (s.Filter == "" ? "(全部)" : s.Filter)
                + " pulls=" + s.Pulls.Count + " back=" + navBack.Count + " fwd=" + navFwd.Count);
    }

    void NavGo(int dir)
    {
        if (dir < 0)
        {
            if (navBack.Count == 0) return;
            NavState target = navBack[navBack.Count - 1];
            navBack.RemoveAt(navBack.Count - 1);
            navFwd.Add(CaptureNav());
            NavApply(target);
        }
        else
        {
            if (navFwd.Count == 0) return;
            NavState target = navFwd[navFwd.Count - 1];
            navFwd.RemoveAt(navFwd.Count - 1);
            navBack.Add(CaptureNav());
            NavApply(target);
        }
        StyleNavBtns();
        Dbg("nav dir=" + dir + " back=" + navBack.Count + " fwd=" + navFwd.Count);
    }

    // 没有可退 / 可进的步骤时：按钮失效 + 文字褪色
    void StyleNavBtns()
    {
        if (btnBack == null || btnFwd == null) return;
        NavButton(btnBack, navBack.Count > 0);
        NavButton(btnFwd, navFwd.Count > 0);
    }

    void NavButton(Button b, bool on)
    {
        b.Enabled = on;
        b.BackColor = on ? Theme.Panel : Theme.Panel2;
        b.ForeColor = on ? Theme.Fg : Theme.Dim;
        b.FlatAppearance.BorderColor = on ? Theme.CtrlLine : Theme.Panel2;
        b.FlatAppearance.MouseOverBackColor = on ? Theme.HoverBg : Theme.Panel2;
    }

    // v75：单选某个法术时，右键「定位到该法术」—— 切回全部法术，仍保持当前场次，把这发滚到可见处并选中
    void LocateInAllSpells(Row target)
    {
        if (target == null) return;
        NavRecord();
        navRestoring = true;
        try
        {
            SetSpellSel(null);
            if (chkOnly.Checked) chkOnly.Checked = false;
            if (renderDelay != null) renderDelay.Stop();
            RenderTimeline();
            int idx = viewRows.FindIndex(delegate(Row r) { return r == target; });
            if (idx < 0)
                idx = viewRows.FindIndex(delegate(Row r)
                {
                    return r.Pi == target.Pi && r.Sp == target.Sp && r.Start == target.Start;
                });
            if (idx >= 0 && idx < gridTl.RowCount)
            {
                int col = 0;
                foreach (DataGridViewColumn dc in gridTl.Columns) { if (dc.Visible) { col = dc.Index; break; } }
                gridTl.ClearSelection();
                gridTl.Rows[idx].Selected = true;
                gridTl.CurrentCell = gridTl.Rows[idx].Cells[col];
                gridTl.FirstDisplayedScrollingRowIndex = Math.Max(0, idx - 6);
            }
            Dbg("locateAll pi=" + (target.Pi + 1) + " sp=" + target.Sp + " sec=" + target.Start.ToString("HH:mm:ss.fff") + " idx=" + idx);
        }
        catch (Exception ex) { Dbg("locateAll fail " + ex.Message); }
        navRestoring = false;
        StyleNavBtns();
    }

    // 从「偏差明细」双击跳回：选中该场、关掉筛选，把时间轴滚到那一发并高亮
    void GotoRow(Row target)
    {
        if (res == null || target == null) return;
        NavRecord();
        SetSpellSel(null);
        if (chkOnly.Checked) chkOnly.Checked = false;
        SelectPulls(new List<int> { target.Pi });
        if (renderDelay != null) renderDelay.Stop();
        RenderTimeline();
        Dbg("goto render tl=" + gridTl.Rows.Count + " vr=" + viewRows.Count);
        int idx = viewRows.FindIndex(delegate(Row r) { return r == target; });
        if (idx < 0)
            idx = viewRows.FindIndex(delegate(Row r)
            {
                return r.Pi == target.Pi && r.Sp == target.Sp && r.Start == target.Start;
            });
        if (idx >= 0 && idx < gridTl.Rows.Count)
        {
            gridTl.ClearSelection();
            gridTl.Rows[idx].Selected = true;
            gridTl.CurrentCell = gridTl.Rows[idx].Cells[1];
            gridTl.FirstDisplayedScrollingRowIndex = Math.Max(0, idx - 6);
            Dbg("goto sel idx=" + idx + " sec=" + gridTl.Rows[idx].Cells[1].Value + " cast=" + gridTl.Rows[idx].Cells[2].Value + " scroll=" + gridTl.FirstDisplayedScrollingRowIndex);
        }
        if (target.Pi < gridPulls.Rows.Count)
            gridPulls.FirstDisplayedScrollingRowIndex = Math.Max(0, Math.Min(target.Pi, gridPulls.Rows.Count - 1));
    }

    void ShowDetail(int idx)
    {
        if (idx < 0 || idx >= viewRows.Count) return;
        var r = viewRows[idx];
        // v110：时间轴上的「死亡」行 —— 不是施法，只给时间与后果，不走进判定/APL 那套
        if (r.Sp == "death")
        {
            var sd = new StringBuilder();
            sd.AppendLine("场次：第 " + (r.Pi + 1) + " 场 · 本场内 "
                + (r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F1") + " 秒 · "
                + r.T.ToString("HH:mm:ss"));
            sd.AppendLine("事件：角色阵亡");
            sd.AppendLine("后果：奥术充能清零（下一发奥冲从 0 层起算）");
            sd.AppendLine("说明：此行只做时间轴标记，不参与一致率统计。");
            ShowDeathDetail(sd.ToString(), r);
            return;
        }
        var sb = new StringBuilder();
        // v114：参照火法验证器，双击时间轴改成「判定详情」：先给结论，再给 APL 依据，再给判定时点的逐项状态，最后给原因
        string verdict;
        if (Verdict.Ignored(r, ignoreSet)) verdict = "已忽略";
        else if (!string.IsNullOrEmpty(r.Tag)) verdict = "偏差";
        else if (r.Exp == "border") verdict = "边界";
        else if (r.Exp == null) verdict = "不参与判定";
        else verdict = "一致";
        sb.AppendLine("【" + verdict + "】  " + (r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F1")
            + "s   实际：" + Ids.Lab(r.Sp));
        if (!string.IsNullOrEmpty(r.Tag)) sb.AppendLine("偏差分类：" + r.Tag);
        sb.AppendLine("APL 期望：" + (r.Exp == "border" ? "边界（±40 ms 窗口两端不一致）"
            : (Ids.DecSp.Contains(r.Exp ?? "") ? Ids.Lab(r.Exp) : "不参与判定")));
        sb.AppendLine("当前模式：" + (r.Aoe ? "AOE" : "单体")
            + "（按 弹幕/宝珠/涌动/脉冲/棱彩飞弹 命中目标数自动判断"
            + (cfg.Spec == "spellslinger" ? "；疾咒：2 目标档 22 层 / 多目标档 " + cfg.SpAoeBarMin + " 层）" : "）"));
        if (r.AplLine > 0)
        {
            sb.AppendLine("APL 行号：L" + r.AplLine);
            sb.AppendLine("APL 原文：");
            sb.AppendLine("  " + cfg.Line(r.AplLine));
        }
        sb.AppendLine();
        sb.AppendLine("判定状态（施法起点 " + r.Start.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
            + "，判定时点 = 起点前 40 ms）：");
        sb.AppendLine("  " + Engine.StateStr(r));
        // v98：奥术齐射统一成「按下 X 层（判定按 Y 层）」
        int sj = r.SalvoJudge >= 0 ? r.SalvoJudge : r.Salvo;
        sb.AppendLine("  奥术齐射：" + (sj == r.Salvo ? "按下 " + r.Salvo + " 层"
            : "按下 " + r.Salvo + " 层（判定按 " + sj + " 层）")
            + (r.SalvoAfter >= 0 ? "，打完后 " + r.SalvoAfter + " 层" : ""));
        sb.AppendLine("  节能施法：判定 " + r.Clear + " / 实时 " + r.ClearNow
            + (r.ClearAfter >= 0 ? " / 打完后 " + r.ClearAfter : ""));
        sb.AppendLine("  棱彩飞弹 Prismatic Bolt：" + (r.Proc
            ? "有（已持续 " + (r.ProcAge.HasValue ? r.ProcAge.Value.ToString("F1") + "s" : "—") + "）"
            : "无")
            + (r.MaskedProc ? "（本发自己触发的 proc 已挡掉）" : ""));
        sb.AppendLine("  奥术涌动 Arcane Surge：" + (r.SurgeAge.HasValue
            ? "已持续 " + r.SurgeAge.Value.ToString("F1") + "s"
                + (r.SurgeRem.HasValue ? "，剩余 " + r.SurgeRem.Value.ToString("F1") + "s" : "")
            : "无"));
        sb.AppendLine("  过载飞弹 Overpowered Missiles：判定 " + (r.Om
            ? "有（已持续 " + (r.OmAge.HasValue ? r.OmAge.Value.ToString("F1") + "s" : "—") + "）" : "无")
            + " / 实时 " + (r.OmNow
            ? "有（已持续 " + (r.OmNowAge.HasValue ? r.OmNowAge.Value.ToString("F1") + "s" : "—") + "）" : "无"));
        sb.AppendLine("  奥术之魂 Arcane Soul：" + (r.Soul ? "有" : "无"));
        if (r.Charge >= 0)
            sb.AppendLine("  奥术充能 Arcane Charge：" + r.Charge + " 层"
                + (r.ChargeAfter >= 0 ? " → 打完后 " + r.ChargeAfter + " 层" : ""));
        sb.AppendLine("  上一发被检查法术：" + (r.Prev == null ? "无" : Ids.Lab(r.Prev)));
        sb.AppendLine();
        sb.AppendLine("原因说明：");
        sb.AppendLine("  " + DetailWhy(r));
        sb.AppendLine();
        sb.AppendLine("施法成功时间：" + r.T.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
            + "（施法起点 " + r.Start.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "）");
        if (r.CdDelay.HasValue)
            sb.AppendLine("冷却延迟：" + r.CdDelay.Value.ToString("F2") + "s（距上次施放 + CD 的偏差）");

        var f = new SkyForm
        {
            Text = "判定详情 · 第 " + (r.Pi + 1) + " 场 " + Ids.Lab(r.Sp) + " "
                + (r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F1") + "s",
            ClientSize = new Size(560, 520),
            StartPosition = FormStartPosition.CenterParent, Font = Theme.Ui
        };
        var box = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, Dock = DockStyle.Fill,
            BackColor = Theme.Panel, ForeColor = Theme.Fg, Font = Theme.Mono, BorderStyle = BorderStyle.None,
            Text = sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n")
        };
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = Color.Transparent };
        host.Controls.Add(box);
        box.Select(box.TextLength, 0);   // 光标落在末尾，避免整页像被选中那样泛蓝
        f.Controls.Add(host);
        if (Program.SnapWin != "")
        {
            // 自检：非模态显示详情窗 → 0.5 s 后抓图 → 关掉
            string sp = Program.SnapWin;
            Program.SnapWin = "";
            f.Show();
            var ts = new System.Windows.Forms.Timer { Interval = 500 };
            ts.Tick += delegate
            {
                ts.Stop(); ts.Dispose();
                try
                {
                    var bmp = new Bitmap(Math.Max(1, f.Width), Math.Max(1, f.Height));
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    bmp.Save(sp, System.Drawing.Imaging.ImageFormat.Png);
                    Dbg("snapwin detail ok " + sp);
                }
                catch (Exception ex) { Dbg("snapwin detail fail " + ex.Message); }
                f.Close();
            };
            ts.Start();
            return;
        }
        f.ShowDialog(this);
    }

    // v115：判定详情里的「原因说明」——按这一行 APL 原文的关键词认出是哪一条，再把判定时点的实际值代进去
    string CondDesc(Row r)
    {
        int ln = r.AplLine;
        string txt = ln > 0 ? (cfg.Line(ln) ?? "") : "";
        if (txt == "") return "";
        bool sp = cfg.Spec == "spellslinger";
        int tg = Math.Max(1, r.Hits);
        int sj = r.SalvoJudge >= 0 ? r.SalvoJudge : r.Salvo;
        string surge = !r.SurgeAge.HasValue ? "涌动已断"
            : (r.SurgeRem.HasValue
                ? "涌动剩余 " + r.SurgeRem.Value.ToString("0.0", CultureInfo.InvariantCulture) + "s"
                : "涌动已持续 " + r.SurgeAge.Value.ToString("0.0", CultureInfo.InvariantCulture) + "s");
        string prevCn = r.Prev == null ? "无" : Ids.Lab(r.Prev);
        var list = new List<string>();
        bool Has(string s) { return txt.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0; }

        if (Has("fight_remains"))
        {
            list.Add("战斗只剩不到 2 个 GCD（fight_remains<gcd.max*2）");
            list.Add("奥术充能 " + r.Charge + " 层（要求 =4）");
        }
        else if (sp && Has("arcane_pulse")) { /* 疾咒无脉冲行 */ }
        else if (Has("buff.arcane_soul.up"))
            list.Add("奥术之魂在身上（buff.arcane_soul.up）");
        else if (Has("arcane_pulse"))
        {
            list.Add("目标数 " + tg + " 个 ≥ aoe_count " + cfg.AoeThreshold + "（active_enemies>=variable.aoe_count）");
            list.Add("没有过载飞弹（buff.overpowered_missiles.down）");
            list.Add("齐射 " + sj + " 层 < 25（buff.arcane_salvo.react<25）");
            list.Add("没有奥术之魂（buff.arcane_soul.down）");
        }
        else if (Has("prismatic_bolt"))
        {
            if (!Has("if="))
                list.Add("前面的条件都不满足、身上有棱彩 proc 时补一发棱彩飞弹");
            else if (sp)
            {
                list.Add("(prev_gcd.1.arcane_missiles|prev_gcd.1.arcane_orb)&buff.arcane_surge.down —— 上一发是 "
                    + prevCn + "、" + surge);
                list.Add("或 buff.arcane_surge.remains>action.arcane_surge.cast_time —— 涌动期内无条件先打棱彩飞弹");
                list.Add("且棱彩飞弹可用（proc 在身上）");
            }
            else
            {
                list.Add("prev_gcd.1.arcane_missiles|buff.arcane_salvo.react=30|prev_gcd.1.arcane_surge —— 上一发是 "
                    + prevCn + "、齐射 " + sj + " 层");
                list.Add("且棱彩飞弹可用（proc 在身上）");
            }
        }
        else if (Has("cooldown.touch_of_the_magi.ready"))
        {
            list.Add("齐射 " + sj + " 层 > 8（buff.arcane_salvo.react>8）");
            list.Add("大法师之触已好（cooldown.touch_of_the_magi.ready）");
        }
        else if (Has("buff.overpowered_missiles.up"))
        {
            list.Add("目标数 " + tg + " 个 ≥ aoe_count " + cfg.AoeThreshold + "（active_enemies>=variable.aoe_count）");
            list.Add("过载飞弹在身上（buff.overpowered_missiles.up）");
            if (sp)
                list.Add("上一发是 " + prevCn + "（prev_gcd.1.prismatic_bolt|arcane_orb）");
            else
                list.Add("上一发是 " + prevCn + "（prev_gcd.1.prismatic_bolt|arcane_pulse|arcane_blast）");
            if (!sp) list.Insert(0, "奥术涌动：" + (!r.SurgeAge.HasValue ? "无"
                : (r.SurgeRem.HasValue ? "剩余 " + r.SurgeRem.Value.ToString("0.0", CultureInfo.InvariantCulture) + "s > 2s" : "在线"))
                + "（buff.arcane_surge.remains>2|buff.arcane_surge.down）");
        }
        else if (Has("buff.arcane_charge.stack>1"))
        {
            list.Add("奥术充能 " + r.Charge + " 层 > 1（buff.arcane_charge.stack>1）");
            list.Add("单体：目标数 " + tg + " 个 < aoe_count " + cfg.AoeThreshold + "（active_enemies<variable.aoe_count）");
            list.Add("齐射 " + sj + " 层 ≥ 24（buff.arcane_salvo.react>=24）");
        }
        else if (Has("active_enemies=2"))
            list.Add("双目标时齐射 ≥22，或目标数 >" + cfg.AoeThreshold + " 时齐射 ≥" + cfg.SpAoeBarMin
                + " —— 实战 " + tg + " 个目标、齐射 " + sj + " 层（active_enemies=2 / active_enemies>variable.aoe_count）");
        else if (Has("salvo.react>=29"))
        {
            list.Add("奥术涌动：" + (!r.SurgeAge.HasValue ? "无"
                    : (r.SurgeRem.HasValue ? "剩余 " + r.SurgeRem.Value.ToString("0.0", CultureInfo.InvariantCulture) + "s > 2s" : "在线"))
                + "（buff.arcane_surge.remains>2|buff.arcane_surge.down）");
            list.Add("单体：目标数 " + tg + " 个 < aoe_count " + cfg.AoeThreshold + "（active_enemies<variable.aoe_count）");
            list.Add("齐射 " + sj + " 层 ≥ 29（buff.arcane_salvo.react>=29）");
        }
        else if (Has("salvo.react>=22"))
        {
            list.Add("目标数 " + tg + " 个 ≥ aoe_count " + cfg.AoeThreshold + "（active_enemies>=variable.aoe_count）");
            list.Add("齐射 " + sj + " 层 ≥ " + cfg.AoeBarrageMin + "（buff.arcane_salvo.react>=" + cfg.AoeBarrageMin + "）");
        }
        else if (Has("salvo.react>=20"))
        {
            list.Add("单体：目标数 " + tg + " 个（active_enemies<variable.aoe_count）");
            list.Add("齐射 " + sj + " 层 ≥ " + cfg.BlastMin + "（buff.arcane_salvo.react>=" + cfg.BlastMin + "）");
        }
        else if (Has("arcane_missiles"))
        {
            if (sp)
            {
                list.Add("节能施法 " + r.Clear + " 层（buff.clearcasting.react）");
                list.Add("齐射 " + sj + " 层 < 20（buff.arcane_salvo.react<20）");
                list.Add("没有过载飞弹，或齐射 " + sj + " 层 < 18 —— 实战" + (r.Om ? "有过载" : "没有过载") + "、齐射 " + sj + " 层");
            }
            else
                list.Add("节能施法 " + r.Clear + " 层（buff.clearcasting.react），chain=1 连续引导");
        }
        else if (Has("arcane_orb"))
        {
            if (sp && Has("stack<4"))
                list.Add("奥术充能 " + r.Charge + " 层 < 4（buff.arcane_charge.stack<4）");
            else if (sp)
                list.Add("active_enemies>=variable.aoe_count（实战 " + tg + " 个目标）或 (prev_gcd.1.arcane_missiles&buff.arcane_salvo.react>=15)（上一发 "
                    + prevCn + "、齐射 " + sj + " 层）");
            else
            {
                list.Add("奥术充能 " + r.Charge + " 层 < 3（buff.arcane_charge.stack<3）");
                list.Add("或 active_enemies>=8 —— 实战 " + tg + " 个目标");
            }
        }
        else if (Has("arcane_blast") || Has("arcane_barrage"))
            list.Add("兜底行：前面所有行都不满足");

        if (list.Count == 0) return "";
        var sbb = new StringBuilder();
        sbb.Append("APL L" + ln + " 成立的条件：");
        for (int i = 0; i < list.Count; i++)
            sbb.Append("\n    " + (list.Count > 1 ? "· " : "") + list[i]);
        return sbb.ToString();
    }
    string DetailWhy(Row r)
    {
        string why = (r.Why ?? "").Trim();
        string tail = "";
        bool isDev = !string.IsNullOrEmpty(r.Tag) && !Verdict.Ignored(r, ignoreSet);
        if (Verdict.Ignored(r, ignoreSet))
            tail = "这一类偏差已在「偏差分类」里被忽略：仍显示在这里，但不计入一致率。";
        else if (isDev)
        {
            string code = r.Tag.Length >= 2 ? r.Tag.Substring(0, 2) : r.Tag;
            string desc = r.Tag.Length > code.Length ? r.Tag.Substring(code.Length).Trim() : r.Tag;
            tail = desc + "（" + code + "）。";
            string cond = CondDesc(r);
            if (cond != "")
                tail += "\n  " + cond
                    + "\n  " + (r.AplLine > 0 ? "按 L" + r.AplLine + " 的判定" : "按 APL 的判定")
                    + "应打 " + Ids.Lab(r.Exp) + "，实际打的是 " + Ids.Lab(r.Sp) + "。";
        }
        else if (r.Exp == "border")
            tail = "判定时点前后 40 ms 两端读到的状态不同、能推出两个期望，按「边界」处理，不计偏差也不计一致。";
        else if (r.Exp == null)
            tail = "这一发不在判定范围内（起手/收尾/CD 或读条未完成等），只作展示。";
        else
        {
            tail = "与 APL L" + r.AplLine + " 的期望一致（" + Ids.Lab(r.Exp) + "）。";
            string cond = CondDesc(r);
            if (cond != "") tail += "\n  " + cond;
        }
        if (why != "") return tail + (tail == "" ? "" : "\n  ") + why;
        return tail;
    }

    // v110：死亡行的详情窗（同一套外观，只给时间与后果）
    void ShowDeathDetail(string text, Row r)
    {
        var f = new SkyForm
        {
            Text = "时间轴事件 · 第 " + (r.Pi + 1) + " 场 "
                + (r.T - pulls[r.Pi].Start).TotalSeconds.ToString("F1") + "s · 角色阵亡",
            ClientSize = new Size(460, 200),
            StartPosition = FormStartPosition.CenterParent, Font = Theme.Ui
        };
        var box = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
            BackColor = Theme.Panel, ForeColor = Theme.Fg, Font = Theme.Mono, BorderStyle = BorderStyle.None,
            Text = text
        };
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = Color.Transparent };
        host.Controls.Add(box);
        box.Select(box.TextLength, 0);
        f.Controls.Add(host);
        if (Program.SnapWin != "")   // v113：自检也要能抓这个窗（否则模态会一直挂着）
        {
            string sp = Program.SnapWin;
            Program.SnapWin = "";
            f.Show();
            var ts = new System.Windows.Forms.Timer { Interval = 500 };
            ts.Tick += delegate
            {
                ts.Stop(); ts.Dispose();
                try
                {
                    var bmp = new Bitmap(Math.Max(1, f.Width), Math.Max(1, f.Height));
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    bmp.Save(sp, System.Drawing.Imaging.ImageFormat.Png);
                    Dbg("snapwin death ok " + sp);
                }
                catch (Exception ex) { Dbg("snapwin death fail " + ex.Message); }
                f.Close();
            };
            ts.Start();
            return;
        }
        f.ShowDialog(this);
    }

    // ---------------- APL 导入 / 导出 / 编辑 / 恢复默认（v10） ----------------
    // v33：APL 说明标签已去掉（只留「APL 导出」按钮），这里只剩重新分析的入口
    void ApplyApl(Cfg c)
    {
        string keepSpec = cfg.Spec;   // S3：换 APL 文本不改变当前选中的循环分支
        cfg = c;
        cfg.Spec = keepSpec;
        aplPath = c.Src;
        Reanalyze();
    }

    // v11：APL 变了就重新分析（正在分析时等它收尾再来一次；有事件缓存只重算判定）
    void Reanalyze()
    {
        bool okChar = wclMode ? (wclGuid != "") : (cmb.SelectedIndex >= 1);
        if (string.IsNullOrEmpty(logPath) || guids.Count == 0 || !okChar)
        {
            Dbg("reanalyze skip（还没选日志/角色）");
            return;
        }
        if (busy)
        {
            Dbg("reanalyze wait busy");
            var t = new System.Windows.Forms.Timer { Interval = 250 };
            t.Tick += delegate { t.Stop(); t.Dispose(); Reanalyze(); };
            t.Start();
            return;
        }
        Dbg("reanalyze apl=" + cfg.Src + " missile<" + cfg.MissileMax + " barrage>=" + cfg.BarrageMin);
        StartAnalyze(false);
    }

}

















// v124：法术框专用的 ComboBox —— 左键点击被这里接管，弹自己的多选浮层；
// 系统自带的单选下拉一律不展开（吞掉左键消息即可，外观和原来完全一样）。
class SpellCombo : ComboBox
{
    public event EventHandler PopupClick;
    protected override void WndProc(ref Message m)
    {
        // WM_LBUTTONDOWN 0x0201 / WM_LBUTTONUP 0x0202 / WM_LBUTTONDBLCLK 0x0203
        if (m.Msg == 0x0201)
        {
            if (PopupClick != null) PopupClick(this, EventArgs.Empty);
            return;
        }
        if (m.Msg == 0x0202 || m.Msg == 0x0203) return;
        base.WndProc(ref m);
    }
}
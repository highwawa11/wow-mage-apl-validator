// 火法循环验证器 · S3 主窗口（界面参考奥法循环验证器 S3）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class NavState
{
    public int[] Pulls;
    public int SpellIndex;
    public int ScrollRow;
}

class ComboItem
{
    public string Text, Value;
    public ComboItem(string text, string value) { Text = text; Value = value; }
    public override string ToString() { return Text ?? ""; }
}

class MainForm : Form
{
    Cfg cfg;
    string logPath = "";
    string guid = "";
    List<ResultSet> sets = new List<ResultSet>();
    WclReport wclRep;
    WclFight curFight;
    WclActor curActor;
    string shotPath;
    bool loading = false;
    bool building = false;
    bool wclPlaceholder = true;
    bool manualSpec = false;
    bool seqOnly = false;
    bool navApply = false;
    List<string> wclHist = new List<string>();
    List<NavState> nav = new List<NavState>();
    int navPos = -1;

    Panel wclBox;
    TextBox txtWcl;
    Button btnFetch, btnHist, btnOpen, btnPull, btnAll, btnSeq, btnBack, btnFwd;
    ComboBox cmbFight, cmbActor, cmbSpec;
    SpellCombo cmbSpell;
    List<string> spellSel = new List<string>();
    PopupPanel spellPop;
    CheckedListBox spellList;
    bool spellSync = false;
    bool loadingSpell = false;
    DateTime spellPopShown = DateTime.MinValue;
    PopupDismissFilter popFilter;

    // 浮层是主窗体内的面板，所以不会有 Deactivate；改用消息过滤器：点到面板以外就收起（点法术框本身交给 ToggleSpellPop）
    class PopupDismissFilter : IMessageFilter
    {
        readonly MainForm host;
        public PopupDismissFilter(MainForm h) { host = h; }
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x0201 && m.Msg != 0x0204) return false;
            if (host.spellPop == null || !host.spellPop.Visible) return false;
            Control c = Control.FromHandle(m.HWnd);
            if (c == host.cmbSpell) return false;
            for (Control p = c; p != null; p = p.Parent) if (p == host.spellPop) return false;
            host.HideSpellPop();
            return false;
        }
    }
    static readonly string[] SpellKeys = new string[] { "", "fireball", "frostfire", "pyro", "flame", "meteor", "scorch", "fireblast", "combust" };
    static readonly string[] SpellLabels = new string[] { "全部法术", "火球术", "霜火箭", "炎爆术", "烈焰风暴", "流星", "灼烧", "火焰冲击", "燃烧" };
    CheckBox chkOnly;
    Label lblStatus, lblEmpty;
    Label lblPullCnt, lblDur, lblDec, lblOk, lblDev, lblBorder, lblRate;
    DataGridView gridPulls, gridSp, gridTl;
    int devGroupRow = -1, devGroupPos = -1;
    ContextMenuStrip spMenu, tlMenu;
    HashSet<string> ignoreCls = new HashSet<string>();
    HashSet<string> ignoreRows = new HashSet<string>();

    // 偏差分类键：优先用引擎写入的标号（D1/D2…），没有标号时回退到 法术|期望|APL行
    static string CatKey(Row r)
    {
        string code = Engine.Code(r == null ? null : r.Tag);
        return code.Length > 0 ? code : (r.Sp + "|" + r.Exp + "|" + r.AplLine);
    }
    static string CatLabel(Row r)
    {
        if (r != null && !string.IsNullOrEmpty(r.Tag)) return r.Tag;
        return Ids.Name(r.Sp) + (r.Exp != r.Sp ? "→" + Ids.Name(r.Exp) : "") + " L" + r.AplLine;
    }
    // 时间轴「判定」列文字：偏差带分类标号，便于对照左下偏差明细
    static string GradeTxt(Row r)
    {
        if (r == null) return "";
        if (r.Grade == "偏差")
        {
            string code = Engine.Code(r.Tag);
            return code.Length > 0 ? "偏差 " + code : "偏差";
        }
        return r.Grade;
    }
    static string StateWithMode(Row r)
    {
        string m = r.Aoe ? "AOE" : "单体";
        string s = Engine.StateStr(r.St);
        return s.Length > 0 ? s + " " + m : m;
    }
    static string RowKey(Row r) { return r.Pi + "|" + r.Seq + "|" + r.Sp + "|" + r.Exp; }
    bool IsIgnoredRow(Row r)
    {
        if (r == null || r.Grade != "偏差") return false;
        return ignoreRows.Contains(RowKey(r)) || ignoreCls.Contains(CatKey(r));
    }
    SplitContainer splitCtl;
    System.Windows.Forms.Timer shotTimer;
    System.Windows.Forms.Timer renderDelay;

    public MainForm(string startFile, string specMode, string aoeMode, string shot)
    {
        shotPath = shot;
        Text = "火法循环验证器 S3 · 图形界面";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1360, 860);
        MinimumSize = new Size(1260, 760);
        BackColor = Color.FromArgb(0xe4, 0xf2, 0xfb);
        Font = Theme.Ui;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;

        cfg = Program.LoadCfg(null, specMode, aoeMode);
        BuildUi();
        LoadWclHistory();
        loading = true;
        if (specMode == "sunfury") { cmbSpec.SelectedIndex = 0; manualSpec = true; }
        else if (specMode == "frostfire") { cmbSpec.SelectedIndex = 1; manualSpec = true; }
        else { cmbSpec.SelectedIndex = 0; manualSpec = false; }
        cmbSpell.SelectedIndex = 0;
        loading = false;

        Shown += delegate
        {
            try { if (splitCtl != null && splitCtl.Width > 690) splitCtl.SplitterDistance = 262; } catch { }
            if (!string.IsNullOrEmpty(startFile) && File.Exists(startFile)) LoadLocal(startFile, null);
            else ShowWelcome();
        };
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var br = new LinearGradientBrush(ClientRectangle, Theme.Sky1, Theme.Sky2, LinearGradientMode.Vertical))
            e.Graphics.FillRectangle(br, ClientRectangle);
    }

    // ================= 界面构建 =================
    void BuildUi()
    {
        var top = new Panel();
        top.Dock = DockStyle.Top; top.Height = 268; top.BackColor = Color.Transparent;
        top.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, top.Height - 1, top.Width, top.Height - 1);
        };

        // 第一行：WCL 链接 + 读取报告 + 历史
        wclBox = new Panel();
        wclBox.Location = new Point(14, 18); wclBox.Size = new Size(248, 24);
        wclBox.BackColor = Theme.Panel; wclBox.BorderStyle = BorderStyle.FixedSingle;
        txtWcl = new TextBox();
        txtWcl.BorderStyle = BorderStyle.None; txtWcl.BackColor = Theme.Panel; txtWcl.ForeColor = Theme.Dim;
        txtWcl.Font = Theme.Ui; txtWcl.Location = new Point(6, 4); txtWcl.Size = new Size(234, 18);
        txtWcl.Text = "粘贴WCL链接或报告代码";
        txtWcl.KeyPress += delegate(object s, KeyPressEventArgs ke)
        {
            if (wclPlaceholder && (!char.IsControl(ke.KeyChar) || ke.KeyChar == '\b'))
            {
                wclPlaceholder = false;
                txtWcl.Text = "";
                txtWcl.ForeColor = Theme.Fg;
            }
        };
        txtWcl.TextChanged += delegate
        {
            if (wclPlaceholder && txtWcl.Text != "粘贴WCL链接或报告代码")
            {
                wclPlaceholder = false;
                txtWcl.ForeColor = Theme.Fg;
            }
        };
        txtWcl.KeyDown += delegate(object s, KeyEventArgs ke)
        {
            if (ke.KeyCode == Keys.Enter) { ke.SuppressKeyPress = true; if (btnFetch.Enabled) FetchReport(); }
        };
        txtWcl.MouseUp += delegate(object s, MouseEventArgs me)
        {
            if (me.Button == MouseButtons.Right) ShowHistMenu(true);
        };
        wclBox.Click += delegate { txtWcl.Focus(); };
        wclBox.Controls.Add(txtWcl);
        top.Controls.Add(wclBox);

        btnFetch = MkButton("读取报告", 270, 18, 120, true); btnFetch.Height = 26; top.Controls.Add(btnFetch);
        btnHist = MkButton("历史", 398, 18, 120, true); btnHist.Height = 26; top.Controls.Add(btnHist);
        btnHist.Click += delegate { ShowHistMenu(false); };

        lblStatus = new Label();
        lblStatus.Text = "就绪"; lblStatus.ForeColor = Theme.Dim; lblStatus.BackColor = Color.Transparent;
        lblStatus.Font = Theme.Ui; lblStatus.AutoSize = false; lblStatus.TextAlign = ContentAlignment.MiddleRight;
        lblStatus.Location = new Point(700, 20); lblStatus.Size = new Size(520, 20);
        top.Controls.Add(lblStatus);
        top.Resize += delegate
        {
            try { lblStatus.Location = new Point(Math.Max(600, top.Width - 534), 20); lblStatus.Size = new Size(520, 20); } catch { }
        };

        // 第二行：场次 + 拉取并分析 + 导入本地日志
        cmbFight = MkCombo(14, 54, 248); top.Controls.Add(cmbFight);
        cmbFight.Items.Add(new ComboItem("场次", ""));
        cmbFight.SelectedIndex = 0;
        btnPull = MkButton("拉取并分析", 270, 54, 120, true); btnPull.Height = 26; top.Controls.Add(btnPull);
        btnOpen = MkButton("导入本地日志", 398, 54, 120, true); btnOpen.Height = 26; top.Controls.Add(btnOpen);

        // 第三行：角色 / 法术筛选 / 只看偏差 ±3 GCD / 专精
        cmbActor = MkCombo(14, 90, 248); top.Controls.Add(cmbActor);
        cmbActor.Items.Add(new ComboItem("角色", "")); cmbActor.SelectedIndex = 0;
        cmbSpell = new SpellCombo();
        cmbSpell.DropDownStyle = ComboBoxStyle.DropDownList; cmbSpell.FlatStyle = FlatStyle.Flat;
        cmbSpell.BackColor = Theme.Panel; cmbSpell.ForeColor = Theme.Fg; cmbSpell.Font = Theme.Ui;
        cmbSpell.Location = new Point(270, 90); cmbSpell.Size = new Size(248, 24);
        cmbSpell.PopupClick += delegate { ToggleSpellPop(); };
        top.Controls.Add(cmbSpell);
        UpdateSpellCombo();
        chkOnly = new CheckBox();
        chkOnly.Text = "只看偏差 ±3 GCD"; chkOnly.ForeColor = Theme.Dim; chkOnly.BackColor = Color.Transparent;
        chkOnly.Font = Theme.Ui; chkOnly.AutoSize = true; chkOnly.Location = new Point(526, 92);
        chkOnly.FlatStyle = FlatStyle.Flat;
        top.Controls.Add(chkOnly);
        cmbSpec = MkCombo(688, 90, 168);
        cmbSpec.Items.AddRange(new object[] { "日怒 Sunfury", "霜火 Frostfire" });
        top.Controls.Add(cmbSpec);

        // 第四行：全选分段 / 只看序列 / 倒退 / 前进
        btnAll = MkButton("全选分段", 14, 126, 120, false); btnAll.Height = 26; top.Controls.Add(btnAll);
        btnSeq = MkButton("只看序列", 142, 126, 120, false); btnSeq.Height = 26; top.Controls.Add(btnSeq);
        btnBack = MkButton("←", 270, 126, 56, false); btnBack.Height = 26; top.Controls.Add(btnBack);
        btnFwd = MkButton("→", 334, 126, 56, false); btnFwd.Height = 26; top.Controls.Add(btnFwd);

        // 统计卡片区
        var statsBlock = new Panel();
        statsBlock.Location = new Point(0, 160); statsBlock.Size = new Size(1340, 100);
        statsBlock.BackColor = Color.Transparent; statsBlock.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        top.Controls.Add(statsBlock);
        Panel c;
        c = MkCard(statsBlock, "已选场次", Theme.Fg, 14, 120, out lblPullCnt); lblPullCnt.Text = "—";
        c = MkCard(statsBlock, "死亡", Color.FromArgb(0x5b, 0x2e, 0x8f), 142, 120, out lblDur); lblDur.Text = "—";
        c = MkCard(statsBlock, "施法次数", Theme.Fg, 270, 120, out lblDec); lblDec.Text = "—";
        c = MkCard(statsBlock, "一致", Theme.OkC, 398, 120, out lblOk); lblOk.Text = "—";
        c = MkCard(statsBlock, "偏差", Theme.Bad, 526, 120, out lblDev); lblDev.Text = "—";
        lblDev.Parent.Cursor = Cursors.Hand; lblDev.Parent.DoubleClick += delegate { JumpNextGrade("偏差"); };
        lblDev.Cursor = Cursors.Hand; lblDev.DoubleClick += delegate { JumpNextGrade("偏差"); };
        c = MkCard(statsBlock, "边界", Theme.Warn, 654, 120, out lblBorder); lblBorder.Text = "—";
        lblBorder.Parent.Cursor = Cursors.Hand; lblBorder.Parent.DoubleClick += delegate { JumpNextGrade("边界"); };
        lblBorder.Cursor = Cursors.Hand; lblBorder.DoubleClick += delegate { JumpNextGrade("边界"); };
        c = MkCard(statsBlock, "一致率", Theme.Acc, 782, 120, out lblRate); lblRate.Text = "—";

        Controls.Add(top);

        // 主体：左侧场次表 + 法术统计，右侧时间轴
        var split = new SplitContainer();
        split.Dock = DockStyle.Fill; split.Orientation = Orientation.Vertical;
        split.SplitterWidth = 8; split.BackColor = Color.FromArgb(0xd6, 0xe8, 0xf5);
        split.BorderStyle = BorderStyle.None; split.IsSplitterFixed = true; split.FixedPanel = FixedPanel.Panel1;
        split.SplitterDistance = 262;
        Controls.Add(split);
        split.BringToFront();
        split.Panel1MinSize = 240; split.Panel2MinSize = 420;
        splitCtl = split;
        split.SizeChanged += delegate
        {
            try
            {
                if (split.SplitterDistance != 262 && split.Width > 262 + 420 + split.SplitterWidth)
                    split.SplitterDistance = 262;
            }
            catch { }
        };
        split.Panel1.BackColor = Color.Transparent;
        split.Panel2.BackColor = Color.Transparent;

        var left = new TableLayoutPanel();
        left.Dock = DockStyle.Fill; left.BackColor = Color.Transparent; left.ColumnCount = 1; left.RowCount = 2;
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 225));
        split.Panel1.Controls.Add(left);

        gridPulls = MakeGrid();
        gridPulls.ShowCellToolTips = false;
        gridPulls.Margin = new Padding(14, 4, 0, 4);
        gridPulls.MultiSelect = true;
        gridPulls.Columns.Add(Col("no", "场", 38, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
        gridPulls.Columns.Add(Col("dur", "时长", 56, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
        gridPulls.Columns.Add(Col("dec", "施法次数", 72, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
        gridPulls.Columns.Add(Col("rate", "一致率", 60, DataGridViewAutoSizeColumnMode.Fill, DataGridViewContentAlignment.MiddleCenter));
        gridPulls.SelectionChanged += delegate
        {
            if (building) return;
            if (renderDelay != null) { renderDelay.Stop(); renderDelay.Start(); }
        };
        gridPulls.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            string col = gridPulls.Columns[e.ColumnIndex].Name;
            if (col == "rate" && e.Value != null)
            {
                string t = Convert.ToString(e.Value);
                double v;
                if (double.TryParse(t.Replace("%", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                {
                    if (v >= 97.0) e.CellStyle.ForeColor = Theme.OkC;
                    else if (v >= 90.0) e.CellStyle.ForeColor = Theme.Warn;
                    else e.CellStyle.ForeColor = Theme.Bad;
                }
            }
        };
        left.Controls.Add(gridPulls, 0, 0);

        gridSp = MakeGrid();
        gridSp.ShowCellToolTips = false;
        gridSp.Margin = new Padding(14, 0, 0, 6);
        gridSp.ColumnHeadersHeight = 26;
        gridSp.RowTemplate.Height = 24;
        gridSp.Columns.Add(Col("sp", "偏差分类", 142, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleLeft));
        gridSp.Columns.Add(Col("n", "次数", 48, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
        gridSp.Columns.Add(Col("pct", "占比", 64, DataGridViewAutoSizeColumnMode.Fill, DataGridViewContentAlignment.MiddleCenter));
        gridSp.ScrollBars = ScrollBars.None;
        gridSp.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            List<Row> list = gridSp.Rows[e.RowIndex].Tag as List<Row>;
            if (list == null || list.Count == 0) return;
            if (devGroupRow == e.RowIndex) devGroupPos = (devGroupPos + 1) % list.Count;
            else { devGroupRow = e.RowIndex; devGroupPos = 0; }
            LocateTimelineRow(list[devGroupPos]);
        };
        spMenu = new ContextMenuStrip();
        spMenu.ShowImageMargin = false;
        spMenu.Opening += delegate
        {
            if (spMenu == null) return;
            spMenu.Items.Clear();
            int ri = gridSp.CurrentRow != null ? gridSp.CurrentRow.Index : -1;
            List<Row> list = ri >= 0 ? gridSp.Rows[ri].Tag as List<Row> : null;
            var mi = new ToolStripMenuItem("查看明细");
            mi.Enabled = list != null && list.Count > 0;
            mi.Click += delegate { if (list != null) ShowDevGroup(list, Convert.ToString(gridSp.Rows[ri].Cells[0].Value)); };
            spMenu.Items.Add(mi);
            if (list != null && list.Count > 0)
            {
                spMenu.Items.Add(new ToolStripSeparator());
                Row r0 = list[0];
                string ck = CatKey(r0);
                int n = 0;
                if (sets != null) foreach (ResultSet rs in sets) foreach (Row r in rs.Rows) if (r.Grade == "偏差" && CatKey(r) == ck) n++;
                bool on = ignoreCls.Contains(ck);
                var miIgn = new ToolStripMenuItem((on ? "取消忽略整类（共 " : "忽略整类（共 ") + n + " 次）");
                miIgn.Click += delegate { ToggleIgnoreClass(ck); };
                spMenu.Items.Add(miIgn);
            }
            if (ignoreCls.Count > 0 || ignoreRows.Count > 0)
            {
                spMenu.Items.Add(new ToolStripSeparator());
                var miClear = new ToolStripMenuItem("取消全部忽略（" + ignoreCls.Count + " 类 · " + ignoreRows.Count + " 行）");
                miClear.Click += delegate { ClearAllIgnores(); };
                spMenu.Items.Add(miClear);
            }
        };
        gridSp.CellMouseDown += delegate(object s, DataGridViewCellMouseEventArgs ce)
        {
            if (ce.Button != MouseButtons.Right || ce.RowIndex < 0 || ce.RowIndex >= gridSp.Rows.Count) return;
            if (!gridSp.Rows[ce.RowIndex].Selected)
            {
                gridSp.ClearSelection();
                gridSp.Rows[ce.RowIndex].Selected = true;
                int col = Math.Max(0, Math.Min(ce.ColumnIndex, gridSp.Columns.Count - 1));
                try { gridSp.CurrentCell = gridSp.Rows[ce.RowIndex].Cells[col]; } catch { }
            }
        };
        gridSp.ContextMenuStrip = spMenu;
        left.Controls.Add(gridSp, 0, 1);

        var right = new Panel();
        right.Dock = DockStyle.Fill; right.BackColor = Color.White; right.Padding = new Padding(0, 4, 14, 6);
        split.Panel2.Controls.Add(right);

        gridTl = MakeGrid();
        gridTl.Dock = DockStyle.Fill;
        gridTl.MultiSelect = true;
        gridTl.Columns.Add(Col("no", "场", 42, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
        gridTl.Columns.Add(Col("sec", "秒", 54, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
        gridTl.Columns.Add(Col("sp", "法术", 92, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
        gridTl.Columns.Add(Col("state", "状态", 380, DataGridViewAutoSizeColumnMode.Fill, DataGridViewContentAlignment.MiddleLeft));
        gridTl.Columns.Add(Col("exp", "APL 期望", 100, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleLeft));
        gridTl.Columns.Add(Col("grade", "判定", 76, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
        gridTl.ShowCellToolTips = false;
        gridTl.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) ShowDetailDialog(gridTl.Rows[e.RowIndex].Tag as Row);
        };
        gridTl.SelectionChanged += delegate
        {
            if (gridTl.SelectedRows.Count == 1)
            {
                int si = gridTl.SelectedRows[0].Index;
                for (int i = 0; i < gridTl.Rows.Count; i++)
                    gridTl.Rows[i].DefaultCellStyle.Font = (i == si) ? Theme.UiB : Theme.Ui;
            }
        };
        tlMenu = new ContextMenuStrip();
        tlMenu.ShowImageMargin = false;
        tlMenu.Opening += delegate
        {
            tlMenu.Items.Clear();
            Row r = gridTl.CurrentRow != null ? gridTl.CurrentRow.Tag as Row : null;
            if (r != null && r.Grade != "偏差")
            {
                var mi0 = new ToolStripMenuItem("该行判定为「" + r.Grade + "」，没有偏差可忽略");
                mi0.Enabled = false;
                tlMenu.Items.Add(mi0);
            }
            else if (r != null)
            {
                string ck = CatKey(r);
                bool ignCls = ignoreCls.Contains(ck);
                bool ignRow = ignoreRows.Contains(RowKey(r));
                var miRow = new ToolStripMenuItem((ignRow ? "取消忽略这一行" : "忽略这一行")
                    + "（第 " + r.Pi + " 场 " + r.InPull.ToString("0.0", CultureInfo.InvariantCulture) + "s）");
                if (ignCls && !ignRow) { miRow.Text = "本类已整类忽略（先取消整类再单行忽略）"; miRow.Enabled = false; }
                else miRow.Click += delegate { ToggleIgnoreRow(r); };
                tlMenu.Items.Add(miRow);
                int n = 0;
                if (sets != null) foreach (ResultSet rs in sets) foreach (Row x in rs.Rows) if (x.Grade == "偏差" && CatKey(x) == ck) n++;
                var miCls = new ToolStripMenuItem((ignCls ? "取消忽略整类（共 " : "忽略整类（共 ") + n + " 次）");
                miCls.Click += delegate { ToggleIgnoreClass(ck); };
                tlMenu.Items.Add(miCls);
            }
            if (ignoreCls.Count > 0 || ignoreRows.Count > 0)
            {
                tlMenu.Items.Add(new ToolStripSeparator());
                var miClear = new ToolStripMenuItem("取消全部忽略（" + ignoreCls.Count + " 类 · " + ignoreRows.Count + " 行）");
                miClear.Click += delegate { ClearAllIgnores(); };
                tlMenu.Items.Add(miClear);
            }
        };
        gridTl.CellMouseDown += delegate(object s, DataGridViewCellMouseEventArgs ce)
        {
            if (ce.Button != MouseButtons.Right || ce.RowIndex < 0 || ce.RowIndex >= gridTl.Rows.Count) return;
            if (!gridTl.Rows[ce.RowIndex].Selected)
            {
                gridTl.ClearSelection();
                gridTl.Rows[ce.RowIndex].Selected = true;
                int col = Math.Max(0, Math.Min(ce.ColumnIndex, gridTl.Columns.Count - 1));
                try { gridTl.CurrentCell = gridTl.Rows[ce.RowIndex].Cells[col]; } catch { }
            }
        };
        gridTl.ContextMenuStrip = tlMenu;
        right.Controls.Add(gridTl);

        lblEmpty = new Label();
        lblEmpty.Dock = DockStyle.Fill; lblEmpty.BackColor = Color.White; lblEmpty.ForeColor = Theme.Dim;
        lblEmpty.Font = new Font(Theme.UiFamilyName, 16F, FontStyle.Regular, GraphicsUnit.Pixel);
        lblEmpty.TextAlign = ContentAlignment.MiddleCenter;
        lblEmpty.Text = "";
        right.Controls.Add(lblEmpty);
        lblEmpty.BringToFront();

        renderDelay = new System.Windows.Forms.Timer();
        renderDelay.Interval = 40;
        renderDelay.Tick += delegate { renderDelay.Stop(); RenderTimeline(); PushNav(); };

        // 事件
        btnFetch.Click += delegate { FetchReport(); };
        btnPull.Click += delegate { PullAndAnalyze(); };
        btnOpen.Click += delegate { OpenLocal(); };
        btnAll.Click += delegate { SelectAllPulls(); };
        btnSeq.Click += delegate { ToggleSeqOnly(); };
        btnBack.Click += delegate { NavGo(-1); };
        btnFwd.Click += delegate { NavGo(1); };
        chkOnly.CheckedChanged += delegate { if (!loading && !navApply) { RenderTimeline(); PushNav(); } };
        cmbSpec.SelectedIndexChanged += delegate { OnModeChanged(); };
        cmbSpell.SelectedIndexChanged += delegate { if (!loading && !loadingSpell && !navApply) { RenderTimeline(); PushNav(); } };
        cmbActor.SelectedIndexChanged += delegate
        {
            if (loading || building) return;
            var ca = cmbActor.SelectedItem as ComboItem;
            if (ca != null && ca.Value.Length > 0 && !string.IsNullOrEmpty(logPath)) { guid = ca.Value; AnalyzeCurrent(); }
        };

        if (!string.IsNullOrEmpty(shotPath))
        {
            shotTimer = new System.Windows.Forms.Timer();
            shotTimer.Interval = 1800;
            shotTimer.Tick += delegate
            {
                shotTimer.Stop();
                try
                {
                    if (gridTl.Rows.Count > 0)
                    {
                        int pick = 0;
                        for (int i = 0; i < gridTl.Rows.Count; i++)
                            if (Convert.ToString(gridTl.Rows[i].Cells["grade"].Value).StartsWith("偏差")) { pick = i; break; }
                        gridTl.ClearSelection();
                        gridTl.Rows[pick].Selected = true;
                        gridTl.FirstDisplayedScrollingRowIndex = Math.Max(0, pick - 2);
                        Application.DoEvents();
                    }
                    using (var bmp = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                        bmp.Save(shotPath, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Close();
                }
                catch { Close(); }
            };
            shotTimer.Start();
        }
    }

    static DataGridViewColumn Col(string name, string header, int width, DataGridViewAutoSizeColumnMode mode, DataGridViewContentAlignment align)
    {
        var c = new DataGridViewTextBoxColumn();
        c.Name = name; c.HeaderText = header; c.Width = width;
        c.AutoSizeMode = mode; c.SortMode = DataGridViewColumnSortMode.NotSortable;
        c.DefaultCellStyle.Alignment = align;
        c.HeaderCell.Style.Alignment = align;
        return c;
    }

    static DataGridView MakeGrid()
    {
        var g = new DataGridView();
        g.Dock = DockStyle.Fill; g.BackgroundColor = Color.White; g.BorderStyle = BorderStyle.None;
        g.ReadOnly = true; g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false; g.RowHeadersVisible = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersHeight = 28;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.GridColor = Theme.Line;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.ShowCellToolTips = true;
        g.ColumnHeadersDefaultCellStyle.BackColor = Theme.HeadBg;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Fg;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.HeadBg;
        g.ColumnHeadersDefaultCellStyle.Font = Theme.UiB;
        g.DefaultCellStyle.BackColor = Color.White;
        g.DefaultCellStyle.ForeColor = Theme.Fg;
        g.DefaultCellStyle.SelectionBackColor = Theme.SelBg;
        g.DefaultCellStyle.SelectionForeColor = Theme.Fg;
        g.DefaultCellStyle.Font = Theme.Ui;
        g.DefaultCellStyle.Padding = new Padding(4, 3, 4, 3);
        g.RowTemplate.Height = 26;
        try
        {
            typeof(DataGridView).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.SetProperty,
                null, g, new object[] { true });
        }
        catch { }
        return g;
    }

    Button MkButton(string text, int x, int y, int w, bool primary) { return MkButton(text, x, y, w, primary, 30); }
    Button MkButton(string text, int x, int y, int w, bool primary, int h)
    {
        var b = new Button();
        b.Text = text; b.Location = new Point(x, y); b.Size = new Size(w, h);
        b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 1; b.Font = Theme.UiB; b.Cursor = Cursors.Hand;
        if (primary)
        {
            b.BackColor = Theme.Acc; b.ForeColor = Color.White; b.FlatAppearance.BorderColor = Theme.Acc;
            b.FlatAppearance.MouseOverBackColor = Theme.AccHover;
        }
        else
        {
            b.BackColor = Color.FromArgb(0xf3, 0xf9, 0xfd); b.ForeColor = Theme.Fg; b.FlatAppearance.BorderColor = Color.FromArgb(0xc8, 0xc8, 0xc8);
            b.FlatAppearance.MouseOverBackColor = Theme.SelBg;
        }
        return b;
    }

    ComboBox MkCombo(int x, int y, int w)
    {
        var c = new ComboBox();
        c.Location = new Point(x, y); c.Width = w; c.DropDownStyle = ComboBoxStyle.DropDownList;
        c.Font = Theme.Ui; c.FlatStyle = FlatStyle.Flat; c.BackColor = Color.White; c.ForeColor = Theme.Fg;
        c.Height = 24;
        return c;
    }

    Panel MkCard(Panel parent, string cap, Color valColor, int x, int w, out Label val)
    {
        var p = new Panel();
        p.Location = new Point(x, 8); p.Size = new Size(w, 72); p.BackColor = Color.White;
        p.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
        var lc = new Label();
        lc.Text = cap; lc.Location = new Point(2, 6); lc.Width = w - 4; lc.Height = 18;
        lc.TextAlign = ContentAlignment.MiddleCenter; lc.ForeColor = Theme.Fg; lc.Font = Theme.Small; lc.BackColor = Color.White;
        val = new Label();
        val.Text = "—"; val.Location = new Point(2, 28); val.Width = w - 4; val.Height = 32;
        val.TextAlign = ContentAlignment.MiddleCenter; val.Font = Theme.Big; val.ForeColor = valColor; val.BackColor = Color.White;
        p.Controls.Add(lc); p.Controls.Add(val);
        parent.Controls.Add(p);
        return p;
    }

    void RefreshAplInfo()
    {
        int lines = (cfg.AplText ?? "").Replace("\r", "").Split('\n').Length;
        SetStatus("APL：" + cfg.Src + " · " + lines + " 行 · 燃烧CD " + cfg.CombustionCd.ToString("0.0", CultureInfo.InvariantCulture)
            + "s · 流星CD 日怒" + cfg.SfMeteorCd.ToString("0.0", CultureInfo.InvariantCulture) + "/霜火" + cfg.FfMeteorCd.ToString("0.0", CultureInfo.InvariantCulture) + "s");
    }

    void OnModeChanged()
    {
        if (loading || building) return;
        manualSpec = true;
        cfg.SpecMode = cmbSpec.SelectedIndex == 1 ? "frostfire" : "sunfury";
        if (!string.IsNullOrEmpty(logPath)) AnalyzeCurrent();
    }

    void SetStatus(string s) { lblStatus.Text = s; try { Application.DoEvents(); } catch { } }

    void ShowWelcome()
    {
        lblEmpty.Visible = true; lblEmpty.BringToFront();
        gridPulls.Rows.Clear(); gridSp.Rows.Clear(); gridTl.Rows.Clear();
    }

    // ================= WCL 读取 =================
    enum CredResult { Cancel, Updated }

    // 参考奥法验证器：缺少密钥或密钥失效（401/403）时弹出凭据窗，现场填写并写回 ini 后继续读取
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

        var f = new Form
        {
            Text = "WCL 凭据", ClientSize = new Size(520, 320),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedSingle,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            Font = Theme.Ui, Padding = new Padding(0),
            AutoScaleMode = AutoScaleMode.None, BackColor = Color.White
        };
        Size szTitle = TextRenderer.MeasureText("读取 WCL 报告需要你自己的 API 凭据", Theme.UiB, new Size(boxW, 0), TextFormatFlags.WordBreak);
        Size szTip = TextRenderer.MeasureText(tipText, Theme.Small, new Size(boxW, 0), TextFormatFlags.WordBreak);
        var lblTitle = new Label
        {
            Text = "读取 WCL 报告需要你自己的 API 凭据", Location = new Point(padL, 14),
            Size = new Size(boxW, szTitle.Height), Font = Theme.UiB, ForeColor = Theme.Fg, BackColor = Color.Transparent
        };
        int yTip = 14 + szTitle.Height + 8;
        var lblTip = new Label
        {
            Text = tipText, Location = new Point(padL, yTip),
            Size = new Size(boxW, szTip.Height + 4), Font = Theme.Small, ForeColor = Theme.Dim, BackColor = Color.Transparent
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
            Font = Theme.Small, ForeColor = Theme.Dim, BackColor = Color.Transparent, AutoEllipsis = true
        };
        y += 26;
        int btnY = y;
        f.Controls.Add(lblTitle); f.Controls.Add(lblTip); f.Controls.Add(lblId); f.Controls.Add(txtId);
        f.Controls.Add(lblSec); f.Controls.Add(txtSec); f.Controls.Add(chkShow); f.Controls.Add(lblPath);

        var btnSave = MkButton("更新密钥", 380, btnY, 124, true);
        var btnCancel = MkButton("取消", 300, btnY, 68, false);
        f.Controls.Add(btnSave); f.Controls.Add(btnCancel);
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
                SetStatus("密钥已写入 " + p);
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
        f.ShowDialog(this);
        return res;
    }

    void FetchReport()
    {
        string url = wclPlaceholder ? "" : txtWcl.Text.Trim();
        if (url.Length == 0 || !WclInputOk(url))
        {
            MessageBox.Show(this, "请粘贴 Warcraft Logs 报告链接（例如 https://cn.warcraftlogs.com/reports/xxxx?fight=14），\n或只填报告代码（链接 /reports/ 后面那一段，例如 hwYQmZbjRXLcPCv3）。", "提示");
            return;
        }
        WclImport.LoadConfig(Path.GetDirectoryName(Application.ExecutablePath));
        if (!WclImport.HasCred)
        {
            if (AskCred() != CredResult.Updated)
            {
                SetStatus("未配置 WCL 凭据：无法读取报告");
                return;
            }
            WclImport.LoadConfig(Path.GetDirectoryName(Application.ExecutablePath));
            if (!WclImport.HasCred)
            {
                SetStatus("密钥没能保存下来：请检查程序所在目录是否可写（被系统保护时换个目录）");
                return;
            }
        }
        try
        {
            Cursor = Cursors.WaitCursor; SetStatus("正在读取 WCL 报告信息...");
            wclRep = WclImport.Fetch(url);
            AddWclHistory(url);
            manualSpec = false;
            building = true;
            cmbFight.Items.Clear();
            int wantFight = WclImport.FightIdFromUrl(url);
            int sel = 0, n = 0;
            foreach (WclFight f in wclRep.Fights)
            {
                cmbFight.Items.Add(new ComboItem("#" + f.Id + "  " + f.Name + "  (" + f.Dur.ToString("0", CultureInfo.InvariantCulture) + "s)", f.Id.ToString()));
                if (f.Id == wantFight) sel = n;
                n++;
            }
            cmbActor.Items.Clear();
            int ai = 0, an = 0;
            foreach (WclActor a in WclImport.Mages(wclRep))
            {
                cmbActor.Items.Add(new ComboItem(a.Name + " · " + a.Server + " · " + a.Fights + " 场", a.Id.ToString()));
                if ("Player (1)" == a.Name) ai = an;
                an++;
            }
            if (cmbFight.Items.Count > 0) cmbFight.SelectedIndex = sel;
            if (cmbActor.Items.Count > 0) cmbActor.SelectedIndex = (an > 1 ? ai : 0);
            // 记下这次选定的场次/角色：分析完日志后角色下拉框会被「解析出的玩家」替换，
            // 里面就不再是 WclActor 的 id 了，再次拉取时要靠这里记住的引用来对上。
            if (cmbFight.SelectedItem is ComboItem)
            {
                int fid0;
                if (int.TryParse(((ComboItem)cmbFight.SelectedItem).Value, out fid0))
                    foreach (WclFight f in wclRep.Fights) if (f.Id == fid0) curFight = f;
            }
            if (cmbActor.SelectedItem is ComboItem)
            {
                int aid0;
                if (int.TryParse(((ComboItem)cmbActor.SelectedItem).Value, out aid0))
                    foreach (WclActor a in wclRep.Actors) if (a.Id == aid0) curActor = a;
            }
            building = false;
            SetStatus("已读取报告「" + wclRep.Title + "」：" + wclRep.Fights.Count + " 场，选择场次后点「拉取并分析」");
        }
        catch (Exception ex)
        {
            building = false;
            SetStatus("读取报告失败：" + ex.Message);
            if ((ex.Message.IndexOf("401") >= 0 || ex.Message.IndexOf("403") >= 0 || ex.Message.IndexOf("拒权") >= 0) && AskCred() == CredResult.Updated)
            {
                Cursor = Cursors.Default;
                FetchReport();
                return;
            }
            MessageBox.Show(this, ex.Message, "读取报告失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { Cursor = Cursors.Default; }
    }

    void PullAndAnalyze()
    {
        // 已有报告就直接用（切换场次不该每次重读报告）；只有没读到过报告时才去读一次。
        if (wclRep == null) { FetchReport(); if (wclRep == null) { SetStatus("还没有可用的报告：请先粘贴 WCL 链接并点「读取报告」"); return; } }
        var cf = cmbFight.SelectedItem as ComboItem;
        var ca = cmbActor.SelectedItem as ComboItem;
        if (cf == null || ca == null) { MessageBox.Show(this, "请先选择场次与角色", "提示"); return; }
        int fid, aid;
        int.TryParse(cf.Value, out fid); int.TryParse(ca.Value, out aid);
        WclFight wf = null; WclActor wa = null;
        foreach (WclFight f in wclRep.Fights) if (f.Id == fid) wf = f;
        foreach (WclActor a in wclRep.Actors) if (a.Id == aid) wa = a;
        // 角色下拉框在分析过日志之后装的是「解析出的玩家」（Value 不是 WclActor id），
        // 这种时候沿用上次拉取用的角色，其次退回报告里的第一个法师，避免对不上就静默什么都不做。
        if (wa == null) wa = curActor;
        if (wa == null) { var ms = WclImport.Mages(wclRep); if (ms.Count > 0) wa = ms[0]; }
        if (wf == null && curFight != null && curFight.Id == fid) wf = curFight;
        if (wf == null || wa == null)
        {
            // 场次/角色对不上：只有当链接框里确实换了一份报告时才重读，普通切换场次不重读
            string wantCode = WclImport.Code(wclPlaceholder ? "" : txtWcl.Text.Trim());
            if (wantCode.Length >= 6 && !string.Equals(wantCode, wclRep.Code, StringComparison.OrdinalIgnoreCase))
            {
                FetchReport();
                if (wclRep != null)
                {
                    foreach (WclFight f in wclRep.Fights) { if (f.Id == fid) wf = f; }
                    foreach (WclActor a in wclRep.Actors) if (a.Id == aid) wa = a;
                }
            }
            if (wf == null || wa == null)
            {
                SetStatus("没有找到对应的场次或角色：请重新「读取报告」后在下方下拉框里再选一次");
                MessageBox.Show(this, "当前下拉框里的场次/角色不属于已读取的报告，请重新点「读取报告」后再选。", "无法拉取",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
        }
        try
        {
            Cursor = Cursors.WaitCursor;
            Directory.CreateDirectory(Program.CacheDir);
            string cache = Path.Combine(Program.CacheDir, wclRep.Code + "_f" + wf.Id + "_a" + wa.Id + WclImport.CacheTag + ".txt");
            if (!File.Exists(cache))
            {
                SetStatus("正在从 WCL 拉取 " + wf.Name + " ...");
                WclImport.OnWait = delegate(int sec) { SetStatus("WCL 限流，等待 " + sec + " 秒后重试..."); Thread.Sleep(50); };
                WclImport.BuildLog(wclRep, wf, wa, cache, delegate(string s) { SetStatus("拉取中：" + s); });
            }
            Cursor = Cursors.Default;
            LoadLocal(cache, wa.Name);
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            SetStatus("拉取失败：" + ex.Message);
            if ((ex.Message.IndexOf("401") >= 0 || ex.Message.IndexOf("403") >= 0 || ex.Message.IndexOf("拒权") >= 0) && AskCred() == CredResult.Updated)
            {
                PullAndAnalyze();
                return;
            }
            MessageBox.Show(this, ex.Message, "拉取失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void OpenLocal()
    {
        using (var dlg = new OpenFileDialog())
        {
            dlg.Title = "选择 WoWCombatLog 或合成日志";
            dlg.Filter = "日志文件 (*.txt;*.log)|*.txt;*.log|所有文件 (*.*)|*.*";
            if (dlg.ShowDialog(this) == DialogResult.OK) LoadLocal(dlg.FileName, null);
        }
    }

    void LoadLocal(string path, string preferName)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            SetStatus("正在解析日志：" + Path.GetFileName(path));
            logPath = path; Program.LastLogPath = path;
            manualSpec = false;
            if (seqOnly) ToggleSeqOnly();
            List<ComboItem> players = FindPlayers(path);
            building = true;
            cmbActor.Items.Clear();
            int sel = 0, n = 0;
            foreach (ComboItem it in players)
            {
                cmbActor.Items.Add(it);
                if (preferName != null && it.Text.StartsWith(preferName + " ·", StringComparison.Ordinal)) sel = n;
                n++;
            }
            if (cmbActor.Items.Count > 0) cmbActor.SelectedIndex = sel;
            guid = players.Count > 0 ? players[sel].Value : "";
            building = false;
            AnalyzeCurrent();
            Cursor = Cursors.Default;
        }
        catch (Exception ex)
        {
            building = false; Cursor = Cursors.Default;
            SetStatus("解析日志失败：" + ex.Message);
            MessageBox.Show(this, ex.Message, "解析失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    static List<ComboItem> FindPlayers(string path)
    {
        var list = new List<ComboItem>();
        var seen = new HashSet<string>();
        try
        {
            using (var sr = new StreamReader(path, Encoding.UTF8, true, 1 << 16))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (line.IndexOf("SPELL_CAST_SUCCESS", StringComparison.Ordinal) < 0) continue;
                    if (line.IndexOf(",190319,", StringComparison.Ordinal) < 0) continue;
                    var f = LogParser.CsvFields(line, 10);
                    if (f.Length <= 9) continue;
                    string g = f[1];
                    if (string.IsNullOrEmpty(g) || !seen.Add(g)) continue;
                    string nm = f.Length > 2 && f[2].Length > 0 ? f[2] : g;
                    list.Add(new ComboItem(nm + " · " + g, g));
                }
            }
        }
        catch { }
        return list;
    }

    // ================= 判定与展示 =================
    static int CountDeaths(string path, string guid)
    {
        int n = 0;
        try
        {
            using (var sr = new StreamReader(path, Encoding.UTF8, true, 1 << 16))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (line.IndexOf("UNIT_DIED", StringComparison.Ordinal) < 0 && line.IndexOf("PLAYER_DEATH", StringComparison.Ordinal) < 0) continue;
                    if (!string.IsNullOrEmpty(guid) && line.IndexOf(guid, StringComparison.Ordinal) < 0) continue;
                    if (line.IndexOf("Player-", StringComparison.Ordinal) >= 0 || line.IndexOf(guid ?? "", StringComparison.Ordinal) >= 0 || line.IndexOf("\"Player", StringComparison.Ordinal) >= 0) n++;
                }
            }
        }
        catch { }
        return n;
    }

    void AnalyzeCurrent()
    {
        if (string.IsNullOrEmpty(logPath) || !File.Exists(logPath)) { ShowWelcome(); return; }
        try
        {
            Cursor = Cursors.WaitCursor;
            var ca = cmbActor.SelectedItem as ComboItem;
            if (ca != null && ca.Value.Length > 0) guid = ca.Value;
            cfg.SpecMode = manualSpec ? (cmbSpec.SelectedIndex == 1 ? "frostfire" : "sunfury") : "auto";
            cfg.AoeMode = "auto";
            sets = Engine.AnalyzeFile(logPath, guid, cfg, null);
            if (!manualSpec && sets.Count > 0)
            {
                loading = true;
                cmbSpec.SelectedIndex = sets[0].Spec == "frostfire" ? 1 : 0;
                loading = false;
            }
            ignoreCls.Clear(); ignoreRows.Clear();
            nav.Clear(); navPos = -1;
            RebuildPullGrid();
            RenderTimeline();
            PushNav();
            try { if (gridTl.Rows.Count > 0) gridTl.Focus(); } catch { }
            double dur = 0;
            foreach (ResultSet rs in sets)
            {
                if (Program.PullsStatic != null && rs.Pi >= 1 && rs.Pi <= Program.PullsStatic.Count)
                    dur += Program.PullsStatic[rs.Pi - 1].Dur;
            }
            lblDur.Text = CountDeaths(logPath, guid).ToString();
            lblPullCnt.Text = sets.Count.ToString();
            SetStatus("已判定 " + Path.GetFileName(logPath) + " · " + sets.Count + " 场 · 一致率 " + lblRate.Text);
        }
        catch (Exception ex)
        {
            SetStatus("判定失败：" + ex.Message);
            MessageBox.Show(this, ex.Message, "判定失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { Cursor = Cursors.Default; }
    }

    void RebuildPullGrid()
    {
        building = true;
        gridPulls.Rows.Clear();
        for (int i = 0; i < sets.Count; i++)
        {
            ResultSet rs = sets[i];
            double d = 0;
            if (Program.PullsStatic != null && rs.Pi >= 1 && rs.Pi <= Program.PullsStatic.Count) d = Program.PullsStatic[rs.Pi - 1].Dur;
            int ok, dev, bd;
            PullCounts(rs, out ok, out dev, out bd);
            int dec = ok + dev;
            double rate = dec > 0 ? 100.0 * ok / dec : 0;
            var row = gridPulls.Rows[gridPulls.Rows.Add(
                "#" + rs.Pi,
                d > 0 ? d.ToString("0", CultureInfo.InvariantCulture) + "s" : "—",
                dec.ToString(),
                dec > 0 ? rate.ToString("0.00", CultureInfo.InvariantCulture) + "%" : "—")];
            row.Tag = i;
            foreach (DataGridViewCell cell in row.Cells)
            {
                cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }
        if (gridPulls.Rows.Count > 0)
        {
            gridPulls.ClearSelection();
            gridPulls.Rows[0].Selected = true;
        }
        building = false;
    }

    HashSet<int> SelectedSetIndexes()
    {
        var set = new HashSet<int>();
        if (gridPulls == null || gridPulls.Rows.Count == 0) return set;
        foreach (DataGridViewRow row in gridPulls.SelectedRows)
            if (row.Tag is int) set.Add((int)row.Tag);
        if (set.Count == 0)
            for (int i = 0; i < gridPulls.Rows.Count; i++) set.Add(i);
        return set;
    }

    void PullCounts(ResultSet rs, out int ok, out int dev, out int bd)
    {
        ok = 0; dev = 0; bd = 0;
        foreach (Row r in rs.Rows)
        {
            if (IsIgnoredRow(r)) continue;
            if (r.Grade == "一致") ok++;
            else if (r.Grade == "偏差") dev++;
            else if (r.Grade == "边界") bd++;
        }
    }

    void ToggleIgnoreRow(Row r)
    {
        string k = RowKey(r);
        if (ignoreRows.Contains(k)) ignoreRows.Remove(k); else ignoreRows.Add(k);
        RefreshIgnore();
    }

    void ToggleIgnoreClass(string ck)
    {
        if (ignoreCls.Contains(ck)) ignoreCls.Remove(ck); else ignoreCls.Add(ck);
        RefreshIgnore();
    }

    void ClearAllIgnores()
    {
        ignoreCls.Clear(); ignoreRows.Clear();
        RefreshIgnore();
    }

    void RefreshIgnore()
    {
        try
        {
            if (sets != null)
            {
                for (int i = 0; i < sets.Count && i < gridPulls.Rows.Count; i++)
                {
                    ResultSet rs = sets[i];
                    int ok, dev, bd;
                    PullCounts(rs, out ok, out dev, out bd);
                    int dec = ok + dev;
                    gridPulls.Rows[i].Cells["dec"].Value = dec.ToString();
                    gridPulls.Rows[i].Cells["rate"].Value = dec > 0 ? (100.0 * ok / dec).ToString("0.00", CultureInfo.InvariantCulture) + "%" : "—";
                }
            }
        }
        catch { }
        Row keepRow = null;
        int keepScroll = 0;
        try
        {
            if (gridTl.SelectedRows.Count > 0) keepRow = gridTl.SelectedRows[0].Tag as Row;
            keepScroll = gridTl.FirstDisplayedScrollingRowIndex;
        }
        catch { }
        RenderTimeline();
        if (keepRow != null)
        {
            for (int i = 0; i < gridTl.Rows.Count; i++)
            {
                if (!ReferenceEquals(gridTl.Rows[i].Tag, keepRow)) continue;
                gridTl.ClearSelection();
                gridTl.Rows[i].Selected = true;
                gridTl.CurrentCell = gridTl.Rows[i].Cells["state"];
                break;
            }
        }
        try
        {
            if (gridTl.Rows.Count > 0 && keepScroll >= 0)
                gridTl.FirstDisplayedScrollingRowIndex = Math.Min(keepScroll, gridTl.Rows.Count - 1);
        }
        catch { }
        PushNav();
    }

    void RenderTimeline()
    {
        if (sets == null) return;
        HashSet<int> selIdx = SelectedSetIndexes();
        bool filterAll = spellSel.Count == 0;

        int totOk = 0, totDev = 0, totBorder = 0, totDec = 0;
        foreach (int idx in selIdx)
        {
            if (idx < 0 || idx >= sets.Count) continue;
            int ok, dev, bd;
            PullCounts(sets[idx], out ok, out dev, out bd);
            totOk += ok; totDev += dev; totBorder += bd;
        }
        totDec = totOk + totDev;
        lblOk.Text = totOk.ToString(); lblDev.Text = totDev.ToString(); lblBorder.Text = totBorder.ToString();
        lblDec.Text = totDec.ToString();
        lblRate.Text = totDec > 0 ? (100.0 * totOk / totDec).ToString("0.00", CultureInfo.InvariantCulture) + "%" : "—";

        // 左下：偏差明细（按 法术→期望 / APL 行 分组）
        gridSp.Rows.Clear();
        var devGrp = new Dictionary<string, List<Row>>();
        foreach (int idx in selIdx)
        {
            if (idx < 0 || idx >= sets.Count) continue;
            foreach (Row r in sets[idx].Rows)
            {
                if (r.Grade != "偏差") continue;
                if (IsIgnoredRow(r)) continue;
                if (!filterAll && !spellSel.Contains(r.Sp)) continue;
                string key = CatLabel(r);
                List<Row> lst;
                if (!devGrp.TryGetValue(key, out lst)) { lst = new List<Row>(); devGrp[key] = lst; }
                lst.Add(r);
            }
        }
        devGroupRow = -1; devGroupPos = -1;
        var devList = new List<KeyValuePair<string, List<Row>>>(devGrp);
        devList.Sort(delegate(KeyValuePair<string, List<Row>> x, KeyValuePair<string, List<Row>> y)
        {
            int c = y.Value.Count.CompareTo(x.Value.Count);
            return c != 0 ? c : string.CompareOrdinal(x.Key, y.Key);
        });
        foreach (var kv in devList)
        {
            string nm = kv.Key;     // 形如 "D3 火冲无热力迸发"（与奥法验证器一致：分类行自带标号）
            double share = totDec > 0 ? 100.0 * kv.Value.Count / totDec : 0;
            int ri = gridSp.Rows.Add(nm, kv.Value.Count.ToString(), share.ToString("0.0", CultureInfo.InvariantCulture) + "%");
            gridSp.Rows[ri].Tag = kv.Value;
            gridSp.Rows[ri].Cells[1].Style.ForeColor = Theme.Bad;
            gridSp.Rows[ri].Cells[2].Style.ForeColor = Theme.Dim;
        }

        // 右侧时间轴
        gridTl.SuspendLayout();
        gridTl.Rows.Clear();
        foreach (int idx in selIdx)
        {
            if (idx < 0 || idx >= sets.Count) continue;
            ResultSet rs = sets[idx];
            foreach (Row r in rs.Rows)
            {
                if (!filterAll && !spellSel.Contains(r.Sp)) continue;
                if (chkOnly.Checked && r.Grade == "一致") continue;
                bool ignored = IsIgnoredRow(r);
                int ri = gridTl.Rows.Add(
                    "#" + rs.Pi,
                    r.InPull.ToString("0.0", CultureInfo.InvariantCulture),
                    Ids.Name(r.Sp),
                    StateWithMode(r),
                    Ids.Name(r.Exp),
                    seqOnly ? "—" : (ignored ? "忽略" : GradeTxt(r)));
                DataGridViewRow gr = gridTl.Rows[ri];
                gr.Tag = r;
                                if (seqOnly) continue;
                if (ignored)
                {
                    gr.DefaultCellStyle.BackColor = Color.FromArgb(0xf0, 0xf0, 0xf0);
                    gr.DefaultCellStyle.ForeColor = Theme.Dim;
                    gr.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0xd4, 0xd4, 0xd4);
                    gr.DefaultCellStyle.SelectionForeColor = Theme.Dim;
                }
                else if (r.Grade == "偏差")
                {
                    gr.DefaultCellStyle.BackColor = Theme.BadBg; gr.DefaultCellStyle.ForeColor = Theme.BadFg;
                    gr.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0xf4, 0xa6, 0xae);
                    gr.DefaultCellStyle.SelectionForeColor = Theme.BadFg;
                }
                else if (r.Grade == "边界")
                {
                    gr.DefaultCellStyle.BackColor = Theme.BorderBg; gr.DefaultCellStyle.ForeColor = Theme.BorderFg;
                    gr.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0xf5, 0xd8, 0x7a);
                    gr.DefaultCellStyle.SelectionForeColor = Theme.BorderFg;
                }
            }
        }
        gridTl.ResumeLayout();
        bool has = gridTl.Rows.Count > 0;
        lblEmpty.Visible = !has;
        if (!has)
        {
            lblEmpty.Text = "";
            lblEmpty.BringToFront();
        }
    }

    // ================= 分段 / 序列 / 导航 =================
    void SelectAllPulls()
    {
        if (gridPulls.Rows.Count == 0) return;
        building = true;
        gridPulls.ClearSelection();
        foreach (DataGridViewRow r in gridPulls.Rows) r.Selected = true;
        building = false;
        RenderTimeline();
        PushNav();
    }

    void ToggleSeqOnly()
    {
        seqOnly = !seqOnly;
        btnSeq.Text = seqOnly ? "返回判定" : "只看序列";
        btnSeq.BackColor = seqOnly ? Theme.Acc : Color.FromArgb(0xf3, 0xf9, 0xfd);
        btnSeq.ForeColor = seqOnly ? Color.White : Theme.Fg;
        btnSeq.FlatAppearance.BorderColor = Color.FromArgb(0xc8, 0xc8, 0xc8);
        btnSeq.FlatAppearance.MouseOverBackColor = seqOnly ? Theme.AccHover : Theme.SelBg;
        RenderTimeline();
        SetStatus(seqOnly ? "只看序列：仅显示施法序列，不做偏差着色与判定" : "已返回判定模式");
    }

    NavState CaptureNav()
    {
        var st = new NavState();
        var ps = new List<int>();
        foreach (DataGridViewRow r in gridPulls.SelectedRows) ps.Add(r.Index);
        ps.Sort();
        st.Pulls = ps.ToArray();
        st.SpellIndex = cmbSpell.SelectedIndex;
        try { st.ScrollRow = gridTl.FirstDisplayedScrollingRowIndex; } catch { st.ScrollRow = 0; }
        return st;
    }

    static bool SameNav(NavState a, NavState b)
    {
        if (a == null || b == null) return false;
        if (a.SpellIndex != b.SpellIndex) return false;
        if ((a.Pulls ?? new int[0]).Length != (b.Pulls ?? new int[0]).Length) return false;
        int[] pa = a.Pulls ?? new int[0]; int[] pb = b.Pulls ?? new int[0];
        for (int i = 0; i < pa.Length; i++) if (pa[i] != pb[i]) return false;
        return true;
    }

    void PushNav()
    {
        if (navApply || sets == null || sets.Count == 0) return;
        NavState st = CaptureNav();
        if (navPos >= 0 && navPos < nav.Count && SameNav(nav[navPos], st)) return;
        if (navPos < nav.Count - 1) nav.RemoveRange(navPos + 1, nav.Count - navPos - 1);
        nav.Add(st); navPos = nav.Count - 1;
        if (nav.Count > 120) { nav.RemoveAt(0); navPos--; }
    }

    void NavGo(int dir)
    {
        if (nav.Count == 0) return;
        int np = navPos + dir;
        if (np < 0 || np >= nav.Count) return;
        navPos = np;
        navApply = true;
        try
        {
            NavState st = nav[np];
            loading = true;
            if (st.SpellIndex >= 0 && st.SpellIndex < cmbSpell.Items.Count) cmbSpell.SelectedIndex = st.SpellIndex;
            loading = false;
            building = true;
            gridPulls.ClearSelection();
            foreach (int i in st.Pulls) if (i >= 0 && i < gridPulls.Rows.Count) gridPulls.Rows[i].Selected = true;
            building = false;
            RenderTimeline();
            try { if (st.ScrollRow >= 0 && st.ScrollRow < gridTl.Rows.Count) gridTl.FirstDisplayedScrollingRowIndex = st.ScrollRow; } catch { }
        }
        finally { navApply = false; }
    }

    // ================= WCL 链接历史 =================
    string WclHistPath
    {
        get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "wcl_history.txt"); }
    }

    // 输入可以是完整链接，也可以只有报告代码（/reports/ 后面那一段）
    static bool WclInputOk(string s)
    {
        s = (s ?? "").Trim();
        if (s.Length == 0) return false;
        if (s.IndexOf("warcraftlogs.com", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (s.IndexOf(' ') >= 0 || s.IndexOf('/') >= 0 || s.IndexOf('?') >= 0 || s.IndexOf('#') >= 0) return false;
        return System.Text.RegularExpressions.Regex.IsMatch(s, @"^[A-Za-z0-9]{6,32}$");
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
        // 只填了报告代码：统一成完整链接，历史记录与去重口径保持一致
        if (WclInputOk(s)) return "https://www.warcraftlogs.com/reports/" + s;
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
        catch { }
    }

    void SaveWclHistory()
    {
        try { File.WriteAllLines(WclHistPath, wclHist.ToArray(), new UTF8Encoding(false)); }
        catch { }
    }

    void AddWclHistory(string link)
    {
        string s = NormWclLink(link);
        if (s == "" || s == "https://www.warcraftlogs.com/reports/") return;
        wclHist.Remove(s);
        wclHist.Insert(0, s);
        while (wclHist.Count > 30) wclHist.RemoveAt(wclHist.Count - 1);
        SaveWclHistory();
    }

    void ShowHistMenu(bool fromRightClick)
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
            foreach (string link0 in wclHist)
            {
                string link = link0;
                var mi = new ToolStripMenuItem(link);
                mi.Tag = link;
                mi.ToolTipText = "左键填入输入框；右键直接删除这一条";
                mi.Click += delegate
                {
                    wclPlaceholder = false;
                    txtWcl.ForeColor = Theme.Fg;
                    txtWcl.Text = link;
                    SetStatus("已填入历史链接，点「读取报告」");
                };
                mi.MouseDown += delegate(object s3, MouseEventArgs me)
                {
                    if (me.Button != MouseButtons.Right) return;
                    wclHist.Remove(link);
                    SaveWclHistory();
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
            string cur = NormWclLink(wclPlaceholder ? "" : txtWcl.Text);
            var del = new ToolStripMenuItem("删除这一条链接");
            del.Enabled = wclHist.Contains(cur);
            del.Click += delegate
            {
                wclHist.Remove(cur);
                SaveWclHistory();
                wclPlaceholder = true;
                txtWcl.ForeColor = Theme.Dim;
                txtWcl.Text = "粘贴WCL链接或报告代码";
                SetStatus("已删除这条链接的历史记录（剩 " + wclHist.Count + " 条）");
            };
            menu.Items.Add(del);
        }
        var clr = new ToolStripMenuItem("清空历史记录");
        clr.Enabled = wclHist.Count > 0;
        clr.Click += delegate { wclHist.Clear(); SaveWclHistory(); SetStatus("WCL 链接历史已清空"); };
        menu.Items.Add(clr);
        if (fromRightClick) menu.Show(txtWcl, new Point(0, txtWcl.Height));
        else menu.Show(btnHist, new Point(0, btnHist.Height));
    }

    void JumpNextGrade(string grade)
    {
        if (gridTl.Rows.Count == 0) return;
        int start = gridTl.SelectedRows.Count > 0 ? gridTl.SelectedRows[0].Index + 1 : 0;
        for (int k = 0; k < gridTl.Rows.Count; k++)
        {
            int i = (start + k) % gridTl.Rows.Count;
            if (Convert.ToString(gridTl.Rows[i].Cells["grade"].Value).StartsWith(grade))
            {
                gridTl.ClearSelection();
                gridTl.Rows[i].Selected = true;
                gridTl.CurrentCell = gridTl.Rows[i].Cells["state"];
                gridTl.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 2);
                PushNav();
                return;
            }
        }
    }

    void ShowDetailDialog(Row r)
    {
        if (r == null) return;
        var sb = new StringBuilder();
        sb.AppendLine("【" + GradeTxt(r) + "】  " + r.InPull.ToString("0.0", CultureInfo.InvariantCulture) + "s   实际：" + Ids.Label(r.Sp));
        if (!string.IsNullOrEmpty(r.Tag)) sb.AppendLine("偏差分类：" + r.Tag);
        sb.AppendLine("APL 期望：" + Ids.Label(r.Exp));
        sb.AppendLine("当前模式：" + (r.Aoe ? "AOE" : "单体") + "（按 点燃/流星/烈焰风暴/临界爆发符文 命中目标数自动判断）");
        sb.AppendLine("APL 行号：L" + r.AplLine);
        sb.AppendLine("APL 原文：");
        sb.AppendLine(r.LineText ?? "");
        sb.AppendLine();
        sb.AppendLine("判定状态（施法起点 " + r.Start.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "，判定时点 = 起点前 40 ms）：");
        sb.AppendLine("  " + Engine.StateStr(r.St));
        sb.AppendLine("  热力迸发 Heating Up：" + (r.St.Heating ? "有" : "无"));
        sb.AppendLine("  炽热连击 Hot Streak!：" + (r.St.Hot ? "有" : "无"));
        sb.AppendLine("  燃烧 Combustion：" + (r.St.Comb ? "有（剩余 " + r.St.CombRemain.ToString("0.00", CultureInfo.InvariantCulture) + "s）" : "无")
            + "   燃烧CD剩余 " + r.St.CombCdRemain.ToString("0.0", CultureInfo.InvariantCulture) + "s");
        sb.AppendLine("  流星 CD 剩余：" + r.St.MetCdRemain.ToString("0.0", CultureInfo.InvariantCulture) + "s"
            + "   即将进入燃烧预读：" + (r.St.CombSoon ? "是" : "否"));
        sb.AppendLine("  灼烧执行阶段：" + (r.St.ScorchExec ? "是" : "否")
            + "   灼烧接炎爆条件：" + (r.St.RecentScorchHeat ? "满足" : "不满足")
            + "   过热高温：" + (r.St.Hyper ? "有" : "无")
            + "   热能闪光：" + (r.St.Shimmer ? "有" : "无"));
        sb.AppendLine();
        sb.AppendLine("原因说明：");
        sb.AppendLine("  " + r.Why);
        sb.AppendLine();
        sb.AppendLine("上一发被检查法术：" + r.Prev);
        sb.AppendLine("施法成功时间：" + r.T.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "（施法起点 " + r.Start.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "）");
        if (!string.IsNullOrEmpty(r.BorderAlt))
            sb.AppendLine("边界替代期望：" + Ids.Name(r.BorderAlt) + "（±40ms 窗口另一端）");

        using (var f = new Form())
        {
            f.Text = "判定详情 · 火法循环验证器 S3";
            f.StartPosition = FormStartPosition.CenterParent;
            f.Size = new Size(760, 580); f.MinimumSize = new Size(560, 400);
            f.BackColor = Color.White; f.Font = Theme.Ui;
            f.AutoScaleMode = AutoScaleMode.None;
            var txt = new TextBox();
            txt.Multiline = true; txt.ReadOnly = true; txt.ScrollBars = ScrollBars.Both; txt.WordWrap = false;
            txt.Dock = DockStyle.Fill; txt.BorderStyle = BorderStyle.None;
            txt.BackColor = Color.White; txt.ForeColor = Theme.Fg;
            txt.Font = new Font(Theme.UiFamilyName, 13F, FontStyle.Regular, GraphicsUnit.Pixel);
            txt.Text = sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
            var bar = new Panel(); bar.Dock = DockStyle.Bottom; bar.Height = 46; bar.BackColor = Theme.HeadBg;
            var ok = MkButton("关闭", 14, 9, 86, true); ok.Height = 28;
            ok.Click += delegate { f.Close(); };
            bar.Controls.Add(ok);
            f.Controls.Add(txt); f.Controls.Add(bar);
            f.ShowDialog(this);
        }
    }

    string SpellSelText()
    {
        if (spellSel.Count == 0) return "全部法术";
        if (spellSel.Count == 1) return Ids.Name(spellSel[0]);
        string a = Ids.Name(spellSel[0]), b = Ids.Name(spellSel[1]);
        return spellSel.Count == 2 ? a + "、" + b : a + "、" + b + " 等 " + spellSel.Count + " 种";
    }

    void UpdateSpellCombo()
    {
        loadingSpell = true;
        cmbSpell.Items.Clear();
        cmbSpell.Items.Add(SpellSelText());
        cmbSpell.SelectedIndex = 0;
        loadingSpell = false;
        SyncSpellList();
    }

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
        UpdateSpellCombo();
    }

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
        if (popFilter == null) { popFilter = new PopupDismissFilter(this); Application.AddMessageFilter(popFilter); }
        // 浮层做成主窗体内部的面板（不是独立窗口）：既不会抢焦点，也不会在点第二次时“切到别的窗口”
        spellPop = new PopupPanel
        {
            BackColor = Theme.Panel, BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.Ui, Size = new Size(cmbSpell.Width, 240), Padding = new Padding(1), Visible = false
        };
        spellList = new CheckedListBox
        {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, CheckOnClick = true,
            BackColor = Theme.Panel, ForeColor = Theme.Fg, Font = Theme.Ui, IntegralHeight = false
        };
        foreach (string s in SpellLabels) spellList.Items.Add(s);
        spellList.ItemCheck += delegate(object s, ItemCheckEventArgs e)
        {
            if (spellSync) return;
            int idx = e.Index;
            BeginInvoke(new Action(delegate { ApplySpellChecks(idx); }));
        };
        spellList.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) HideSpellPop(); };
        spellPop.Controls.Add(spellList);
        Controls.Add(spellPop);
        spellPop.BringToFront();
    }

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
        RenderTimeline();
        PushNav();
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
        Point sc = cmbSpell.PointToScreen(new Point(0, cmbSpell.Height + 2));
        spellPop.Location = PointToClient(sc);
        spellPopShown = DateTime.Now;
        spellPop.Visible = true;
        spellPop.BringToFront();
    }

    void HideSpellPop()
    {
        if (spellPop == null || !spellPop.Visible) return;
        spellPop.Hide();
    }

    void LocateTimelineRow(Row target)
    {
        if (gridTl.Rows.Count == 0) return;
        int n = gridTl.Rows.Count;
        int start = 0;
        if (gridTl.SelectedRows.Count > 0) start = Math.Max(0, gridTl.SelectedRows[0].Index);
        for (int k = 0; k < n; k++)
        {
            int i = (start + k) % n;
            if (!ReferenceEquals(gridTl.Rows[i].Tag, target)) continue;
            gridTl.ClearSelection();
            gridTl.Rows[i].Selected = true;
            gridTl.CurrentCell = gridTl.Rows[i].Cells["state"];
            gridTl.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 2);
            PushNav();
            return;
        }
    }

    void ShowDevGroup(List<Row> list, string title)
    {
        Row picked = null;
        using (var f = new Form())
        {
            f.Text = "偏差明细 · " + title + "（" + list.Count + " 条）";
            f.StartPosition = FormStartPosition.CenterParent;
            f.Size = new Size(980, 520); f.MinimumSize = new Size(760, 360);
            f.Font = Theme.Ui; f.BackColor = Color.White; f.AutoScaleMode = AutoScaleMode.None;
            var g = MakeGrid();
            g.Dock = DockStyle.Fill;
            g.Columns.Add(Col("no", "场", 46, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
            g.Columns.Add(Col("sec", "秒", 62, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
            g.Columns.Add(Col("sp", "实际", 86, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
            g.Columns.Add(Col("exp", "APL 期望", 86, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
            g.Columns.Add(Col("line", "APL 行", 64, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleCenter));
            g.Columns.Add(Col("state", "状态", 260, DataGridViewAutoSizeColumnMode.None, DataGridViewContentAlignment.MiddleLeft));
            g.Columns.Add(Col("why", "原因说明", 360, DataGridViewAutoSizeColumnMode.Fill, DataGridViewContentAlignment.MiddleLeft));
            foreach (Row r in list)
            {
                string pi = "#" + r.Pi;
                int ri = g.Rows.Add(pi, r.InPull.ToString("0.0", CultureInfo.InvariantCulture), Ids.Name(r.Sp), Ids.Name(r.Exp),
                    "L" + r.AplLine, StateWithMode(r), r.Why);
                g.Rows[ri].Tag = r;
                g.Rows[ri].DefaultCellStyle.BackColor = Theme.BadBg;
                g.Rows[ri].DefaultCellStyle.ForeColor = Theme.BadFg;
                g.Rows[ri].DefaultCellStyle.SelectionBackColor = Color.FromArgb(0xf4, 0xa6, 0xae);
                g.Rows[ri].DefaultCellStyle.SelectionForeColor = Theme.BadFg;
            }
            g.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                picked = g.Rows[e.RowIndex].Tag as Row;
                f.DialogResult = DialogResult.OK;
                f.Close();
            };
            var bar = new Panel(); bar.Dock = DockStyle.Bottom; bar.Height = 44; bar.BackColor = Theme.HeadBg;
            var ok = MkButton("关闭", 14, 8, 86, true); ok.Height = 28;
            ok.Click += delegate { f.Close(); };
            var tip = new Label(); tip.Text = "双击任意一行定位到时间轴对应行"; tip.AutoSize = true;
            tip.ForeColor = Theme.Dim; tip.BackColor = Color.Transparent; tip.Font = Theme.Small;
            tip.Location = new Point(116, 15);
            bar.Controls.Add(ok); bar.Controls.Add(tip);
            f.Controls.Add(g); f.Controls.Add(bar);
            f.ShowDialog(this);
        }
        if (picked != null) LocateTimelineRow(picked);
    }

    void EditApl()
    {
        using (var f = new Form())
        {
            f.Text = "编辑 APL · 12.2火v1.simc";
            f.StartPosition = FormStartPosition.CenterParent; f.Size = new Size(1100, 760);
            f.MinimumSize = new Size(800, 500); f.Font = Theme.Ui; f.BackColor = Color.White;
            f.AutoScaleMode = AutoScaleMode.None;
            var txt = new TextBox();
            txt.Multiline = true; txt.ScrollBars = ScrollBars.Both; txt.WordWrap = false;
            txt.Dock = DockStyle.Fill; txt.Font = Theme.Mono; txt.Text = cfg.AplText.Replace("\r\n", "\n");
            var bar = new Panel(); bar.Dock = DockStyle.Bottom; bar.Height = 46; bar.BackColor = Theme.HeadBg;
            var bOk = MkButton("应用并重新判定", 12, 8, 136, true);
            var bDef = MkButton("恢复内置默认", 156, 8, 110, false);
            var bCancel = MkButton("取消", 274, 8, 74, false);
            bar.Controls.Add(bOk); bar.Controls.Add(bDef); bar.Controls.Add(bCancel);
            f.Controls.Add(txt); f.Controls.Add(bar);
            bCancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            bDef.Click += delegate { txt.Text = AplDoc.DefaultText; };
            bOk.Click += delegate
            {
                string err;
                Cfg nc = AplDoc.Parse(txt.Text, "用户编辑 APL", out err);
                if (nc == null) { MessageBox.Show(f, "APL 无效：" + err, "APL 校验失败"); return; }
                if (err != "") { MessageBox.Show(f, err, "APL 校验提示"); return; }
                nc.SpecMode = cfg.SpecMode; nc.AoeMode = cfg.AoeMode;
                cfg = nc;
                RefreshAplInfo();
                f.DialogResult = DialogResult.OK; f.Close();
            };
            if (f.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(logPath)) AnalyzeCurrent();
        }
    }

    void ExportReport()
    {
        if (sets == null || sets.Count == 0) { MessageBox.Show(this, "当前还没有可导出的判定结果", "提示"); return; }
        using (var dlg = new SaveFileDialog())
        {
            dlg.Title = "导出火法验证报告";
            dlg.Filter = "Markdown 报告 (*.md)|*.md|文本文件 (*.txt)|*.txt";
            dlg.FileName = "火法循环验证报告_S3.md";
            dlg.InitialDirectory = Program.AppDir;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                File.WriteAllText(dlg.FileName, Engine.BuildReport(sets, cfg), new UTF8Encoding(false));
                SetStatus("报告已导出：" + dlg.FileName);
            }
            catch (Exception ex) { MessageBox.Show(this, "导出失败：" + ex.Message, "导出失败"); }
        }
    }
}

class SpellCombo : ComboBox
{
    public event EventHandler PopupClick;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0201)
        {
            if (PopupClick != null) PopupClick(this, EventArgs.Empty);
            return;
        }
        if (m.Msg == 0x0202 || m.Msg == 0x0203) return;
        base.WndProc(ref m);
    }
}

// 主窗体内用的浮层面板：只是长得像下拉列表，不是独立窗口，不抢焦点也不进 Alt-Tab
class PopupPanel : Panel
{
}

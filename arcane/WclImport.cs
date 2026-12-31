// WCL v2 → 合成 WoWCombatLog 片段 → 复用现有解析/判定引擎
// 思路：WCL 的 Casts / Buffs / Debuffs / DamageDone / Resources 五类事件，按现有日志格式重写成文本，
// 落盘成缓存文件后交给 LogParser 处理，因此判定口径与本地日志完全一致。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

class WclActor
{
    public int Id;
    public string Name, Server, Cls;
    public int Fights;
}

class WclFight
{
    public int Id, Enc;
    public string Name;
    public double S, E;
    public bool Kill;
    public List<int> Players = new List<int>();
    public double Dur { get { return (E - S) / 1000.0; } }
}

class WclReport
{
    public string Code, Title, Zone;
    public double StartMs;
    public List<WclFight> Fights = new List<WclFight>();
    public List<WclActor> Actors = new List<WclActor>();

    public DateTime Abs(double relMs)
    {
        var ep = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return ep.AddMilliseconds(StartMs + relMs);
    }
}

static class WclImport
{
    // v114：程序不再内置 WCL 凭据。使用者用自己的 WCL client（免费），写进
    // exe 同目录的 wcl_config.ini（或 %APPDATA%\奥法循环验证器\wcl.ini）。
    // 只跑本地日志分析的人完全不需要这个文件。
    public static string ClientId = "";
    public static string ClientSecret = "";
    public static string IniPath = "";        // 本次实际读到的 ini（没有则是空串）
    public static Action<int> OnWait;         // 限流退避回调：参数为等待秒数，供界面提示

    public static bool HasCred
    {
        get { return !string.IsNullOrEmpty(ClientId) && !string.IsNullOrEmpty(ClientSecret); }
    }

    static string _tok;

    // 缓存文件版本后缀：转换口径一旦变化就改这里，避免读到旧缓存
    // S3：缓存再加一个光环 1277009（Overpowered Missiles / 过载飞弹，12.2 新 APL 的判定要用）
    // v7：伤害事件按 targetInstance 区分同名堆叠目标（8 个「构造魔像」堆叠时 targetID 都是 6，只有 targetInstance 不同）
    public const string CacheTag = "_v11";   // v11：棱彩飞弹改看命中伤害 1295939（原 1295924 只有主目标一条）
    // 合成日志的文件头（版本标记）。只有带这行头、且版本号与 CacheTag 一致的缓存才会被复用，
    // 免得老版本导出的缓存（例如没拉 443763 奥术裂片的那批）被当成新数据用，专精识别和判定一起出错。
    public static readonly string CacheHeader = "# WCL 合成日志 " + CacheTag;

    // 缓存是否可以复用：存在、够大、且头行版本与本版本一致
    public static bool CacheValid(string p)
    {
        try
        {
            if (!File.Exists(p) || new FileInfo(p).Length < 20) return false;
            using (var sr = new StreamReader(p, Encoding.UTF8))
            {
                string h = sr.ReadLine();
                return h != null && h.StartsWith(CacheHeader, StringComparison.Ordinal);
            }
        }
        catch { return false; }
    }

    // 需要重写进日志的法术（与引擎 Ids 保持一致）
    static readonly HashSet<int> CastIds = new HashSet<int>
    { 5143, 44425, 30451, 1295924, 1241462, 1449, 153626, 321507, 365350, 12051, 33702, 1295885 };
    static readonly HashSet<int> AuraIds = new HashSet<int>
    { 1242974, 263725, 451038, 365362, 1295942, 210824, 1277009 };
    // v101：伤害事件补齐——判定 AOE 模式时，飞弹 / 弹幕 / 宝珠 / 涌动各看自己的伤害 id
    // （与引擎 Ids.DmgIds 对齐：飞弹 7268、弹幕 44425、魔爆 1449、宝珠 153640、棱彩 1295924、涌动 365350），
    // 以前只拉 44425 / 1449，WCL 路径里飞弹和宝珠的目标数恒为空，AOE 模式判不出来。
    static readonly HashSet<int> DmgIds = new HashSet<int> { 7268, 5143, 44425, 1241462, 1449, 153640, 1295924, 1295939, 365350, 443763, 449569, 1325140 };
    const string DmgFilter = "ability.id in (7268,5143,44425,1241462,1449,153640,1295924,1295939,365350,443763,449569,1325140)";

    static readonly string[] MageCore = new string[] { "5143", "44425", "30451", "1295924" };

    const string TsFmt = "MM/dd/yyyy HH:mm:ss.fff";

    // v114：凭据只从 ini 读，不再有硬编码默认值。
    // 查找顺序：exe 同目录 wcl_config.ini → %APPDATA%\奥法循环验证器\wcl.ini
    static string _dir = "";

    public static void LoadConfig(string dir)
    {
        try
        {
            _dir = dir;
            ClientId = "";
            ClientSecret = "";
            string p = Path.Combine(dir, "wcl_config.ini");
            IniPath = "";
            if (!File.Exists(p))
            {
                string alt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                          "奥法循环验证器", "wcl.ini");
                if (!File.Exists(alt)) return;
                p = alt;
            }
            IniPath = p;
            foreach (string raw in File.ReadAllLines(p, Encoding.UTF8))
            {
                string l = raw.Trim();
                if (l.StartsWith("#") || l.StartsWith(";") || l.StartsWith("//")) continue;
                int k = l.IndexOf('=');
                if (k <= 0) continue;
                string key = l.Substring(0, k).Trim().ToLowerInvariant();
                string val = l.Substring(k + 1).Trim().Trim('"');
                if (val.Length == 0) continue;   // 模板里的空值不覆盖
                if (key == "client_id") ClientId = val;
                else if (key == "client_secret") ClientSecret = val;
            }
        }
        catch { }
    }

    // v115：把弹窗里填的密钥写回 ini（写当前正在用的那个文件；一个都没有就写程序目录）
    public static string SaveCred(string id, string secret)
    {
        id = (id ?? "").Trim();
        secret = (secret ?? "").Trim();
        string p = IniPath;
        if (p.Length == 0) p = Path.Combine(_dir.Length > 0 ? _dir : ".", "wcl_config.ini");
        var sb = new StringBuilder();
        sb.AppendLine("# 奥法循环验证器 · WCL 凭据（由程序写入，可手工修改）");
        sb.AppendLine("# 只有「读取报告 / 拉取并分析」联网时需要；本地日志分析完全不用管这个文件。");
        sb.AppendLine("# 密钥等同密码，别随 exe 一起发给别人；改完再点一次「读取报告」即生效。");
        sb.Append("client_id=").AppendLine(id);
        sb.Append("client_secret=").AppendLine(secret);
        File.WriteAllText(p, sb.ToString(), new UTF8Encoding(false));
        ClientId = id;
        ClientSecret = secret;
        IniPath = p;
        _tok = null;
        return p;
    }

    // 清空凭据：ini 里的两行写成空值（文件留着，方便以后重填），内存与 token 一起清掉
    public static void ClearCred()
    {
        ClientId = "";
        ClientSecret = "";
        _tok = null;
        try
        {
            if (IniPath.Length > 0 && File.Exists(IniPath))
            {
                var sb = new StringBuilder();
                sb.AppendLine("# 奥法循环验证器 · WCL 凭据（已由程序清空）");
                sb.AppendLine("# 需要时点「读取报告」，在弹窗里重新填写。");
                sb.AppendLine("client_id=");
                sb.AppendLine("client_secret=");
                File.WriteAllText(IniPath, sb.ToString(), new UTF8Encoding(false));
            }
        }
        catch { }
    }

    // 缺凭据时给一句人话，别让用户看到 401
    public static void EnsureCred()
    {
        if (HasCred) return;
        string dir = "";
        try { dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location); } catch { }
        throw new Exception("未配置 WCL 凭据：请把 wcl_config.ini 放到程序目录（" + dir + "），"
                          + "里面两行 client_id=… 和 client_secret=…。"
                          + "可登录 warcraftlogs.com 后在「api/clients」页免费创建。"
                          + "本地日志分析不需要凭据。");
    }

    static string Where()
    {
        return IniPath.Length > 0 ? IniPath : "程序目录 wcl_config.ini";
    }

    static string Token()
    {
        if (_tok != null) return _tok;
        EnsureCred();
        _tok = Wcl.Token(ClientId, ClientSecret);
        if (_tok == null)
        {
            string e = Http.LastError ?? "";
            if (e.IndexOf("401") >= 0)
            {
                _tok = null;
                throw new Exception("WCL 拒权（HTTP 401）：client_id / client_secret 不正确，或该 client 已被删除。"
                                  + "当前读取的配置：" + Where());
            }
            throw new Exception("WCL 鉴权失败：" + e);
        }
        return _tok;
    }

    public static string Code(string s)
    {
        s = (s ?? "").Trim();
        int p = s.IndexOf("/reports/", StringComparison.OrdinalIgnoreCase);
        if (p >= 0)
        {
            s = s.Substring(p + 9);
            int q = s.IndexOfAny(new char[] { '?', '#', '/' });
            if (q > 0) s = s.Substring(0, q);
        }
        return s;
    }

    // v114：429 不再直接抛错——按 5/10/20/40 秒退避重试 4 次，仍失败才报「限流」。
    static object Q(string q, string vars)
    {
        bool reauthed = false;
        int waits = 0;
        for (; ; )
        {
            object d = Wcl.Gql(Token(), q, vars);
            if (d != null) return d;
            string e = Http.LastError ?? "";
            if (e.StartsWith("HTTP 401") && !reauthed)
            {
                reauthed = true;      // token 过期，重取一次
                _tok = null;
                continue;
            }
            if (e.StartsWith("HTTP 429") && waits < 4)
            {
                int wait = 5 << waits;   // 5 / 10 / 20 / 40 秒
                waits++;
                if (OnWait != null) { try { OnWait(wait); } catch { } }
                Thread.Sleep(wait * 1000);
                continue;
            }
            if (e.StartsWith("HTTP 429"))
                throw new Exception("WCL 限流：本小时 API 点数已用尽（默认 3600 点/小时，按 client 计）。"
                                  + "已自动等待约 75 秒仍未恢复，请稍后再试，或分几次拉取场次。");
            throw new Exception("WCL 查询失败：" + Wcl.LastErr);
        }
    }

    // ---------------- 报告元数据 ----------------
    public static WclReport Fetch(string link)
    {
        var rep = new WclReport();
        rep.Code = Code(link);
        if (rep.Code.Length < 6) throw new Exception("报告代码不合法：" + rep.Code);
        EnsureCred();   // v114：先查凭据，缺了直接给中文提示，不去打网络

        const string meta =
            "query($c:String!){reportData{report(code:$c){title startTime endTime zone{name}" +
            " fights{id name startTime endTime kill encounterID friendlyPlayers}" +
            " masterData{actors(type:\"Player\"){id name server subType}}}}}";
        object d = Q(meta, "{\"c\":" + Wcl.JsonEscape(rep.Code) + "}");
        object node = Json.Get(d, "reportData.report");
        if (node == null) throw new Exception("报告不存在或无权访问：" + rep.Code);

        rep.Title = Json.S(node, "title");
        rep.Zone = Json.S(node, "zone.name");
        rep.StartMs = Json.D(node, "startTime");

        foreach (object f in Json.Arr(node, "fights"))
        {
            var wf = new WclFight();
            wf.Id = Json.N(f, "id");
            wf.Name = Json.S(f, "name");
            wf.S = Json.D(f, "startTime");
            wf.E = Json.D(f, "endTime");
            wf.Kill = Json.B(f, "kill");
            wf.Enc = Json.N(f, "encounterID");
            foreach (object pl in Json.Arr(f, "friendlyPlayers"))
            {
                string sv = Json.S(pl, "");
                int id = 0;
                if (sv != null) int.TryParse(sv, out id);
                else id = Convert.ToInt32(pl, CultureInfo.InvariantCulture);
                if (id > 0) wf.Players.Add(id);
            }
            rep.Fights.Add(wf);
        }

        foreach (object a in Json.Arr(node, "masterData.actors"))
        {
            var wa = new WclActor();
            wa.Id = Json.N(a, "id");
            wa.Name = Json.S(a, "name");
            wa.Server = Json.S(a, "server");
            wa.Cls = Json.S(a, "subType");
            rep.Actors.Add(wa);
        }
        foreach (WclFight f in rep.Fights)
        {
            foreach (int pid in f.Players)
            {
                foreach (WclActor a in rep.Actors)
                    if (a.Id == pid) { a.Fights++; break; }
            }
        }
        if (rep.Title == null) rep.Title = rep.Code;
        return rep;
    }

    public static List<WclActor> Mages(WclReport rep)
    {
        return rep.Actors.Where(delegate(WclActor a) { return a.Cls == "Mage" && a.Fights > 0; })
                         .OrderByDescending(delegate(WclActor a) { return a.Fights; }).ToList();
    }

    public static List<WclFight> FightsOf(WclReport rep, WclActor a)
    {
        return rep.Fights.Where(delegate(WclFight f) { return f.Players.Contains(a.Id); })
                         .OrderBy(delegate(WclFight f) { return f.S; }).ToList();
    }

    // ---------------- 事件拉取 ----------------
    static List<object> Events(WclReport rep, WclFight f, string dtype, int actorId, string filter,
                               Action<string> log)
    {
        bool useA = actorId > 0;
        bool useX = filter != null && filter.Length > 0;
        string varDecl = "$c:String!,$f:Int!,$s:Float!,$e:Float!,$l:Int"
                       + (useA ? ",$a:Int" : "") + (useX ? ",$x:String" : "");
        string args = "limit:$l" + (useA ? ",sourceID:$a" : "") + (useX ? ",filterExpression:$x" : "");
        string q = "query(" + varDecl + "){reportData{report(code:$c){events(fightIDs:[$f],dataType:" +
                   dtype + ",startTime:$s,endTime:$e," + args + "){data nextPageTimestamp}}}}";

        var all = new List<object>();
        double st = f.S;
        for (int page = 1; page <= 60; page++)
        {
            var sb = new StringBuilder();
            sb.Append("{\"c\":").Append(Wcl.JsonEscape(rep.Code));
            sb.Append(",\"f\":").Append(f.Id.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"s\":").Append(((long)st).ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"e\":").Append(((long)f.E).ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"l\":10000");
            if (useA) sb.Append(",\"a\":").Append(actorId.ToString(CultureInfo.InvariantCulture));
            if (useX) sb.Append(",\"x\":").Append(Wcl.JsonEscape(filter));
            sb.Append("}");

            object d = Q(q, sb.ToString());
            List<object> ev = Json.Arr(d, "reportData.report.events.data");
            all.AddRange(ev);
            string nx = Json.S(d, "reportData.report.events.nextPageTimestamp");
            if (ev.Count == 0 || nx == null) break;
            double nxd = Json.D(d, "reportData.report.events.nextPageTimestamp");
            if (nxd <= st) break;
            st = nxd;
        }
        if (log != null) log(dtype + " " + all.Count + " 条");
        return all;
    }

    // ---------------- 合成日志 ----------------
    static string Guid(int id) { return "Player-WCL-" + id.ToString("D6", CultureInfo.InvariantCulture); }
    static string MobGuid(int id) { return "Creature-WCL-" + id.ToString("D6", CultureInfo.InvariantCulture); }
    // 堆叠的同名怪：WCL 里 targetID 相同、targetInstance = 1/2/3… 不同，AOE 判定靠它区分目标
    static string DmgTargetGuid(int tgt, int inst)
    {
        return inst > 1 ? MobGuid(tgt) + "-" + inst.ToString(CultureInfo.InvariantCulture) : MobGuid(tgt);
    }
    static string Qs(string s)
    {
        if (s == null) s = "";
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
    static string Ts(DateTime t) { return t.ToString(TsFmt, CultureInfo.InvariantCulture); }

    static string AuraName(string ev)
    {
        if (ev == "applybuff") return "SPELL_AURA_APPLIED";
        if (ev == "applybuffstack") return "SPELL_AURA_APPLIED_DOSE";
        if (ev == "refreshbuff") return "SPELL_AURA_REFRESH";
        if (ev == "removebuff") return "SPELL_AURA_REMOVED";
        if (ev == "removebuffstack") return "SPELL_AURA_REMOVED_DOSE";
        if (ev == "applydebuff") return "SPELL_AURA_APPLIED";
        if (ev == "applydebuffstack") return "SPELL_AURA_APPLIED_DOSE";
        if (ev == "refreshdebuff") return "SPELL_AURA_REFRESH";
        if (ev == "removedebuff") return "SPELL_AURA_REMOVED";
        if (ev == "removedebuffstack") return "SPELL_AURA_REMOVED_DOSE";
        return null;
    }

    public static int BuildLog(WclReport rep, WclFight f, WclActor a, string outPath, Action<string> log)
    {
        string pg = Guid(a.Id);
        var lines = new List<string>();       // 已排序前的原始行
        var keys = new List<double>();        // 排序键：绝对毫秒
        long seq = 0;
        var order = new List<long>();
        var sb = new StringBuilder();

        // 施法
        List<object> casts = Events(rep, f, "Casts", a.Id, null, log);
        foreach (object e in casts)
        {
            string ty = Json.S(e, "type");
            int id = Json.N(e, "abilityGameID");
            if (!CastIds.Contains(id)) continue;
            string ev = ty == "cast" ? "SPELL_CAST_SUCCESS"
                      : ty == "begincast" ? "SPELL_CAST_START" : null;
            if (ev == null) continue;
            double t = Json.D(e, "timestamp");
            int tgt = Json.N(e, "targetID");
            sb.Length = 0;
            sb.Append(Ts(rep.Abs(t))).Append("  ").Append(ev).Append(',')
              .Append(pg).Append(',').Append(Qs(a.Name)).Append(",0x511,0x0,")
              .Append(tgt > 0 ? MobGuid(tgt) : "0000000000000000").Append(",nil,0x0,0x0,")
              .Append(id.ToString(CultureInfo.InvariantCulture)).Append(",Spell,1");
            lines.Add(sb.ToString()); keys.Add(t); order.Add(seq++);
        }

        // 自身 buff
        string auraFilter = "ability.id in (" + string.Join(",", AuraIds.Select(delegate(int i)
        { return i.ToString(CultureInfo.InvariantCulture); }).ToArray()) + ")";
        List<object> buffs = Events(rep, f, "Buffs", 0, auraFilter, log);
        foreach (object e in buffs)
        {
            int id = Json.N(e, "abilityGameID");
            if (!AuraIds.Contains(id)) continue;
            if (Json.N(e, "targetID") != a.Id) continue;   // 只取施加在自己身上的
            string ev = AuraName(Json.S(e, "type"));
            if (ev == null) continue;
            EmitAura(lines, keys, order, rep, e, id, ev, pg, a.Name, pg, a.Name, "BUFF", ref seq);
        }

        // 自己施加的 debuff（大法师之触）
        List<object> debs = Events(rep, f, "Debuffs", 0, "ability.id in (210824)", log);
        foreach (object e in debs)
        {
            int id = Json.N(e, "abilityGameID");
            if (!AuraIds.Contains(id)) continue;
            if (Json.N(e, "sourceID") != a.Id) continue;
            string ev = AuraName(Json.S(e, "type"));
            if (ev == null) continue;
            int tgt = Json.N(e, "targetID");
            EmitAura(lines, keys, order, rep, e, id, ev, pg, a.Name,
                     MobGuid(tgt), "mob" + tgt.ToString(CultureInfo.InvariantCulture), "DEBUFF", ref seq);
        }

        // 伤害（弹幕 / 魔爆，用于命中目标数）
        List<object> dmgs = Events(rep, f, "DamageDone", a.Id, DmgFilter, log);
        foreach (object e in dmgs)
        {
            int id = Json.N(e, "abilityGameID");
            if (!DmgIds.Contains(id)) continue;
            double t = Json.D(e, "timestamp");
            int tgt = Json.N(e, "targetID");
            int inst = Json.N(e, "targetInstance");
            sb.Length = 0;
            sb.Append(Ts(rep.Abs(t))).Append("  SPELL_DAMAGE,")
              .Append(pg).Append(',').Append(Qs(a.Name)).Append(",0x511,0x0,")
              .Append(DmgTargetGuid(tgt, inst)).Append(",mob").Append(tgt.ToString(CultureInfo.InvariantCulture))
              .Append(inst > 1 ? "-" + inst.ToString(CultureInfo.InvariantCulture) : "")
              .Append(",0x0,0x0,").Append(id.ToString(CultureInfo.InvariantCulture))
              .Append(",Spell,1,0");
            lines.Add(sb.ToString()); keys.Add(t); order.Add(seq++);
        }

        // v100：奥术充能层数——WCL 的 Resources 事件里 resourceChangeType=16 就是「奥术充能」这一条资源。
        // 合成日志以前只拉 Casts / Buffs / Debuffs / DamageDone，一条 SPELL_ENERGIZE 都没有，
        // 于是层数恒为「未知」：宝珠行不显示充能、D11 也永远不触发。
        // 字段语义：resourceChange 是「应给层数」（未截断），waste 是被满层吃掉的部分，
        // 按本地日志的约定写成「amount = 实得 = rc - waste、over = waste」，两者之和仍等于应给层数。
        List<object> ress = Events(rep, f, "Resources", a.Id, null, log);
        foreach (object e in ress)
        {
            if (Json.N(e, "resourceChangeType") != 16) continue;
            int id = Json.N(e, "abilityGameID");
            int rc = Json.N(e, "resourceChange");
            int ws = Json.N(e, "waste");
            if (rc <= 0) continue;
            int amt = rc - ws;
            if (amt < 0) amt = 0;
            double t = Json.D(e, "timestamp");
            sb.Length = 0;
            sb.Append(Ts(rep.Abs(t))).Append("  SPELL_ENERGIZE,")
              .Append(pg).Append(',').Append(Qs(a.Name)).Append(",0x511,0x0,")
              .Append(pg).Append(',').Append(Qs(a.Name)).Append(",0x0,0x0,")
              .Append(id.ToString(CultureInfo.InvariantCulture)).Append(",Spell,1,0,0,0,0,")
              .Append(amt.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(ws.ToString(CultureInfo.InvariantCulture)).Append(",16,4");
            lines.Add(sb.ToString()); keys.Add(t); order.Add(seq++);
        }

        // v105：死亡也会清空奥术充能，合成日志要带上 UNIT_DIED，否则「复活后第一发」还按死前的层数判。
        // WCL 的 Deaths 事件里 targetID 就是死者；字段按本地日志的 UNIT_DIED 布局写：
        // UNIT_DIED,0000000000000000,nil,0x80000000,0x80000000,<destGUID>,<destName>,0x0,0x0
        List<object> deaths = Events(rep, f, "Deaths", 0, null, log);
        foreach (object e in deaths)
        {
            if (Json.N(e, "targetID") != a.Id) continue;
            double t = Json.D(e, "timestamp");
            sb.Length = 0;
            sb.Append(Ts(rep.Abs(t))).Append("  UNIT_DIED,0000000000000000,nil,0x80000000,0x80000000,")
              .Append(pg).Append(',').Append(Qs(a.Name)).Append(",0x0,0x0");
            lines.Add(sb.ToString()); keys.Add(t); order.Add(seq++);
        }

        // 排序后写出（含 ENCOUNTER_START / END）
        var idx = new List<int>(lines.Count);
        for (int i = 0; i < lines.Count; i++) idx.Add(i);
        idx.Sort(delegate(int x, int y)
        {
            int c = keys[x].CompareTo(keys[y]);
            if (c != 0) return c;
            return order[x].CompareTo(order[y]);
        });

        var outp = new StringBuilder(lines.Count * 40 + 32);
        // 头标记：以后只有带这行头的缓存才会被「拉取并分析」直接复用（老版本导出的缓存缺这行 → 重新拉取）
        outp.Append(CacheHeader).Append("\r\n");
        outp.Append(Ts(rep.Abs(f.S))).Append("  ENCOUNTER_START,")
            .Append(f.Enc.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(Qs(f.Name)).Append(",20,16\r\n");
        foreach (int i in idx) outp.Append(lines[i]).Append("\r\n");
        outp.Append(Ts(rep.Abs(f.E))).Append("  ENCOUNTER_END,")
            .Append(f.Enc.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(Qs(f.Name)).Append(",20,16,0\r\n");

        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllText(outPath, outp.ToString(), new UTF8Encoding(false));
        return lines.Count;
    }

    static void EmitAura(List<string> lines, List<double> keys, List<long> order, WclReport rep,
                         object e, int id, string ev, string srcGuid, string srcName,
                         string dstGuid, string dstName, string auraType, ref long seq)
    {
        double t = Json.D(e, "timestamp");
        string stack = Json.S(e, "stack");
        var sb = new StringBuilder();
        sb.Append(Ts(rep.Abs(t))).Append("  ").Append(ev).Append(',')
          .Append(srcGuid).Append(',').Append(Qs(srcName)).Append(",0x511,0x0,")
          .Append(dstGuid).Append(',').Append(Qs(dstName)).Append(",0x0,0x0,")
          .Append(id.ToString(CultureInfo.InvariantCulture)).Append(",Spell,1,")
          .Append(auraType).Append(',');
        int st = 0;
        bool has = stack != null && int.TryParse(stack, out st) && st > 0;
        if (has) sb.Append(st.ToString(CultureInfo.InvariantCulture));
        lines.Add(sb.ToString()); keys.Add(t); order.Add(seq++);
    }
}


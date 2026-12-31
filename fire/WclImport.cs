// 火法 WCL v2 → 合成 WoWCombatLog 片段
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
    public int Enemies()
    {
        if (string.IsNullOrEmpty(Name)) return 1;
        string n = Name.TrimStart();
        int i = 0;
        while (i < n.Length && char.IsDigit(n[i])) i++;
        if (i > 0 && n.Substring(i).IndexOf("Enem", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            int v;
            if (int.TryParse(n.Substring(0, i), out v) && v > 1) return v;
        }
        return 1;
    }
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
    public static string ClientId = "";
    public static string ClientSecret = "";
    public static string IniPath = "";
    public static Action<int> OnWait;
    public static bool HasCred { get { return !string.IsNullOrEmpty(ClientId) && !string.IsNullOrEmpty(ClientSecret); } }
    static string _tok;
    static string _dir = "";
    public const string CacheTag = "_fire_v2";

    static readonly HashSet<int> CastIds = new HashSet<int>
    { 133, 431044, 11366, 2120, 153561, 2948, 108853, 190319 };
    static readonly HashSet<int> AuraIds = new HashSet<int>
    { 48107, 48108, 190319, 383874, 458964 };
    // 伤害事件：点燃 12654、流星 153564/153561、烈焰风暴 2120/2121、临界爆发符文 1325140（用于单体/AOE 模式判断）
    static readonly HashSet<int> DmgIds = new HashSet<int> { 12654, 153564, 153561, 2120, 2121, 1325140 };
    const string DmgFilter = "ability.id in (12654,153564,153561,2120,2121,1325140)";

    static string DmgTargetGuid(int tgt, int inst)
    {
        return inst > 1 ? MobGuid(tgt) + "-" + inst.ToString(CultureInfo.InvariantCulture) : MobGuid(tgt);
    }
    const string TsFmt = "MM/dd/yyyy HH:mm:ss.fff";

    public static void LoadConfig(string dir)
    {
        try
        {
            _dir = dir;
            ClientId = ""; ClientSecret = ""; IniPath = "";
            string p = Path.Combine(dir, "wcl_config.ini");
            if (!File.Exists(p))
            {
                string alt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                          "火法循环验证器", "wcl.ini");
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
                if (val.Length == 0) continue;
                if (key == "client_id") ClientId = val;
                else if (key == "client_secret") ClientSecret = val;
            }
        }
        catch { }
    }

    public static void EnsureCred()
    {
        if (HasCred) return;
        string dir = "";
        try { dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location); } catch { }
        if (dir.Length == 0) dir = _dir;
        throw new Exception("未配置 WCL 凭据：请把 wcl_config.ini 放到程序目录（" + dir + "），"
                          + "里面两行 client_id=… 和 client_secret=…。"
                          + "可登录 warcraftlogs.com 后在「api/clients」页免费创建。"
                          + "本地日志分析不需要凭据。");
    }

    // 把弹窗里填的密钥写回 ini（写当前正在用的那个文件；没有则写程序目录）
    public static string SaveCred(string id, string secret)
    {
        id = (id ?? "").Trim();
        secret = (secret ?? "").Trim();
        string p = IniPath;
        if (p.Length == 0) p = Path.Combine(_dir.Length > 0 ? _dir : ".", "wcl_config.ini");
        var sb = new StringBuilder();
        sb.AppendLine("# 火法循环验证器 · WCL 凭据（由程序写入，可手工修改）");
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

    static string Token()
    {
        if (_tok != null) return _tok;
        EnsureCred();
        _tok = Wcl.Token(ClientId, ClientSecret);
        if (_tok == null)
        {
            string e = Http.LastError ?? "";
            _tok = null;
            if (e.IndexOf("401") >= 0)
                throw new Exception("WCL 拒权（HTTP 401）：client_id / client_secret 不正确，或该 client 已被删除。"
                                  + "当前读取的配置：" + (IniPath.Length > 0 ? IniPath : "程序目录 wcl_config.ini"));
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

    public static int FightIdFromUrl(string s)
    {
        s = (s ?? "").Trim();
        var m = System.Text.RegularExpressions.Regex.Match(s, @"[?&]fight=(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        int v;
        return m.Success && int.TryParse(m.Groups[1].Value, out v) ? v : 0;
    }

    static object Q(string q, string vars)
    {
        bool reauthed = false;
        int waits = 0;
        for (; ; )
        {
            object d = Wcl.Gql(Token(), q, vars);
            if (d != null) return d;
            string e = Http.LastError ?? "";
            if (e.StartsWith("HTTP 401") && !reauthed) { reauthed = true; _tok = null; continue; }
            if (e.StartsWith("HTTP 429") && waits < 4)
            {
                int wait = 5 << waits; waits++;
                if (OnWait != null) { try { OnWait(wait); } catch { } }
                Thread.Sleep(wait * 1000);
                continue;
            }
            if (e.StartsWith("HTTP 429"))
                throw new Exception("WCL 限流：本小时 API 点数已用尽，请稍后再试。");
            throw new Exception("WCL 查询失败：" + (Wcl.LastErr ?? e));
        }
    }

    public static WclReport Fetch(string link)
    {
        var rep = new WclReport();
        rep.Code = Code(link);
        if (rep.Code.Length < 6) throw new Exception("报告代码不合法：" + rep.Code);
        EnsureCred();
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
                string sv = pl as string;
                int id = 0;
                if (sv != null) int.TryParse(sv, out id);
                else { try { id = Convert.ToInt32(pl, CultureInfo.InvariantCulture); } catch { } }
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
            foreach (int pid in f.Players)
                foreach (WclActor a in rep.Actors)
                    if (a.Id == pid) { a.Fights++; break; }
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

    static List<object> Events(WclReport rep, WclFight f, string dtype, int actorId, string filter, Action<string> log)
    {
        bool useA = actorId > 0;
        bool useX = filter != null && filter.Length > 0;
        string varDecl = "$c:String!,$f:Int!,$s:Float!,$e:Float!,$l:Int"
                       + (useA ? ",$a:Int" : "") + (useX ? ",$x:String" : "");
        string args = "limit:$l" + (useA ? ",sourceID:$a" : "") + (useX ? ",filterExpression:$x" : "");
        string q = "query(" + varDecl + "){reportData{report(code:$c){events(fightIDs:[$f],dataType:" +
                   dtype + ",startTime:$s,endTime:$e," + args + "){data nextPageTimestamp}}}}";
        var all = new List<object>();
        var seen = new HashSet<string>();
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
            foreach (object e in ev)
            {
                // 分页边界可能重叠：按 时间+类型+法术+来源+目标+实例 去重
                string key = Json.S(e, "timestamp") + "|" + Json.S(e, "type") + "|" + Json.S(e, "abilityGameID") + "|"
                           + Json.S(e, "sourceID") + "|" + Json.S(e, "targetID") + "|" + Json.S(e, "targetInstance");
                if (seen.Add(key)) all.Add(e);
            }
            string nx = Json.S(d, "reportData.report.events.nextPageTimestamp");
            if (ev.Count == 0 || nx == null) break;
            double nxd = Json.D(d, "reportData.report.events.nextPageTimestamp");
            if (nxd <= st) break;
            st = nxd;
        }
        if (log != null) log(dtype + " " + all.Count + " 条");
        return all;
    }

    static string Guid(int id) { return "Player-WCL-" + id.ToString("D6", CultureInfo.InvariantCulture); }
    static string MobGuid(int id) { return "Creature-WCL-" + id.ToString("D6", CultureInfo.InvariantCulture); }
    static string Qs(string s) { return "\"" + (s ?? "").Replace("\"", "\"\"") + "\""; }
    static string Ts(DateTime t) { return t.ToString(TsFmt, CultureInfo.InvariantCulture); }

    static string AuraName(string ev)
    {
        if (ev == "applybuff") return "SPELL_AURA_APPLIED";
        if (ev == "applybuffstack") return "SPELL_AURA_APPLIED_DOSE";
        if (ev == "refreshbuff") return "SPELL_AURA_REFRESH";
        if (ev == "removebuff") return "SPELL_AURA_REMOVED";
        if (ev == "removebuffstack") return "SPELL_AURA_REMOVED_DOSE";
        return null;
    }

    public static int BuildLog(WclReport rep, WclFight f, WclActor a, string outPath, Action<string> log)
    {
        string pg = Guid(a.Id);
        var lines = new List<string>();
        var keys = new List<double>();
        var order = new List<long>();
        long seq = 0;
        var sb = new StringBuilder();

        List<object> casts = Events(rep, f, "Casts", a.Id, null, log);
        var seenCast = new HashSet<string>();
        foreach (object e in casts)
        {
            string ty = Json.S(e, "type");
            int id = Json.N(e, "abilityGameID");
            if (!CastIds.Contains(id)) continue;
            string ev = ty == "cast" ? "SPELL_CAST_SUCCESS" : ty == "begincast" ? "SPELL_CAST_START" : null;
            if (ev == null) continue;
            double t = Json.D(e, "timestamp");
            string ck = ev + "|" + t.ToString("0.###", CultureInfo.InvariantCulture) + "|" + id;
            if (!seenCast.Add(ck)) continue;
            int tgt = Json.N(e, "targetID");
            sb.Length = 0;
            sb.Append(Ts(rep.Abs(t))).Append("  ").Append(ev).Append(',')
              .Append(pg).Append(',').Append(Qs(a.Name)).Append(",0x511,0x0,")
              .Append(tgt > 0 ? MobGuid(tgt) : "0000000000000000").Append(",nil,0x0,0x0,")
              .Append(id.ToString(CultureInfo.InvariantCulture)).Append(",Spell,1");
            lines.Add(sb.ToString()); keys.Add(t); order.Add(seq++);
        }

        string auraFilter = "ability.id in (" + string.Join(",", AuraIds.Select(delegate(int i)
        { return i.ToString(CultureInfo.InvariantCulture); }).ToArray()) + ")";
        List<object> buffs = Events(rep, f, "Buffs", 0, auraFilter, log);
        var seenAura = new HashSet<string>();
        foreach (object e in buffs)
        {
            int id = Json.N(e, "abilityGameID");
            if (!AuraIds.Contains(id)) continue;
            if (Json.N(e, "targetID") != a.Id) continue;
            string ev = AuraName(Json.S(e, "type"));
            if (ev == null) continue;
            double t = Json.D(e, "timestamp");
            string ak = ev + "|" + t.ToString("0.###", CultureInfo.InvariantCulture) + "|" + id;
            if (!seenAura.Add(ak)) continue;
            string stack = Json.S(e, "stack");
            sb.Length = 0;
            sb.Append(Ts(rep.Abs(t))).Append("  ").Append(ev).Append(',')
              .Append(pg).Append(',').Append(Qs(a.Name)).Append(",0x511,0x0,")
              .Append(pg).Append(',').Append(Qs(a.Name)).Append(",0x0,0x0,")
              .Append(id.ToString(CultureInfo.InvariantCulture)).Append(",Spell,1,BUFF,");
            int st = 0;
            if (stack != null && int.TryParse(stack, out st) && st > 0)
                sb.Append(st.ToString(CultureInfo.InvariantCulture));
            lines.Add(sb.ToString()); keys.Add(t); order.Add(seq++);
        }

        // 伤害：点燃 / 流星 / 烈焰风暴 / 临界爆发符文，用于自动判断单体/AOE 模式
        List<object> dmgs = Events(rep, f, "DamageDone", a.Id, DmgFilter, log);
        var seenDmg = new HashSet<string>();
        foreach (object e in dmgs)
        {
            int id = Json.N(e, "abilityGameID");
            if (!DmgIds.Contains(id)) continue;
            double t = Json.D(e, "timestamp");
            int tgt = Json.N(e, "targetID");
            int inst = Json.N(e, "targetInstance");
            string dk = t.ToString("0.###", CultureInfo.InvariantCulture) + "|" + id + "|" + tgt + "|" + inst;
            if (!seenDmg.Add(dk)) continue;
            sb.Length = 0;
            sb.Append(Ts(rep.Abs(t))).Append("  SPELL_DAMAGE,")
              .Append(pg).Append(',').Append(Qs(a.Name)).Append(",0x511,0x0,")
              .Append(DmgTargetGuid(tgt, inst)).Append(",mob").Append(tgt.ToString(CultureInfo.InvariantCulture))
              .Append(inst > 1 ? "-" + inst.ToString(CultureInfo.InvariantCulture) : "")
              .Append(",0x0,0x0,").Append(id.ToString(CultureInfo.InvariantCulture)).Append(",Spell,1");
            lines.Add(sb.ToString()); keys.Add(t); order.Add(seq++);
        }

        var idx = new List<int>(lines.Count);
        for (int i = 0; i < lines.Count; i++) idx.Add(i);
        idx.Sort(delegate(int x, int y)
        {
            int c = keys[x].CompareTo(keys[y]);
            return c != 0 ? c : order[x].CompareTo(order[y]);
        });
        var outp = new StringBuilder(lines.Count * 40 + 32);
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
}
// 火法判定引擎：热力迸发 / 炽热连击 / 燃烧（含过热高温、热能闪光）+ 日怒/霜火自动分支
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

class ExpResult
{
    public string Sp = "";
    public int Line;
    public string Why = "";
}

static class Engine
{
    public const int LeadMs = 40;
    public const int ToleranceMs = 40;
    public const double MetGraceSec = 0.3;   // 流星 CD 判断窗口（秒）

    static int LineOf(Cfg cfg, string list, string action, string cond)
    {
        if (cfg == null || string.IsNullOrEmpty(cfg.AplText)) return 0;
        string[] lines = cfg.AplText.Replace("\r", "").Split('\n');
        string prePlus = "actions." + list + "+=/";
        string preEq = "actions." + list + "=";
        for (int i = 0; i < lines.Length; i++)
        {
            string l = lines[i].Trim();
            string rest = null;
            if (l.StartsWith(prePlus, StringComparison.Ordinal)) rest = l.Substring(prePlus.Length);
            else if (l.StartsWith(preEq, StringComparison.Ordinal))
            {
                rest = l.Substring(preEq.Length);
                if (rest.StartsWith("/", StringComparison.Ordinal)) rest = rest.Substring(1);
            }
            if (rest == null) continue;
            string act = rest;
            int cm = act.IndexOf(',');
            if (cm >= 0) act = act.Substring(0, cm);
            if (!string.Equals(act.Trim(), action, StringComparison.Ordinal)) continue;
            if (!string.IsNullOrEmpty(cond) && rest.IndexOf(cond, StringComparison.Ordinal) < 0) continue;
            return i + 1;
        }
        return 0;
    }

    static int LineExact(Cfg cfg, string exact)
    {
        if (cfg == null || string.IsNullOrEmpty(cfg.AplText)) return 0;
        string[] lines = cfg.AplText.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
            if (string.Equals(lines[i].Trim(), exact, StringComparison.Ordinal)) return i + 1;
        return 0;
    }

    static int LineStarts(Cfg cfg, string startsWith)
    {
        if (cfg == null || string.IsNullOrEmpty(cfg.AplText)) return 0;
        string[] lines = cfg.AplText.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
            if (lines[i].Trim().StartsWith(startsWith, StringComparison.Ordinal)) return i + 1;
        return 0;
    }

    static AuraEv LastAura(Dictionary<int, List<AuraEv>> auras, int id, DateTime t)
    {
        List<AuraEv> l;
        if (auras == null || !auras.TryGetValue(id, out l) || l == null || l.Count == 0) return null;
        int lo = 0, hi = l.Count - 1, ans = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (l[mid].T <= t) { ans = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return ans >= 0 ? l[ans] : null;
    }

    static bool ActiveAt(Dictionary<int, List<AuraEv>> auras, int id, DateTime t)
    {
        var e = LastAura(auras, id, t);
        if (e == null) return false;
        return e.Ev != "SPELL_AURA_REMOVED" && e.Ev != "SPELL_AURA_REMOVED_DOSE";
    }

    // 当前这一段 Hot 光环的起始时间（同一段内不因连续行而续用上一次的“已读火球/霜火箭”标记）
    static DateTime HotStartAt(Dictionary<int, List<AuraEv>> auras, DateTime t)
    {
        DateTime res = DateTime.MinValue;
        List<AuraEv> l;
        if (auras == null || !auras.TryGetValue(Ids.Hot, out l) || l == null) return res;
        for (int i = 0; i < l.Count && l[i].T <= t; i++)
            if (l[i].Ev != "SPELL_AURA_REMOVED" && l[i].Ev != "SPELL_AURA_REMOVED_DOSE") res = l[i].T;
        return res;
    }

    // 判断窗口：t 时未激活，但 t 之后 windowMs 内获得该增益 → 视为已满足（给玩家留反应时间）
    static bool ActiveWithin(Dictionary<int, List<AuraEv>> auras, int id, DateTime t, int windowMs)
    {
        if (ActiveAt(auras, id, t)) return true;
        List<AuraEv> l;
        if (auras == null || !auras.TryGetValue(id, out l) || l == null || l.Count == 0) return false;
        int lo = 0, hi = l.Count - 1, first = l.Count;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (l[mid].T > t) { first = mid; hi = mid - 1; }
            else lo = mid + 1;
        }
        DateTime end = t.AddMilliseconds(windowMs);
        for (int i = first; i < l.Count && l[i].T <= end; i++)
            if (l[i].Ev != "SPELL_AURA_REMOVED" && l[i].Ev != "SPELL_AURA_REMOVED_DOSE") return true;
        return false;
    }

    static DateTime AuraEndAfter(Dictionary<int, List<AuraEv>> auras, int id, DateTime t)
    {
        List<AuraEv> l;
        if (auras == null || !auras.TryGetValue(id, out l) || l == null) return t.AddSeconds(18);
        int lo = 0, hi = l.Count - 1, ans = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (l[mid].T <= t) { ans = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        for (int i = ans + 1; i < l.Count; i++)
            if (l[i].Ev == "SPELL_AURA_REMOVED" || l[i].Ev == "SPELL_AURA_REMOVED_DOSE") return l[i].T;
        return t.AddSeconds(18);
    }

    static bool RecentScorchHeat(List<Cast> casts, Dictionary<int, List<AuraEv>> auras, DateTime tStart, Cfg cfg)
    {
        DateTime lastSucc = DateTime.MinValue;
        foreach (Cast c in casts)
        {
            if (c.Sp != "scorch") continue;
            if (c.T > tStart) break;
            if (c.T > lastSucc) lastSucc = c.T;
        }
        if (lastSucc == DateTime.MinValue) return false;
        if ((tStart - lastSucc).TotalMilliseconds > cfg.ScorchHeatMs) return false;
        return ActiveAt(auras, Ids.Heating, tStart.AddMilliseconds(-LeadMs));
    }

    static DateTime FindExecStart(List<Cast> casts, Dictionary<int, List<AuraEv>> auras, Cfg cfg)
    {
        foreach (Cast c in casts)
        {
            if (c.Sp != "scorch") continue;
            DateTime td = c.Start.AddMilliseconds(-LeadMs);
            if (ActiveAt(auras, Ids.Combust, td) || ActiveAt(auras, Ids.Shimmer, td)) continue;
            if (RecentScorchHeat(casts, auras, c.Start, cfg)) continue;
            return c.Start;
        }
        return DateTime.MaxValue;
    }

    static ExpResult Eval(Cfg cfg, string spec, bool aoe, List<Cast> allCasts, Dictionary<int, List<AuraEv>> auras,
                          DateTime execStart, DateTime tDec, DateTime tStart, out State st, bool skipMeteor = false,
                          string actualSp = "")
    {
        var r = new ExpResult();
        st = new State();
        st.T = tDec;
        st.Heating = ActiveAt(auras, Ids.Heating, tDec);
        // 炽热连击：正常只在判定时点已存在时生效；仅额外容忍施法起点后同一服务器 tick 内（≤10ms）才写入日志的触发
        st.Hot = ActiveAt(auras, Ids.Hot, tDec) || ActiveWithin(auras, Ids.Hot, tDec, LeadMs + 10);
        // 火球/霜火箭刚读完、下一手就是炎爆/烈焰风暴：炽热连击由这发的爆击把热力迸发转化而来，
        // 日志里 AURA_APPLIED 常滞后几百毫秒（伤害落地才记），此时按这发的转化放行（只对本行实际是炎爆/烈焰风暴生效）
        if (!st.Hot && (actualSp == "pyro" || actualSp == "flame"))
        {
            bool justFinished = false;
            foreach (Cast c in allCasts)
            {
                if (c.Sp != "fireball" && c.Sp != "frostfire") continue;
                if (c.T < tStart.AddMilliseconds(-150) || c.T > tStart.AddMilliseconds(60)) continue;
                justFinished = true; break;
            }
            if (justFinished && ActiveWithin(auras, Ids.Hot, tDec, 450)) st.Hot = true;
        }
        st.Comb = ActiveAt(auras, Ids.Combust, tDec);
        st.Hyper = ActiveAt(auras, Ids.Hyper, tDec);
        st.Shimmer = ActiveWithin(auras, Ids.Shimmer, tDec, 750);
        st.CombRemain = st.Comb ? Math.Max(0, (AuraEndAfter(auras, Ids.Combust, tDec) - tDec).TotalSeconds) : 0;

        DateTime lastComb = DateTime.MinValue, lastMet = DateTime.MinValue;
        foreach (Cast c in allCasts)
        {
            if (c.Start > tDec) break;
            if (c.Sp == "combust") lastComb = c.Start;
            else if (c.Sp == "meteor") lastMet = c.Start;
        }
        double ccd = lastComb == DateTime.MinValue ? 999 : (tDec - lastComb).TotalSeconds;
        double mcd = lastMet == DateTime.MinValue ? 999 : (tDec - lastMet).TotalSeconds;
        st.CombCdRemain = lastComb == DateTime.MinValue ? 0 : Math.Max(0, cfg.CombustionCd - ccd);
        double metCd = spec == "frostfire" ? cfg.FfMeteorCd : cfg.SfMeteorCd;
        st.MetCdRemain = lastMet == DateTime.MinValue ? 0 : Math.Max(0, metCd - mcd);
        st.CombSoon = ccd >= cfg.CombustionCd - cfg.PrecastSec;
        st.MetReady = mcd >= metCd;
        // CD 判断窗口：回放本身有几十毫秒误差，日志里这一行实际打的正是流星时，
        // CD 只差一点点（≤300ms）也算就绪，避免「刚好卡着 CD 打出来」被误判。
        if (!st.MetReady && actualSp == "meteor" && mcd + MetGraceSec >= metCd) st.MetReady = true;
        if (skipMeteor) st.MetReady = false;
        st.ScorchExec = tStart >= execStart.AddMilliseconds(-LeadMs);
        st.RecentScorchHeat = RecentScorchHeat(allCasts, auras, tStart, cfg);

        if (spec == "frostfire")
        {
            if (!st.Comb && st.CombSoon)
            {
                if (aoe && st.MetReady)
                {
                    r.Sp = "meteor"; r.Line = LineOf(cfg, "ff_combustion", "meteor", "buff.combustion.down");
                    r.Why = "燃烧即将就绪且 AOE：预铺流星（流星就绪）";
                    return r;
                }
                r.Sp = "frostfire"; r.Line = LineOf(cfg, "ff_combustion", "fireball", "buff.combustion.down");
                r.Why = "燃烧即将就绪：预读霜火箭（APL 动作 fireball，霜火分支为霜火箭）";
                return r;
            }
            if (st.Comb)
            {
                if (st.CombRemain > 2.0 && st.MetReady)
                {
                    r.Sp = "meteor"; r.Line = LineOf(cfg, "ff_combustion", "meteor", "buff.combustion.remains>2");
                    r.Why = "燃烧中且剩余 " + st.CombRemain.ToString("0.0", CultureInfo.InvariantCulture) + "s>2：立即流星";
                    return r;
                }
                if (st.Hot)
                {
                    if (aoe) { r.Sp = "flame"; r.Line = LineOf(cfg, "ff_combustion", "flamestrike", "buff.hot_streak.react"); r.Why = "燃烧中 AOE + 炽热连击：烈焰风暴"; }
                    else { r.Sp = "pyro"; r.Line = LineOf(cfg, "ff_combustion", "pyroblast", "buff.hot_streak.react"); r.Why = "燃烧中单体 + 炽热连击：炎爆术"; }
                    return r;
                }
                r.Sp = "frostfire"; r.Line = LineExact(cfg, "actions.ff_combustion+=/fireball");
                r.Why = "燃烧中无炽热连击：霜火箭填充";
                return r;
            }
            // ff_filler
            if (st.MetReady)
            {
                r.Sp = "meteor"; r.Line = LineOf(cfg, "ff_filler", "meteor", "");
                r.Why = "非燃烧阶段：流星已就绪（APL ff_filler 首行）";
                return r;
            }
            if (st.Hot)
            {
                if (aoe) { r.Sp = "flame"; r.Line = LineOf(cfg, "ff_filler", "flamestrike", ""); r.Why = "非燃烧 AOE + 炽热连击：烈焰风暴"; }
                else { r.Sp = "pyro"; r.Line = LineOf(cfg, "ff_filler", "pyroblast", ""); r.Why = "非燃烧单体 + 炽热连击：炎爆术"; }
                return r;
            }
            r.Sp = "frostfire"; r.Line = LineOf(cfg, "ff_filler", "fireball", "");
            r.Why = "霜火填充：既无流星也无炽热连击，读霜火箭";
            return r;
        }
        else
        {
            if (!st.Comb && st.CombSoon)
            {
                if (st.Hot)
                {
                    if (aoe) { r.Sp = "flame"; r.Line = LineOf(cfg, "sf_combustion", "flamestrike", "buff.hot_streak.react"); r.Why = "燃烧即将就绪且已有炽热连击：先打烈焰风暴"; }
                    else { r.Sp = "pyro"; r.Line = LineOf(cfg, "sf_combustion", "pyroblast", "buff.hot_streak.react"); r.Why = "燃烧即将就绪且已有炽热连击：先打炎爆术"; }
                    return r;
                }
                if (st.ScorchExec && cfg.HasScorch)
                {
                    r.Sp = "scorch"; r.Line = LineOf(cfg, "sf_combustion", "scorch", "buff.combustion.down");
                    r.Why = "燃烧即将就绪且目标已进入斩杀：预读灼烧";
                    return r;
                }
                r.Sp = "fireball"; r.Line = LineOf(cfg, "sf_combustion", "fireball", "buff.combustion.down");
                r.Why = "燃烧即将就绪：预读火球术";
                return r;
            }
            if (st.Comb)
            {
                if (st.CombRemain > 2.0 && st.MetReady && (!aoe || !st.Hot))
                {
                    r.Sp = "meteor"; r.Line = LineOf(cfg, "sf_combustion", "meteor", "buff.combustion.remains>2");
                    r.Why = "燃烧中且剩余 " + st.CombRemain.ToString("0.0", CultureInfo.InvariantCulture) + "s>2：" + (aoe ? "当前无炽热连击，" : "单体，") + "先流星";
                    return r;
                }
                if (st.Hot || st.RecentScorchHeat)
                {
                    string tag = st.RecentScorchHeat && !st.Hot ? "上一发灼烧触发热力迸发（prev_gcd.1.scorch）" : "炽热连击";
                    if (aoe) { r.Sp = "flame"; r.Line = LineOf(cfg, "sf_combustion", "flamestrike", "prev_gcd.1.scorch"); r.Why = "燃烧 AOE + " + tag + "：烈焰风暴"; }
                    else { r.Sp = "pyro"; r.Line = LineOf(cfg, "sf_combustion", "pyroblast", "prev_gcd.1.scorch"); r.Why = "燃烧单体 + " + tag + "：炎爆术"; }
                    return r;
                }
                if (cfg.HasScorch)
                {
                    r.Sp = "scorch"; r.Line = LineStarts(cfg, "actions.sf_combustion+=/scorch");
                    r.Why = "燃烧中无炽热连击/无灼烧接炎爆条件：APL 兜底灼烧";
                }
                else
                {
                    r.Sp = "fireball"; r.Line = LineExact(cfg, "actions.sf_combustion+=/fireball");
                    r.Why = "燃烧中无炽热连击：未点灼烧天赋（talent.scorch 不满足），按 APL 落到兜底火球术";
                }
                return r;
            }
            // sf_filler
            if (st.Hot || st.RecentScorchHeat || st.Hyper)
            {
                string tag = st.Hot ? "炽热连击" : (st.RecentScorchHeat ? "上一发灼烧触发热力迸发（prev_gcd.1.scorch）" : "过热高温 Hyperthermia");
                if (aoe) { r.Sp = "flame"; r.Line = LineOf(cfg, "sf_filler", "flamestrike", "prev_gcd.1.scorch"); r.Why = "非燃烧 AOE + " + tag + "：烈焰风暴"; }
                else { r.Sp = "pyro"; r.Line = LineOf(cfg, "sf_filler", "pyroblast", "prev_gcd.1.scorch"); r.Why = "非燃烧单体 + " + tag + "：炎爆术"; }
                return r;
            }
            if ((st.ScorchExec || st.Shimmer) && cfg.HasScorch)
            {
                r.Sp = "scorch"; r.Line = LineOf(cfg, "sf_filler", "scorch", "");
                r.Why = st.ScorchExec ? "目标已进入斩杀：灼烧" : "热能闪光 Heat Shimmer 触发：灼烧";
                return r;
            }
            if ((st.ScorchExec || st.Shimmer) && !cfg.HasScorch)
            {
                r.Sp = "fireball"; r.Line = LineOf(cfg, "sf_filler", "fireball", "");
                r.Why = "未点灼烧天赋（talent.scorch 不满足）：" + (st.ScorchExec ? "斩杀期的灼烧行" : "热能闪光转为灼烧的行") + "跳过，按 APL 落到兜底火球术";
                return r;
            }
            r.Sp = "fireball"; r.Line = LineOf(cfg, "sf_filler", "fireball", "");
            r.Why = "日怒填充：无可用触发，读火球术";
            return r;
        }
    }

    static ExpResult EvalFireblast(Cfg cfg, string spec, bool aoe, List<Cast> allCasts, Dictionary<int, List<AuraEv>> auras,
                                   DateTime execStart, DateTime tDec, DateTime tStart, State st)
    {
        var r = new ExpResult();
        r.Sp = "fireblast";
        bool infFire = false, infFlame = false, infScorch = false;
        foreach (Cast c in allCasts)
        {
            if (c.Sp == "combust" || c.Sp == "meteor" || c.Sp == "fireblast") continue;
            if (c.Start <= tStart && c.T > tStart.AddMilliseconds(50))
            {
                if (c.Sp == "fireball" || c.Sp == "frostfire") infFire = true;
                else if (c.Sp == "flame") infFlame = true;
                else if (c.Sp == "scorch") infScorch = true;
            }
        }
        bool nearEnd = false;
        if (Program.PullsStatic != null)
            foreach (Pull p in Program.PullsStatic)
                if (tStart >= p.Start && tStart <= p.End && (p.End - tStart).TotalSeconds < 1.0) { nearEnd = true; break; }
        // 热力迸发判断给 150ms 前向窗口：火焰冲击命中后约 30ms 才写入热力迸发，同一 tick 内的日志顺序差不该算失败
        bool heatUp = st.Heating || ActiveWithin(auras, Ids.Heating, tDec, 150);
        if ((st.Comb || st.Hyper) && !st.Hot && heatUp)
        {
            r.Line = LineOf(cfg, "fireblast", "fire_blast", "buff.combustion.up|buff.hyperthermia.up");
            r.Why = "火焰冲击：(燃烧/过热高温)中且未带炽热连击，把热力迸发转成炽热连击";
        }
        else if ((infFire || infFlame) && !st.Hot && heatUp && !st.ScorchExec)
        {
            r.Line = LineOf(cfg, "fireblast", "fire_blast", "action.fireball.executing");
            r.Why = "火焰冲击：" + (infFire ? "火球/霜火箭" : "烈焰风暴") + "读条中，把热力迸发转成炽热连击";
        }
        else if (st.ScorchExec && infScorch && !st.Hot && !heatUp && !st.Shimmer)
        {
            r.Line = LineOf(cfg, "fireblast", "fire_blast", "action.scorch.executing");
            r.Why = "火焰冲击：斩杀阶段灼烧读条中，热能闪光未激活，热力迸发转炽热连击";
        }
        else if (st.CombSoon && infFire && !st.Hot && heatUp)
        {
            r.Line = LineOf(cfg, "fireblast", "fire_blast", "time<variable.combustion_delay");
            r.Why = "火焰冲击：燃烧前火球读条中，热力迸发转炽热连击";
        }
        else if (nearEnd)
        {
            r.Line = LineOf(cfg, "fireblast", "fire_blast", "fight_remains<1");
            r.Why = "火焰冲击：战斗剩余不足 1 秒，把剩余火焰冲击打光";
        }
        else if (!st.Hot && heatUp)
        {
            r.Line = LineStarts(cfg, "actions.fireblast=fire_blast");
            r.Why = "火焰冲击：当前有热力迸发（Heating Up）且未带炽热连击，层数接近上限/即将溢出，按 APL 施放";
        }
        else
        {
            string bad;
            if (st.Hot) bad = "当前已有炽热连击（Hot Streak!）";
            else if (!heatUp)
            {
                if (infScorch && !st.ScorchExec) bad = "灼烧未进入斩杀期，且当前没有热力迸发（Heating Up）";
                else if (!(infFire || infFlame || infScorch)) bad = "当前没有热力迸发（Heating Up），也没有火球/霜火箭/烈焰风暴/灼烧读条";
                else bad = "读条中且当前没有热力迸发（Heating Up）";
            }
            else bad = "没有燃烧/过热高温或对应的读条条件";
            State st2;
            ExpResult e = Eval(cfg, spec, aoe, allCasts, auras, execStart, tDec, tStart, out st2);
            e.Why = "火焰冲击不满足 APL 条件（" + bad + "，且充能未达到 2.9 的溢出线）：APL 应打[" + Ids.Name(e.Sp) + "]，" + e.Why;
            return e;
        }
        return r;
    }

    static DateTime PullStartFor(List<Pull> pulls, DateTime t)
    {
        foreach (Pull p in pulls) if (t >= p.Start && t <= p.End) return p.Start;
        return pulls.Count > 0 ? pulls[0].Start : t;
    }

    static List<KeyValuePair<DateTime, int>> BuildAoeObs(Dictionary<int, List<KeyValuePair<DateTime, string>>> dmg)
    {
        var evs = new List<KeyValuePair<DateTime, string>>();
        if (dmg != null)
            foreach (var kv in dmg)
                foreach (var e in kv.Value)
                    if (!string.IsNullOrEmpty(e.Value)) evs.Add(e);
        evs.Sort(delegate(KeyValuePair<DateTime, string> a, KeyValuePair<DateTime, string> b) { return a.Key.CompareTo(b.Key); });
        var obs = new List<KeyValuePair<DateTime, int>>();
        int i = 0;
        while (i < evs.Count)
        {
            DateTime t0 = evs[i].Key;
            DateTime tEnd = t0.AddMilliseconds(500);
            var set = new HashSet<string>();
            while (i < evs.Count && evs[i].Key <= tEnd)
            {
                set.Add(evs[i].Value);
                i++;
            }
            obs.Add(new KeyValuePair<DateTime, int>(t0, set.Count));
        }
        return obs;
    }

    public static List<ResultSet> AnalyzeFile(string path, string guid, Cfg cfg, List<int> onlyPis)
    {
        var pulls = new List<Pull>();
        var casts = new List<Cast>();
        var auras = new Dictionary<int, List<AuraEv>>();
        Dictionary<string, string> names;
        if (string.IsNullOrEmpty(guid))
        {
            // 自动取第一个施放了火法核心技能的玩家
            string text = LogParser.ReadTextSmart(path);
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.IndexOf("SPELL_CAST_SUCCESS", StringComparison.Ordinal) < 0) continue;
                var f = LogParser.CsvFields(line, 12);
                if (f.Length <= 9) continue;
                int id;
                if (!int.TryParse(f[9], out id) || !Ids.CastIds.Contains(id)) continue;
                guid = f[1]; break;
            }
        }
        var dmg = new Dictionary<int, List<KeyValuePair<DateTime, string>>>();
        LogParser.Scan(path, guid ?? "", pulls, casts, auras, out names, dmg);
        Program.PullsStatic = pulls;
        string detected = !string.IsNullOrEmpty(guid) ? LogParser.DetectSpec(path, guid) : "";
        string spec = cfg.SpecMode == "auto" ? (detected == "" ? "sunfury" : detected) : cfg.SpecMode;
        DateTime execStart = FindExecStart(casts, auras, cfg);
        // 天赋检查：APL 里 `scorch,if=talent.scorch` 这类行只在天赋已点时才存在。
        // 日志本身不含天赋信息，按「整份日志有没有灼烧施法」推断：一次都没有 → 视为未点灼烧，
        // 这些行跳过，落到下一行（fireball / 火球术）。
        bool scorchSeen = false;
        foreach (Cast c in casts) if (c.Sp == "scorch") { scorchSeen = true; break; }
        cfg.HasScorch = scorchSeen;
        cfg.TalentNote = scorchSeen
            ? "灼烧 Scorch：日志中出现过灼烧施法 → 按已点天赋（APL `talent.scorch` 行参与判定）"
            : "灼烧 Scorch：整份日志没有灼烧施法 → 按未点天赋（APL 中 `talent.scorch` 相关行动跳过，落到 fireball 火球术）";
        // 单体/AOE 模式判断：把 点燃/流星/烈焰风暴/临界爆发符文 的伤害按 0.5s 内的命中聚合为一次判定事件，
        // 数该次命中的不同目标数：≥4 → AOE 候选，1~3 → 单体候选；连续两次同向候选才切换模式（参考奥法验证器）。
        var aoeObs = BuildAoeObs(dmg);

        var sets = new List<ResultSet>();
        for (int pi = 0; pi < pulls.Count; pi++)
        {
            if (onlyPis != null && onlyPis.Count > 0 && onlyPis.IndexOf(pi + 1) < 0) continue;
            Pull pull = pulls[pi];
            var rs = new ResultSet();
            rs.Pi = pi + 1;
            rs.PullName = string.IsNullOrEmpty(pull.Name) ? ("第 " + (pi + 1) + " 段") : pull.Name;
            rs.Enemies = pull.Enemies;
            rs.Spec = spec;
            rs.Aoe = cfg.AoeMode == "on" ? true : (cfg.AoeMode == "off" ? false : pull.Enemies >= 4);
            var rows = new List<Row>();
            foreach (Cast c in casts)
            {
                if (!Ids.CheckSet.Contains(c.Sp)) continue;
                if (c.Start < pull.Start.AddSeconds(-1) || c.Start > pull.End.AddSeconds(1)) continue;
                var row = new Row();
                row.Pi = pi + 1;
                row.Sp = c.Sp; row.Name = Ids.Name(c.Sp);
                row.T = c.T; row.Start = c.Start; row.Seq = c.Seq;
                row.Aoe = rs.Aoe;
                rows.Add(row);
            }
            rows.Sort(delegate(Row a, Row b)
            {
                int cmp = a.Start.CompareTo(b.Start);
                return cmp != 0 ? cmp : a.Seq.CompareTo(b.Seq);
            });

            bool forceMode = cfg.AoeMode == "on" || cfg.AoeMode == "off";
            bool aoeMode = cfg.AoeMode == "on" ? true : (cfg.AoeMode == "off" ? false : (aoeObs.Count == 0 && pull.Enemies >= 4));
            int aoeWant = -1, aoeCnt = 0, obsIdx = 0;
            bool hotWindowSeen = false, hotFireballUsed = false;
            DateTime hotStartKey = DateTime.MinValue;
            while (obsIdx < aoeObs.Count && aoeObs[obsIdx].Key < pull.Start.AddSeconds(-1)) obsIdx++;
            for (int ri = 0; ri < rows.Count; ri++)
            {
                Row row = rows[ri];
                DateTime tStart = row.Start;
                DateTime tDec = tStart.AddMilliseconds(-LeadMs);
                while (!forceMode && obsIdx < aoeObs.Count && aoeObs[obsIdx].Key <= row.Start && aoeObs[obsIdx].Key <= pull.End)
                {
                    int hits = aoeObs[obsIdx].Value;
                    obsIdx++;
                    if (hits < 1) continue;
                    bool want = hits >= 4;
                    if (want == aoeMode) { aoeWant = -1; aoeCnt = 0; }
                    else
                    {
                        int wi = want ? 1 : 0;
                        if (wi == aoeWant) aoeCnt++; else { aoeWant = wi; aoeCnt = 1; }
                        if (aoeCnt >= 2) { aoeMode = want; aoeWant = -1; aoeCnt = 0; }
                    }
                }
                row.Aoe = aoeMode;
                State st;
                ExpResult exp;
                if (row.Sp == "fireblast")
                {
                    State st0;
                    Eval(cfg, spec, aoeMode, casts, auras, execStart, tDec, tStart, out st0);
                    row.St = st0;
                    exp = EvalFireblast(cfg, spec, aoeMode, casts, auras, execStart, tDec, tStart, st0);
                    // 偏差情况1（无热力迸发也无炽热连击）：连续打了 2 个火焰冲击时不判偏差
                    bool adjFireblast = (ri > 0 && rows[ri - 1].Sp == "fireblast") || (ri + 1 < rows.Count && rows[ri + 1].Sp == "fireblast");
                    if (exp.Sp != "fireblast" && !st0.Hot && !st0.Heating && adjFireblast)
                    {
                        string oldWhy = exp.Why;
                        exp.Sp = "fireblast";
                        exp.Line = LineStarts(cfg, "actions.fireblast=fire_blast");
                        exp.Why = "火焰冲击：连续施放 2 个火焰冲击，按连打放行不判为偏差。原判定：" + oldWhy;
                    }
                }
                else if (row.Sp == "combust")
                {
                    State st0;
                    exp = Eval(cfg, spec, aoeMode, casts, auras, execStart, tDec, tStart, out st0);
                    row.St = st0;
                    if (!st0.Comb && st0.CombCdRemain <= 0.05)
                    {
                        var ec = new ExpResult();
                        ec.Sp = "combust";
                        ec.Line = spec == "frostfire" ? LineOf(cfg, "ff_combustion", "combustion", "") : LineOf(cfg, "sf_combustion", "combustion", "");
                        ec.Why = "燃烧冷却已就绪且处于 APL 预读/读条尾窗口：开启燃烧";
                        exp = ec;
                    }
                    else
                    {
                        string oldWhy = exp.Why;
                        exp.Why = "燃烧未到使用时机（剩余 CD " + st0.CombCdRemain.ToString("0.0", CultureInfo.InvariantCulture) + "s）：按 APL 应打[" + Ids.Name(exp.Sp) + "]，" + oldWhy;
                    }
                }
                else
                {
                    exp = Eval(cfg, spec, aoeMode, casts, auras, execStart, tDec, tStart, out st, false, row.Sp);
                    row.St = st;
                }
                // 期望为流星但下一手实际就是流星：本技能跳过流星条件，改判其他条件
                if (exp.Sp == "meteor" && ri + 1 < rows.Count && rows[ri + 1].Sp == "meteor")
                {
                    State stSkip;
                    ExpResult eSkip = Eval(cfg, spec, aoeMode, casts, auras, execStart, tDec, tStart, out stSkip, true, row.Sp);
                    eSkip.Why += "（下一手实际为流星，本次跳过流星条件改判其他条件）";
                    exp = eSkip;
                    row.St = stSkip;
                }
                bool hotUp = row.St != null && row.St.Hot;
                if (!hotUp) { hotWindowSeen = false; hotFireballUsed = false; }
                else
                {
                    DateTime hk = HotStartAt(auras, tDec);
                    if (!hotWindowSeen || hk != hotStartKey) { hotWindowSeen = true; hotFireballUsed = false; hotStartKey = hk; }
                    if ((row.Sp == "fireball" || row.Sp == "frostfire") && exp.Sp != row.Sp && !hotFireballUsed)
                    {
                        hotFireballUsed = true;
                        string fillName = row.Sp == "frostfire" ? "霜火箭" : "火球术";
                        exp.Sp = row.Sp;
                        exp.Line = spec == "frostfire" ? LineOf(cfg, "ff_filler", "fireball", "") : LineOf(cfg, "sf_filler", "fireball", "");
                        exp.Why = "炽热连击期间第一次读" + fillName + "：按规则不判为偏差（视作填充" + fillName + "）";
                    }
                }
                // 燃烧即将就绪的预读窗口：APL 优先预读火球/霜火箭（或灼烧），实际打填充技（烈焰风暴/灼烧等）视作同一预读窗口的填充，不判偏差
                bool preReadComb = exp.Why.Contains("燃烧即将就绪") && (exp.Sp == "fireball" || exp.Sp == "frostfire" || exp.Sp == "scorch");
                bool isFillerSp = row.Sp == "flame" || row.Sp == "scorch" || row.Sp == "fireball" || row.Sp == "frostfire";
                if (preReadComb && isFillerSp && exp.Sp != row.Sp)
                {
                    exp.Why = "燃烧即将就绪预读窗口：实际[" + Ids.Name(row.Sp) + "]按填充处理，不判为偏差（APL 原期望：" + Ids.Name(exp.Sp) + "）。" + exp.Why;
                    exp.Sp = row.Sp;
                }
                row.Exp = exp.Sp; row.AplLine = exp.Line; row.Why = exp.Why;
                row.LineText = AplDoc.GetLine(cfg, exp.Line);
                row.Prev = ri > 0 ? rows[ri - 1].Name : "—";
                if (ri < 3)
                {
                    row.Grade = "跳过";
                    row.Why = "每场战斗前 3 行不参与判定（按 APL 原判定：" + Ids.Name(exp.Sp) + "）。" + row.Why;
                }
                else if (row.Sp == row.Exp)
                {
                    row.Grade = "一致";
                }
                else
                {
                    // 判定时点前后 ±40 ms 内状态变化导致期望不同 → 边界（实际符合另一侧）
                    State dummy;
                    DateTime tLate = tStart.AddMilliseconds(80), tEarly = tStart.AddMilliseconds(-80);
                    ExpResult eLate = Eval(cfg, spec, row.Aoe, casts, auras, execStart, tLate.AddMilliseconds(-LeadMs), tLate, out dummy, false, row.Sp);
                    ExpResult eEarly = Eval(cfg, spec, row.Aoe, casts, auras, execStart, tEarly.AddMilliseconds(-LeadMs), tEarly, out dummy, false, row.Sp);
                    string alt = null;
                    if (row.Sp == eLate.Sp) alt = eLate.Sp;
                    else if (row.Sp == eEarly.Sp) alt = eEarly.Sp;
                    if (alt != null)
                    {
                        row.Grade = "边界"; row.IsBoundary = true; row.BorderAlt = alt;
                        row.Why += "；判定时点（施法前 " + LeadMs + " ms）±" + ToleranceMs + " ms 内状态变化，实际符合另一侧期望（" + Ids.Name(alt) + "）";
                    }
                    else
                    {
                        row.Grade = "偏差"; row.IsDeviation = true;
                        row.Tag = DevTag(row);
                        row.Why = "偏差[" + Code(row.Tag) + "]：实际[" + Ids.Name(row.Sp) + "]，APL 期望[" + Ids.Name(row.Exp) + "]。" + row.Why;
                    }
                }
                rs.Rows.Add(row);
                rs.Res.Add(row);
            }
            rs.Aoe = rows.Count > 0 && rows[rows.Count - 1].Aoe;
            foreach (Row rr in rows) if (rr.Aoe) { rs.Aoe = true; break; }
            sets.Add(rs);
        }
        return sets;
    }

    // 偏差分类标号（参考奥法验证器）：每一类偏差给固定编号 + 短标签，
    // 编号由成因决定，跨场次稳定；时间轴「判定」列显示 D<n>，左下偏差明细按整条标签分组。
    public static string DevTag(Row row)
    {
        string code, desc;
        bool comb = row.St != null && row.St.Comb;
        if (row.Sp == "fireblast")
        {
            if (row.St != null && row.St.Hot) { code = "D4"; desc = "火冲有炽热连击"; }
            else { code = "D3"; desc = "火冲无热力迸发"; }
        }
        else if (row.Sp == "combust") { code = "D6"; desc = "燃烧时机未到"; }
        else if (row.Sp == "meteor") { code = "D5"; desc = "流星条件未满足"; }
        else if (row.Exp == "meteor") { code = "D8"; desc = "该先打流星"; }
        else if (comb) { code = "D1"; desc = "燃烧阶段优先级"; }
        else if (row.Why != null && row.Why.IndexOf("燃烧即将就绪") >= 0) { code = "D2"; desc = "燃烧预读窗口"; }
        else { code = "D7"; desc = "填充优先级不符"; }
        return code + " " + desc;
    }

    public static string Code(string tag)
    {
        if (string.IsNullOrEmpty(tag)) return "";
        int sp = tag.IndexOf(' ');
        return sp > 0 ? tag.Substring(0, sp) : tag;
    }

    public static string StateStr(State s)
    {
        if (s == null) return "";
        var sb = new StringBuilder();
        // 只显示当前实际存在的增益
        if (s.Heating) sb.Append("热力迸发");
        if (s.Hot) { if (sb.Length > 0) sb.Append(" "); sb.Append("炽热连击"); }
        if (s.Comb) { if (sb.Length > 0) sb.Append(" "); sb.Append("燃烧(").Append(s.CombRemain.ToString("0.0", CultureInfo.InvariantCulture)).Append("s)"); }
        if (s.Hyper) { if (sb.Length > 0) sb.Append(" "); sb.Append("过热高温"); }
        if (s.Shimmer) { if (sb.Length > 0) sb.Append(" "); sb.Append("热能闪光"); }
        return sb.ToString();
    }

    public static string BuildReport(List<ResultSet> sets, Cfg cfg)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# 火法循环验证报告 · S3（12.2 PTR）");
        sb.AppendLine();
        sb.AppendLine("- APL：`" + cfg.Src + "`（" + (cfg.AplText ?? "").Replace("\r", "").Split('\n').Length + " 行）");
        sb.AppendLine("- 判定口径：施法起点前 " + LeadMs + " ms 读取状态；状态在 ±" + ToleranceMs + " ms 内变化且实际符合另一侧时记为「边界」，不计入一致率分母。");
        if (!string.IsNullOrEmpty(cfg.TalentNote)) sb.AppendLine("- 天赋检查：" + cfg.TalentNote);
        sb.AppendLine("- 燃烧 CD 按 " + cfg.CombustionCd.ToString("0.0", CultureInfo.InvariantCulture) + "s，流星 CD：日怒 " + cfg.SfMeteorCd.ToString("0.0", CultureInfo.InvariantCulture) + "s / 霜火 " + cfg.FfMeteorCd.ToString("0.0", CultureInfo.InvariantCulture) + "s；灼烧执行阶段由日志中首个非燃烧/非热能闪光的灼烧推断。");
        sb.AppendLine("- 自动分支：出现霜火箭（431044）→ 霜火 Frostfire，否则 → 日怒 Sunfury；单体/AOE 模式按 点燃（12654）/流星/烈焰风暴（2120）/临界爆发符文（1325140）每 0.5s 聚合命中的不同目标数判断：≥4 为 AOE 候选、1~3 为单体候选，连续两次同向确认后切换（无伤害事件时回退为战斗名目标数 ≥4）。");
        sb.AppendLine();
        sb.AppendLine("## 汇总");
        sb.AppendLine();
        sb.AppendLine("| 场次 | 战斗 | 专精 | 模式 | 判定 | 一致 | 偏差 | 边界 | 一致率 |");
        sb.AppendLine("|---|---|---|---|---:|---:|---:|---:|---:|");
        int ok = 0, dec = 0, dev = 0, bd = 0;
        foreach (ResultSet rs in sets)
        {
            sb.AppendLine("| #" + rs.Pi + " | " + rs.PullName.Replace("|", "/") + " | " + Ids.SpecLabel(rs.Spec) + " | " + (rs.Aoe ? "AOE" : "单体")
                + " | " + rs.Res.Dec + " | " + rs.Res.Ok + " | " + rs.Res.Dev + " | " + rs.Res.Border
                + " | " + rs.Res.Rate.ToString("0.00") + "% |");
            ok += rs.Res.Ok; dec += rs.Res.Dec; dev += rs.Res.Dev; bd += rs.Res.Border;
        }
        sb.AppendLine("| **合计** |  |  |  | **" + dec + "** | **" + ok + "** | **" + dev + "** | **" + bd + "** | **" + (dec > 0 ? (100.0 * ok / dec).ToString("0.00") : "0.00") + "%** |");
        sb.AppendLine();
        sb.AppendLine("## 分法术统计（全部场次合计）");
        sb.AppendLine();
        sb.AppendLine("| 法术 | 一致 | 偏差 | 边界 | 小计 | 一致率 |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|");
        var agg = new Dictionary<string, int[]>();
        foreach (ResultSet rs in sets)
            foreach (var kv in rs.Res.BySp)
            {
                int[] a;
                if (!agg.TryGetValue(kv.Key, out a)) { a = new int[4]; agg[kv.Key] = a; }
                for (int k = 0; k < 4; k++) a[k] += kv.Value[k];
            }
        foreach (string sp in Ids.CheckSp)
        {
            int[] a;
            if (!agg.TryGetValue(sp, out a) || a[0] == 0) continue;
            int d = a[1] + a[2];
            sb.AppendLine("| " + Ids.Label(sp) + " | " + a[1] + " | " + a[2] + " | " + a[3] + " | " + a[0] + " | "
                + (d > 0 ? (100.0 * a[1] / d).ToString("0.00") : "0.00") + "% |");
        }
        sb.AppendLine();
        sb.AppendLine("## 偏差明细");
        sb.AppendLine();
        foreach (ResultSet rs in sets)
        {
            sb.AppendLine("### #" + rs.Pi + " " + rs.PullName + "（" + Ids.SpecLabel(rs.Spec) + " / " + (rs.Aoe ? "AOE" : "单体") + "）");
            sb.AppendLine();
            sb.AppendLine("| 时间(s) | 实际 | 期望 | APL 行 | 状态 | 说明 |");
            sb.AppendLine("|---:|---|---|---:|---|---|");
            foreach (Row r in rs.Rows)
            {
                if (r.Grade != "偏差") continue;
                sb.AppendLine("| " + r.InPull.ToString("0.0", CultureInfo.InvariantCulture) + " | " + Ids.Name(r.Sp) + " | " + Ids.Name(r.Exp)
                    + " | L" + r.AplLine + " | " + StateStr(r.St).Replace("|", "/") + " | " + r.Why.Replace("|", "/") + " |");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }
}

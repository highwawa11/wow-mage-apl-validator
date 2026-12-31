// WCL v2 API 客户端（client credentials 流程）+ 极简 JSON 解析
// C#5 兼容（csc v4.0.30319）
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;

static class Json
{
    public static object Parse(string s)
    {
        int i = 0;
        object v = Val(s, ref i);
        return v;
    }

    static void Ws(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
    }

    static string Str(string s, ref int i)
    {
        // 进入时 s[i] == '"'
        i++;
        var sb = new StringBuilder();
        while (i < s.Length)
        {
            char c = s[i++];
            if (c == '"') break;
            if (c == '\\' && i < s.Length)
            {
                char e = s[i++];
                if (e == 'n') sb.Append('\n');
                else if (e == 't') sb.Append('\t');
                else if (e == 'r') sb.Append('\r');
                else if (e == 'b') sb.Append('\b');
                else if (e == 'f') sb.Append('\f');
                else if (e == 'u')
                {
                    int code = int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    sb.Append((char)code);
                    i += 4;
                }
                else sb.Append(e);
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    static object Val(string s, ref int i)
    {
        Ws(s, ref i);
        if (i >= s.Length) return null;
        char c = s[i];
        if (c == '{')
        {
            i++;
            var d = new Dictionary<string, object>();
            Ws(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Ws(s, ref i);
                string k = Str(s, ref i);
                Ws(s, ref i);
                i++; // ':'
                object v = Val(s, ref i);
                d[k] = v;
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // '}'
                break;
            }
            return d;
        }
        if (c == '[')
        {
            i++;
            var l = new List<object>();
            Ws(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(Val(s, ref i));
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // ']'
                break;
            }
            return l;
        }
        if (c == '"') return Str(s, ref i);
        if (c == 't') { i += 4; return true; }
        if (c == 'f') { i += 5; return false; }
        if (c == 'n') { i += 4; return null; }
        int st = i;
        while (i < s.Length && "-+.eE0123456789".IndexOf(s[i]) >= 0) i++;
        return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
    }

    // ---- 取值辅助 ----
    public static object Get(object o, string path)
    {
        string[] parts = path.Split('.');
        object cur = o;
        foreach (string p in parts)
        {
            if (cur == null) return null;
            var d = cur as Dictionary<string, object>;
            if (d == null) return null;
            if (!d.ContainsKey(p)) return null;
            cur = d[p];
        }
        return cur;
    }

    public static string S(object o, string path)
    {
        object v = Get(o, path);
        return v == null ? null : Convert.ToString(v, CultureInfo.InvariantCulture);
    }

    public static int N(object o, string path)
    {
        object v = Get(o, path);
        if (v == null) return 0;
        return (int)double.Parse(Convert.ToString(v, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    public static double D(object o, string path)
    {
        object v = Get(o, path);
        if (v == null) return 0;
        return double.Parse(Convert.ToString(v, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    public static bool B(object o, string path)
    {
        object v = Get(o, path);
        return v is bool && (bool)v;
    }

    public static List<object> Arr(object o, string path)
    {
        object v = Get(o, path);
        var l = v as List<object>;
        return l == null ? new List<object>() : l;
    }
}

static class Http
{
    public static string LastError;

    public static string Get(string url)
    {
        LastError = null;
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
        try
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = 120000;
            req.ReadWriteTimeout = 120000;
            req.UserAgent = "ArcaneAplValidator/1.0";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var rs = resp.GetResponseStream())
            using (var sr = new StreamReader(rs, Encoding.UTF8))
                return sr.ReadToEnd();
        }
        catch (WebException we)
        {
            var r = we.Response as HttpWebResponse;
            string txt = we.Message;
            if (r != null)
            {
                try
                {
                    using (var rs = r.GetResponseStream())
                    using (var sr = new StreamReader(rs, Encoding.UTF8))
                        txt = "HTTP " + (int)r.StatusCode + " " + r.StatusDescription + " · "
                              + sr.ReadToEnd().Substring(0, 300);
                }
                catch { }
            }
            LastError = txt;
            return null;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            return null;
        }
    }

    public static string Post(string url, string body, string basicUser, string basicPass,
                              string bearer, string contentType)
    {
        LastError = null;
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        try
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.Timeout = 90000;
            req.ReadWriteTimeout = 90000;
            req.UserAgent = "ArcaneAplValidator/1.0";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.ContentType = contentType;
            if (!string.IsNullOrEmpty(basicUser))
            {
                string token = Convert.ToBase64String(Encoding.UTF8.GetBytes(basicUser + ":" + basicPass));
                req.Headers["Authorization"] = "Basic " + token;
            }
            else if (!string.IsNullOrEmpty(bearer))
            {
                req.Headers["Authorization"] = "Bearer " + bearer;
            }
            byte[] data = Encoding.UTF8.GetBytes(body);
            req.ContentLength = data.Length;
            using (var s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var rs = resp.GetResponseStream())
            using (var sr = new StreamReader(rs, Encoding.UTF8))
                return sr.ReadToEnd();
        }
        catch (WebException we)
        {
            var r = we.Response as HttpWebResponse;
            string txt = we.Message;
            if (r != null)
            {
                try
                {
                    using (var rs = r.GetResponseStream())
                    using (var sr = new StreamReader(rs, Encoding.UTF8))
                        txt = "HTTP " + (int)r.StatusCode + " " + r.StatusDescription + " · " + sr.ReadToEnd();
                }
                catch { }
            }
            LastError = txt;
            return null;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            return null;
        }
    }
}

static class Wcl
{
    public const string TokenUrl = "https://www.warcraftlogs.com/oauth/token";
    public const string GqlUrl = "https://www.warcraftlogs.com/api/v2/client";

    public static string Token(string id, string secret)
    {
        string body = Http.Post(TokenUrl, "grant_type=client_credentials", id, secret, null,
                                "application/x-www-form-urlencoded");
        if (body == null) return null;
        object o = Json.Parse(body);
        return Json.S(o, "access_token");
    }

    // 返回 data 节点；失败返回 null，LastErr 里放错误文本
    public static string LastErr;

    public static object Gql(string token, string query, string varsJson)
    {
        LastErr = null;
        string vars = string.IsNullOrEmpty(varsJson) ? "{}" : varsJson;
        string body = "{\"query\":" + JsonEscape(query) + ",\"variables\":" + vars + "}";
        string resp = Http.Post(GqlUrl, body, null, null, token, "application/json");
        if (resp == null) { LastErr = Http.LastError; return null; }
        object o = Json.Parse(resp);
        object errs = Json.Get(o, "errors");
        if (errs != null)
        {
            var l = errs as List<object>;
            if (l != null && l.Count > 0)
                LastErr = Json.S(l[0], "message");
            return null;
        }
        object d = Json.Get(o, "data");
        if (d == null) { LastErr = "返回里没有 data 节点"; return null; }
        return d;
    }

    public static string JsonEscape(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            if (c == '"') sb.Append("\\\"");
            else if (c == '\\') sb.Append("\\\\");
            else if (c == '\n') sb.Append("\\n");
            else if (c == '\r') sb.Append("\\r");
            else if (c == '\t') sb.Append("\\t");
            else sb.Append(c);
        }
        sb.Append('"');
        return sb.ToString();
    }
}

// 老 v1 API（api_key 鉴权）；官方标注 deprecated，但仍在服务
static class WclV1
{
    public const string Base = "https://www.warcraftlogs.com/v1";
    public static string LastErr;
    public static string LastRaw;      // 上一次的原始响应，便于排查

    static object Call(string path, string key)
    {
        LastErr = null;
        string url = Base + path + (path.IndexOf('?') >= 0 ? "&" : "?") + "api_key=" + Uri.EscapeDataString(key);
        string raw = Http.Get(url);
        LastRaw = raw;
        if (raw == null) { LastErr = Http.LastError; return null; }
        try { return Json.Parse(raw); }
        catch (Exception ex) { LastErr = "JSON 解析失败: " + ex.Message; return null; }
    }

    public static object Fights(string code, string key)
    {
        return Call("/report/fights/" + Uri.EscapeDataString(code), key);
    }

    // view: casts / buffs / debuffs / damage-done / damage-taken / healing ...
    public static object Events(string view, string code, string key, double start, double end, int actor)
    {
        var sb = new StringBuilder();
        sb.Append("/report/events/").Append(view).Append('/').Append(Uri.EscapeDataString(code));
        sb.Append("?start=").Append(((long)start)).Append("&end=").Append(((long)end));
        if (actor > 0) sb.Append("&actorid=").Append(actor);
        return Call(sb.ToString(), key);
    }
}

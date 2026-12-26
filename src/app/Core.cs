// 日省 · 数据模型与本地存储（纯原生实现，不依赖浏览器 / 网页服务）
// 数据文件：%LOCALAPPDATA%\Rixing\data.json、config.json、bg.jpg
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

/// <summary>极薄的 JSON 门面：序列化 / 反序列化 + 安全取值。</summary>
static class Json
{
    static readonly JavaScriptSerializer Ser = Create();
    static JavaScriptSerializer Create()
    {
        JavaScriptSerializer s = new JavaScriptSerializer();
        s.MaxJsonLength = int.MaxValue;
        s.RecursionLimit = 100;
        return s;
    }
    public static string Stringify(object o) { return Ser.Serialize(o); }
    public static object Parse(string s) { return Ser.DeserializeObject(s); }
    public static Dictionary<string, object> Obj(object o) { return o as Dictionary<string, object>; }
    public static IList List(object o) { return o as IList; }
    public static string Str(object o)
    {
        if (o == null) return null;
        string s = o as string;
        if (s != null) return s;
        return Convert.ToString(o, CultureInfo.InvariantCulture);
    }
    public static long Long(object o, long d)
    {
        if (o == null) return d;
        try
        {
            if (o is int) return (int)o;
            if (o is long) return (long)o;
            if (o is decimal) return (long)(decimal)o;
            if (o is double) return (long)(double)o;
            if (o is bool) return ((bool)o) ? 1 : 0;
            long r;
            if (long.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out r)) return r;
        }
        catch { }
        return d;
    }
    public static int Int(object o, int d) { return (int)Long(o, d); }
    public static double Dbl(object o, double d)
    {
        if (o == null) return d;
        try
        {
            if (o is double) return (double)o;
            if (o is decimal) return (double)(decimal)o;
            if (o is int) return (int)o;
            if (o is long) return (long)o;
            double r;
            if (double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out r)) return r;
        }
        catch { }
        return d;
    }
    public static bool Bool(object o, bool d)
    {
        if (o == null) return d;
        if (o is bool) return (bool)o;
        if (o is int) return (int)o != 0;
        if (o is long) return (long)o != 0;
        string s = o as string;
        if (s != null) return s == "true" || s == "1";
        return d;
    }
    public static object Get(Dictionary<string, object> o, string key)
    {
        if (o == null) return null;
        object v;
        return o.TryGetValue(key, out v) ? v : null;
    }
}

class PlanItem
{
    public string id = "";
    public string text = "";
    public string status = "open";
    public string doneDate;
    public long createdAt;
}

class EntryItem
{
    public string date = "";
    public string done = "";
    public string problem = "";
    public string planText = "";
    public List<PlanItem> plans = new List<PlanItem>();
    public bool ai;
    public bool backfill;
    public long updatedAt;
}

class CountdownItem
{
    public string id = "";
    public string name = "";
    public string date = "";
    public bool pin = true;
    public long createdAt;
    public long updatedAt;
}

class TodoItem
{
    public string id = "";
    public string text = "";
    public string status = "open";
    public string doneDate;
    public long createdAt;
}

class SummaryItem
{
    public string kind = "";
    public string rangeStart = "";
    public string rangeEnd = "";
    public string text = "";
    public long createdAt;
}

class AiConfig
{
    public string baseUrl = "https://api.deepseek.com/v1";
    public string apiKey = "";
    public string model = "deepseek-chat";
    public bool on = true;
}

class RemindConfig
{
    public bool on;
    public string at = "21:30";
}

class AppConfig
{
    public string bgFile;
    public double dim = 0.30;
    public int blur = 0;
    public string font = "sans";
    public string viewMode = "list";
    public string fortuneSeed = "";
    public AiConfig ai = new AiConfig();
    public RemindConfig remind = new RemindConfig();
}

class AppData
{
    public Dictionary<string, EntryItem> entries = new Dictionary<string, EntryItem>();
    public Dictionary<string, SummaryItem> summaries = new Dictionary<string, SummaryItem>();
    public List<CountdownItem> countdowns = new List<CountdownItem>();
    public List<TodoItem> todos = new List<TodoItem>();
}

/// <summary>本地文件存储。所有记录只保存在这台电脑上。</summary>
static class Store
{
    public static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rixing");
    public static string DataFile { get { return Path.Combine(DataDir, "data.json"); } }
    public static string CfgFile { get { return Path.Combine(DataDir, "config.json"); } }

    static void EnsureDir()
    {
        try { if (!Directory.Exists(DataDir)) Directory.CreateDirectory(DataDir); } catch { }
    }

    static void WriteAtomic(string path, string text)
    {
        EnsureDir();
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        if (File.Exists(path))
        {
            try { File.Replace(tmp, path, null); return; } catch { }
            try { File.Delete(path); } catch { }
        }
        File.Move(tmp, path);
    }

    // ---------- data.json ----------
    public static AppData LoadData()
    {
        AppData d = new AppData();
        try
        {
            if (!File.Exists(DataFile)) return d;
            Dictionary<string, object> root = Json.Obj(Json.Parse(File.ReadAllText(DataFile, Encoding.UTF8)));
            if (root == null) return d;

            Dictionary<string, object> em = Json.Obj(Json.Get(root, "entries"));
            if (em != null)
            {
                foreach (KeyValuePair<string, object> kv in em)
                {
                    EntryItem e = EntryFromJson(kv.Key, Json.Obj(kv.Value));
                    if (e != null) d.entries[kv.Key] = e;
                }
            }
            Dictionary<string, object> sm = Json.Obj(Json.Get(root, "summaries"));
            if (sm != null)
            {
                foreach (KeyValuePair<string, object> kv in sm)
                {
                    Dictionary<string, object> o = Json.Obj(kv.Value);
                    if (o == null) continue;
                    SummaryItem s = new SummaryItem();
                    s.kind = Json.Str(Json.Get(o, "kind")) ?? "";
                    s.text = Json.Str(Json.Get(o, "text")) ?? "";
                    s.createdAt = Json.Long(Json.Get(o, "createdAt"), 0);
                    Dictionary<string, object> rg = Json.Obj(Json.Get(o, "range"));
                    if (rg != null)
                    {
                        s.rangeStart = Json.Str(Json.Get(rg, "start")) ?? "";
                        s.rangeEnd = Json.Str(Json.Get(rg, "end")) ?? "";
                    }
                    else
                    {
                        s.rangeStart = Json.Str(Json.Get(o, "rangeStart")) ?? "";
                        s.rangeEnd = Json.Str(Json.Get(o, "rangeEnd")) ?? "";
                    }
                    d.summaries[kv.Key] = s;
                }
            }
            IList cds = Json.List(Json.Get(root, "countdowns"));
            if (cds != null)
            {
                foreach (object it in cds)
                {
                    Dictionary<string, object> o = Json.Obj(it);
                    if (o == null) continue;
                    string id = Json.Str(Json.Get(o, "id"));
                    string date = Json.Str(Json.Get(o, "date"));
                    if (string.IsNullOrEmpty(id)) continue;
                    if (!App.IsDateKey(date)) continue;
                    CountdownItem c = new CountdownItem();
                    c.id = id;
                    c.name = Json.Str(Json.Get(o, "name")) ?? "未命名";
                    if (c.name.Length == 0) c.name = "未命名";
                    c.date = date;
                    c.pin = Json.Bool(Json.Get(o, "pin"), false);
                    c.createdAt = Json.Long(Json.Get(o, "createdAt"), 0);
                    if (c.createdAt == 0) c.createdAt = App.NowMs();
                    c.updatedAt = Json.Long(Json.Get(o, "updatedAt"), 0);
                    d.countdowns.Add(c);
                }
            }
            IList tds = Json.List(Json.Get(root, "todos"));
            if (tds != null)
            {
                foreach (object it in tds)
                {
                    Dictionary<string, object> o = Json.Obj(it);
                    if (o == null) continue;
                    string id = Json.Str(Json.Get(o, "id"));
                    string text = (Json.Str(Json.Get(o, "text")) ?? "").Trim();
                    if (string.IsNullOrEmpty(id) || text.Length == 0) continue;
                    TodoItem t = new TodoItem();
                    t.id = id;
                    t.text = App.Slice(text, 60);
                    t.status = Json.Str(Json.Get(o, "status")) == "done" ? "done" : "open";
                    t.doneDate = Json.Str(Json.Get(o, "doneDate"));
                    if (string.IsNullOrEmpty(t.doneDate)) t.doneDate = null;
                    t.createdAt = Json.Long(Json.Get(o, "createdAt"), 0);
                    if (t.createdAt == 0) t.createdAt = App.NowMs();
                    d.todos.Add(t);
                }
            }
        }
        catch { }
        return d;
    }

    public static EntryItem EntryFromJson(string key, Dictionary<string, object> o)
    {
        if (o == null) return null;
        EntryItem e = new EntryItem();
        e.date = Json.Str(Json.Get(o, "date"));
        if (!App.IsDateKey(e.date)) e.date = key;
        if (!App.IsDateKey(e.date)) return null;
        e.done = Json.Str(Json.Get(o, "done")) ?? "";
        e.problem = Json.Str(Json.Get(o, "problem")) ?? "";
        e.planText = Json.Str(Json.Get(o, "planText")) ?? "";
        e.ai = Json.Bool(Json.Get(o, "ai"), false);
        e.backfill = Json.Bool(Json.Get(o, "backfill"), false);
        e.updatedAt = Json.Long(Json.Get(o, "updatedAt"), 0);
        IList ps = Json.List(Json.Get(o, "plans"));
        if (ps != null)
        {
            foreach (object it in ps)
            {
                Dictionary<string, object> p = Json.Obj(it);
                if (p == null) continue;
                string id = Json.Str(Json.Get(p, "id"));
                string text = Json.Str(Json.Get(p, "text"));
                if (string.IsNullOrEmpty(id) || text == null) continue;
                PlanItem pi = new PlanItem();
                pi.id = id;
                pi.text = text;
                pi.status = Json.Str(Json.Get(p, "status")) == "done" ? "done" : "open";
                pi.doneDate = Json.Str(Json.Get(p, "doneDate"));
                if (string.IsNullOrEmpty(pi.doneDate)) pi.doneDate = null;
                pi.createdAt = Json.Long(Json.Get(p, "createdAt"), 0);
                e.plans.Add(pi);
            }
        }
        return e;
    }

    public static Dictionary<string, object> DataToObject(AppData d)
    {
        Dictionary<string, object> root = new Dictionary<string, object>();
        root["version"] = 1;
        Dictionary<string, object> em = new Dictionary<string, object>();
        foreach (KeyValuePair<string, EntryItem> kv in d.entries)
        {
            EntryItem e = kv.Value;
            Dictionary<string, object> eo = new Dictionary<string, object>();
            eo["date"] = e.date;
            eo["done"] = e.done ?? "";
            eo["problem"] = e.problem ?? "";
            eo["planText"] = e.planText ?? "";
            List<object> ps = new List<object>();
            foreach (PlanItem p in e.plans)
            {
                Dictionary<string, object> po = new Dictionary<string, object>();
                po["id"] = p.id;
                po["text"] = p.text;
                po["status"] = p.status;
                po["doneDate"] = p.doneDate;
                po["createdAt"] = p.createdAt;
                ps.Add(po);
            }
            eo["plans"] = ps;
            eo["ai"] = e.ai;
            eo["backfill"] = e.backfill;
            eo["updatedAt"] = e.updatedAt;
            em[kv.Key] = eo;
        }
        root["entries"] = em;
        Dictionary<string, object> sm = new Dictionary<string, object>();
        foreach (KeyValuePair<string, SummaryItem> kv in d.summaries)
        {
            SummaryItem s = kv.Value;
            Dictionary<string, object> so = new Dictionary<string, object>();
            so["kind"] = s.kind;
            Dictionary<string, object> rg = new Dictionary<string, object>();
            rg["start"] = s.rangeStart;
            rg["end"] = s.rangeEnd;
            so["range"] = rg;
            so["text"] = s.text;
            so["createdAt"] = s.createdAt;
            sm[kv.Key] = so;
        }
        root["summaries"] = sm;
        List<object> cds = new List<object>();
        foreach (CountdownItem c in d.countdowns)
        {
            Dictionary<string, object> co = new Dictionary<string, object>();
            co["id"] = c.id;
            co["name"] = c.name;
            co["date"] = c.date;
            co["pin"] = c.pin;
            co["createdAt"] = c.createdAt;
            cds.Add(co);
        }
        root["countdowns"] = cds;
        List<object> tds = new List<object>();
        foreach (TodoItem t in d.todos)
        {
            Dictionary<string, object> to = new Dictionary<string, object>();
            to["id"] = t.id;
            to["text"] = t.text;
            to["status"] = t.status;
            to["doneDate"] = t.doneDate;
            to["createdAt"] = t.createdAt;
            tds.Add(to);
        }
        root["todos"] = tds;
        return root;
    }

    public static void SaveData(AppData d)
    {
        try { WriteAtomic(DataFile, Json.Stringify(DataToObject(d))); }
        catch { }
    }

    // ---------- config.json ----------
    public static AppConfig LoadConfig()
    {
        AppConfig c = new AppConfig();
        try
        {
            if (File.Exists(CfgFile))
            {
                Dictionary<string, object> o = Json.Obj(Json.Parse(File.ReadAllText(CfgFile, Encoding.UTF8)));
                if (o != null)
                {
                    string bgf = Json.Str(Json.Get(o, "bgFile"));
                    if (!string.IsNullOrEmpty(bgf) && File.Exists(Path.Combine(DataDir, bgf))) c.bgFile = bgf;
                    c.dim = Json.Dbl(Json.Get(o, "dim"), 0.30);
                    c.blur = Json.Int(Json.Get(o, "blur"), 0);
                    c.font = Json.Str(Json.Get(o, "font")) == "serif" ? "serif" : "sans";
                    c.viewMode = Json.Str(Json.Get(o, "viewMode")) == "day" ? "day" : "list";
                    c.fortuneSeed = Json.Str(Json.Get(o, "fortuneSeed")) ?? "";
                    Dictionary<string, object> ai = Json.Obj(Json.Get(o, "ai"));
                    if (ai != null)
                    {
                        c.ai.baseUrl = Json.Str(Json.Get(ai, "baseUrl")) ?? c.ai.baseUrl;
                        c.ai.apiKey = Json.Str(Json.Get(ai, "apiKey")) ?? "";
                        c.ai.model = Json.Str(Json.Get(ai, "model")) ?? c.ai.model;
                        if (string.IsNullOrEmpty(c.ai.model)) c.ai.model = "deepseek-chat";
                        c.ai.on = Json.Bool(Json.Get(ai, "on"), true);
                    }
                    Dictionary<string, object> rm = Json.Obj(Json.Get(o, "remind"));
                    if (rm != null)
                    {
                        c.remind.on = Json.Bool(Json.Get(rm, "on"), false);
                        string at = Json.Str(Json.Get(rm, "at"));
                        if (!string.IsNullOrEmpty(at)) c.remind.at = at;
                    }
                }
            }
        }
        catch { }
        if (c.dim < 0) c.dim = 0;
        if (c.dim > 0.8) c.dim = 0.8;
        if (c.blur < 0) c.blur = 0;
        if (c.blur > 20) c.blur = 20;
        return c;
    }

    public static void SaveConfig(AppConfig c)
    {
        try
        {
            Dictionary<string, object> o = new Dictionary<string, object>();
            o["bgFile"] = c.bgFile;
            o["dim"] = c.dim;
            o["blur"] = c.blur;
            o["font"] = c.font;
            o["viewMode"] = c.viewMode;
            o["fortuneSeed"] = c.fortuneSeed;
            Dictionary<string, object> ai = new Dictionary<string, object>();
            ai["baseUrl"] = c.ai.baseUrl;
            ai["apiKey"] = c.ai.apiKey;
            ai["model"] = c.ai.model;
            ai["on"] = c.ai.on;
            o["ai"] = ai;
            Dictionary<string, object> rm = new Dictionary<string, object>();
            rm["on"] = c.remind.on;
            rm["at"] = c.remind.at;
            o["remind"] = rm;
            WriteAtomic(CfgFile, Json.Stringify(o));
        }
        catch { }
    }
}

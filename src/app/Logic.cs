// 日省 · 业务逻辑（由原网页版 app.js 的数据逻辑逐条移植，行为保持一致）
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>一条待办 / 遗留计划（展示用）。</summary>
class OpenItem
{
    public string kind;      // "todo" | "plan"
    public string id;
    public string text;
    public string from;      // 计划的来源日期；手动待办为空
    public int warnDays;
    public string doneDate;
    public long createdAt;
}

class FortuneResult
{
    public string levelName, seal, tone, line, good, bad, colorName, colorHex;
    public int number;
}

class AiResult
{
    public List<string> tips = new List<string>();
    public List<string> questions = new List<string>();
    public string rewrite = "";
    public string from = "local";
    public string error = "";
}

class RangeInfo
{
    public string start, end, label;
}

class CarryFact { public string text; public string from; public int days; }
class RepeatFact { public string sample; public int count; }
class UpcomingFact { public string name; public int days; }

class Facts
{
    public int span, days, words, done, prob, plans, rate, prevDays, prevDone, prevProb, streak;
    public List<CarryFact> carried = new List<CarryFact>();
    public List<RepeatFact> repeats = new List<RepeatFact>();
    public List<UpcomingFact> upcoming = new List<UpcomingFact>();
}

static class App
{
    public const string Version = "v2.0.0";
    public const string AppTitle = "日省";

    public static AppData Data;
    public static AppConfig Config;

    static readonly string[] WEEK = { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };
    public static readonly string[] FieldKeys = { "done", "problem", "planText" };
    public static readonly string[] FieldIcons = { "done", "problem", "plan" };
    public static readonly string[] FieldTitles = { "今日完成", "遇到的问题", "明天计划" };
    public static readonly string[] FieldPlaceholders = {
        "具体做了什么？建议写清「对象 + 结果」，例如：写完方案第 3 章，交给王工评审",
        "卡在哪里？是资源、信息还是能力问题？",
        "一行一件事，明天会自动出现在你的待办里"
    };

    static readonly Random Rnd = new Random();
    static readonly object RndLock = new object();

    // ---------- 初始化 ----------
    public static void Init()
    {
        Data = Store.LoadData();
        Config = Store.LoadConfig();
        if (string.IsNullOrEmpty(Config.fortuneSeed))
        {
            Config.fortuneSeed = GenSeed();
            Store.SaveConfig(Config);
        }
    }

    public static void Save() { Store.SaveData(Data); }
    public static void SaveConfig() { Store.SaveConfig(Config); }

    // ---------- 基础工具 ----------
    public static long NowMs()
    {
        return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
    }

    public static string DateKey(DateTime d)
    {
        return d.Year.ToString("0000", CultureInfo.InvariantCulture) + "-" +
               d.Month.ToString("00", CultureInfo.InvariantCulture) + "-" +
               d.Day.ToString("00", CultureInfo.InvariantCulture);
    }

    public static string TodayKey() { return DateKey(DateTime.Now); }

    public static DateTime ParseKey(string k)
    {
        DateTime d;
        if (!string.IsNullOrEmpty(k) && k.Length == 10 &&
            DateTime.TryParseExact(k, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
            return d;
        return DateTime.Today;
    }

    public static string ShiftKey(string k, int delta) { return DateKey(ParseKey(k).AddDays(delta)); }

    public static bool IsDateKey(string k)
    {
        if (string.IsNullOrEmpty(k)) return false;
        if (!Regex.IsMatch(k, "^\\d{4}-\\d{2}-\\d{2}$")) return false;
        DateTime d;
        if (!DateTime.TryParseExact(k, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return false;
        return DateKey(d) == k;
    }

    public static string CnDate(DateTime d)
    {
        return d.Year + "年" + (d.Month) + "月" + d.Day + "日";
    }

    public static string ShortDate(string k)
    {
        DateTime d = ParseKey(k);
        return (d.Month) + "月" + d.Day + "日";
    }

    public static string Weekday(string k) { return WEEK[(int)ParseKey(k).DayOfWeek]; }

    public static int DaysBetween(string a, string b)
    {
        return (int)Math.Round((ParseKey(b) - ParseKey(a)).TotalDays);
    }

    public static string Esc(string s)
    {
        if (s == null) return "";
        return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
    }

    /// <summary>字数：去掉所有空白后的字符数（和原版一致）。</summary>
    public static int Words(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int n = 0;
        for (int i = 0; i < s.Length; i++) if (!char.IsWhiteSpace(s[i])) n++;
        return n;
    }

    public static string Slice(string s, int n)
    {
        if (s == null) return "";
        if (s.Length <= n) return s;
        if (n > 0 && char.IsHighSurrogate(s[n - 1])) return s.Substring(0, n - 1);
        return s.Substring(0, n);
    }

    static string Base36(long v)
    {
        if (v == 0) return "0";
        const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
        StringBuilder sb = new StringBuilder();
        ulong u = v < 0 ? (ulong)(-v) : (ulong)v;
        while (u > 0) { sb.Insert(0, digits[(int)(u % 36)]); u /= 36; }
        return sb.ToString();
    }

    static string RandBase36(int len)
    {
        const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
        StringBuilder sb = new StringBuilder();
        lock (RndLock) { for (int i = 0; i < len; i++) sb.Append(digits[Rnd.Next(36)]); }
        return sb.ToString();
    }

    public static string Uid()
    {
        string ts = Base36(NowMs());
        return "p" + ts + RandBase36(5);
    }

    public static string GenSeed()
    {
        string ts = Base36(NowMs());
        if (ts.Length > 4) ts = ts.Substring(ts.Length - 4);
        return "u" + RandBase36(8) + ts;
    }

    static readonly char[] BulletChars = { '•', '·', '-', '*', '—', '✓', '☐', '[', ']', 'x' };

    public static string StripBullet(string s)
    {
        if (s == null) return "";
        int i = 0;
        while (i < s.Length)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            bool hit = false;
            for (int k = 0; k < BulletChars.Length; k++) if (BulletChars[k] == c) { hit = true; break; }
            if (!hit) break;
            i++;
        }
        return s.Substring(i).Trim();
    }

    public static List<string> Lines(string s)
    {
        List<string> r = new List<string>();
        if (string.IsNullOrEmpty(s)) return r;
        string[] parts = s.Split('\n');
        for (int i = 0; i < parts.Length; i++)
        {
            string l = parts[i].Trim();
            if (l.Length > 0) r.Add(l);
        }
        return r;
    }

    public static List<string> SplitItems(string t)
    {
        List<string> r = new List<string>();
        if (string.IsNullOrEmpty(t)) return r;
        string[] parts = Regex.Split(t, "[\\n；;。]");
        for (int i = 0; i < parts.Length; i++)
        {
            string s = StripBullet(parts[i]);
            if (s.Length > 1) r.Add(s);
        }
        return r;
    }

    // ---------- 条目 ----------
    public static EntryItem NewEntry(string date)
    {
        EntryItem e = new EntryItem();
        e.date = date;
        e.done = "";
        e.problem = "";
        e.planText = "";
        e.ai = false;
        e.backfill = false;
        e.updatedAt = NowMs();
        return e;
    }

    public static EntryItem GetEntry(string date)
    {
        EntryItem e;
        return Data.entries.TryGetValue(date, out e) ? e : null;
    }

    public static EntryItem EnsureEntry(string date)
    {
        EntryItem e = GetEntry(date);
        if (e == null) { e = NewEntry(date); Data.entries[date] = e; }
        return e;
    }

    public static string GetField(EntryItem e, string field)
    {
        if (e == null) return "";
        if (field == "done") return e.done ?? "";
        if (field == "problem") return e.problem ?? "";
        if (field == "planText") return e.planText ?? "";
        return "";
    }

    public static void SetField(EntryItem e, string field, string val)
    {
        if (field == "done") e.done = val ?? "";
        else if (field == "problem") e.problem = val ?? "";
        else if (field == "planText") e.planText = val ?? "";
    }

    public static bool IsEmpty(EntryItem e)
    {
        if (e == null) return true;
        for (int i = 0; i < FieldKeys.Length; i++)
            if ((GetField(e, FieldKeys[i])).Trim().Length > 0) return false;
        return e.plans == null || e.plans.Count == 0;
    }

    public static void SyncPlans(EntryItem entry)
    {
        List<PlanItem> old = entry.plans ?? new List<PlanItem>();
        HashSet<string> used = new HashSet<string>();
        List<PlanItem> next = new List<PlanItem>();
        foreach (string text in Lines(entry.planText))
        {
            string clean = StripBullet(text);
            PlanItem hit = null;
            foreach (PlanItem p in old)
                if (!used.Contains(p.id) && p.text == clean) { hit = p; break; }
            if (hit == null)
                foreach (PlanItem p in old)
                    if (!used.Contains(p.id) && StripBullet(p.text) == clean) { hit = p; break; }
            if (hit != null)
            {
                used.Add(hit.id);
                hit.text = clean;
                next.Add(hit);
            }
            else
            {
                PlanItem np = new PlanItem();
                np.id = Uid();
                np.text = clean;
                np.status = "open";
                np.doneDate = null;
                np.createdAt = NowMs();
                next.Add(np);
            }
        }
        entry.plans = next;
    }

    /// <summary>所有历史遗留、尚未完成的计划（按写入日期升序）。</summary>
    public static List<OpenItem> OpenPlans(string beforeKey)
    {
        string today = string.IsNullOrEmpty(beforeKey) ? TodayKey() : beforeKey;
        List<OpenItem> outList = new List<OpenItem>();
        foreach (KeyValuePair<string, EntryItem> kv in Data.entries)
        {
            EntryItem e = kv.Value;
            if (string.CompareOrdinal(e.date, today) >= 0) continue;
            if (e.plans == null) continue;
            foreach (PlanItem p in e.plans)
            {
                if (p.status != "open") continue;
                OpenItem oi = new OpenItem();
                oi.kind = "plan";
                oi.id = p.id;
                oi.text = p.text;
                oi.from = e.date;
                oi.createdAt = p.createdAt;
                outList.Add(oi);
            }
        }
        outList.Sort(delegate(OpenItem a, OpenItem b) { return string.CompareOrdinal(a.from, b.from); });
        return outList;
    }

    public static List<OpenItem> DonePlansToday()
    {
        string today = TodayKey();
        List<OpenItem> outList = new List<OpenItem>();
        foreach (KeyValuePair<string, EntryItem> kv in Data.entries)
        {
            EntryItem e = kv.Value;
            if (e.plans == null) continue;
            foreach (PlanItem p in e.plans)
            {
                if (p.status != "done" || p.doneDate != today) continue;
                OpenItem oi = new OpenItem();
                oi.kind = "plan";
                oi.id = p.id;
                oi.text = p.text;
                oi.from = e.date;
                oi.createdAt = p.createdAt;
                outList.Add(oi);
            }
        }
        return outList;
    }

    static void AppendDoneLine(EntryItem t, string text)
    {
        foreach (string l in Lines(t.done))
            if (StripBullet(l) == text) { t.updatedAt = NowMs(); return; }
        string cur = (t.done ?? "");
        string trimmedEnd = cur.TrimEnd();
        t.done = (trimmedEnd.Length > 0 ? trimmedEnd + "\n" : "") + "• " + text;
    }

    static void RemoveDoneLine(EntryItem t, string text)
    {
        List<string> keep = new List<string>();
        foreach (string l in Lines(t.done))
            if (StripBullet(l) != text) keep.Add(l);
        t.done = string.Join("\n", keep.ToArray());
    }

    public static void CheckPlan(string id, string from, bool on)
    {
        EntryItem src = GetEntry(from);
        if (src == null) return;
        PlanItem p = null;
        if (src.plans != null) foreach (PlanItem x in src.plans) if (x.id == id) { p = x; break; }
        if (p == null) return;
        string today = TodayKey();
        EntryItem t = EnsureEntry(today);
        if (on)
        {
            p.status = "done";
            p.doneDate = today;
            AppendDoneLine(t, p.text);
        }
        else
        {
            p.status = "open";
            p.doneDate = null;
            RemoveDoneLine(t, p.text);
        }
        t.updatedAt = NowMs();
        if (IsEmpty(t)) Data.entries.Remove(today);
        Save();
    }

    public static bool DeletePlan(string id, string from)
    {
        EntryItem src = GetEntry(from);
        if (src == null || src.plans == null) return false;
        PlanItem p = null;
        foreach (PlanItem x in src.plans) if (x.id == id) { p = x; break; }
        if (p == null) return false;
        src.plans.Remove(p);
        List<string> keep = new List<string>();
        foreach (string l in Lines(src.planText))
            if (StripBullet(l) != p.text) keep.Add(l);
        src.planText = string.Join("\n", keep.ToArray());
        src.updatedAt = NowMs();
        if (IsEmpty(src)) Data.entries.Remove(from);
        Save();
        return true;
    }

    public static int CalcStreak()
    {
        int n = 0;
        DateTime cur = DateTime.Today;
        if (GetEntry(DateKey(cur)) == null) cur = cur.AddDays(-1);
        while (GetEntry(DateKey(cur)) != null) { n++; cur = cur.AddDays(-1); }
        return n;
    }

    public static List<EntryItem> AllEntriesDesc()
    {
        List<EntryItem> list = new List<EntryItem>();
        foreach (KeyValuePair<string, EntryItem> kv in Data.entries)
            if (!IsEmpty(kv.Value)) list.Add(kv.Value);
        list.Sort(delegate(EntryItem a, EntryItem b) { return string.CompareOrdinal(b.date, a.date); });
        return list;
    }

    public static int CountEntries()
    {
        int n = 0;
        foreach (KeyValuePair<string, EntryItem> kv in Data.entries) if (!IsEmpty(kv.Value)) n++;
        return n;
    }

    // ---------- 倒计时 ----------
    public static int CdDays(string dateKey, string baseKey = null)
    {
        return DaysBetween(string.IsNullOrEmpty(baseKey) ? TodayKey() : baseKey, dateKey);
    }

    public static List<CountdownItem> CdList()
    {
        List<CountdownItem> list = new List<CountdownItem>(Data.countdowns);
        string t = TodayKey();
        list.Sort(delegate(CountdownItem a, CountdownItem b)
        {
            int da = CdDays(a.date, t), db = CdDays(b.date, t);
            bool pa = da < 0, pb = db < 0;
            if (pa != pb) return pa ? 1 : -1;
            if (pa) return db - da;
            if (da != db) return da - db;
            return a.createdAt.CompareTo(b.createdAt);
        });
        return list;
    }

    public static CountdownItem CdGet(string id)
    {
        foreach (CountdownItem c in Data.countdowns) if (c.id == id) return c;
        return null;
    }

    public static CountdownItem CdAdd(string name, string date, bool pin)
    {
        CountdownItem e = new CountdownItem();
        e.id = Uid();
        e.name = (name ?? "").Trim();
        e.date = date;
        e.pin = pin;
        e.createdAt = NowMs();
        Data.countdowns.Add(e);
        return e;
    }

    public static CountdownItem CdUpdate(string id, string name, string date, bool pin)
    {
        CountdownItem e = CdGet(id);
        if (e == null) return null;
        e.name = name;
        e.date = date;
        e.pin = pin;
        e.updatedAt = NowMs();
        return e;
    }

    public static bool CdDelete(string id)
    {
        for (int i = 0; i < Data.countdowns.Count; i++)
            if (Data.countdowns[i].id == id) { Data.countdowns.RemoveAt(i); return true; }
        return false;
    }

    public static CountdownItem CdTogglePin(string id)
    {
        CountdownItem e = CdGet(id);
        if (e == null) return null;
        e.pin = !e.pin;
        return e;
    }

    public static string CdTone(int days)
    {
        if (days < 0) return "#88909C";
        if (days == 0) return "#B7392D";
        if (days <= 7) return "#C0573F";
        if (days <= 30) return "#B88334";
        return "#5F8298";
    }

    public static string CdHeadline(int days)
    {
        if (days > 0) return "还有 " + days + " 天";
        if (days == 0) return "就是今天";
        return "已过 " + (-days) + " 天";
    }

    // ---------- 手动待办 ----------
    public static List<OpenItem> OpenTodos()
    {
        List<OpenItem> list = new List<OpenItem>();
        foreach (TodoItem t in Data.todos)
        {
            if (t.status != "open") continue;
            OpenItem oi = new OpenItem();
            oi.kind = "todo";
            oi.id = t.id;
            oi.text = t.text;
            oi.from = "";
            oi.createdAt = t.createdAt;
            list.Add(oi);
        }
        list.Sort(delegate(OpenItem a, OpenItem b) { return a.createdAt.CompareTo(b.createdAt); });
        return list;
    }

    public static List<OpenItem> DoneTodosToday()
    {
        string tk = TodayKey();
        List<OpenItem> list = new List<OpenItem>();
        foreach (TodoItem t in Data.todos)
        {
            if (t.status != "done" || t.doneDate != tk) continue;
            OpenItem oi = new OpenItem();
            oi.kind = "todo";
            oi.id = t.id;
            oi.text = t.text;
            oi.from = "";
            oi.createdAt = t.createdAt;
            list.Add(oi);
        }
        return list;
    }

    public static TodoItem TodoGet(string id)
    {
        foreach (TodoItem t in Data.todos) if (t.id == id) return t;
        return null;
    }

    public static TodoItem AddTodo(string text)
    {
        string clean = Regex.Replace((text ?? "").Trim(), "\\s+", " ");
        clean = Slice(clean, 60).Trim();
        if (clean.Length == 0) return null;
        TodoItem t = new TodoItem();
        t.id = Uid();
        t.text = clean;
        t.status = "open";
        t.doneDate = null;
        t.createdAt = NowMs();
        Data.todos.Add(t);
        return t;
    }

    public static bool CheckTodo(string id, bool on)
    {
        TodoItem t = TodoGet(id);
        if (t == null) return false;
        string today = TodayKey();
        EntryItem e = EnsureEntry(today);
        if (on)
        {
            t.status = "done";
            t.doneDate = today;
            AppendDoneLine(e, t.text);
        }
        else
        {
            t.status = "open";
            t.doneDate = null;
            RemoveDoneLine(e, t.text);
        }
        e.updatedAt = NowMs();
        if (IsEmpty(e)) Data.entries.Remove(today);
        Save();
        return true;
    }

    public static bool DeleteTodo(string id)
    {
        for (int i = 0; i < Data.todos.Count; i++)
            if (Data.todos[i].id == id) { Data.todos.RemoveAt(i); return true; }
        return false;
    }

    /// <summary>首页 / 单日视图的待办列表：手动待办在前，历史计划在后。</summary>
    public static List<OpenItem> OpenItemsFor(string baseKey)
    {
        List<OpenItem> items = new List<OpenItem>();
        string today = TodayKey();
        foreach (OpenItem t in OpenTodos())
        {
            string createdKey = DateKey(FromUnixMs(t.createdAt));
            t.warnDays = DaysBetween(createdKey, baseKey);
            items.Add(t);
        }
        foreach (OpenItem p in OpenPlans(baseKey))
        {
            p.warnDays = DaysBetween(p.from, baseKey);
            items.Add(p);
        }
        return items;
    }

    public static DateTime FromUnixMs(long ms)
    {
        return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Local).AddMilliseconds(ms);
    }

    // ---------- 每日运势 ----------
    static uint HashStr(string s)
    {
        uint h = 2166136261;
        for (int i = 0; i < s.Length; i++)
        {
            h ^= (uint)s[i];
            h = unchecked(h * 16777619u);
        }
        return h;
    }

    class Rng
    {
        uint a;
        public Rng(uint seed) { a = seed; }
        public double Next()
        {
            unchecked
            {
                a += 0x6D2B79F5u;
                uint t = (a ^ (a >> 15)) * (1u | a);
                t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }

    static readonly string[] FL_NAMES = { "大吉", "中吉", "小吉", "平", "宜静" };
    static readonly string[] FL_SEALS = { "吉", "吉", "吉", "平", "静" };
    static readonly string[] FL_TONES = { "#B7392D", "#C0573F", "#B88334", "#5F8298", "#787F8A" };
    static readonly string[] FORTUNE_LINES = {
        "慢一点，写下来就算数。",
        "今天做成的事，不会因为没人看见而变小。",
        "卡住的时候，先写下你卡在哪。",
        "有些问题不需要今天解决，只需要今天记下。",
        "把明天缩小到一件事，你就赢了一半。",
        "别急着复盘，先允许自己累。",
        "你以为是浪费的时间，常常在替你消化。",
        "话说清楚，事就成了一半。",
        "今天少做一件，明天就少欠一件。",
        "情绪是数据，不是判决。",
        "事情做完了要记，没做完更要记。",
        "真正推着你往前的是小事，不是决心。",
        "允许自己是普通人，记录才有意义。",
        "今天的犹豫，是明天的答案。",
        "写下「我做到了」，比写下「我应该」有用。",
        "慢一天没关系，别停两天。",
        "你不是效率机器，你是要过完这一天的人。",
        "好的计划，都留有余地。",
        "反复出现的问题，值得单独排时间。",
        "一句话也算总结。",
        "今天不想写，就写「今天不想写」。",
        "把难受的那件事拆成两半，先处理小的一半。"
    };
    static readonly string[] FORTUNE_GOOD = { "写总结", "早睡", "复盘", "运动", "联系朋友", "整理桌面", "读十页书", "散步",
        "做减法", "提前完成", "说清一件事", "清理待办", "向人请教", "记下灵感", "认真吃饭", "泡杯茶" };
    static readonly string[] FORTUNE_BAD = { "熬夜", "拖延", "多线程", "空想", "冲动决定", "反复刷手机", "硬撑", "和人比较",
        "过度计划", "憋着不说", "边做边改需求", "空腹喝咖啡", "连轴转", "自我否定" };
    static readonly string[] FC_NAMES = { "墨蓝", "暖赭", "米白", "松绿", "藕粉", "芥黄", "烟灰", "砖红", "靛青", "苔绿" };
    static readonly string[] FC_HEX = { "#2B3A55", "#B4523A", "#EFE6D6", "#4A6B5A", "#D8A0AE", "#D6A62B", "#7A7F8A", "#A63A2E", "#37506E", "#6E7B4B" };

    static readonly Dictionary<string, FortuneResult> fortuneCache = new Dictionary<string, FortuneResult>();

    public static void ResetFortuneCache() { fortuneCache.Clear(); }

    public static FortuneResult GetFortune(string dateKey)
    {
        string k = string.IsNullOrEmpty(dateKey) ? TodayKey() : dateKey;
        string seed = Config.fortuneSeed ?? "";
        string cacheKey = seed + "|" + k;
        FortuneResult cached;
        if (fortuneCache.TryGetValue(cacheKey, out cached)) return cached;

        Rng rnd = new Rng(HashStr("fortune:" + seed + ":" + k));
        double r = rnd.Next();
        int li = r < 0.15 ? 0 : r < 0.40 ? 1 : r < 0.65 ? 2 : r < 0.90 ? 3 : 4;
        FortuneResult f = new FortuneResult();
        f.levelName = FL_NAMES[li];
        f.seal = FL_SEALS[li];
        f.tone = FL_TONES[li];
        f.line = FORTUNE_LINES[(int)Math.Floor(rnd.Next() * FORTUNE_LINES.Length)];
        f.good = FORTUNE_GOOD[(int)Math.Floor(rnd.Next() * FORTUNE_GOOD.Length)];
        f.bad = FORTUNE_BAD[(int)Math.Floor(rnd.Next() * FORTUNE_BAD.Length)];
        int ci = (int)Math.Floor(rnd.Next() * FC_NAMES.Length);
        f.colorName = FC_NAMES[ci];
        f.colorHex = FC_HEX[ci];
        f.number = 1 + (int)Math.Floor(rnd.Next() * 99);
        fortuneCache[cacheKey] = f;
        return f;
    }

    // ---------- 本地规则引擎 ----------
    static readonly Regex VERB = new Regex("^(完成|写|跑|读|整理|修|做|改|开|发|对|讨论|复盘|学|看|测|上线|提交|输出|联系|安排|准备|验证|调研|设计|优化|删|加|练|背|听|推|跟|确认|同步|汇报|拆|列|补|拉|约)");
    static readonly Regex HAS_NUM = new Regex("\\d");
    static readonly Regex PUNCT_CN = new Regex("[，,：:]");
    static readonly Regex RESOLVED = new Regex("(已|解决|确认|问过|搞清|搞定)");
    static readonly Regex ACTION_WORDS = new Regex("(沟通|对齐|确认|讨论|问|找|请教|开会|同步)");
    static readonly Regex PROB_STRIP = new Regex("[，,。.：:、\\s]");
    static readonly Regex RESOLVED2 = new Regex("(已|解决|确认)");

    static string Join(string sep, IEnumerable<string> items)
    {
        return string.Join(sep, new List<string>(items).ToArray());
    }

    public static AiResult LocalAnalyze(EntryItem e)
    {
        AiResult res = new AiResult();
        List<string> tips = res.tips, questions = res.questions;
        List<string> done = SplitItems(e.done), prob = SplitItems(e.problem), plan = SplitItems(e.planText);

        if (done.Count == 0) tips.Add("<b>「今日完成」还是空的。</b>哪怕只写一件事也比留白好——它是你之后回看时唯一能证明「今天存在过」的东西。");
        else if (done.Count == 1) tips.Add("<b>今天只记了 1 件事。</b>试试把「" + Esc(Slice(done[0], 14)) + "…」再拆细，或者补上没写进来的小事（沟通、决策、被打断的活）。");
        else tips.Add("<b>完成项 " + done.Count + " 条，结构完整。</b>建议按「重要性」而不是「时间顺序」排列，回看时更省力。");

        List<string> vague = new List<string>();
        foreach (string s in done) if (!HAS_NUM.IsMatch(s) && !PUNCT_CN.IsMatch(s) && s.Length < 12) vague.Add(s);
        if (vague.Count > 0)
        {
            List<string> shown = new List<string>();
            for (int i = 0; i < vague.Count && i < 3; i++) shown.Add("「" + Esc(vague[i]) + "」");
            tips.Add("<b>这几条偏笼统：</b>" + Join("、", shown) + "。补上<b>对象 + 结果</b>（给谁、交付了什么、什么状态），三个月后的你才看得懂。");
        }

        List<string> noVerb = new List<string>();
        foreach (string s in done) if (!VERB.IsMatch(s)) noVerb.Add(s);
        if (noVerb.Count > 0)
        {
            List<string> shown = new List<string>();
            for (int i = 0; i < noVerb.Count && i < 2; i++) shown.Add("「" + Esc(Slice(noVerb[i], 10)) + "」");
            tips.Add("<b>用动词开头更像「成果」。</b>试试把 " + Join("、", shown) + " 改成「完成了…」「输出了…」「推进了…」。");
        }

        if (prob.Count == 0)
        {
            questions.Add("今天真的没有遇到任何卡点吗？有时候「没遇到问题」本身就是最值得警惕的信号。");
        }
        else
        {
            tips.Add("<b>问题记了 " + prob.Count + " 条，很好。</b>如果再补一句<b>你的判断或下一步</b>（等人、等资源，还是自己没想清），它就从一个抱怨变成了待办。");
            List<string> un = new List<string>();
            foreach (string s in prob) if (!RESOLVED.IsMatch(s)) un.Add(s);
            if (un.Count > 0) questions.Add("「" + Esc(Slice(un[0], 18)) + "」——这件事现在<b>卡在谁身上</b>？明天你能主动做的第一小步是什么？");
        }

        if (plan.Count == 0) tips.Add("<b>「明天计划」空着。</b>至少写 1 条「明天第一件要做的事」，第二天启动成本会低很多。");
        else
        {
            if (plan.Count > 3) tips.Add("<b>明天列了 " + plan.Count + " 件事，偏多。</b>人的有效深度工作通常只够支撑 2–3 件，挑出最重要的三件。");
            if (prob.Count > 0 && !ACTION_WORDS.IsMatch(Join(" ", plan)))
                questions.Add("今天记录的问题，明天计划里<b>没有对应的动作</b>——打算什么时候推它？问题不会自己消失。");
        }

        List<EntryItem> recent = new List<EntryItem>();
        foreach (KeyValuePair<string, EntryItem> kv in Data.entries)
            if (string.CompareOrdinal(kv.Value.date, e.date) < 0) recent.Add(kv.Value);
        recent.Sort(delegate(EntryItem a, EntryItem b) { return string.CompareOrdinal(b.date, a.date); });
        if (recent.Count > 6) recent = recent.GetRange(0, 6);
        foreach (string p in prob)
        {
            string kw = Slice(PROB_STRIP.Replace(p, ""), 5);
            if (kw.Length < 3) continue;
            bool dup = false;
            foreach (EntryItem r in recent)
                if (PROB_STRIP.Replace(r.problem ?? "", "").IndexOf(kw, StringComparison.Ordinal) >= 0) { dup = true; break; }
            if (dup)
            {
                tips.Add("<b>「" + Esc(kw) + "…」不是第一次出现了。</b>重复出现的问题多半不是「问题」，而是需要专门排时间处理的<b>结构性障碍</b>。");
                break;
            }
        }

        int carried = OpenPlans(null).Count + OpenTodos().Count;
        if (carried > 0) tips.Add("<b>有 " + carried + " 条待办还没完成。</b>要么现在就做掉，要么承认它不重要、直接删掉——挂着的待办是最消耗心力的东西。");

        int streak = CalcStreak();
        if (streak >= 3) tips.Add("<b>你已经连续记录 " + streak + " 天。</b>坚持到第 7 天，回看这一周会明显感觉到收益。");

        if (tips.Count > 6) tips = tips.GetRange(0, 6);
        if (questions.Count > 2) questions = questions.GetRange(0, 2);
        res.tips = tips;
        res.questions = questions;
        res.rewrite = BuildRewrite(done, prob, plan);
        res.from = "local";
        return res;
    }

    static string BuildRewrite(List<string> done, List<string> prob, List<string> plan)
    {
        List<string> parts = new List<string>();
        if (done.Count > 0)
        {
            List<string> ls = new List<string>();
            foreach (string s in done) ls.Add("• " + (VERB.IsMatch(s) ? s : "完成 " + s));
            parts.Add("【今日完成】\n" + string.Join("\n", ls.ToArray()));
        }
        if (prob.Count > 0)
        {
            List<string> ls = new List<string>();
            foreach (string s in prob) ls.Add("• " + s + (RESOLVED2.IsMatch(s) ? "" : "（待处理）"));
            parts.Add("【遇到的问题】\n" + string.Join("\n", ls.ToArray()));
        }
        if (plan.Count > 0)
        {
            List<string> ls = new List<string>();
            foreach (string s in plan) ls.Add("☐ " + s);
            parts.Add("【明天计划】\n" + string.Join("\n", ls.ToArray()));
        }
        return string.Join("\n\n", parts.ToArray());
    }

    // ---------- 周 / 月回顾 ----------
    static readonly Regex NORM_STRIP = new Regex("[，,。.：:、；;！!？?（）()【】\\[\\]「」“”\"\\s]");

    public static string NormItem(string s) { return NORM_STRIP.Replace(s ?? "", ""); }

    public static int SharedRun(string a, string b)
    {
        int best = 0;
        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++)
            {
                int k = 0;
                while (i + k < a.Length && j + k < b.Length && a[i + k] == b[j + k]) k++;
                if (k > best) best = k;
            }
        }
        return best;
    }

    public static List<RepeatFact> ClusterItems(List<string> items)
    {
        List<RepeatFact> groups = new List<RepeatFact>();
        List<string> heads = new List<string>();
        List<List<string>> buckets = new List<List<string>>();
        foreach (string it in items)
        {
            string n = NormItem(it);
            if (n.Length < 4) continue;
            int hit = -1;
            for (int i = 0; i < heads.Count; i++) if (SharedRun(heads[i], n) >= 4) { hit = i; break; }
            if (hit >= 0) buckets[hit].Add(it);
            else { heads.Add(n); buckets.Add(new List<string> { it }); }
        }
        List<RepeatFact> outList = new List<RepeatFact>();
        for (int i = 0; i < buckets.Count; i++)
        {
            if (buckets[i].Count <= 1) continue;
            RepeatFact rf = new RepeatFact();
            rf.sample = buckets[i][0];
            rf.count = buckets[i].Count;
            outList.Add(rf);
        }
        outList.Sort(delegate(RepeatFact a, RepeatFact b) { return b.count.CompareTo(a.count); });
        return outList;
    }

    public static List<CarryFact> CarriedItems()
    {
        string today = TodayKey();
        List<CarryFact> raw = new List<CarryFact>();
        foreach (OpenItem p in OpenPlans(null)) { CarryFact c = new CarryFact(); c.text = p.text; c.from = p.from; raw.Add(c); }
        foreach (OpenItem t in OpenTodos())
        {
            CarryFact c = new CarryFact();
            c.text = t.text;
            c.from = t.createdAt > 0 ? DateKey(FromUnixMs(t.createdAt)) : today;
            raw.Add(c);
        }
        HashSet<string> seen = new HashSet<string>();
        List<CarryFact> res = new List<CarryFact>();
        foreach (CarryFact x in raw)
        {
            if (seen.Contains(x.text)) continue;
            seen.Add(x.text);
            CarryFact y = new CarryFact();
            y.text = x.text;
            y.from = x.from;
            y.days = Math.Max(0, DaysBetween(x.from, today));
            res.Add(y);
        }
        res.Sort(delegate(CarryFact a, CarryFact b) { return b.days.CompareTo(a.days); });
        return res;
    }

    public static RangeInfo RangeOf(string kind)
    {
        DateTime t = DateTime.Today;
        RangeInfo r = new RangeInfo();
        if (kind == "week")
        {
            int idx = ((int)t.DayOfWeek + 6) % 7;
            DateTime start = t.AddDays(-idx), end = start.AddDays(6);
            r.start = DateKey(start);
            r.end = DateKey(end);
            r.label = ShortDate(r.start) + " – " + ShortDate(r.end);
            return r;
        }
        DateTime s = new DateTime(t.Year, t.Month, 1);
        DateTime e = new DateTime(t.Year, t.Month, DateTime.DaysInMonth(t.Year, t.Month));
        r.start = DateKey(s);
        r.end = DateKey(e);
        r.label = t.Year + " 年 " + (t.Month) + " 月";
        return r;
    }

    public static List<EntryItem> EntriesInRange(string start, string end)
    {
        List<EntryItem> list = new List<EntryItem>();
        foreach (KeyValuePair<string, EntryItem> kv in Data.entries)
        {
            EntryItem e = kv.Value;
            if (IsEmpty(e)) continue;
            if (string.CompareOrdinal(e.date, start) >= 0 && string.CompareOrdinal(e.date, end) <= 0) list.Add(e);
        }
        list.Sort(delegate(EntryItem a, EntryItem b) { return string.CompareOrdinal(a.date, b.date); });
        return list;
    }

    public static Facts FactsOf(RangeInfo R, List<EntryItem> list)
    {
        Facts f = new Facts();
        List<string> doneAll = new List<string>(), probAll = new List<string>(), planAll = new List<string>();
        int donePlans = 0, planCount = 0;
        foreach (EntryItem e in list)
        {
            doneAll.AddRange(SplitItems(e.done));
            probAll.AddRange(SplitItems(e.problem));
            planAll.AddRange(SplitItems(e.planText));
            if (e.plans != null)
            {
                planCount += e.plans.Count;
                foreach (PlanItem p in e.plans) if (p.status == "done") donePlans++;
            }
        }
        f.span = Math.Max(1, DaysBetween(R.start, R.end) + 1);
        string prevStart = DateKey(ParseKey(R.start).AddDays(-f.span));
        string prevEnd = DateKey(ParseKey(R.start).AddDays(-1));
        int prevDays = 0, prevDone = 0, prevProb = 0;
        foreach (KeyValuePair<string, EntryItem> kv in Data.entries)
        {
            EntryItem e = kv.Value;
            if (IsEmpty(e)) continue;
            if (string.CompareOrdinal(e.date, prevStart) >= 0 && string.CompareOrdinal(e.date, prevEnd) <= 0)
            {
                prevDays++;
                prevDone += SplitItems(e.done).Count;
                prevProb += SplitItems(e.problem).Count;
            }
        }
        List<UpcomingFact> upcoming = new List<UpcomingFact>();
        foreach (CountdownItem x in Data.countdowns)
        {
            int d = CdDays(x.date);
            if (d < 0 || d > 30) continue;
            bool dup = false;
            foreach (UpcomingFact u in upcoming) if (u.name == x.name) { dup = true; break; }
            if (dup) continue;
            UpcomingFact uf = new UpcomingFact();
            uf.name = x.name;
            uf.days = d;
            upcoming.Add(uf);
        }
        upcoming.Sort(delegate(UpcomingFact a, UpcomingFact b) { return a.days.CompareTo(b.days); });

        int wordsSum = 0;
        foreach (EntryItem e in list) wordsSum += Words(e.done) + Words(e.problem) + Words(e.planText);
        f.days = list.Count;
        f.words = wordsSum;
        f.done = doneAll.Count;
        f.prob = probAll.Count;
        f.plans = planAll.Count;
        f.rate = planCount > 0 ? (int)Math.Round((double)donePlans / planCount * 100) : 0;
        f.prevDays = prevDays;
        f.prevDone = prevDone;
        f.prevProb = prevProb;
        f.carried = CarriedItems();
        f.repeats = ClusterItems(probAll);
        f.upcoming = upcoming;
        f.streak = CalcStreak();
        return f;
    }

    public static string FactsText(Facts f)
    {
        List<string> L = new List<string>();
        L.Add("记录：" + f.days + "/" + f.span + " 天，共 " + f.words + " 字（上一区间 " + f.prevDays + " 天）");
        L.Add("完成：" + f.done + " 项（上一区间 " + f.prevDone + " 项）");
        L.Add("问题：" + f.prob + " 条（上一区间 " + f.prevProb + " 条）");
        L.Add("计划：写了 " + f.plans + " 条，完成率 " + f.rate + "%");
        if (f.carried.Count > 0)
        {
            List<string> xs = new List<string>();
            for (int i = 0; i < f.carried.Count && i < 5; i++) xs.Add("「" + f.carried[i].text + "」（已拖 " + f.carried[i].days + " 天）");
            L.Add("遗留待办：" + Join("；", xs));
        }
        if (f.repeats.Count > 0)
        {
            List<string> xs = new List<string>();
            for (int i = 0; i < f.repeats.Count && i < 3; i++) xs.Add("「" + Slice(f.repeats[i].sample, 18) + "」（" + f.repeats[i].count + " 次）");
            L.Add("反复出现：" + Join("；", xs));
        }
        if (f.upcoming.Count > 0)
        {
            List<string> xs = new List<string>();
            foreach (UpcomingFact u in f.upcoming) xs.Add(u.name + "（还有 " + u.days + " 天）");
            L.Add("临近的日子：" + Join("；", xs));
        }
        if (f.streak > 1) L.Add("连续记录：" + f.streak + " 天");
        return string.Join("\n", L.ToArray());
    }

    public static string LocalSummary(Facts f)
    {
        List<string> parts = new List<string>();
        parts.Add("## 一句话\n这 " + f.span + " 天记了 " + f.days + " 天、完成 " + f.done + " 项，还挂着 " + f.carried.Count + " 条待办。");

        List<string> nums = new List<string>();
        nums.Add("记录 " + f.days + "/" + f.span + " 天，共 " + f.words + " 字");
        if (f.prevDone > 0 || f.prevProb > 0) nums.Add("完成 " + f.done + " 项（上一区间 " + f.prevDone + " 项）");
        else nums.Add("完成 " + f.done + " 项");
        if (f.plans > 0) nums.Add("计划完成率 " + f.rate + "%");
        List<string> numLines = new List<string>();
        foreach (string s in nums) numLines.Add("- " + s);
        parts.Add("## 数字\n" + string.Join("\n", numLines.ToArray()));

        List<string> stuck = new List<string>();
        if (f.carried.Count > 0) stuck.Add("- 「" + f.carried[0].text + "」已经拖了 " + f.carried[0].days + " 天");
        if (f.carried.Count > 1) stuck.Add("- 「" + f.carried[1].text + "」拖了 " + f.carried[1].days + " 天");
        if (f.repeats.Count > 0) stuck.Add("- 「" + f.repeats[0].sample + "」这类问题出现 " + f.repeats[0].count + " 次，一直没被当成一件事来处理");
        parts.Add("## 卡住的\n" + (stuck.Count > 0 ? string.Join("\n", stuck.ToArray()) : "- 这一段没有明显卡点，可以把注意力放到还没写进来的事上"));

        List<string> acts = new List<string>();
        if (f.carried.Count > 0) acts.Add("把「" + f.carried[0].text + "」排进明天上午的第一件事，做完的标准：状态推到「已确认」，并写进当天的完成");
        if (f.repeats.Count > 0) acts.Add("给「" + Slice(f.repeats[0].sample, 16) + "」单独留 1 小时，只做这一件，做完再回到计划里");
        if (f.rate < 50) acts.Add("每天计划砍到 3 条以内（这一段完成率 " + f.rate + "%），少写一条就多做完一条");
        else acts.Add("保持现在的节奏，明天加一件「一直想做但没排」的事");
        if (f.upcoming.Count > 0) acts.Add(f.upcoming[0].name + "还有 " + f.upcoming[0].days + " 天，提前定好那天要做的准备");
        List<string> actLines = new List<string>();
        for (int i = 0; i < acts.Count && i < 3; i++) actLines.Add((i + 1) + ". " + acts[i]);
        parts.Add("## 下一步只做三件事\n" + string.Join("\n", actLines.ToArray()));

        return string.Join("\n\n", parts.ToArray()) + "\n\n> 本地汇总（未调用 AI）。数字来自你的记录；在设置里填 API Key，可获得针对你原文的分析。";
    }

    // ---------- AI 提示词 ----------
    public static string BuildDailyPrompt(EntryItem e)
    {
        List<EntryItem> recent = new List<EntryItem>();
        foreach (KeyValuePair<string, EntryItem> kv in Data.entries)
        {
            EntryItem x = kv.Value;
            if (string.CompareOrdinal(x.date, e.date) < 0 && !IsEmpty(x)) recent.Add(x);
        }
        recent.Sort(delegate(EntryItem a, EntryItem b) { return string.CompareOrdinal(b.date, a.date); });
        if (recent.Count > 2) recent = recent.GetRange(0, 2);
        List<string> recentLines = new List<string>();
        foreach (EntryItem x in recent)
            recentLines.Add(x.date + "：完成 " + (x.done.Length > 0 ? x.done : "—") + "｜问题 " + (x.problem.Length > 0 ? x.problem : "—"));
        string recentText = recentLines.Count > 0 ? string.Join("\n", recentLines.ToArray()) : "（无）";

        List<string> carry = new List<string>();
        List<CarryFact> cf = CarriedItems();
        for (int i = 0; i < cf.Count && i < 3; i++) carry.Add("「" + cf[i].text + "」（已拖 " + cf[i].days + " 天）");
        string carryText = carry.Count > 0 ? string.Join("；", carry.ToArray()) : "（无）";

        string prompt = "你是我的每日复盘教练。以下是我 " + e.date + " 的记录：\n\n" +
            "【今日完成】\n" + (e.done.Length > 0 ? e.done : "（空）") + "\n\n" +
            "【遇到的问题】\n" + (e.problem.Length > 0 ? e.problem : "（空）") + "\n\n" +
            "【明天计划】\n" + (e.planText.Length > 0 ? e.planText : "（空）") + "\n\n" +
            "【前两天的记录】\n" + recentText + "\n\n" +
            "【还挂着的待办】\n" + carryText + "\n\n" +
            "只返回 JSON，不要任何多余文字：\n" +
            "{\n" +
            "  \"tips\": [\"最多 3 条。只说我可能没意识到的：前后矛盾、被漏记的成果、反复出现却被当成新问题的事。每条必须用「」引用我的原话，并给出下一步的具体动作\"],\n" +
            "  \"questions\": [\"最多 2 个问题，戳我回避或含糊的地方，不要泛泛而问\"],\n" +
            "  \"rewrite\": \"对我三段记录的改写：用「【今日完成】/【遇到的问题】/【明天计划】」三个标题分段，完成项用 • 开头并动词化，问题项未解决的标注（待处理），计划项用 ☐ 开头\"\n" +
            "}\n" +
            "禁止：空泛建议（如\"注意身体\"\"保持节奏\"）、我原文里没有的内容、复述我已经写清楚的。";
        return prompt;
    }

    public static string BuildWeeklyPrompt(RangeInfo R, Facts facts, List<EntryItem> list, string kind)
    {
        List<string> blocks = new List<string>();
        foreach (EntryItem e in list)
        {
            blocks.Add("### " + e.date + " " + Weekday(e.date) + "\n完成：" + (e.done.Length > 0 ? e.done : "—") +
                "\n问题：" + (e.problem.Length > 0 ? e.problem : "—") + "\n计划：" + (e.planText.Length > 0 ? e.planText : "—"));
        }
        string prompt = "以下是我 " + R.label + " 的复盘材料。请只基于这些内容写，不要编造。\n\n" +
            "【事实（从我的记录里算出来的）】\n" + FactsText(facts) + "\n\n" +
            "【原文】\n" + string.Join("\n\n", blocks.ToArray()) + "\n\n" +
            "请用 Markdown 输出，严格按这个结构：\n" +
            "**主线：** 一句话概括这" + (kind == "week" ? "周" : "个月") + "（25 字内，不要套话）\n" +
            "## 数字\n引用上面事实里的数字，至少 3 个，一行一个。\n" +
            "## 模式\n1–2 条我自己没意识到的规律。每条必须用「」引用我的原话作为证据。\n" +
            "## 卡住的\n点名最该处理的那一条（优先遗留最久的待办，或反复出现的问题），说清它为什么一直没动。\n" +
            "## 下周只做三件事\n每条都必须包含：具体动作 + 哪天做 + 怎么算完成。\n\n" +
            "禁止：复述我已经完成的事项、空话鼓励、我原文里没有的内容。总长 500 字以内。";
        return prompt;
    }

    // ---------- 导出 / 导入 ----------
    static Dictionary<string, object> ConfigToObject(bool includeBg)
    {
        Dictionary<string, object> o = new Dictionary<string, object>();
        o["bg"] = null;
        o["dim"] = Config.dim;
        o["blur"] = Config.blur;
        o["font"] = Config.font;
        o["viewMode"] = Config.viewMode;
        o["fortuneSeed"] = Config.fortuneSeed;
        Dictionary<string, object> ai = new Dictionary<string, object>();
        ai["baseUrl"] = Config.ai.baseUrl;
        ai["apiKey"] = Config.ai.apiKey;
        ai["model"] = Config.ai.model;
        ai["on"] = Config.ai.on;
        o["ai"] = ai;
        Dictionary<string, object> rm = new Dictionary<string, object>();
        rm["on"] = Config.remind.on;
        rm["at"] = Config.remind.at;
        o["remind"] = rm;
        return o;
    }

    public static string ExportJson()
    {
        Dictionary<string, object> root = new Dictionary<string, object>();
        root["data"] = Store.DataToObject(Data);
        root["cfg"] = ConfigToObject(false);
        return Json.Stringify(root);
    }

    public static string ExportMarkdown()
    {
        List<EntryItem> list = AllEntriesDesc();
        StringBuilder sb = new StringBuilder();
        sb.Append("# 日省 · 每日总结\n\n导出时间：").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
          .Append("\n共 ").Append(list.Count).Append(" 天\n\n---\n\n");
        for (int i = 0; i < list.Count; i++)
        {
            EntryItem e = list[i];
            sb.Append("## ").Append(e.date).Append(" ").Append(Weekday(e.date)).Append("\n\n");
            sb.Append("### 今日完成\n").Append(e.done.Length > 0 ? e.done : "_（空）_").Append("\n\n");
            sb.Append("### 遇到的问题\n").Append(e.problem.Length > 0 ? e.problem : "_（空）_").Append("\n\n");
            sb.Append("### 明天计划\n").Append(e.planText.Length > 0 ? e.planText : "_（空）_").Append("\n");
            if (i < list.Count - 1) sb.Append("\n---\n\n");
        }
        return sb.ToString();
    }

    /// <summary>从 JSON 备份合并恢复；返回给用户看的结果文案。格式错误时抛异常。</summary>
    public static string ImportJson(string text)
    {
        object parsed;
        try { parsed = Json.Parse(text); }
        catch { throw new Exception("不是有效的 JSON 文件"); }
        Dictionary<string, object> o = Json.Obj(parsed);
        if (o == null) throw new Exception("格式不对");
        Dictionary<string, object> inc = Json.Obj(Json.Get(o, "data")) ?? o;
        Dictionary<string, object> entries = Json.Obj(Json.Get(inc, "entries"));
        if (entries == null) throw new Exception("格式不对");
        int added = 0, merged = 0;
        foreach (KeyValuePair<string, object> kv in entries)
        {
            if (!IsDateKey(kv.Key)) continue;
            EntryItem v = Store.EntryFromJson(kv.Key, Json.Obj(kv.Value));
            if (v == null || IsEmpty(v)) continue;
            EntryItem exist;
            if (Data.entries.TryGetValue(kv.Key, out exist) && !IsEmpty(exist)) merged++;
            else { Data.entries[kv.Key] = v; added++; }
        }
        Dictionary<string, object> sums = Json.Obj(Json.Get(inc, "summaries"));
        if (sums != null)
        {
            foreach (KeyValuePair<string, object> kv in sums)
            {
                if (Data.summaries.ContainsKey(kv.Key)) continue;
                Dictionary<string, object> so = Json.Obj(kv.Value);
                if (so == null) continue;
                SummaryItem s = new SummaryItem();
                s.kind = Json.Str(Json.Get(so, "kind")) ?? "";
                s.text = Json.Str(Json.Get(so, "text")) ?? "";
                s.createdAt = Json.Long(Json.Get(so, "createdAt"), 0);
                Data.summaries[kv.Key] = s;
            }
        }
        int cdAdded = 0;
        IList cds = Json.List(Json.Get(inc, "countdowns"));
        if (cds != null)
        {
            foreach (object it in cds)
            {
                Dictionary<string, object> c = Json.Obj(it);
                if (c == null) continue;
                string id = Json.Str(Json.Get(c, "id"));
                string date = Json.Str(Json.Get(c, "date"));
                string name = Json.Str(Json.Get(c, "name"));
                if (string.IsNullOrEmpty(id) || !IsDateKey(date) || string.IsNullOrEmpty(name)) continue;
                if (CdGet(id) != null) continue;
                CountdownItem ci = new CountdownItem();
                ci.id = id;
                ci.name = Slice(name, 24);
                ci.date = date;
                ci.pin = Json.Bool(Json.Get(c, "pin"), false);
                ci.createdAt = Json.Long(Json.Get(c, "createdAt"), 0);
                if (ci.createdAt == 0) ci.createdAt = NowMs();
                Data.countdowns.Add(ci);
                cdAdded++;
            }
        }
        int tdAdded = 0;
        IList tds = Json.List(Json.Get(inc, "todos"));
        if (tds != null)
        {
            foreach (object it in tds)
            {
                Dictionary<string, object> t = Json.Obj(it);
                if (t == null) continue;
                string id = Json.Str(Json.Get(t, "id"));
                string ttxt = (Json.Str(Json.Get(t, "text")) ?? "").Trim();
                if (string.IsNullOrEmpty(id) || ttxt.Length == 0) continue;
                if (TodoGet(id) != null) continue;
                TodoItem ti = new TodoItem();
                ti.id = id;
                ti.text = Slice(ttxt, 60);
                ti.status = Json.Str(Json.Get(t, "status")) == "done" ? "done" : "open";
                ti.doneDate = Json.Str(Json.Get(t, "doneDate"));
                if (string.IsNullOrEmpty(ti.doneDate)) ti.doneDate = null;
                ti.createdAt = Json.Long(Json.Get(t, "createdAt"), 0);
                if (ti.createdAt == 0) ti.createdAt = NowMs();
                Data.todos.Add(ti);
                tdAdded++;
            }
        }
        Save();
        string msg = "导入完成：新增 " + added + " 天，跳过 " + merged + " 天（已存在）";
        if (cdAdded > 0) msg += "，倒计时 " + cdAdded + " 个";
        if (tdAdded > 0) msg += "，待办 " + tdAdded + " 条";
        return msg;
    }

    public static void ResetAll()
    {
        Data = new AppData();
        Config = new AppConfig();
        Config.fortuneSeed = GenSeed();
        try
        {
            if (System.IO.File.Exists(Store.DataFile)) System.IO.File.Delete(Store.DataFile);
            Store.SaveConfig(Config);
        }
        catch { }
        ResetFortuneCache();
    }

    public static string ParseAiJsonField(string raw, out List<string> tips, out List<string> questions, out string rewrite)
    {
        tips = null; questions = null; rewrite = null;
        string cleaned = Regex.Replace(raw ?? "", "^```json\\s*", "");
        cleaned = Regex.Replace(cleaned, "\\s*```$", "").Trim();
        Dictionary<string, object> j = Json.Obj(Json.Parse(cleaned));
        if (j == null) throw new Exception("AI 返回格式无法解析");
        object tv;
        if (j.TryGetValue("tips", out tv))
        {
            IList arr = Json.List(tv);
            if (arr != null && arr.Count > 0)
            {
                tips = new List<string>();
                foreach (object t in arr) tips.Add(Esc(Json.Str(t) ?? ""));
            }
        }
        object qv;
        if (j.TryGetValue("questions", out qv))
        {
            IList arr = Json.List(qv);
            if (arr != null && arr.Count > 0)
            {
                questions = new List<string>();
                foreach (object t in arr) questions.Add(Esc(Json.Str(t) ?? ""));
            }
        }
        object rv;
        if (j.TryGetValue("rewrite", out rv))
        {
            string r = Json.Str(rv);
            if (!string.IsNullOrEmpty(r) && r.Trim().Length > 0) rewrite = r.Trim();
        }
        return raw;
    }

    /// <summary>从改写文本里取出某一段（按【标题】分段）。</summary>
    public static string PickRewriteSection(string raw, string tag)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        string[] parts = raw.Split('【');
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].StartsWith(tag + "】", StringComparison.Ordinal))
                return parts[i].Substring((tag + "】").Length).Trim();
        }
        return "";
    }
}

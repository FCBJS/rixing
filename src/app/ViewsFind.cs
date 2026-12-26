// 日省 · 查找（月历 + 关键词）与回顾（周 / 月总结、热力图）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;

partial class Canvas
{
    // =====================================================================
    //  查找
    // =====================================================================
    void DrawFind(Graphics g, float W, float colX, float colW)
    {
        float x = colX + 20, w = colW - 40;
        float y = 8 + 14;

        Ui.Line1(g, "查找", 23f, true, pal.Fg, x, y - 2, 200, 34, StringAlignment.Near, false);
        Ui.Line1(g, "按日期翻，或直接搜关键词", 13f, false, pal.Fg2, x, y + 32, w - 50, 20, StringAlignment.Near, false);
        IconButton(g, x + w - 36, y, "back", 0, null);
        Ui.Circle(g, pal.Card, x + w - 18, y + 18, 17);
        Ico.Back(g, pal.Fg, x + w - 17, y + 18, 1f);
        y += 34 + 5 + 20 + 14;

        // 搜索框
        RectangleF sb = new RectangleF(x, y, w, 46);
        Ui.FillRound(g, pal.Card, sb, 15);
        Ui.StrokeRound(g, pal.Stroke, sb, 15, 1f);
        Ico.Search(g, pal.Fg3, x + 24, y + 23, 0.95f);
        Spec("search", x + 40, y, w - 40 - (query.Length > 0 ? 36 : 8), 46, 0, 0, "搜内容，如「跑步」「方案」", 15f, false);
        if (query.Length > 0)
        {
            Ico.Close(g, pal.Fg3, x + w - 24, y + 23, 0.85f);
            Hot(x + w - 42, y, 42, 46, "clearq");
        }
        y += 46 + 16;

        // 月历卡片
        int y0 = viewMonth.Year, m0 = viewMonth.Month;
        DateTime first = new DateTime(y0, m0, 1);
        int startIdx = (((int)first.DayOfWeek) + 6) % 7;
        int dim = DateTime.DaysInMonth(y0, m0);
        string tk = App.TodayKey();
        int totalWeeks = (int)Math.Ceiling((startIdx + dim) / 7.0);
        float innerW = w - 28;
        float cellW = innerW / 7f;
        float cellH = Math.Min(46f, cellW * 0.9f);
        float calH = 16 + 30 + 10 + 24 + totalWeeks * cellH + 12 + 18 + 12;

        RectangleF cal = new RectangleF(x, y, w, calH);
        Ui.Card(g, pal, cal, 20, true);
        float cy = y + 16;
        float hx = x + 14 + 4;
        // 上月 / 下月
        Ui.Circle(g, Color.FromArgb(60, pal.Fg), hx + 15, cy + 15, 14);
        Ico.Chev(g, pal.Fg2, hx + 15, cy + 15, 0.85f, true);
        Hot(hx, cy, 30, 30, "prevmonth");
        Ui.Circle(g, Color.FromArgb(60, pal.Fg), x + w - 14 - 4 - 30 + 15, cy + 15, 14);
        Ico.Chev(g, pal.Fg2, x + w - 14 - 4 - 15, cy + 15, 0.85f, false);
        Hot(x + w - 14 - 4 - 30, cy, 30, 30, "nextmonth");
        Ui.Line1(g, y0 + " 年 " + m0 + " 月", 15f, true, pal.Fg, x + 44, cy, w - 88, 30, StringAlignment.Center, false);
        cy += 30 + 10;

        string[] wd = { "一", "二", "三", "四", "五", "六", "日" };
        for (int i = 0; i < 7; i++)
            Ui.Line1(g, wd[i], 11f, true, pal.Fg3, x + 14 + i * cellW, cy, cellW, 24, StringAlignment.Center, false);
        cy += 24;

        Font fDay = Ui.Font(13.5f, false, false);
        Font fDayB = Ui.Font(13.5f, true, false);
        for (int idx = 0; idx < totalWeeks * 7; idx++)
        {
            int col = idx % 7, row = idx / 7;
            float cx = x + 14 + col * cellW;
            float cyy = cy + row * cellH;
            int dayNum = idx - startIdx + 1;
            DateTime dd = first.AddDays(dayNum - 1);
            string key = App.DateKey(dd);
            bool inMonth = dayNum >= 1 && dayNum <= dim;
            RectangleF cr = new RectangleF(cx + 1.5f, cyy + 1.5f, cellW - 3, cellH - 3);
            if (!inMonth)
            {
                Ui.Line1(g, dd.Day.ToString(), 13.5f, false, Ui.Alpha(70, pal.Fg3), cx, cyy, cellW, cellH, StringAlignment.Center, false);
                continue;
            }
            bool has = !App.IsEmpty(App.GetEntry(key));
            bool isToday = key == tk;
            if (has) Ui.FillRound(g, pal.Card2, cr, 11);
            if (isToday)
            {
                Ui.StrokeRound(g, pal.Accent, cr, 11, 1.6f);
            }
            Ui.Line1(g, dayNum.ToString(), 13.5f, isToday || has, isToday ? pal.Accent : (has ? pal.Fg : pal.Fg3), cx, cyy, cellW, cellH, StringAlignment.Center, false);
            if (has)
                Ui.Circle(g, pal.Accent, cx + cellW / 2f, cyy + cellH - 8, 2f);
            Hot(cr.X, cr.Y, cr.Width, cr.Height, "open", key);
        }
        cy += totalWeeks * cellH + 12;
        Ui.Line1(g, "共 " + App.CountEntries() + " 天有记录 · 点任意日期可查看或补记", 11.5f, false, pal.Fg3, x + 18, cy, w - 36, 18, StringAlignment.Near, false);
        y += calH + 8;

        // 搜索结果
        string q = query.Trim().ToLowerInvariant();
        if (q.Length > 0)
        {
            List<EntryItem> hits = new List<EntryItem>();
            foreach (EntryItem e in App.AllEntriesDesc())
            {
                string all = ((e.done ?? "") + (e.problem ?? "") + (e.planText ?? "")).ToLowerInvariant();
                if (all.IndexOf(q, StringComparison.Ordinal) >= 0) hits.Add(e);
            }
            y += 22;
            Ui.Line1(g, "搜索「" + Ui.Ellipsis(g, query, 11.5f, false, w - 180, false) + "」· " + hits.Count + " 条结果", 11.5f, false, pal.Fg3, x + 4, y, w - 8, 18, StringAlignment.Near, false);
            y += 18 + 10;
            if (hits.Count > 0)
            {
                foreach (EntryItem e in hits)
                {
                    y += DrawEntryCard(g, x, y, w, e, q, true) + 12;
                }
            }
            else
            {
                EmptyState(g, x, y + 36, w, "没有匹配的记录", null);
                y += 36 + 24 + 10;
            }
        }
        contentH = y + 130;
    }

    // =====================================================================
    //  极简 Markdown 渲染
    // =====================================================================
    class MdBlock
    {
        public List<RRun> Runs;
        public float PadTop;
        public float PadBottom;
        public float LineH;
        public bool Quote;
    }

    List<RRun> InlineRuns(string s, float px, bool baseBold, Color c, Color strongC)
    {
        Font normal = Ui.Font(px, baseBold, false);
        Font bold = Ui.Font(px, true, false);
        List<RRun> runs = new List<RRun>();
        string[] parts = s.Split(new string[] { "**" }, StringSplitOptions.None);
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0) continue;
            bool b = (i % 2 == 1) || baseBold && i % 2 == 0;
            if (baseBold && i % 2 == 1) b = true;
            runs.Add(new RRun { Text = parts[i], Font = b ? bold : normal, Color = b ? strongC : c });
        }
        return runs;
    }

    List<MdBlock> BuildMarkdown(Graphics g, string md, float px, float w)
    {
        List<MdBlock> blocks = new List<MdBlock>();
        if (string.IsNullOrEmpty(md)) return blocks;
        string norm = md.Replace("\r\n", "\n").Replace("\r", "\n");
        string[] raw = norm.Split('\n');
        Color baseC = pal.Fg2, headC = pal.Fg, strongC = pal.Fg;
        float bodyLh = px * 1.78f;
        bool first = true;
        foreach (string rawLine in raw)
        {
            string t = rawLine.Trim();
            if (t.Length == 0) continue;
            MdBlock b = new MdBlock();
            if (t.StartsWith("## ") || t.StartsWith("### ") || t.StartsWith("# "))
            {
                int cut = t.StartsWith("### ") ? 4 : (t.StartsWith("## ") ? 3 : 2);
                float hpx = px + 1.5f;
                b.Runs = InlineRuns(t.Substring(cut), hpx, true, headC, headC);
                b.LineH = hpx * 1.55f;
                b.PadTop = first ? 0 : 12;
                b.PadBottom = 4;
            }
            else if (t.StartsWith("> "))
            {
                b.Runs = InlineRuns(t.Substring(2), px - 0.5f, false, pal.Fg3, pal.Fg2);
                b.LineH = (px - 0.5f) * 1.7f;
                b.PadTop = 6;
                b.PadBottom = 6;
                b.Quote = true;
            }
            else if (t.StartsWith("- ") || t.StartsWith("• ") || t.StartsWith("* "))
            {
                List<RRun> runs = new List<RRun>();
                runs.Add(new RRun { Text = "•  ", Font = Ui.Font(px, true, false), Color = pal.Accent });
                runs.AddRange(InlineRuns(t.Substring(2), px, false, baseC, strongC));
                b.Runs = runs;
                b.LineH = bodyLh;
                b.PadTop = 2.5f;
                b.PadBottom = 2.5f;
            }
            else
            {
                Match m = Regex.Match(t, @"^(\d+)\.\s+(.*)$");
                if (m.Success)
                {
                    List<RRun> runs = new List<RRun>();
                    runs.Add(new RRun { Text = m.Groups[1].Value + ". ", Font = Ui.Font(px, true, false), Color = pal.Accent });
                    runs.AddRange(InlineRuns(m.Groups[2].Value, px, false, baseC, strongC));
                    b.Runs = runs;
                    b.LineH = bodyLh;
                    b.PadTop = 2.5f;
                    b.PadBottom = 2.5f;
                }
                else
                {
                    b.Runs = InlineRuns(t, px, false, baseC, strongC);
                    b.LineH = bodyLh;
                    b.PadTop = 4;
                    b.PadBottom = 4;
                }
            }
            first = false;
            blocks.Add(b);
        }
        return blocks;
    }

    float MarkdownHeight(Graphics g, List<MdBlock> blocks, float px, float w)
    {
        float h = 0;
        for (int i = 0; i < blocks.Count; i++)
        {
            MdBlock b = blocks[i];
            float bw = w - (b.Quote ? 12 : 0);
            List<RLine> lines = Ui.WrapRuns(g, b.Runs, bw);
            h += b.PadTop + Math.Max(1, lines.Count) * b.LineH + b.PadBottom;
        }
        return h;
    }

    float DrawMarkdown(Graphics g, List<MdBlock> blocks, float px, float x, float y, float w)
    {
        float cy = y;
        for (int i = 0; i < blocks.Count; i++)
        {
            MdBlock b = blocks[i];
            float bw = w - (b.Quote ? 12 : 0);
            List<RLine> lines = Ui.WrapRuns(g, b.Runs, bw);
            float bh = Math.Max(1, lines.Count) * b.LineH;
            cy += b.PadTop;
            if (b.Quote)
            {
                Ui.FillRound(g, Color.FromArgb(90, pal.Accent), new RectangleF(x + 1, cy + 2, 3, bh - 4), 1.5f);
                Ui.DrawLines(g, lines, x + 12, cy, b.LineH);
            }
            else
            {
                Ui.DrawLines(g, lines, x, cy, b.LineH);
            }
            cy += bh + b.PadBottom;
        }
        return cy - y;
    }

    // =====================================================================
    //  回顾（周 / 月总结）
    // =====================================================================
    void DrawStats(Graphics g, float W, float colX, float colW)
    {
        float x = colX + 20, w = colW - 40;
        float y = 8 + 14;

        Ui.Line1(g, "回顾", 23f, true, pal.Fg, x, y - 2, 200, 34, StringAlignment.Near, false);
        Ui.Line1(g, "单日记录的价值，在这里兑现", 13f, false, pal.Fg2, x, y + 32, w - 50, 20, StringAlignment.Near, false);
        IconButton(g, x + w - 36, y, "back", 0, null);
        Ui.Circle(g, pal.Card, x + w - 18, y + 18, 17);
        Ico.Back(g, pal.Fg, x + w - 17, y + 18, 1f);
        y += 34 + 5 + 20 + 14;

        // 本周 / 本月
        RectangleF seg = new RectangleF(x, y, w, 42);
        Ui.FillRound(g, pal.Card2, seg, 14);
        Ui.StrokeRound(g, pal.Stroke, seg, 14, 1f);
        float half = (w - 8) / 2f;
        for (int i = 0; i < 2; i++)
        {
            string v = i == 0 ? "week" : "month";
            bool on = statRange == v;
            RectangleF sr = new RectangleF(x + 4 + i * half, y + 4, half, 34);
            if (on) Ui.FillRound(g, pal.Accent, sr, 10);
            Ui.Line1(g, i == 0 ? "本周" : "本月", 13f, true, on ? Color.White : pal.Fg2, sr.X, sr.Y, sr.Width, sr.Height, StringAlignment.Center, false);
            Hot(sr.X, sr.Y, sr.Width, sr.Height, "range", v);
        }
        y += 42 + 14;

        RangeInfo R = App.RangeOf(statRange);
        Ui.Line1(g, R.label, 11.5f, false, pal.Fg3, x + 4, y, w - 8, 16, StringAlignment.Near, false);
        y += 16 + 4;

        List<EntryItem> inRange = App.EntriesInRange(R.start, R.end);
        int totalDays = statRange == "week" ? 7 : DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month);
        int wordsSum = 0;
        foreach (EntryItem e in inRange) wordsSum += App.Words(e.done) + App.Words(e.problem) + App.Words(e.planText);
        List<CarryFact> carried = App.CarriedItems();
        int cdSoon = 0;
        foreach (CountdownItem c in App.Data.countdowns) { int d = App.CdDays(c.date); if (d >= 0 && d <= 30) cdSoon++; }

        int allPlans = 0, donePlans = 0;
        foreach (KeyValuePair<string, EntryItem> kv in App.Data.entries)
        {
            EntryItem e = kv.Value;
            if (string.CompareOrdinal(e.date, R.start) < 0 || string.CompareOrdinal(e.date, R.end) > 0) continue;
            if (e.plans == null) continue;
            foreach (PlanItem p in e.plans) { allPlans++; if (p.status == "done") donePlans++; }
        }
        int rate = allPlans > 0 ? (int)Math.Round((double)donePlans / allPlans * 100) : 0;

        // 三个统计卡
        float cw = (w - 20) / 3f;
        float ch = 84;
        string[] vals = { inRange.Count.ToString(), wordsSum.ToString(), rate.ToString() };
        string[] units = { "/" + totalDays, "", "%" };
        string[] labs = { "记录天数", "总字数", "计划完成率" };
        for (int i = 0; i < 3; i++)
        {
            RectangleF cr = new RectangleF(x + i * (cw + 10), y, cw, ch);
            Ui.Card(g, pal, cr, 20, true);
            Font fv = Ui.Font(24f, true, false);
            float vw = Ui.Measure(g, vals[i], fv);
            float uw = units[i].Length > 0 ? Ui.Measure(g, units[i], Ui.Font(13f, true, false)) : 0;
            float sx = cr.X + (cw - vw - uw) / 2f;
            Ui.Line1(g, vals[i], 24f, true, pal.Fg, sx, cr.Y + 13, vw + 2, 30, StringAlignment.Near, false);
            if (units[i].Length > 0) Ui.Line1(g, units[i], 13f, true, pal.Fg, sx + vw + 1, cr.Y + 23, uw + 2, 20, StringAlignment.Near, false);
            Ui.Line1(g, labs[i], 11f, false, pal.Fg3, cr.X, cr.Y + 50, cw, 18, StringAlignment.Center, false);
        }
        y += ch + 12;
        if (carried.Count > 0)
        {
            string note = "还挂着 <b>" + carried.Count + "</b> 条待办";
            if (carried[0].days > 0) note += "，最久的「" + App.Esc(App.Slice(carried[0].text, 12)) + "」已经 " + carried[0].days + " 天";
            Ui.Text(g, note, 11.5f, false, pal.Fg3, x + 4, y, w - 8, 18, false, true, pal.Fg, false);
            y += 18 + 6;
        }

        // 热力图
        DateTime today = DateTime.Today;
        int endIdx = (((int)today.DayOfWeek) + 6) % 7;
        DateTime gridEnd = today.AddDays(6 - endIdx);
        DateTime gridStart = gridEnd.AddDays(-18 * 7 + 1);
        float heatH = 16 + 24 + 12 + (7 * 14 - 3) + 16 + 4;
        RectangleF heat = new RectangleF(x, y, w, heatH);
        Ui.Card(g, pal, heat, 20, true);
        Ui.Line1(g, "最近 18 周", 15f, true, pal.Fg, x + 16, y + 14, 120, 24, StringAlignment.Near, false);
        Ui.Line1(g, "越深 = 写得越多", 11.5f, false, pal.Fg3, x + 16, y + 14, w - 32, 24, StringAlignment.Far, false);
        float gx = x + 16, gy = y + 14 + 24 + 12;
        for (int i = 0; i < 18 * 7; i++)
        {
            DateTime d = gridStart.AddDays(i);
            EntryItem e = App.GetEntry(App.DateKey(d));
            int n = e != null ? App.Words(e.done) + App.Words(e.problem) + App.Words(e.planText) : 0;
            Color col;
            if (n == 0) col = Ui.Alpha(120, pal.Card2);
            else if (n < 40) col = Ui.Alpha(77, pal.Accent);
            else if (n < 100) col = Ui.Alpha(140, pal.Accent);
            else if (n < 200) col = Ui.Alpha(199, pal.Accent);
            else col = pal.Accent;
            int colIdx = i / 7, rowIdx = i % 7;
            Ui.FillRound(g, col, new RectangleF(gx + colIdx * 14, gy + rowIdx * 14, 11, 11), 3);
        }
        y += heatH + 16;

        // 生成按钮
        string btnLabel = aiBusy ? "正在生成…" : (aiOut.Length > 0 ? "重新生成" : "生成" + (statRange == "week" ? "周" : "月") + "总结");
        Button(g, x, y, w, 46, btnLabel, "cta", "weekly", null, true, 15f);
        y += 46 + 8;
        if (!AiClient.Ready())
        {
            Ui.Line1(g, "未配置 API Key：会生成一份根据你记录算出来的本地汇总", 11.5f, false, pal.Fg3, x, y, w, 18, StringAlignment.Center, false);
            y += 22;
        }
        if (inRange.Count > 0)
        {
            Ui.Line1(g, "依据：" + inRange.Count + " 天记录 · " + carried.Count + " 条待办 · " + cdSoon + " 个 30 天内的倒计时", 11.5f, false, pal.Fg3, x + 4, y, w - 8, 18, StringAlignment.Near, false);
            y += 18;
        }
        y += 8;

        // 总结正文
        SummaryItem saved = null;
        foreach (SummaryItem s in App.Data.summaries.Values)
        {
            if (s.kind != statRange) continue;
            if (saved == null || s.createdAt > saved.createdAt) saved = s;
        }
        if (aiBusy && aiOut.Length == 0)
        {
            float sh = 118;
            RectangleF sr = new RectangleF(x, y, w, sh);
            Ui.Card(g, pal, sr, 20, true);
            Dots(g, x + w / 2f, y + 52);
        }
        else if (aiOut.Length > 0 || (saved != null && !aiBusy))
        {
            string text = aiOut.Length > 0 ? aiOut : saved.text;
            List<MdBlock> blocks = BuildMarkdown(g, text, 13.5f, w - 34);
            float bodyH = MarkdownHeight(g, blocks, 13.5f, w - 34);
            float footerH = (aiOut.Length == 0 && saved != null) ? 24 : 0;
            RectangleF sr = new RectangleF(x, y, w, 17 + bodyH + footerH + 17);
            Ui.Card(g, pal, sr, 20, true);
            DrawMarkdown(g, blocks, 13.5f, x + 17, y + 17, w - 34);
            if (footerH > 0)
            {
                DateTime ct = App.FromUnixMs(saved.createdAt);
                string ft = "生成于 " + ct.ToString("yyyy-MM-dd HH:mm");
                Ui.Line1(g, ft, 11.5f, false, pal.Fg3, x + 17, y + 17 + bodyH + 6, w - 34, 18, StringAlignment.Near, false);
            }
            y += sr.Height + 16;
        }
        contentH = y + 130;
    }
}

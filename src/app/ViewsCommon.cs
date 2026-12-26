// 日省 · 通用界面部件（按钮、开关、复选框、筛选标签、卡片位图）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

partial class Canvas
{
    void IconButton(Graphics g, float x, float y, string act, int kind, string id)
    {
        Ui.Circle(g, pal.Card, x + 18, y + 18, 18);
        Ui.Ring(g, pal.Stroke, x + 18, y + 18, 18, 1f);
        if (kind == 0) Ico.Phone(g, pal.Fg, x + 18, y + 18, 1f);
        else if (kind == 1) Ico.Lines(g, pal.Fg, x + 18, y + 18, 1f);
        else if (kind == 2) Ico.Bar(g, pal.Fg, x + 18, y + 18, 1f);
        else Ico.Gear(g, pal.Fg, x + 18, y + 18, 1f);
        if (act != null) Hot(x, y, 36, 36, act, id, null);
    }

    /// <summary>返回按钮高度。style: primary / ghost / soft / cta / accentSoft / danger</summary>
    float Button(Graphics g, float x, float y, float w, float h, string text, string style, string act, string id, bool sparkle, float px)
    {
        RectangleF r = new RectangleF(x, y, w, h);
        bool bold = style == "primary" || style == "cta" || style == "accentSoft";
        Color tc = pal.Fg;
        if (style == "primary")
        {
            Ui.FillRound(g, pal.Accent, r, 14);
            tc = Color.White;
        }
        else if (style == "cta")
        {
            using (LinearGradientBrush br = new LinearGradientBrush(new RectangleF(x - 2, y - 2, w + 4, h + 4), pal.Accent, pal.Accent2, 15f))
                Ui.FillRound(g, br, r, 14);
            tc = Color.White;
        }
        else if (style == "accentSoft")
        {
            Ui.FillRound(g, pal.AccentSoft, r, 12);
            tc = pal.Accent;
        }
        else if (style == "soft")
        {
            Ui.FillRound(g, pal.Card, r, 14);
            Ui.StrokeRound(g, pal.Stroke, r, 14, 1f);
            tc = pal.Fg;
        }
        else if (style == "danger")
        {
            Ui.StrokeRound(g, pal.Stroke, r, 14, 1f);
            tc = pal.Danger;
        }
        else
        {
            Ui.StrokeRound(g, pal.Stroke, r, 14, 1f);
            tc = pal.Fg;
        }
        Font f = Ui.Font(px, bold, false);
        float tw = Ui.Measure(g, text, f);
        float total = tw + (sparkle ? 20 : 0);
        float sx = x + (w - total) / 2f;
        if (sparkle)
        {
            Ico.Sparkle(g, tc, sx + 7, y + h / 2f, 0.9f);
            sx += 20;
        }
        Ui.Line1(g, text, px, bold, tc, sx, y, tw + 1, h, StringAlignment.Near, false);
        if (act != null) Hot(x, y, w, h, act, id, null);
        return h;
    }

    void Switch(Graphics g, float x, float y, bool on)
    {
        RectangleF r = new RectangleF(x, y, 50, 30);
        Ui.FillRound(g, on ? pal.Accent : Color.FromArgb(46, pal.Fg), r, 15);
        Ui.Circle(g, Color.FromArgb(250, 250, 252), on ? x + 35 : x + 15, y + 15, 12);
    }

    void CheckBox(Graphics g, float x, float y, float size, bool done)
    {
        RectangleF r = new RectangleF(x, y, size, size);
        if (done)
        {
            Ui.FillRound(g, pal.Accent, r, size * 0.3f);
            using (Pen p = new Pen(Color.White, 2.2f))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                g.DrawLines(p, new PointF[] {
                    new PointF(x + size * 0.24f, y + size * 0.52f),
                    new PointF(x + size * 0.44f, y + size * 0.72f),
                    new PointF(x + size * 0.78f, y + size * 0.30f)
                });
            }
        }
        else
        {
            Ui.StrokeRound(g, pal.Fg3, r, size * 0.3f, 1.7f);
        }
    }

    float Chip(Graphics g, float x, float y, string text)
    {
        Font f = Ui.Font(11f, false, false);
        float tw = Ui.Measure(g, text, f);
        float w = tw + 18, h = 22;
        Ui.FillRound(g, pal.Card2, new RectangleF(x, y, w, h), 11);
        Ui.StrokeRound(g, pal.Stroke, new RectangleF(x, y, w, h), 11, 1f);
        Ui.Line1(g, text, 11f, false, pal.Fg2, x, y, w, h, StringAlignment.Center, false);
        return w;
    }

    void Dot(Graphics g, float x, float y, float size, Color c)
    {
        Ui.FillRound(g, c, new RectangleF(x, y, size, size), size * 0.28f);
    }

    /// <summary>三点跳动的加载指示。</summary>
    void Dots(Graphics g, float cx, float y)
    {
        for (int i = 0; i < 3; i++)
        {
            float ph = loadingPhase * 1.3f - i * 0.18f;
            float t = (float)(Math.Sin(ph * Math.PI * 2) * 0.5 + 0.5);
            float lift = Math.Max(0, t - 0.55f) * 9f;
            int alpha = (int)(70 + 150 * Math.Max(0, t));
            Ui.Circle(g, Color.FromArgb(Math.Min(255, alpha), pal.Accent), cx + (i - 1) * 12f, y + 8 - lift, 3.2f);
        }
    }

    // ---------- 顶栏（首页 / 单日视图共用） ----------
    float TopBarHome(Graphics g, float colX, float colW, float y, bool dayMode)
    {
        float x = colX + 20, right = colX + colW - 20;
        int streak = App.CalcStreak();
        float ty = y + 14;

        Ui.Line1(g, "日省", 27, true, pal.Fg, x, ty - 2, 220, 38, StringAlignment.Near, false);
        Ui.Line1(g, App.CnDate(DateTime.Today) + " · " + App.Weekday(App.TodayKey()), 13, false, pal.Fg2, x, ty + 37, 320, 20, StringAlignment.Near, false);
        float bottom = ty + 37 + 20;

        if (streak > 1)
        {
            string st = "连续记录 " + streak + " 天";
            Font f = Ui.Font(12f, true, false);
            float tw = Ui.Measure(g, st, f);
            float pw = 11 + 13 + 5 + tw + 12, ph = 25;
            float py = bottom + 8;
            Ui.FillRound(g, pal.AccentSoft, new RectangleF(x, py, pw, ph), ph / 2f);
            Ico.Flame(g, pal.Accent, x + 17, py + ph / 2f, 0.62f);
            Ui.Line1(g, st, 12f, true, pal.Accent, x + 28, py, tw + 2, ph, StringAlignment.Near, false);
            bottom = py + ph;
        }

        float ix = right - (36 * 3 + 7 * 2);
        IconButton(g, ix, ty + 4, "togglemode", dayMode ? 1 : 0, null);
        IconButton(g, ix + 43, ty + 4, "openbar", 2, null);
        IconButton(g, ix + 86, ty + 4, "go", 3, "settings");

        bottom = Math.Max(bottom, ty + 4 + 36);
        return bottom + 20;
    }

    // ---------- 运势卡 ----------
    float DrawFortuneCard(Graphics g, float x, float y, float w, string dateKey)
    {
        FortuneResult f = App.GetFortune(dateKey);
        string label = dateKey == App.TodayKey() ? "今日运势" : "这天运势";
        Color tone = Ui.Hex(f.tone);
        float tx = x + 17 + 50 + 14;
        float tw = w - 17 - 50 - 14 - 17;

        Font fLabel = Ui.Font(11f, false, false);
        Font fLevel = Ui.Font(15f, true, false);
        List<RLine> line = Ui.Layout(g, "「" + f.line + "」", 13f, false, pal.Fg2, tw, true, false, null, false);
        float lh = 20.5f;

        float bodyH = 5 + 20 + 5 + line.Count * lh + 8 + 18 + 3 + 16;
        float h = Math.Max(82, bodyH + 30);
        RectangleF r = new RectangleF(x, y, w, h);
        Ui.Card(g, pal, r, 20, true);

        // 印章
        GraphicsState st = g.Save();
        g.TranslateTransform(x + 17 + 25, y + h / 2f);
        g.RotateTransform(-8f);
        Ui.Circle(g, Color.FromArgb(250, 255, 255, 255), 0, 0, 25);
        if (pal.Dark) Ui.Circle(g, Color.FromArgb(250, 30, 33, 42), 0, 0, 25);
        Ui.Ring(g, tone, 0, 0, 24, 2.4f);
        Font sf = Ui.Font(21, true, true);
        Ui.Line1(g, f.seal, 21, true, tone, -25, -25, 50, 50, StringAlignment.Center, true);
        g.Restore(st);

        float cy = y + (h - bodyH) / 2f;
        // 标题行
        float lx = tx;
        Ui.Line1(g, label, 11f, false, pal.Fg3, lx, cy, 120, 18, StringAlignment.Near, false);
        lx += Ui.Measure(g, label, fLabel) + 8;
        Ui.Line1(g, f.levelName, 15f, true, tone, lx, cy - 1, 100, 20, StringAlignment.Near, false);
        cy += 25;
        cy += Ui.DrawLines(g, line, tx, cy, lh);
        cy += 8;
        // 宜 / 忌
        Font fb = Ui.Font(11.5f, true, false);
        Font fn = Ui.Font(11.5f, false, false);
        float mx = tx;
        Ui.Line1(g, "宜", 11.5f, true, pal.Accent, mx, cy, 14, 18, StringAlignment.Near, false);
        mx += Ui.Measure(g, "宜", fb) + 4;
        Ui.Line1(g, f.good, 11.5f, false, pal.Fg2, mx, cy, 100, 18, StringAlignment.Near, false);
        mx += Ui.Measure(g, f.good, fn) + 12;
        Ui.Line1(g, "忌", 11.5f, true, Color.FromArgb(192, 87, 63), mx, cy, 14, 18, StringAlignment.Near, false);
        mx += Ui.Measure(g, "忌", fb) + 4;
        Ui.Line1(g, f.bad, 11.5f, false, pal.Fg2, mx, cy, 120, 18, StringAlignment.Near, false);
        cy += 21;
        // 幸运色 · 幸运数
        Dot(g, tx, cy + 5, 9, Ui.Hex(f.colorHex));
        float lx2 = tx + 14;
        string lucky = f.colorName + "  ·  幸运数 " + f.number;
        Ui.Line1(g, lucky, 11.5f, false, pal.Fg3, lx2, cy, 200, 16, StringAlignment.Near, false);

        return h;
    }

    // ---------- 倒计时卡（总结视图） ----------
    float DrawCountdownCard(Graphics g, float x, float y, float w, CountdownItem ev, string baseKey)
    {
        int days = App.CdDays(ev.date, baseKey);
        Color tone = Ui.Hex(App.CdTone(days));
        float h = 86;
        RectangleF r = new RectangleF(x, y, w, h);
        Ui.Card(g, pal, r, 20, true);

        GraphicsState st = g.Save();
        g.TranslateTransform(x + 17 + 27, y + h / 2f);
        g.RotateTransform(-6f);
        Ui.Circle(g, pal.Dark ? Color.FromArgb(250, 30, 33, 42) : Color.FromArgb(250, 255, 255, 255), 0, 0, 26);
        Ui.Ring(g, tone, 0, 0, 26, 2.4f);
        Ui.Line1(g, Math.Abs(days).ToString(), 18, true, tone, -27, -21, 54, 26, StringAlignment.Center, true);
        Ui.Line1(g, days < 0 ? "天前" : "天", 9, false, tone, -27, 6, 54, 13, StringAlignment.Center, false);
        g.Restore(st);

        float tx = x + 17 + 54 + 14;
        float tw = w - 17 - 54 - 14 - 17;
        Ui.Line1(g, "倒计时", 11f, false, pal.Fg3, tx, y + 15, 60, 18, StringAlignment.Near, false);
        Ui.Line1(g, App.CdHeadline(days), 15f, true, tone, tx + 52, y + 14, 140, 20, StringAlignment.Near, false);
        Ui.Line1(g, Ui.Ellipsis(g, ev.name, 14f, true, tw, false), 14f, true, pal.Fg, tx, y + 37, tw, 20, StringAlignment.Near, false);
        Ui.Line1(g, App.CnDate(App.ParseKey(ev.date)) + " · " + App.Weekday(ev.date), 11.5f, false, pal.Fg3, tx, y + 60, tw, 16, StringAlignment.Near, false);

        Hot(x, y, w, h, "openbar");
        return h;
    }

    // ---------- 条目卡片 ----------
    float DrawEntryCard(Graphics g, float x, float y, float w, EntryItem e, string q, bool clickable)
    {
        float padX = 17, padY = 16;
        float tx = x + padX + 25;
        float tw = w - padX * 2 - 25;
        DateTime d = App.ParseKey(e.date);
        bool isToday = e.date == App.TodayKey();
        string dateLabel = isToday ? "今天" : App.CnDate(d);

        // 预先排版
        List<int> secKinds = new List<int>();
        List<List<RLine>> secLines = new List<List<RLine>>();
        for (int i = 0; i < App.FieldKeys.Length; i++)
        {
            string raw = App.GetField(e, App.FieldKeys[i]);
            if (q != null)
            {
                if (raw.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0) continue;
            }
            List<string> ls = App.Lines(raw);
            if (ls.Count == 0) continue;
            string text = string.Join(" · ", ls.ToArray());
            secKinds.Add(i);
            secLines.Add(Ui.ClampLines(g, text, 13f, false, pal.Fg2, tw, 2, useSerif));
        }

        float secH = 0;
        for (int i = 0; i < secLines.Count; i++)
        {
            float lh = 20f;
            secH += (i == 0 ? 0 : 9) + Math.Max(1, secLines[i].Count) * lh;
        }

        float chipsH = 22;
        float h = padY + 20 + 11 + secH + (secLines.Count > 0 ? 12 : 0) + chipsH + padY;
        if (secLines.Count == 0) h = padY + 20 + 8 + chipsH + padY;
        RectangleF r = new RectangleF(x, y, w, h);
        Ui.Card(g, pal, r, 20, true);

        float cy = y + padY;
        Ui.Line1(g, dateLabel, 15f, true, pal.Fg, x + padX, cy, w - padX * 2 - 60, 20, StringAlignment.Near, false);
        float dlw = Ui.Measure(g, dateLabel, Ui.Font(15f, true, false));
        Ui.Line1(g, App.Weekday(e.date), 11.5f, false, pal.Fg3, x + padX + dlw + 8, cy + 1, 80, 18, StringAlignment.Near, false);
        cy += 20 + 11;

        for (int i = 0; i < secLines.Count; i++)
        {
            if (i > 0) cy += 9;
            Ico.Field(g, secKinds[i], x + padX + 8, cy + 10, 0.86f);
            cy += Ui.DrawLines(g, secLines[i], tx, cy, 20f);
        }
        if (secLines.Count > 0) cy += 12;

        int words = App.Words(e.done) + App.Words(e.problem) + App.Words(e.planText);
        float cx = x + padX;
        cx += Chip(g, cx, cy, words + " 字") + 6;
        if (e.backfill) cx += Chip(g, cx, cy, "补记") + 6;
        if (e.ai) cx += Chip(g, cx, cy, "AI 已优化") + 6;

        if (clickable) Hot(x, y, w, h, "open", e.date);
        return h;
    }

    // ---------- 空状态 ----------
    void EmptyState(Graphics g, float x, float y, float w, string line1, string line2)
    {
        float cy = y;
        Ui.Line1(g, line1, 13.5f, false, pal.Fg3, x, cy, w, 24, StringAlignment.Center, false);
        cy += 24;
        if (!string.IsNullOrEmpty(line2)) Ui.Line1(g, line2, 13.5f, false, pal.Fg3, x, cy, w, 24, StringAlignment.Center, false);
    }
}

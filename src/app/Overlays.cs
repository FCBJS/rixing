// 日省 · 覆盖层：任务栏抽屉、底部抽屉（AI 建议 / 倒计时详情与表单）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

partial class Canvas
{
    void ApplySlider(Hit h, float x)
    {
        float t = (x - (h.R.X + 6f)) / Math.Max(1f, h.R.Width - 12f);
        t = Math.Max(0f, Math.Min(1f, t));
        if (h.Act == "slider:dim")
        {
            App.Config.dim = Math.Round(t * 80.0) / 100.0;
        }
        else if (h.Act == "slider:blur")
        {
            App.Config.blur = (int)Math.Round(t * 20.0);
        }
        App.SaveConfig();
        bgCacheKey = null;
        Invalidate();
    }

    // =====================================================================
    //  任务栏（右侧抽屉）
    // =====================================================================
    void DrawDrawer(Graphics g, float W, float H)
    {
        using (SolidBrush mask = new SolidBrush(Color.FromArgb(88, 6, 8, 14))) g.FillRectangle(mask, 0, 0, W, H);

        float dw = Math.Min(344f, W * 0.86f);
        float dx = W - dw;
        hitTarget = ovHots;
        ovHots.Clear();
        htx = 0; hty = 0;

        // 抽屉底
        Ui.FillRound(g, pal.CardSolid, new RectangleF(dx - 26, 0, dw + 26, H), 26);
        Ui.Line(g, pal.Stroke, dx, 0, dx, H, 1f);

        float padX = 20;
        float cx = dx + padX, cw = dw - padX * 2;
        float y = 16 - drawerScroll;
        float x = cx, w = cw;

        // 头部
        Ui.Line1(g, "任务栏", 20f, true, pal.Fg, x, y, 200, 26, StringAlignment.Near, false);
        Ui.Line1(g, "查找 · 周总结 · 倒计时", 11.5f, false, pal.Fg3, x, y + 27, 200, 18, StringAlignment.Near, false);
        float closeX = x + w - 32, closeY = y + 2;
        Ui.Circle(g, pal.Card2, closeX + 16, closeY + 16, 16);
        Ui.Ring(g, pal.Stroke, closeX + 16, closeY + 16, 16, 1f);
        Ico.Close(g, pal.Fg2, closeX + 16, closeY + 16, 0.8f);
        Hot(closeX, closeY, 32, 32, "closebar");
        y += 30 + 14;

        // 两个入口
        string[] linkTitles = { "查找", "周总结" };
        string[] linkSubs = { "翻月历、搜关键词，跳到任意一天", "本周 / 本月统计，生成回顾" };
        string[] linkRoutes = { "find", "stats" };
        for (int i = 0; i < 2; i++)
        {
            RectangleF lr = new RectangleF(x, y, w, 62);
            Ui.FillRound(g, pal.Card2, lr, 16);
            Ui.StrokeRound(g, pal.Stroke, lr, 16, 1f);
            Ui.FillRound(g, pal.AccentSoft, new RectangleF(x + 13, y + 13, 35, 35), 12);
            if (i == 0) Ico.Search(g, pal.Accent, x + 30.5f, y + 30.5f, 0.85f);
            else Ico.Chart(g, pal.Accent, x + 30.5f, y + 30.5f, 0.85f);
            Ui.Line1(g, linkTitles[i], 14.5f, true, pal.Fg, x + 60, y + 10, w - 90, 22, StringAlignment.Near, false);
            Ui.Line1(g, Ui.Ellipsis(g, linkSubs[i], 11.5f, false, w - 90, false), 11.5f, false, pal.Fg3, x + 60, y + 32, w - 86, 18, StringAlignment.Near, false);
            Ico.Chev(g, pal.Fg3, x + w - 17, y + 31, 0.9f, false);
            Hot(x, y, w, 62, "drawergo", linkRoutes[i]);
            y += 62 + 9;
        }
        y += 13;
        Ui.Line(g, pal.Stroke, x, y, x + w, y, 1f);
        y += 16;

        // 倒计时
        List<CountdownItem> list = App.CdList();
        Ui.Line1(g, "倒计时", 14f, true, pal.Fg, x, y, 100, 28, StringAlignment.Near, false);
        Button(g, x + w - 66, y, 66, 28, "＋ 新建", "accentSoft", "cdnew", null, false, 12f);
        y += 28 + 7;
        Ui.Line1(g, list.Count > 0 ? "按近到远排好 · 共 " + list.Count + " 个" : "把日子存进来，替自己数着", 11.5f, false, pal.Fg3, x, y, w, 18, StringAlignment.Near, false);
        y += 18 + 12;

        bool anyPin = false;
        if (list.Count == 0)
        {
            RectangleF er = new RectangleF(x, y, w, 66);
            Ui.StrokeRoundDashed(g, pal.Stroke, er, 16, 1.5f, 5f);
            Ui.Line1(g, "还没有事件。新建一个，它会一直在这里替你数着。", 12.5f, false, pal.Fg3, x + 14, y, w - 28, 66, StringAlignment.Center, false);
            y += 66;
        }
        else
        {
            foreach (CountdownItem ev in list)
            {
                if (ev.pin) anyPin = true;
                int days = App.CdDays(ev.date);
                Color tone = Ui.Hex(App.CdTone(days));
                RectangleF rr = new RectangleF(x, y, w, 64);
                Ui.FillRound(g, pal.Card2, rr, 15);
                Ui.StrokeRound(g, pal.Stroke, rr, 15, 1f);
                RectangleF sr = new RectangleF(x + 10, y + 10, 44, 44);
                Ui.FillRound(g, Color.FromArgb(0, 0, 0, 0), sr, 13);
                Ui.StrokeRound(g, Color.FromArgb(200, tone), sr, 13, 1.5f);
                Ui.Line1(g, Math.Abs(days).ToString(), 16f, true, tone, sr.X, sr.Y + 5, sr.Width, 20, StringAlignment.Center, false);
                Ui.Line1(g, days < 0 ? "天前" : "天", 9f, false, Ui.Alpha(220, tone), sr.X, sr.Y + 25, sr.Width, 12, StringAlignment.Center, false);
                float ix = x + 10 + 44 + 11;
                float iw = w - (ix - x) - 28;
                Ui.Line1(g, Ui.Ellipsis(g, ev.name, 13.5f, true, iw, false), 13.5f, true, pal.Fg, ix, y + 11, iw, 20, StringAlignment.Near, false);
                string sub = App.ShortDate(ev.date) + " · " + App.Weekday(ev.date) + (ev.pin ? " · 已上卡" : "");
                Ui.Line1(g, Ui.Ellipsis(g, sub, 11f, false, iw, false), 11f, false, pal.Fg3, ix, y + 33, iw, 18, StringAlignment.Near, false);
                Ico.Chev(g, pal.Fg3, x + w - 16, y + 32, 0.85f, false);
                Hot(x, y, w, 64, "cdopen", ev.id);
                y += 64 + 8;
            }
        }
        if (anyPin)
        {
            y += 6;
            y += Ui.Text(g, "★ 已上卡的会出现在单日视图「今天」那屏，和每日运势并排。", 11.5f, false, pal.Fg3, x, y, w, 19, false);
        }
        y += 14;
        Ui.Line1(g, "共 " + App.CountEntries() + " 天记录", 11.5f, false, pal.Fg3, x, y, w / 2, 18, StringAlignment.Near, false);
        Ui.Line1(g, "点空白处或按 Esc 关闭", 11.5f, false, pal.Fg3, x, y, w, 18, StringAlignment.Far, false);
        y += 18 + 14;
        drawerMax = Math.Max(0, y - (16 - drawerScroll) - H);
        if (drawerMax < 1) drawerScroll = 0;
    }

    // =====================================================================
    //  底部抽屉
    // =====================================================================
    float MeasureSheet(Graphics g, float sw)
    {
        float innerW = sw - 40;
        float top = 30;
        if (sheet == "ai-short")
        {
            string lead = "先写几句话再来～内容太少时 AI 也给不出有价值的建议。";
            return top + 24 + 6 + Ui.TextH(g, lead, 12.5f, false, innerW, 19, false, false) + 18 + 46 + 30;
        }
        if (sheet == "ai-loading")
        {
            return top + 24 + 6 + 19 + 18 + 58 + 30;
        }
        if (sheet == "ai-result")
        {
            AiResult r = aiResult;
            float h = top + 24 + 6 + 19 + 18;
            if (r == null) return h + 60;
            for (int i = 0; i < r.tips.Count; i++)
                h += 12 + Ui.TextH(g, r.tips[i], 13.5f, false, innerW - 16, 22.3f, false, true) + 12;
            if (r.questions.Count > 0)
            {
                string q = "<b>AI 想追问你：</b><br>" + string.Join("<br><br>", r.questions.ToArray());
                h += 12 + Ui.TextH(g, q, 13.5f, false, innerW - 16, 22.3f, false, true) + 12;
            }
            if (!string.IsNullOrEmpty(r.rewrite))
            {
                h += 16 + 15 + 16 + 9 + Ui.TextH(g, r.rewrite, 13.5f, false, innerW - 30, 23.6f, false, false) + 15;
            }
            h += 18 + 46 + 30;
            return h;
        }
        if (sheet == "cd-detail")
        {
            return top + 4 + 72 + 14 + 26 + 7 + 18 + 20 + 46 + 10 + 46 + 30;
        }
        if (sheet == "cd-form")
        {
            bool editing = cdFormId != null;
            float h = top + 24 + 6 + 19 + 18;
            h += (16 + 7 + 46 + 12) * 2;             // 两个输入项
            h += 13 + 20 + 4 + 19 + 4 + 19 + 12;     // 开关行
            h += 46 + 18 + 12;                       // 操作按钮
            if (editing) h += 46 + 10;
            h += 30;
            return h;
        }
        return 200;
    }

    void DrawGrab(Graphics g, float sx, float sw, float y)
    {
        Ui.FillRound(g, pal.Fg3, new RectangleF(sx + sw / 2f - 19, y, 38, 4.5f), 2.5f);
    }

    void SheetTitle(Graphics g, float x, float y, string title, bool sparkle)
    {
        if (sparkle)
        {
            Ico.Sparkle(g, pal.Accent, x + 7, y + 12, 0.9f);
            Ui.Line1(g, title, 17f, true, pal.Fg, x + 21, y, 300, 24, StringAlignment.Near, false);
        }
        else
        {
            Ui.Line1(g, title, 17f, true, pal.Fg, x, y, 300, 24, StringAlignment.Near, false);
        }
    }

    void DrawSheet(Graphics g, float W, float H)
    {
        using (SolidBrush mask = new SolidBrush(Color.FromArgb(112, 6, 8, 14))) g.FillRectangle(mask, 0, 0, W, H);
        hitTarget = ovHots;
        ovHots.Clear();
        htx = 0; hty = 0;

        float sw = Math.Min(W, 620f);
        float sx = (W - sw) / 2f;
        float totalH = MeasureSheet(g, sw);
        float maxH = H * 0.86f;
        float sh = Math.Min(maxH, totalH);
        float sy = H - sh;
        sheetMax = Math.Max(0, totalH - sh);
        if (sheetScroll > sheetMax) sheetScroll = sheetMax;
        if (sheetScroll < 0) sheetScroll = 0;

        Ui.FillRound(g, pal.CardSolid, new RectangleF(sx, sy, sw, sh + 40), 26);
        Ui.Line(g, pal.Stroke, sx + 10, sy, sx + sw - 10, sy, 1f);

        GraphicsState sst = g.Save();
        g.SetClip(new RectangleF(sx, sy, sw, sh));
        g.TranslateTransform(0, sy - sheetScroll);
        htx = 0; hty = sy - sheetScroll;
        float ox = sx + 20, ow = sw - 40;
        float y = 10;
        float baseY = sy - sheetScroll;
        DrawSheetBody(g, ox, ow, y, baseY);
        g.Restore(sst);
        g.ResetTransform();
        g.ScaleTransform(Ui.S, Ui.S);

        htx = 0; hty = 0;
        hitTarget = ovHots;
        DrawScrollbar(g, sx + sw - 9, sy + 6, sh - 12, totalH, sh, sheetScroll, Color.FromArgb(70, 120, 125, 140));
    }

    void DrawSheetBody(Graphics g, float x, float w, float y, float baseY)
    {
        DrawGrab(g, x - 20, w + 40, y);
        y += 4 + 16;

        if (sheet == "ai-short")
        {
            SheetTitle(g, x, y, "AI 优化建议", true);
            y += 24 + 6;
            y += Ui.Text(g, "先写几句话再来～内容太少时 AI 也给不出有价值的建议。", 12.5f, false, pal.Fg3, x, y, w, 19, false) + 18;
            Button(g, x, y, w, 46, "好，我去写", "soft", "closesheet", null, false, 14f);
            return;
        }
        if (sheet == "ai-loading")
        {
            SheetTitle(g, x, y, "AI 优化建议", true);
            y += 24 + 6;
            string lead = AiClient.Ready() ? "正在让模型读这天的记录…" : "正在用本地规则分析这天的记录…";
            Ui.Line1(g, lead, 12.5f, false, pal.Fg3, x, y, w, 19, StringAlignment.Near, false);
            y += 19 + 18;
            Dots(g, x + w / 2f, y + 24);
            return;
        }
        if (sheet == "ai-result")
        {
            AiResult r = aiResult;
            SheetTitle(g, x, y, "AI 优化建议", true);
            y += 24 + 6;
            string from = r == null ? "本地规则引擎" : (r.from == "local" ? "本地规则引擎" : r.from);
            Ui.Line1(g, from + " · 基于你这天的原文", 12.5f, false, pal.Fg3, x, y, w, 19, StringAlignment.Near, false);
            y += 19 + 18;
            if (r == null) return;
            bool first = true;
            for (int i = 0; i < r.tips.Count; i++)
            {
                if (!first) Ui.Line(g, pal.Stroke, x, y, x + w, y, 1f);
                first = false;
                y += 12;
                Ui.Circle(g, pal.Accent, x + 5, y + 9.5f, 3f);
                y += Ui.Text(g, r.tips[i], 13.5f, false, pal.Fg2, x + 16, y, w - 16, 22.3f, false, true, pal.Fg, false);
                y += 12;
            }
            if (r.questions.Count > 0)
            {
                Ui.Line(g, pal.Stroke, x, y, x + w, y, 1f);
                y += 12;
                Ui.Circle(g, Color.FromArgb(224, 162, 76), x + 5, y + 9.5f, 3f);
                y += Ui.Text(g, "<b>AI 想追问你：</b>", 13.5f, false, pal.Fg2, x + 16, y, w - 16, 22.3f, false, true, pal.Fg, false);
                y += 4;
                y += Ui.Text(g, string.Join("<br><br>", r.questions.ToArray()), 13.5f, false, pal.Fg2, x + 16, y, w - 16, 22.3f, false, true, pal.Fg, false);
                y += 12;
            }
            if (!string.IsNullOrEmpty(r.rewrite))
            {
                y += 16;
                float th = Ui.TextH(g, r.rewrite, 13.5f, false, w - 30, 23.6f, false, false);
                RectangleF rr = new RectangleF(x, y, w, 15 + 16 + 9 + th + 15);
                Ui.FillRound(g, pal.Field, rr, 16);
                Ui.StrokeRound(g, pal.Stroke, rr, 16, 1f);
                Ui.Line1(g, "改写预览", 11.5f, false, pal.Fg3, x + 15, y + 15, 100, 16, StringAlignment.Near, false);
                Ui.Text(g, r.rewrite, 13.5f, false, pal.Fg, x + 15, y + 15 + 16 + 9, w - 30, 23.6f, false);
                y += rr.Height;
            }
            y += 18;
            if (!string.IsNullOrEmpty(r.rewrite))
            {
                float bw = (w - 10) / 2f;
                Button(g, x, y, bw, 46, "保留原文", "soft", "closesheet", null, false, 14f);
                Button(g, x + bw + 10, y, bw, 46, "采纳改写", "primary", "adopt", null, false, 14f);
            }
            else
            {
                Button(g, x, y, w, 46, "保留原文", "soft", "closesheet", null, false, 14f);
            }
            return;
        }
        if (sheet == "cd-detail")
        {
            CountdownItem ev = App.CdGet(cdDetailId);
            if (ev == null) { return; }
            int days = App.CdDays(ev.date);
            Color tone = Ui.Hex(App.CdTone(days));
            y += 4;
            float sxx = x + w / 2f;
            GraphicsState st = g.Save();
            g.TranslateTransform(sxx, y + 36);
            g.RotateTransform(-6f);
            Ui.Circle(g, pal.CardSolid, 0, 0, 36);
            Ui.Ring(g, tone, 0, 0, 36, 2.6f);
            Ui.Line1(g, Math.Abs(days).ToString(), 27f, true, tone, -36, -27, 72, 34, StringAlignment.Center, true);
            Ui.Line1(g, days < 0 ? "天前" : "天", 10f, false, tone, -36, 9, 72, 14, StringAlignment.Center, false);
            g.Restore(st);
            y += 72 + 14;
            Ui.Line1(g, ev.name, 19f, true, pal.Fg, x, y, w, 26, StringAlignment.Center, false);
            y += 26 + 7;
            Ui.Line1(g, App.CnDate(App.ParseKey(ev.date)) + " · " + App.Weekday(ev.date), 12.5f, false, pal.Fg3, x, y, w, 18, StringAlignment.Center, false);
            y += 18 + 20;
            if (ev.pin) Button(g, x, y, w, 46, "★ 已在总结视图 · 点此取消", "ghost", "cdpin", ev.id, false, 14f);
            else Button(g, x, y, w, 46, "☆ 显示在总结视图", "primary", "cdpin", ev.id, false, 14f);
            y += 46 + 10;
            float bw = (w - 10) / 2f;
            Button(g, x, y, bw, 46, "编辑", "ghost", "cdedit", ev.id, false, 14f);
            Button(g, x + bw + 10, y, bw, 46, "删除", "danger", "cddel", ev.id, false, 14f);
            return;
        }
        if (sheet == "cd-form")
        {
            bool editing = cdFormId != null;
            SheetTitle(g, x, y, editing ? "编辑倒计时" : "新建倒计时", false);
            y += 24 + 6;
            Ui.Line1(g, "起个名字、选个日子，剩下的交给它替你数。", 12.5f, false, pal.Fg3, x, y, w, 19, StringAlignment.Near, false);
            y += 19 + 18;
            Ui.Line1(g, "事件名称", 12.5f, true, pal.Fg2, x, y, w, 16, StringAlignment.Near, false);
            y += 16 + 7;
            Ui.FillRound(g, pal.Field, new RectangleF(x, y, w, 46), 13);
            Spec("cdname", x, y + baseY, w, 46, 13, 0, "例如：项目上线 / 考试 / 生日", 14.5f, false);
            y += 46 + 12;
            Ui.Line1(g, "日期", 12.5f, true, pal.Fg2, x, y, w, 16, StringAlignment.Near, false);
            y += 16 + 7;
            Ui.FillRound(g, pal.Field, new RectangleF(x, y, w, 46), 13);
            Spec("cddate", x + 6, y + 4, w - 12, 38, 0, 0, null, 14.5f, false);
            y += 46 + 12;
            Ui.Line(g, pal.Stroke, x, y, x + w, y, 1f);
            y += 13;
            Ui.Line1(g, "显示在总结视图", 13.5f, true, pal.Fg, x, y, w - 60, 20, StringAlignment.Near, false);
            Ui.Line1(g, "像每日运势一样，占一张小卡", 11f, false, pal.Fg3, x, y + 21, w - 60, 16, StringAlignment.Near, false);
            Switch(g, x + w - 50, y + 2, cdFormPin);
            Hot(x, y - 4, w, 44, "cdfpin");
            y += 20 + 4 + 19 + 12;
            float bw = (w - 10) / 2f;
            Button(g, x, y, bw, 46, "取消", "soft", "closesheet", null, false, 14f);
            Button(g, x + bw + 10, y, bw, 46, "保存", "primary", "cdsave", null, false, 14f);
            y += 46 + 18;
            if (editing)
            {
                Button(g, x, y, w, 46, "删除这个倒计时", "danger", "cddel", cdFormId, false, 14f);
            }
            return;
        }
    }
}

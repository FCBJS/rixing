// 日省 · 编辑器 / 详情
using System;
using System.Collections.Generic;
using System.Drawing;

partial class Canvas
{
    /// <summary>留在桌上的事：待办清单 + 手动添加 + 已完成折叠。返回卡片高度。</summary>
    float DrawCarryBlock(Graphics g, float x, float y, float w, bool isToday)
    {
        float padX = 17, padY = 16;
        List<OpenItem> todos = App.OpenTodos();
        List<OpenItem> plans = App.OpenPlans(null);
        List<OpenItem> open = new List<OpenItem>();
        open.AddRange(todos);
        open.AddRange(plans);
        List<OpenItem> done = new List<OpenItem>();
        done.AddRange(App.DoneTodosToday());
        done.AddRange(App.DonePlansToday());
        string today = App.TodayKey();

        float rowW = w - padX * 2;
        float textX = 21 + 11;
        float textW = rowW - textX - 30;

        // 先排版所有行（计算高度）
        List<List<RLine>> openLines = new List<List<RLine>>();
        List<float> openHeights = new List<float>();
        for (int i = 0; i < open.Count; i++)
        {
            List<RLine> ls = Ui.Layout(g, open[i].text, 14f, false, pal.Fg, textW, useSerif, false, null, false);
            if (ls.Count > 2)
            {
                List<RLine> clamped = Ui.ClampLines(g, open[i].text, 14f, false, pal.Fg, textW, 2, useSerif);
                ls = clamped;
            }
            openLines.Add(ls);
            openHeights.Add(11 + Math.Max(1, ls.Count) * 21.5f + 4 + 16 + 11);
        }
        List<List<RLine>> doneLines = new List<List<RLine>>();
        List<float> doneHeights = new List<float>();
        if (showDonePlans)
        {
            for (int i = 0; i < done.Count; i++)
            {
                List<RLine> ls = Ui.ClampLines(g, done[i].text, 14f, false, pal.Fg3, textW, 2, useSerif);
                doneLines.Add(ls);
                doneHeights.Add(11 + Math.Max(1, ls.Count) * 21.5f + 4 + 16 + 9);
            }
        }

        float h = padY + 22 + 6;
        if (open.Count == 0) h += 22;
        else { h += 6; for (int i = 0; i < openHeights.Count; i++) h += openHeights[i]; }
        if (isToday) h += 12 + 44;
        if (done.Count > 0) h += 12 + 26;
        if (showDonePlans && done.Count > 0) h += 6; 
        for (int i = 0; i < doneHeights.Count; i++) h += doneHeights[i];
        h += padY - 4;

        RectangleF r = new RectangleF(x, y, w, h);
        Ui.FillRound(g, pal.Card, r, 20);
        Ui.StrokeRoundDashed(g, pal.Stroke, r, 20, 1.5f, 5f);

        float cy = y + padY;
        // 标题
        Ico.Pin(g, pal.Fg, x + padX + 8, cy + 9, 0.82f);
        Ui.Line1(g, "留在桌上的事", 13.5f, true, pal.Fg, x + padX + 21, cy, 200, 22, StringAlignment.Near, false);
        string rightText = open.Count > 0 ? open.Count + " 项待办" : "暂无待办";
        Ui.Line1(g, rightText, 11.5f, false, pal.Fg3, x + padX, cy, rowW, 22, StringAlignment.Far, false);
        cy += 22;
        if (open.Count == 0)
        {
            cy += 6;
            Ui.Line1(g, "没有遗留的待办，很干净。", 11.5f, false, pal.Fg3, x + padX, cy, rowW, 22, StringAlignment.Near, false);
            cy += 22;
        }
        else
        {
            cy += 6;
            for (int i = 0; i < open.Count; i++)
            {
                OpenItem it = open[i];
                float rh = openHeights[i];
                if (i > 0) Ui.Line(g, pal.Stroke, x + padX, cy, x + padX + rowW, cy, 1f);
                float top = cy + 11;
                CheckBox(g, x + padX, top + 1, 21, false);
                Ui.DrawLines(g, openLines[i], x + padX + textX, top, 21.5f);
                float metaY = top + openLines[i].Count * 21.5f + 4;
                float mx = x + padX + textX;
                string meta1 = it.kind == "todo"
                    ? "手动添加 · " + App.ShortDate(App.DateKey(App.FromUnixMs(it.createdAt)))
                    : App.ShortDate(it.from) + " 写下";
                Ui.Line1(g, meta1, 11f, false, pal.Fg3, mx, metaY, 160, 16, StringAlignment.Near, false);
                int days = it.kind == "todo" ? App.DaysBetween(App.DateKey(App.FromUnixMs(it.createdAt)), today) : App.DaysBetween(it.from, today);
                if (days >= 2)
                {
                    float m1w = Ui.Measure(g, meta1, Ui.Font(11f, false, false));
                    Ui.Line1(g, "已拖 " + days + " 天", 11f, true, pal.Warn, mx + m1w + 7, metaY, 80, 16, StringAlignment.Near, false);
                }
                // 删除按钮
                float delX = x + padX + rowW - 26, delY = top - 2;
                Ico.Close(g, pal.Fg3, delX + 14, delY + 14, 0.78f);
                string act = it.kind == "todo" ? "deltodo" : "delplan";
                Hot(delX, delY, 28, 28, act, it.id, it.kind == "plan" ? it.from : null);
                // 整行勾选
                Hot(x + padX, cy + 2, rowW - 34, rh - 4, it.kind == "todo" ? "toggletodo" : "toggleplan", it.id, it.kind == "plan" ? it.from : null);
                cy += rh;
            }
        }
        // 手动添加待办
        if (isToday)
        {
            cy += 12;
            RectangleF ar = new RectangleF(x + padX, cy, rowW, 42);
            Ui.StrokeRoundDashed(g, pal.Stroke, ar, 13, 1.4f, 5f);
            float btnW = 48, btnH = 30;
            float btnX = ar.Right - 6 - btnW, btnY = ar.Y + 6;
            Button(g, btnX, btnY, btnW, btnH, "添加", "accentSoft", "addtodo", null, false, 12.5f);
            Spec("todo", ar.X, ar.Y, ar.Width - btnW - 12, ar.Height, 12, 8, "手动加一条待办…", 13.5f, false);
            cy += 44;
        }
        // 已完成折叠
        if (done.Count > 0)
        {
            cy += 12;
            if (open.Count == 0) cy -= 6;
            string dt = "今天已完成 " + done.Count + " 项";
            CheckBox(g, x + padX, cy + 5, 15, true);
            Ui.Line1(g, dt, 12.5f, true, pal.Fg3, x + padX + 22, cy, 220, 24, StringAlignment.Near, false);
            Ico.Chev(g, pal.Fg3, x + padX + rowW - 8, cy + 12, 0.8f, false);
            Hot(x + padX, cy, rowW, 26, "toggledone");
            cy += 26;
            if (showDonePlans)
            {
                cy += 4;
                for (int i = 0; i < done.Count; i++)
                {
                    OpenItem it = done[i];
                    float rh = doneHeights[i];
                    if (i > 0) Ui.Line(g, pal.Stroke, x + padX, cy, x + padX + rowW, cy, 1f);
                    float top = cy + 11;
                    CheckBox(g, x + padX, top + 1, 21, true);
                    Ui.DrawLines(g, doneLines[i], x + padX + textX, top, 21.5f);
                    float metaY = top + doneLines[i].Count * 21.5f + 4;
                    Ui.Line1(g, "✓ 今日完成", 11f, false, pal.Fg3, x + padX + textX, metaY, 120, 16, StringAlignment.Near, false);
                    Hot(x + padX, cy + 2, rowW, rh - 4, it.kind == "todo" ? "toggletodo" : "toggleplan", it.id, it.kind == "plan" ? it.from : null);
                    cy += rh;
                }
            }
        }
        return h;
    }

    void DrawEditor(Graphics g, float W, float colX, float colW)
    {
        if (draft == null) { DrawHome(g, W, colX, colW); return; }
        float x = colX + 20, w = colW - 40;
        float y = 8 + 14;

        // 顶栏：返回 / 换日期 / 保存
        IconButton(g, x, y, "back", 0, null);
        // 覆盖成返回箭头
        Ui.Circle(g, pal.Card, x + 18, y + 18, 17);
        Ico.Back(g, pal.Fg, x + 19, y + 18, 1f);
        float saveW = 64, dateW = 76;
        Button(g, x + w - saveW, y, saveW, 36, "保存", "primary", "save", null, false, 13.5f);
        Button(g, x + w - saveW - 8 - dateW, y, dateW, 36, "换日期", "ghost", "go", "find", false, 13f);
        y += 36 + 12;

        string dateKey = draft.date;
        DateTime d = App.ParseKey(dateKey);
        bool isToday = dateKey == App.TodayKey();
        // 大日期
        Ui.Line1(g, App.CnDate(d), 31, true, pal.Fg, x, y, w, 44, StringAlignment.Near, false);
        y += 44 + 4;
        Ui.Line1(g, App.Weekday(dateKey) + (isToday ? " · 今天" : " · 补记"), 14f, false, pal.Fg2, x, y, w, 22, StringAlignment.Near, false);
        y += 22 + 10;
        // 自动识别徽标
        string badge = "日期已自动识别" + (isToday ? "" : "（补记）");
        Font bf = Ui.Font(11f, true, false);
        float bw = 10 + 15 + 5 + Ui.Measure(g, badge, bf) + 11;
        Ui.FillRound(g, pal.AccentSoft, new RectangleF(x, y, bw, 25), 12.5f);
        Ico.Clock(g, pal.Accent, x + 17, y + 12.5f, 0.62f);
        Ui.Line1(g, badge, 11f, true, pal.Accent, x + 29, y, bw - 30, 25, StringAlignment.Near, false);
        y += 25 + 14;

        // 留在桌上的事
        y += DrawCarryBlock(g, x, y, w, isToday) + 14;

        // 三栏
        int[] rows = { 3, 3, 4 };
        float[] rowH = { 0, 0, 0 };
        string[] tbIds = { "done", "problem", "plan" };
        for (int i = 0; i < 3; i++)
        {
            string fieldKey = App.FieldKeys[i];
            string val = App.GetField(draft, fieldKey);
            float fieldH = 12 + rows[i] * 21.5f + 12;
            float cardH = 16 + 20 + 9 + fieldH + 6 + 14 + 14;
            RectangleF card = new RectangleF(x, y, w, cardH);
            Ui.Card(g, pal, card, 20, true);

            float cy = y + 16;
            Ico.Field(g, i, x + 17 + 8, cy + 10, 0.9f);
            Ui.Line1(g, App.FieldTitles[i], 13.5f, true, pal.Fg, x + 17 + 24, cy, 200, 20, StringAlignment.Near, false);
            cy += 20 + 9;

            RectangleF fr = new RectangleF(x + 17, cy, w - 34, fieldH);
            Ui.FillRound(g, pal.Field, fr, 13);
            Spec(tbIds[i], fr.X, fr.Y, fr.Width, fr.Height, 13, 11, App.FieldPlaceholders[i], 14f, useSerif);
            cy += fieldH + 6;
            Ui.Line1(g, App.Words(val) + " 字", 10.5f, false, pal.Fg3, x + 17, cy, w - 34, 14, StringAlignment.Far, false);
            y += cardH + 14;
        }

        // AI 按钮
        y += 2;
        Button(g, x, y, w, 46, "AI 优化建议", "cta", "ai", null, true, 15f);
        y += 46 + 12;
        string tip = "内容自动保存在本机 · " + (AiClient.Ready() ? "" : "未配置 API Key，当前使用本地规则建议");
        Ui.Line1(g, tip, 11.5f, false, pal.Fg3, x, y, w, 18, StringAlignment.Center, false);
        y += 18;
        contentH = y + 130;
    }

    void DrawBlockquote(Graphics g, ref float y, float x, float w, int idx, string text, bool serif)
    {
        bool blank = string.IsNullOrEmpty(text.Trim());
        List<RLine> lines;
        float bodyH;
        if (blank)
        {
            lines = Ui.Layout(g, "（未填写）", 14f, false, pal.Fg3, w - 34, serif, false, null, false);
            bodyH = lines.Count * 24f;
        }
        else
        {
            lines = null;
            bodyH = Ui.TextH(g, text, 14f, false, w - 34, 24.2f, serif, false);
        }
        float cardH = 16 + 20 + 9 + bodyH + 16;
        RectangleF card = new RectangleF(x, y, w, cardH);
        Ui.Card(g, pal, card, 20, true);
        float cy = y + 16;
        Ico.Field(g, idx, x + 17 + 8, cy + 10, 0.9f);
        Ui.Line1(g, App.FieldTitles[idx], 13f, true, pal.Fg, x + 17 + 24, cy, 200, 20, StringAlignment.Near, false);
        cy += 20 + 9;
        if (blank) Ui.DrawLines(g, lines, x + 17, cy, 24f);
        else Ui.Text(g, text, 14f, false, pal.Fg2, x + 17, cy, w - 34, 24.2f, serif);
        y += cardH + 14;
    }

    void DrawDetail(Graphics g, float W, float colX, float colW)
    {
        EntryItem e = App.GetEntry(cursor);
        if (App.IsEmpty(e)) { DrawHome(g, W, colX, colW); return; }
        float x = colX + 20, w = colW - 40;
        float y = 8 + 14;

        IconButton(g, x, y, "back", 0, null);
        Ui.Circle(g, pal.Card, x + 18, y + 18, 17);
        Ico.Back(g, pal.Fg, x + 19, y + 18, 1f);
        float editW = 64, delW = 36;
        Button(g, x + w - editW, y, editW, 36, "编辑", "primary", "edit", e.date, false, 13.5f);
        float dx = x + w - editW - 8 - delW;
        Ui.Circle(g, pal.Card, dx + 18, y + 18, 17);
        Ico.Trash(g, pal.Fg, dx + 18, y + 18, 0.95f);
        Hot(dx, y, 36, 36, "askdelete", e.date);
        y += 36 + 12;

        DateTime d = App.ParseKey(e.date);
        bool isToday = e.date == App.TodayKey();
        Ui.Line1(g, App.CnDate(d), 24f, true, pal.Fg, x, y, w, 34, StringAlignment.Near, false);
        y += 34 + 4;
        int words = App.Words(e.done) + App.Words(e.problem) + App.Words(e.planText);
        string meta = App.Weekday(e.date) + (isToday ? " · 今天" : "") + " · " + words + " 字" + (e.backfill ? " · 补记" : "");
        Ui.Line1(g, meta, 13f, false, pal.Fg2, x, y, w, 20, StringAlignment.Near, false);
        y += 20 + 14;

        DrawBlockquote(g, ref y, x, w, 0, e.done, useSerif);
        DrawBlockquote(g, ref y, x, w, 1, e.problem, useSerif);
        DrawBlockquote(g, ref y, x, w, 2, e.planText, useSerif);

        y += 2;
        Button(g, x, y, w, 46, "让 AI 看看这天", "soft", "ai", null, true, 15f);
        y += 46;
        contentH = y + 120;
    }
}

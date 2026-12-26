// 日省 · 单日视图（每屏都是那一天）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

partial class Canvas
{
    float DrawDayTodos(Graphics g, float x, float y, float w)
    {
        string today = App.TodayKey();
        List<OpenItem> items = App.OpenItemsFor(today);
        if (items.Count == 0)
        {
            float h0 = 62;
            RectangleF r = new RectangleF(x, y, w, h0);
            Ui.FillRound(g, pal.Card, r, 20);
            Ui.StrokeRoundDashed(g, pal.Stroke, r, 20, 1.4f, 5f);
            Ui.FillRound(g, pal.Accent, new RectangleF(x + 16, y + 18, 26, 26), 9);
            Ico.Plus(g, Color.White, x + 29, y + 31, 6, 2f);
            Ui.Line1(g, "加一条待办", 13.5f, true, pal.Fg, x + 53, y + 12, 200, 20, StringAlignment.Near, false);
            Ui.Line1(g, "写下今天还没做的事", 11.5f, false, pal.Fg3, x + 53, y + 32, 200, 18, StringAlignment.Near, false);
            Hot(x, y, w, h0, "edit", today);
            return h0;
        }
        int shown = dayExpand ? items.Count : Math.Min(2, items.Count);
        int hidden = Math.Max(0, items.Count - 2);
        float padTop = 15, padX = 17;
        float h = padTop + 24 + shown * 42 + (hidden > 0 ? 26 : 0) + 8;
        RectangleF cr = new RectangleF(x, y, w, h);
        Ui.Card(g, pal, cr, 20, true);
        float cy = y + padTop;
        Ui.Line1(g, "待办", 14f, true, pal.Fg, x + padX, cy, 60, 24, StringAlignment.Near, false);
        float tw = Ui.Measure(g, "待办", Ui.Font(14f, true, false));
        Ui.Line1(g, items.Count + " 条", 11f, true, pal.Fg3, x + padX + tw + 8, cy, 60, 24, StringAlignment.Near, false);
        Ui.Line1(g, "＋ 添加", 12f, true, pal.Accent, x + padX, cy, w - padX * 2, 24, StringAlignment.Far, false);
        Hot(x + w - padX - 48, cy, 48, 24, "edit", today);
        cy += 24;
        for (int i = 0; i < shown; i++)
        {
            if (i > 0) Ui.Line(g, pal.Stroke, x + padX, cy, x + w - padX, cy, 1f);
            DrawTodoLine(g, x + padX, cy, w - padX * 2, 42, items[i], false);
            cy += 42;
        }
        if (hidden > 0)
        {
            string mt = dayExpand ? "收起" : "展开剩余 " + hidden + " 条";
            Ui.Line1(g, mt, 12f, false, pal.Fg3, x + padX, cy, 200, 26, StringAlignment.Near, false);
            Hot(x + padX, cy, w - padX * 2, 26, "expandtodos", null, "day");
            cy += 26;
        }
        return h;
    }

    float DrawDaySlide(Graphics g, float x, float w, float y, string dateKey)
    {
        bool isToday = dateKey == App.TodayKey();
        EntryItem e = App.GetEntry(dateKey);
        bool has = !App.IsEmpty(e);

        if (isToday)
        {
            y += DrawDayTodos(g, x, y, w) + 14;
        }
        y += DrawFortuneCard(g, x, y, w, dateKey) + 14;
        if (isToday)
        {
            foreach (CountdownItem ev in App.CdList())
            {
                if (!ev.pin) continue;
                y += DrawCountdownCard(g, x, y, w, ev, dateKey) + 14;
            }
        }
        if (has)
        {
            DrawBlockquote(g, ref y, x, w, 0, e.done, useSerif);
            DrawBlockquote(g, ref y, x, w, 1, e.problem, useSerif);
            DrawBlockquote(g, ref y, x, w, 2, e.planText, useSerif);
            y += 2;
            float bw = (w - 10) / 2f;
            Button(g, x, y, bw, 46, "看看这天", "soft", "ai", null, true, 14.5f);
            Button(g, x + bw + 10, y, bw, 46, "编辑", "primary", "edit", dateKey, false, 14.5f);
            y += 46 + 26;
            Ui.Line(g, pal.Stroke, x, y, x + w, y, 1f);
            y += 1 + 14;
            Ui.Line1(g, "删除这天的总结", 12.5f, false, pal.Fg3, x, y, w, 22, StringAlignment.Center, false);
            Hot(x, y, w, 22, "askdelete", dateKey);
            y += 22 + 6;
        }
        else
        {
            float h = 38 + 22 + 18 + 46 + 38;
            RectangleF r = new RectangleF(x, y, w, h);
            Ui.Card(g, pal, r, 20, true);
            Ui.Line1(g, isToday ? "今天还没写总结" : "这天还没有总结", 13.5f, false, pal.Fg3, x, y + 38, w, 22, StringAlignment.Center, false);
            float bw2 = 156;
            Button(g, x + (w - bw2) / 2f, y + 38 + 22 + 18, bw2, 46, isToday ? "写今天的总结" : "补记这天", "primary", "edit", dateKey, false, 14.5f);
            y += h;
        }
        y += 22;
        Ui.Line1(g, "← 左右滑动查看其他日期 →", 11f, false, Ui.Alpha(170, pal.Fg3), x, y, w, 16, StringAlignment.Center, false);
        y += 16 + 46;
        return y;
    }

    void DrawDay(Graphics g, float W, float H, float colX, float colW)
    {
        float x = colX + 20, w = colW - 40;
        hitTarget = hots;
        htx = 0; hty = 0;

        // 固定顶栏
        float topBottom = TopBarHome(g, colX, colW, 8, true);
        headH = topBottom - 8;

        // 当天页内容
        GraphicsState dst = g.Save();
        g.SetClip(new RectangleF(0, headH, W, H - headH));
        g.TranslateTransform(daySlideDx, headH - scrollY);
        htx = daySlideDx; hty = headH - scrollY;
        float contentBottom = DrawDaySlide(g, x, w, 4, cursor);
        g.Restore(dst);
        contentH = contentBottom;
        maxScroll = Math.Max(0, contentH - (H - headH) + 4);
        if (scrollY > maxScroll) scrollY = maxScroll;
        DrawScrollbar(g, W - 7, headH + 4, H - headH - 8, contentH, H - headH, scrollY, Color.FromArgb(60, 120, 125, 140));

        htx = 0; hty = 0;
        // 左右箭头
        float cy = headH + (H - headH) / 2f - 24;
        float lx = colX + 4;
        Ui.Circle(g, pal.Card2, lx + 15, cy, 15);
        Ui.Ring(g, pal.Stroke, lx + 15, cy, 15, 1f);
        Ico.Chev(g, pal.Fg2, lx + 15, cy, 0.9f, true);
        Hot(lx, cy - 15, 30, 30, "prevday");

        bool canNext = cursor != App.TodayKey();
        float rx = colX + colW - 4 - 30;
        if (canNext)
        {
            Ui.Circle(g, pal.Card2, rx + 15, cy, 15);
            Ui.Ring(g, pal.Stroke, rx + 15, cy, 15, 1f);
            Ico.Chev(g, pal.Fg2, rx + 15, cy, 0.9f, false);
            Hot(rx, cy - 15, 30, 30, "nextday");
        }
        else
        {
            Ui.Circle(g, Ui.Alpha(70, pal.Card2), rx + 15, cy, 15);
            Ico.Chev(g, Ui.Alpha(60, pal.Fg2), rx + 15, cy, 0.9f, false);
        }

        // 回到今天
        if (canNext)
        {
            float bw = 88, bh = 32;
            float bx = colX + colW - 20 - bw, by = H - 24 - bh;
            Ui.Shadow(g, new RectangleF(bx, by, bw, bh), 16, pal.Dark);
            Ui.FillRound(g, pal.Card, new RectangleF(bx, by, bw, bh), 16);
            Ui.StrokeRound(g, pal.Stroke, new RectangleF(bx, by, bw, bh), 16, 1f);
            Ui.Line1(g, "回到今天", 12f, true, pal.Fg2, bx, by, bw, bh, StringAlignment.Center, false);
            Hot(bx, by, bw, bh, "gotoday");
        }
    }
}

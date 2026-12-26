// 日省 · 首页（总结流）
using System;
using System.Collections.Generic;
using System.Drawing;

partial class Canvas
{
    void DrawTodoLine(Graphics g, float x, float y, float w, float h, OpenItem it, bool extra)
    {
        bool done = it.doneDate != null;
        CheckBox(g, x, y + (h - 19) / 2f, 19, done);
        float tx = x + 19 + 10;
        float warnW = it.warnDays >= 2 && !done ? 52 : 0;
        string label = Ui.Ellipsis(g, it.text, 13.5f, false, w - 29 - warnW, false);
        bool strike = false;
        Ui.Line1(g, label, 13.5f, false, done ? pal.Fg3 : pal.Fg, tx, y, w - 29 - warnW, h, StringAlignment.Near, false);
        if (strike)
        {
            float tw = Ui.Measure(g, label, Ui.Font(13.5f, false, false));
            Ui.Line(g, pal.Fg3, tx, y + h / 2f + 0.5f, tx + tw, y + h / 2f + 0.5f, 1f);
        }
        if (warnW > 0)
            Ui.Line1(g, it.warnDays + " 天", 10.5f, true, pal.Warn, x + w - warnW, y, warnW - 2, h, StringAlignment.Far, false);
        string act = it.kind == "todo" ? "toggletodo" : "toggleplan";
        Hot(x, y, w, h, act, it.id, it.kind == "plan" ? it.from : null);
    }

    float DrawTodayCard(Graphics g, float x, float y, float w)
    {
        string today = App.TodayKey();
        bool hasToday = !App.IsEmpty(App.GetEntry(today));
        List<OpenItem> items = App.OpenItemsFor(today);
        int openCount = items.Count;
        int shown = homeExpand ? openCount : Math.Min(2, openCount);
        int hidden = Math.Max(0, openCount - 2);
        float padTop = 15, padX = 17;
        float h = padTop + 24 + shown * 42 + (hidden > 0 ? 26 : 0) + 13;
        RectangleF r = new RectangleF(x, y, w, h);
        Ui.Card(g, pal, r, 20, true);
        if (!hasToday) Hot(x, y, w, h, "new");

        float cy = y + padTop;
        string title = hasToday ? "今日待办" : "今天还没写总结";
        Ui.Line1(g, title, 14.5f, true, pal.Fg, x + padX, cy, 200, 24, StringAlignment.Near, false);
        float tw = Ui.Measure(g, title, Ui.Font(14.5f, true, false));
        if (openCount > 0) Ui.Line1(g, openCount + " 条", 11f, true, pal.Fg3, x + padX + tw + 8, cy, 60, 24, StringAlignment.Near, false);
        if (!hasToday) Ui.Line1(g, "写总结 ›", 12.5f, true, pal.Accent, x + padX, cy, w - padX * 2, 24, StringAlignment.Far, false);
        cy += 24;
        for (int i = 0; i < shown; i++)
        {
            if (i > 0) Ui.Line(g, pal.Stroke, x + padX, cy, x + w - padX, cy, 1f);
            DrawTodoLine(g, x + padX, cy, w - padX * 2, 42, items[i], false);
            cy += 42;
        }
        if (hidden > 0)
        {
            string mt = homeExpand ? "收起" : "展开剩余 " + hidden + " 条";
            Ui.Line1(g, mt, 12f, false, pal.Fg3, x + padX, cy, 200, 26, StringAlignment.Near, false);
            Hot(x + padX, cy, w - padX * 2, 26, "expandtodos", null, "home");
            cy += 26;
        }
        return h;
    }

    void DrawHome(Graphics g, float W, float colX, float colW)
    {
        float x = colX + 20, w = colW - 40;
        float y = 8;
        y = TopBarHome(g, colX, colW, y, false);
        string today = App.TodayKey();
        bool hasToday = !App.IsEmpty(App.GetEntry(today));
        int openCount = App.OpenItemsFor(today).Count;
        if (!hasToday || openCount > 0)
        {
            y += DrawTodayCard(g, x, y, w) + 16;
        }
        y += DrawFortuneCard(g, x, y, w, today) + 14;

        List<EntryItem> list = App.AllEntriesDesc();
        for (int i = 0; i < list.Count; i++)
        {
            y += DrawEntryCard(g, x, y, w, list[i], null, true) + 12;
        }
        if (list.Count == 0)
        {
            EmptyState(g, x, y + 40, w, "还没有任何记录", "点右下角的 ＋ 写下第一篇");
            y += 40 + 48 + 20;
        }
        contentH = y + 130;
    }
}

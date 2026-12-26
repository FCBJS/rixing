// 日省 · 设置（目录 + 子页）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

partial class Canvas
{
    static readonly string[] SetKeys = { "appearance", "remind", "ai", "fortune", "data", "about" };
    static readonly string[] SetTitles = { "外观", "提醒", "AI 优化建议", "每日运势", "数据与备份", "关于" };

    void SetSubHeader(Graphics g, float x, float y, float w, string title)
    {
        IconButton(g, x, y, "back", 0, null);
        Ui.Circle(g, pal.Card, x + 18, y + 18, 17);
        Ico.Back(g, pal.Fg, x + 19, y + 18, 1f);
        Ui.Line1(g, title, 20f, true, pal.Fg, x + 46, y, w - 46, 36, StringAlignment.Near, false);
    }

    void Slider(Graphics g, float x, float y, float w, float val01, string act)
    {
        val01 = Math.Max(0, Math.Min(1, val01));
        Ui.FillRound(g, Color.FromArgb(42, pal.Fg), new RectangleF(x, y + 12, w, 4), 2);
        if (val01 > 0) Ui.FillRound(g, pal.Accent, new RectangleF(x, y + 12, Math.Max(4, val01 * w), 4), 2);
        float tx = x + val01 * w;
        Ui.Circle(g, Color.FromArgb(40, 0, 0, 0), tx, y + 15.5f, 10.5f);
        Ui.Circle(g, pal.Accent, tx, y + 14, 9.5f);
        Hot(x - 6, y, w + 12, 28, act);
    }

    float SetRowText(Graphics g, float x, float y, float w, string k, string small)
    {
        Ui.Line1(g, k, 14f, true, pal.Fg, x, y, w, 20, StringAlignment.Near, false);
        if (!string.IsNullOrEmpty(small))
        {
            Ui.Line1(g, small, 11f, false, pal.Fg3, x, y + 21, w, 16, StringAlignment.Near, false);
            return 40;
        }
        return 22;
    }

    void DrawSettings(Graphics g, float W, float colX, float colW)
    {
        if (setSub == null) { DrawSettingsDir(g, W, colX, colW); return; }
        float x = colX + 20, w = colW - 40;
        float y = 8 + 14;
        string title = "设置";
        for (int i = 0; i < SetKeys.Length; i++) if (SetKeys[i] == setSub) title = SetTitles[i];
        SetSubHeader(g, x, y, w, title);
        y += 36 + 12;

        if (setSub == "appearance") y = DrawSetAppearance(g, x, y, w);
        else if (setSub == "remind") y = DrawSetRemind(g, x, y, w);
        else if (setSub == "ai") y = DrawSetAi(g, x, y, w);
        else if (setSub == "fortune") y = DrawSetFortune(g, x, y, w);
        else if (setSub == "data") y = DrawSetData(g, x, y, w);
        else if (setSub == "about") y = DrawSetAbout(g, x, y, w);
        contentH = y + 130;
    }

    void DrawSettingsDir(Graphics g, float W, float colX, float colW)
    {
        float x = colX + 20, w = colW - 40;
        float y = 8 + 14;
        IconButton(g, x, y + 2, "back", 0, null);
        Ui.Circle(g, pal.Card, x + 18, y + 20, 17);
        Ico.Back(g, pal.Fg, x + 19, y + 20, 1f);
        Ui.Line1(g, "设置", 23f, true, pal.Fg, x + 46, y - 2, 200, 34, StringAlignment.Near, false);
        Ui.Line1(g, "点进去再改，入口永远只有几行", 13f, false, pal.Fg2, x + 46, y + 32, w - 46, 20, StringAlignment.Near, false);
        y += 34 + 5 + 20 + 18;

        int n = App.CountEntries();
        string[] vals = {
            (App.Config.font == "serif" ? "衬线" : "无衬线") + (App.Config.bgFile != null ? " · 自定义背景" : ""),
            App.Config.remind.on ? App.Config.remind.at + " · 已开" : "已关闭",
            !App.Config.ai.on ? "已关闭" : (!string.IsNullOrEmpty(App.Config.ai.apiKey) ? "已配置" : "未填 Key"),
            "种子 " + App.Slice(App.Config.fortuneSeed ?? "", 8),
            n + " 天记录",
            App.Version
        };
        float rowH = 52;
        float cardH = rowH * 6;
        RectangleF card = new RectangleF(x, y, w, cardH);
        Ui.Card(g, pal, card, 20, true);
        for (int i = 0; i < 6; i++)
        {
            float ry = y + i * rowH;
            if (i > 0) Ui.Line(g, pal.Stroke, x + 16, ry, x + w - 16, ry, 1f);
            Ui.Line1(g, SetTitles[i], 14.5f, true, pal.Fg, x + 17, ry, 160, rowH, StringAlignment.Near, false);
            Ui.Line1(g, vals[i], 12f, false, pal.Fg3, x + 150, ry, w - 150 - 36, rowH, StringAlignment.Far, false);
            Ico.Chev(g, pal.Fg3, x + w - 20, ry + rowH / 2f, 0.9f, false);
            Hot(x, ry, w, rowH, "gosub", SetKeys[i]);
        }
        y += cardH + 12;
        Ui.Line1(g, "日省 · Windows 原生版 · 数据永不离开你的设备", 11.5f, false, pal.Fg3, x, y, w, 18, StringAlignment.Center, false);
        contentH = y + 18 + 130;
    }

    float DrawSetAppearance(Graphics g, float x, float y, float w)
    {
        float padX = 18, padTop = 17;
        float cardH = 17 + 24 + 14 + 132 + 12 + 42 + 14 + 46 + 46 + 46 + 17;
        RectangleF r = new RectangleF(x, y, w, cardH);
        Ui.Card(g, pal, r, 20, true);
        float cx = x + padX, cy = y + padTop;
        float iw = w - padX * 2;

        // 标题 + 状态
        Ui.Line1(g, "背景照片", 15f, true, pal.Fg, cx, cy, 140, 24, StringAlignment.Near, false);
        bool hasBg = App.Config.bgFile != null;
        if (hasBg)
        {
            string pt = "已启用";
            float pw = Ui.Measure(g, pt, Ui.Font(11f, true, false)) + 20;
            Ui.FillRound(g, pal.AccentSoft, new RectangleF(x + w - padX - pw, cy + 1, pw, 22), 11);
            Ui.Line1(g, pt, 11f, true, pal.Accent, x + w - padX - pw, cy + 1, pw, 22, StringAlignment.Center, false);
        }
        else
        {
            Ui.Line1(g, "未设置", 12.5f, false, pal.Fg3, cx, cy, iw, 24, StringAlignment.Far, false);
        }
        cy += 24 + 14;

        // 预览
        RectangleF pv = new RectangleF(cx, cy, iw, 132);
        using (GraphicsPath clip = Ui.RoundRect(pv, 16))
        {
            GraphicsState st = g.Save();
            g.SetClip(clip, CombineMode.Intersect);
            if (hasBg && bgOriginal != null)
            {
                float sc = Math.Max(pv.Width / bgOriginal.Width, pv.Height / bgOriginal.Height);
                float dw = bgOriginal.Width * sc, dh = bgOriginal.Height * sc;
                g.DrawImage(bgOriginal, new RectangleF(pv.X + (pv.Width - dw) / 2f, pv.Y + (pv.Height - dh) / 2f, dw, dh));
                int alpha = (int)(App.Config.dim * 255);
                if (alpha > 0) using (SolidBrush vb = new SolidBrush(Color.FromArgb(alpha, 8, 10, 15))) g.FillRectangle(vb, pv);
            }
            else
            {
                using (LinearGradientBrush br = new LinearGradientBrush(pv, Color.FromArgb(238, 243, 251), Color.FromArgb(247, 241, 236), 68f))
                {
                    ColorBlend cb = new ColorBlend();
                    cb.Colors = new Color[] { Color.FromArgb(238, 243, 251), Color.FromArgb(228, 235, 247), Color.FromArgb(239, 233, 246), Color.FromArgb(247, 241, 236) };
                    cb.Positions = new float[] { 0f, 0.38f, 0.72f, 1f };
                    br.InterpolationColors = cb;
                    g.FillRectangle(br, pv);
                }
            }
            g.Restore(st);
        }
        Ui.StrokeRound(g, pal.Stroke, pv, 16, 1f);
        cy += 132 + 12;

        // 选图 / 移除
        if (hasBg)
        {
            float bw = (iw - 10) * 0.62f;
            Button(g, cx, cy, bw, 42, "从相册选择", "soft", "pickbg", null, false, 13.5f);
            Button(g, cx + bw + 10, cy, iw - bw - 10, 42, "移除", "ghost", "clearbg", null, false, 13.5f);
        }
        else
        {
            Button(g, cx, cy, iw, 42, "从相册选择", "soft", "pickbg", null, false, 13.5f);
        }
        cy += 42 + 14;

        // 遮罩浓度
        float sw = 132;
        float sx = cx + iw - sw;
        SetRowText(g, cx, cy + 3, iw - sw - 14, "遮罩浓度", "保证文字可读");
        Slider(g, sx, cy + 8, sw, (float)(App.Config.dim / 0.80), "slider:dim");
        cy += 46;
        Ui.Line(g, pal.Stroke, cx, cy, cx + iw, cy, 1f);
        cy += 6;
        SetRowText(g, cx, cy + 3, iw - sw - 14, "背景模糊", null);
        Slider(g, sx, cy + 9, sw, App.Config.blur / 20f, "slider:blur");
        cy += 46;
        Ui.Line(g, pal.Stroke, cx, cy, cx + iw, cy, 1f);
        cy += 6;
        Ui.Line1(g, "正文字体", 14f, true, pal.Fg, cx, cy, 120, 34, StringAlignment.Near, false);
        float fb1 = 68, fb2 = 68;
        Button(g, cx + iw - fb1 - fb2 - 6, cy + 1, fb1, 32, "无衬线", App.Config.font == "sans" ? "primary" : "ghost", "font", "sans", false, 12.5f);
        Button(g, cx + iw - fb2, cy + 1, fb2, 32, "衬线", App.Config.font == "serif" ? "primary" : "ghost", "font", "serif", false, 12.5f);
        return y + cardH + 14;
    }

    float DrawSetRemind(Graphics g, float x, float y, float w)
    {
        float cardH = 17 + 52 + 17;
        RectangleF r = new RectangleF(x, y, w, cardH);
        Ui.Card(g, pal, r, 20, true);
        float cx = x + 18, iw = w - 36, cy = y + 17;
        SetRowText(g, cx, cy + 8, iw - 150, "每晚提醒", "到点在这台电脑上提醒你");
        float swx = x + w - 18 - 50;
        Switch(g, swx, cy + 11, App.Config.remind.on);
        Hot(swx - 4, cy + 7, 58, 38, "toggleremind");
        float tw = 76;
        RectangleF tr = new RectangleF(swx - 9 - tw, cy + 6, tw, 38);
        Ui.FillRound(g, pal.Field, tr, 11);
        Spec("remind", tr.X, tr.Y, tr.Width, tr.Height, 10, 0, "21:30", 13.5f, false);
        y += cardH + 12;
        Ui.Line1(g, "到点只在这台电脑上提醒，不联网。", 11.5f, false, pal.Fg3, x, y, w, 18, StringAlignment.Center, false);
        return y + 18 + 14;
    }

    float DrawSetAi(Graphics g, float x, float y, float w)
    {
        float padX = 18, padTop = 17;
        float cx = x + padX, iw = w - padX * 2;
        // 先算高度
        float noteH = Ui.TextH(g, "不配置也能用——会回落到本地规则引擎，完全离线、零成本。", 11.5f, false, iw, 18, false, false);
        float cardH = padTop + 24 + 6 + noteH + 8 + 3 * 48 + 12 + 40 + 10 + 36 + padTop;
        RectangleF r = new RectangleF(x, y, w, cardH);
        Ui.Card(g, pal, r, 20, true);
        float cy = y + padTop;
        Ui.Line1(g, "启用", 15f, true, pal.Fg, cx, cy, 100, 24, StringAlignment.Near, false);
        float swx = x + w - padX - 50;
        Switch(g, swx, cy - 3, App.Config.ai.on);
        Hot(swx - 4, cy - 7, 58, 38, "toggleai");
        cy += 24 + 6;
        cy += Ui.Text(g, "不配置也能用——会回落到本地规则引擎，完全离线、零成本。", 11.5f, false, pal.Fg3, cx, cy, iw, 18, false);
        cy += 8;
        string[] labels = { "接口地址", "API Key", "模型" };
        string[] ph = { "https://api.deepseek.com/v1", "sk-...", "deepseek-chat" };
        string[] ids = { "aibase", "aikey", "aimodel" };
        for (int i = 0; i < 3; i++)
        {
            Ui.Line1(g, labels[i], 12.5f, false, pal.Fg2, cx, cy, 74, 40, StringAlignment.Near, false);
            RectangleF br = new RectangleF(cx + 78, cy + 2, iw - 78, 36);
            Ui.FillRound(g, pal.Card2, br, 11);
            Ui.StrokeRound(g, pal.Stroke, br, 11, 1f);
            Spec(ids[i], br.X, br.Y, br.Width, br.Height, 11, 0, ph[i], 13.5f, false);
            cy += 48;
        }
        cy += 2;
        float bw1 = (iw - 10) * 0.62f;
        Button(g, cx, cy, bw1, 40, "测试连接", "soft", "testai", null, false, 13.5f);
        Button(g, cx + bw1 + 10, cy, iw - bw1 - 10, 40, "保存", "ghost", "saveai", null, false, 13.5f);
        cy += 40 + 10;
        cy += Ui.Text(g, "Key 只保存在这台电脑的应用数据目录里，不会上传到任何第三方。", 11.5f, false, pal.Fg3, cx, cy, iw, 18, false);
        return y + cardH + 14;
    }

    float DrawSetFortune(Graphics g, float x, float y, float w)
    {
        float padX = 18, padTop = 17;
        float cx = x + padX, iw = w - padX * 2;
        string para = "运势由「种子 + 日期」算出。换个种子，你看到的运势就跟着换；同一种子每天的结果固定。每台电脑首次打开会自动分配一个随机种子，所以本来就和别人不一样。";
        float paraH = Ui.TextH(g, para, 11.5f, false, iw, 19, false, false);
        string tip = "改成你的名字或生日，运势就是「你的」了。留空会重新随机。";
        float tipH = Ui.TextH(g, tip, 11.5f, false, iw, 18, false, false);
        float cardH = padTop + paraH + 12 + 40 + 12 + 40 + 10 + tipH + padTop;
        RectangleF r = new RectangleF(x, y, w, cardH);
        Ui.Card(g, pal, r, 20, true);
        float cy = y + padTop;
        cy += Ui.Text(g, para, 11.5f, false, pal.Fg3, cx, cy, iw, 19, false) + 12;
        Ui.Line1(g, "种子", 12.5f, false, pal.Fg2, cx, cy, 50, 40, StringAlignment.Near, false);
        RectangleF br = new RectangleF(cx + 50, cy + 2, iw - 50, 36);
        Ui.FillRound(g, pal.Card2, br, 11);
        Ui.StrokeRound(g, pal.Stroke, br, 11, 1f);
        Spec("seed", br.X, br.Y, br.Width, br.Height, 11, 0, "名字 / 生日 / 任意字", 13.5f, false);
        cy += 40 + 12;
        float bw1 = (iw - 10) * 0.62f;
        Button(g, cx, cy, bw1, 40, "随机换一个", "soft", "rerollseed", null, false, 13.5f);
        Button(g, cx + bw1 + 10, cy, iw - bw1 - 10, 40, "保存", "ghost", "saveseed", null, false, 13.5f);
        cy += 40 + 10;
        cy += Ui.Text(g, tip, 11.5f, false, pal.Fg3, cx, cy, iw, 18, false);
        return y + cardH + 14;
    }

    float DrawSetData(Graphics g, float x, float y, float w)
    {
        // 统计
        float h1 = 17 + 3 * 38 + 17;
        Ui.Card(g, pal, new RectangleF(x, y, w, h1), 20, true);
        string[][] rows = {
            new string[] { "总结记录", App.CountEntries() + " 天" },
            new string[] { "待办", App.Data.todos.Count + " 条" },
            new string[] { "倒计时", App.Data.countdowns.Count + " 个" }
        };
        for (int i = 0; i < 3; i++)
        {
            float ry = y + 17 + i * 38;
            if (i > 0) Ui.Line(g, pal.Stroke, x + 18, ry, x + w - 18, ry, 1f);
            Ui.Line1(g, rows[i][0], 14f, true, pal.Fg, x + 18, ry, 150, 38, StringAlignment.Near, false);
            Ui.Line1(g, rows[i][1], 12.5f, false, pal.Fg3, x + 18, ry, w - 36, 38, StringAlignment.Far, false);
        }
        y += h1 + 14;

        // 备份
        float cx = x + 18, iw = w - 36;
        string note = "数据只保存在这台电脑上。换电脑或重装系统前，务必先导出备份。";
        float noteH = Ui.TextH(g, note, 11.5f, false, iw, 18, false, false);
        float h2 = 17 + 24 + 6 + noteH + 12 + 42 + 10 + 42 + 17;
        Ui.Card(g, pal, new RectangleF(x, y, w, h2), 20, true);
        float cy = y + 17;
        Ui.Line1(g, "备份", 15f, true, pal.Fg, cx, cy, 120, 24, StringAlignment.Near, false);
        cy += 24 + 6;
        cy += Ui.Text(g, note, 11.5f, false, pal.Fg3, cx, cy, iw, 18, false) + 12;
        float bw = (iw - 10) / 2f;
        Button(g, cx, cy, bw, 42, "导出 JSON", "soft", "exportjson", null, false, 13.5f);
        Button(g, cx + bw + 10, cy, bw, 42, "导出 Markdown", "soft", "exportmd", null, false, 13.5f);
        cy += 42 + 10;
        Button(g, cx, cy, iw, 42, "从 JSON 恢复", "ghost", "import", null, false, 13.5f);
        y += h2 + 14;

        Button(g, x, y, w, 46, "清空全部数据", "danger", "reset", null, false, 14f);
        y += 46;
        return y;
    }

    float DrawSetAbout(Graphics g, float x, float y, float w)
    {
        float h1 = 17 + 3 * 46 + 17;
        Ui.Card(g, pal, new RectangleF(x, y, w, h1), 20, true);
        string[] keys = { "版本", "检查更新", "数据位置" };
        string[] smalls = { null, "当前已是最新版本时点这里没变化", null };
        for (int i = 0; i < 3; i++)
        {
            float ry = y + 17 + i * 46;
            if (i > 0) Ui.Line(g, pal.Stroke, x + 18, ry, x + w - 18, ry, 1f);
            Ui.Line1(g, keys[i], 14f, true, pal.Fg, x + 18, ry + (smalls[i] == null ? 0 : 3), 160, smalls[i] == null ? 46 : 20, StringAlignment.Near, false);
            if (smalls[i] != null) Ui.Line1(g, smalls[i], 10.5f, false, pal.Fg3, x + 18, ry + 23, 220, 16, StringAlignment.Near, false);
        }
        Ui.Line1(g, App.Version, 12.5f, false, pal.Fg3, x + 18, y + 17, w - 36, 46, StringAlignment.Far, false);
        Button(g, x + w - 18 - 76, y + 17 + 46 + 7, 76, 32, "立即检查", "soft", "checkupdate", null, false, 12.5f);
        Button(g, x + w - 18 - 76, y + 17 + 46 * 2 + 7, 76, 32, "打开目录", "soft", "openfolder", null, false, 12.5f);
        y += h1 + 12;
        Ui.Line1(g, "日省 · Windows 原生版 · 数据永不离开你的设备", 11.5f, false, pal.Fg3, x, y, w, 18, StringAlignment.Center, false);
        return y + 18 + 14;
    }
}

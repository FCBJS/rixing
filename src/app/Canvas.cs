// 日省 · 画布核心：自绘渲染循环、滚动、命中测试、原生输入控件叠加
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Hit
{
    public RectangleF R;
    public string Act;
    public string Id;
    public string Extra;
}

partial class Canvas : Control
{
    // ---------- 页面状态 ----------
    string route = "home";
    readonly List<string> stack = new List<string>();
    string cursor = App.TodayKey();
    DateTime viewMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
    string query = "";
    EntryItem draft;
    bool showDonePlans, homeExpand, dayExpand;
    float daySlideDx;
    bool dayDragging;
    bool dayDragAxisX;
    float dayDragStartX, dayDragStartY;
    string statRange = "week";
    string setSub;
    string aiOut = "";
    bool aiBusy;
    float slideAnim;   // 单日视图翻页动画：-1 / 0 / 1

    // ---------- 覆盖层状态 ----------
    bool drawerOpen;
    float drawerScroll, drawerMax;
    string sheet;                 // null | ai-short | ai-loading | ai-result | cd-detail | cd-form
    AiResult aiResult;
    string cdDetailId;
    string cdFormId;
    bool cdFormPin = true;
    float sheetScroll, sheetMax;

    // ---------- 彩蛋 ----------
    bool loveOn;
    readonly List<LoveHeart> hearts = new List<LoveHeart>();
    class LoveHeart { public float x, y, s, vy, sway, amp, rot, vr, a; public Color c; }

    // ---------- 滚动 ----------
    float scrollY, maxScroll, contentH;
    bool inDay;            // 是否单日视图（固定顶栏）
    float headH;           // 单日视图顶栏高度

    // ---------- 命中区 ----------
    readonly List<Hit> hots = new List<Hit>();
    List<Hit> hitTarget;
    float htx, hty;
    Hit sliderDrag;

    // ---------- 调色板 / 背景 ----------
    Palette pal = Ui.MakePalette(false);
    bool isDark;
    bool useSerif;
    Bitmap bgOriginal, bgBlurred;
    string bgCacheKey;
    double bgLum = 0.65;
    int bgDimPx;

    // ---------- 输入控件 ----------
    class InputSpec
    {
        public string Id;
        public RectangleF R;
        public float PadX, PadY;
        public string Placeholder;
    }
    readonly List<InputSpec> inputSpecs = new List<InputSpec>();
    readonly Dictionary<string, Control> inputs = new Dictionary<string, Control>();
    readonly Dictionary<string, Label> phLabels = new Dictionary<string, Label>();
    readonly Dictionary<string, float> inputPx = new Dictionary<string, float>();
    readonly Dictionary<string, bool> inputSerif = new Dictionary<string, bool>();
    bool suppressInput;
    string lastInputText = "";
    bool textJustChanged;

    // ---------- 提示 ----------
    string toastMsg;
    int toastUntil;
    float loadingPhase;
    System.Windows.Forms.Timer animTimer;
    System.Windows.Forms.Timer autoSaveTimer;
    bool dashboardDirty = true;

    public Canvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = false;
        BackColor = Color.FromArgb(238, 243, 251);
        InitInputs();

        animTimer = new System.Windows.Forms.Timer();
        animTimer.Interval = 50;
        animTimer.Tick += delegate
        {
            loadingPhase += 0.05f;
            bool need = false;
            if (loveOn) { UpdateHearts(); need = true; }
            if (aiBusy || sheet == "ai-loading") need = true;
            if (toastMsg != null && Environment.TickCount > toastUntil) { toastMsg = null; need = true; }
            if (need) Invalidate();
        };
        animTimer.Start();

        autoSaveTimer = new System.Windows.Forms.Timer();
        autoSaveTimer.Interval = 1200;
        autoSaveTimer.Tick += delegate
        {
            autoSaveTimer.Stop();
            if (route == "editor" && draft != null) CommitDraft(true);
        };
    }

    // =====================================================================
    //  输入控件（原生 TextBox / DateTimePicker 叠加在绘制层上）
    // =====================================================================
    TextBox MakeTb(string id, bool multiline, int maxLen, bool password)
    {
        TextBox tb = new TextBox();
        tb.BorderStyle = BorderStyle.None;
        tb.BorderStyle = BorderStyle.None;
        tb.Multiline = multiline;
        tb.WordWrap = multiline;
        tb.AcceptsReturn = multiline;
        tb.AutoSize = false;
        tb.ScrollBars = ScrollBars.None;
        tb.MaxLength = maxLen;
        tb.UseSystemPasswordChar = password;
        tb.ShortcutsEnabled = true;
        tb.TabStop = true;
        tb.Visible = false;
        tb.TextChanged += delegate
        {
            if (suppressInput) return;
            OnInputText(id, tb);
        };
        tb.KeyDown += delegate(object s, KeyEventArgs e)
        {
            OnInputKey(id, tb, e);
        };
        tb.MouseWheel += delegate(object s, MouseEventArgs e)
        {
            ForwardWheel(e.Delta);
        };
        tb.GotFocus += delegate { Invalidate(); };
        tb.LostFocus += delegate { Invalidate(); };
        inputs[id] = tb;
        Controls.Add(tb);

        {
            Label lab = new Label();
            lab.AutoSize = false;
            lab.AutoEllipsis = true;
            lab.UseMnemonic = false;
            lab.Visible = false;
            lab.Cursor = Cursors.IBeam;
            lab.BackColor = Color.White;
            string capId = id;
            lab.Click += delegate
            {
                Control c;
                if (inputs.TryGetValue(capId, out c)) c.Focus();
            };
            phLabels[id] = lab;
            Controls.Add(lab);
        }
        return tb;
    }

    void InitInputs()
    {
        MakeTb("done", true, 4000, false);
        MakeTb("problem", true, 4000, false);
        MakeTb("plan", true, 4000, false);
        MakeTb("todo", false, 60, false);
        MakeTb("search", false, 80, false);
        MakeTb("seed", false, 60, false);
        MakeTb("aibase", false, 300, false);
        MakeTb("aikey", false, 300, true);
        MakeTb("aimodel", false, 80, false);
        MakeTb("remind", false, 5, false);
        MakeTb("cdname", false, 24, false);

        DateTimePicker dt = new DateTimePicker();
        dt.Format = DateTimePickerFormat.Custom;
        dt.CustomFormat = "yyyy-MM-dd";
        dt.Visible = false;
        dt.Font = Ui.FontScaled(14.5f, false, useSerif, Ui.S);
        inputs["cddate"] = dt;
        Controls.Add(dt);
        dt.MouseWheel += delegate(object s, MouseEventArgs e) { ForwardWheel(e.Delta); };
    }

    void ForwardWheel(int delta)
    {
        float d = -delta / 120f * 64f;
        if (sheet != null)
        {
            sheetScroll = Math.Max(0, Math.Min(sheetMax, sheetScroll + d));
            Invalidate();
        }
        else
        {
            scrollY = Math.Max(0, Math.Min(maxScroll, scrollY + d));
            Invalidate();
        }
    }

    void Spec(string id, float x, float y, float w, float h, float padX, float padY, string placeholder, float fontPx, bool serif)
    {
        InputSpec s = new InputSpec();
        s.Id = id;
        s.R = new RectangleF(x, y, w, h);
        s.PadX = padX;
        s.PadY = padY;
        s.Placeholder = placeholder;
        inputSpecs.Add(s);
        inputPx[id] = fontPx;
        inputSerif[id] = serif;
    }

    TextBox Tb(string id)
    {
        Control c;
        if (inputs.TryGetValue(id, out c)) return c as TextBox;
        return null;
    }

    void SyncInputs(float W, float H)
    {
        HashSet<string> active = new HashSet<string>();
        for (int i = 0; i < inputSpecs.Count; i++)
        {
            InputSpec spec = inputSpecs[i];
            Control c;
            if (!inputs.TryGetValue(spec.Id, out c)) continue;
            active.Add(spec.Id);
            bool vis = spec.R.Y + spec.R.Height > -2 && spec.R.Y < H + 2;
            if (c.Visible != vis) c.Visible = vis;
            if (!vis)
            {
                Label pl0;
                if (phLabels.TryGetValue(spec.Id, out pl0)) pl0.Visible = false;
                continue;
            }
            float px;
            if (!inputPx.TryGetValue(spec.Id, out px)) px = 13.5f;
            bool serif;
            if (!inputSerif.TryGetValue(spec.Id, out serif)) serif = false;

            if (c is DateTimePicker)
            {
                DateTimePicker dt = (DateTimePicker)c;
                dt.Font = Ui.FontScaled(px, false, serif, Ui.S);
                dt.BackColor = pal.Field;
                dt.ForeColor = pal.Fg;
                int dw = (int)Math.Round(spec.R.Width * Ui.S);
                int dh = (int)Math.Round(spec.R.Height * Ui.S);
                dt.SetBounds((int)Math.Round(spec.R.X * Ui.S), (int)Math.Round(spec.R.Y * Ui.S), dw, dh);
                continue;
            }

            TextBox tb = (TextBox)c;
            tb.Font = Ui.FontScaled(px, false, serif, Ui.S);
            tb.BackColor = pal.Field;
            tb.ForeColor = pal.Fg;
            int x = (int)Math.Round((spec.R.X + spec.PadX) * Ui.S);
            int y = (int)Math.Round((spec.R.Y + spec.PadY) * Ui.S);
            int w = Math.Max(10, (int)Math.Round((spec.R.Width - spec.PadX * 2) * Ui.S));
            int h = Math.Max(10, (int)Math.Round((spec.R.Height - spec.PadY * 2) * Ui.S));
            if (tb.Multiline)
            {
                tb.SetBounds(x, y, w, h);
            }
            else
            {
                int th = (int)Math.Ceiling(tb.Font.GetHeight() * 1.5f);
                th = Math.Min(th, h);
                tb.SetBounds(x, y + (h - th) / 2, w, th);
            }

            Label pl;
            if (phLabels.TryGetValue(spec.Id, out pl))
            {
                bool show = tb.Text.Length == 0 && spec.Placeholder != null;
                pl.Visible = show;
                if (show)
                {
                    pl.Text = spec.Placeholder;
                    pl.Font = tb.Font;
                    pl.BackColor = tb.BackColor;
                    pl.ForeColor = pal.Fg3;
                    if (tb.Multiline)
                    {
                        int pw = w;
                        int phh = Math.Min(h, (int)(tb.Font.GetHeight() * 3.4f));
                        pl.SetBounds(x, y, pw, phh);
                    }
                    else
                    {
                        pl.SetBounds(x, tb.Top, w, tb.Height);
                    }
                    pl.BringToFront();
                }
            }
        }
        foreach (KeyValuePair<string, Control> kv in inputs)
        {
            if (!active.Contains(kv.Key) && kv.Value.Visible) kv.Value.Visible = false;
            Label pl;
            if (!active.Contains(kv.Key) && phLabels.TryGetValue(kv.Key, out pl)) pl.Visible = false;
        }
    }

    void FocusInput(string id)
    {
        Control c;
        if (inputs.TryGetValue(id, out c) && c.Visible) c.Focus();
    }

    void SetInputText(string id, string text)
    {
        TextBox tb = Tb(id);
        if (tb == null) return;
        bool old = suppressInput;
        suppressInput = true;
        tb.Text = text ?? "";
        suppressInput = old;
        Label pl;
        if (phLabels.TryGetValue(id, out pl)) pl.Visible = (tb.Text.Length == 0);
    }

    void RefreshPlaceholders()
    {
        foreach (KeyValuePair<string, Label> kv in phLabels)
        {
            Label pl = kv.Value;
            if (!pl.Visible) continue;
            pl.ForeColor = pal.Fg3;
            pl.BackColor = pal.Field;
        }
    }

    // =====================================================================
    //  滚动条（细，不抢视觉）
    // =====================================================================
    void DrawScrollbar(Graphics g, float x, float y, float h, float total, float view, float pos, Color c)
    {
        if (total <= view + 1) return;
        float track = h - 4;
        float thumb = Math.Max(30f, track * view / total);
        float t = pos / (total - view);
        float ty = y + 2 + (track - thumb) * Math.Max(0, Math.Min(1, t));
        Ui.FillRound(g, c, new RectangleF(x, ty, 4.5f, thumb), 2.5f);
    }

    // =====================================================================
    //  背景 / 调色板
    // =====================================================================
    void EnsureBg()
    {
        string f = App.Config.bgFile;
        int blur = App.Config.blur;
        if (f != null && !File.Exists(Path.Combine(Store.DataDir, f))) { App.Config.bgFile = null; App.SaveConfig(); f = null; }
        string key = (f ?? "") + "|" + blur;
        if (key == bgCacheKey) return;
        bgCacheKey = key;
        if (bgOriginal != null) { try { bgOriginal.Dispose(); } catch { } bgOriginal = null; }
        if (bgBlurred != null) { try { bgBlurred.Dispose(); } catch { } bgBlurred = null; }
        if (f == null) { bgLum = 0.65; return; }
        try
        {
            string path = Path.Combine(Store.DataDir, f);
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (Image img = Image.FromStream(fs))
            {
                bgOriginal = new Bitmap(img);
            }
            bgLum = ComputeLuminance(bgOriginal);
            if (blur > 0) bgBlurred = MakeBlurred(bgOriginal, blur);
        }
        catch { bgOriginal = null; bgLum = 0.65; }
    }

    static double ComputeLuminance(Bitmap bmp)
    {
        double sum = 0; int n = 0;
        int stepX = Math.Max(1, bmp.Width / 24), stepY = Math.Max(1, bmp.Height / 24);
        for (int y = 0; y < bmp.Height; y += stepY)
            for (int x = 0; x < bmp.Width; x += stepX)
            {
                Color c = bmp.GetPixel(x, y);
                sum += (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
                n++;
            }
        return n > 0 ? sum / n : 0.65;
    }

    static Bitmap MakeBlurred(Bitmap src, int blur)
    {
        int sw = Math.Max(8, src.Width / 6), sh = Math.Max(8, src.Height / 6);
        using (Bitmap small = new Bitmap(sw, sh))
        {
            using (Graphics g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(src, 0, 0, sw, sh);
            }
            int rad = Math.Max(1, (int)Math.Round(blur * 0.45f));
            for (int pass = 0; pass < 2; pass++)
            {
                BoxBlur(small, rad, true);
                BoxBlur(small, rad, false);
            }
            Bitmap big = new Bitmap(src.Width, src.Height);
            using (Graphics g = Graphics.FromImage(big))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(small, 0, 0, src.Width, src.Height);
            }
            return big;
        }
    }

    static void BoxBlur(Bitmap bmp, int rad, bool horizontal)
    {
        int w = bmp.Width, h = bmp.Height;
        int outer = horizontal ? h : w, inner = horizontal ? w : h;
        Color[] line = new Color[inner];
        for (int o = 0; o < outer; o++)
        {
            for (int i = 0; i < inner; i++) line[i] = horizontal ? bmp.GetPixel(i, o) : bmp.GetPixel(o, i);
            for (int i = 0; i < inner; i++)
            {
                int r = 0, gg = 0, b = 0, cnt = 0;
                for (int k = -rad; k <= rad; k++)
                {
                    int j = i + k;
                    if (j < 0 || j >= inner) continue;
                    r += line[j].R; gg += line[j].G; b += line[j].B; cnt++;
                }
                Color c = Color.FromArgb(r / cnt, gg / cnt, b / cnt);
                if (horizontal) bmp.SetPixel(i, o, c); else bmp.SetPixel(o, i, c);
            }
        }
    }

    void DrawBackground(Graphics g, float W, float H)
    {
        EnsureBg();
        string f = App.Config.bgFile;
        bool hasBg = f != null && bgOriginal != null;
        isDark = hasBg && bgLum < 0.56;
        pal = Ui.MakePalette(isDark);
        useSerif = App.Config.font == "serif";

        if (hasBg)
        {
            using (SolidBrush b = new SolidBrush(isDark ? Color.FromArgb(18, 20, 26) : Color.FromArgb(230, 233, 240))) g.FillRectangle(b, 0, 0, W, H);
            Bitmap img = App.Config.blur > 0 && bgBlurred != null ? bgBlurred : bgOriginal;
            float sc = Math.Max(W / img.Width, H / img.Height);
            float dw = img.Width * sc, dh = img.Height * sc;
            float dx = (W - dw) / 2f, dy = (H - dh) / 2f;
            RectangleF srcR = new RectangleF(0, 0, img.Width, img.Height);
            g.DrawImage(img, new RectangleF(dx, dy, dw, dh), srcR, GraphicsUnit.Pixel);
            int alpha = (int)Math.Round(App.Config.dim * 255);
            if (alpha > 0)
            {
                using (SolidBrush veil = new SolidBrush(Color.FromArgb(alpha, 8, 10, 15))) g.FillRectangle(veil, 0, 0, W, H);
            }
        }
        else
        {
            using (LinearGradientBrush br = new LinearGradientBrush(new RectangleF(0, 0, Math.Max(2, W), Math.Max(2, H)), Color.FromArgb(238, 243, 251), Color.FromArgb(247, 241, 236), 68f))
            {
                ColorBlend cb = new ColorBlend();
                cb.Colors = new Color[] { Color.FromArgb(238, 243, 251), Color.FromArgb(228, 235, 247), Color.FromArgb(239, 233, 246), Color.FromArgb(247, 241, 236) };
                cb.Positions = new float[] { 0f, 0.38f, 0.72f, 1f };
                br.InterpolationColors = cb;
                g.FillRectangle(br, 0, 0, W, H);
            }
        }
    }

    // =====================================================================
    //  提示条（Toast）
    // =====================================================================
    void ShowToast(string msg, int ms)
    {
        toastMsg = msg;
        toastUntil = Environment.TickCount + ms;
        Invalidate();
    }
    void ShowToast(string msg) { ShowToast(msg, 2200); }

    void DrawToast(Graphics g, float W, float H)
    {
        if (toastMsg == null) return;
        float px = 13.5f;
        Font f = Ui.Font(px, true, false);
        float maxW = W - 80;
        List<RLine> lines = Ui.WrapRuns(g, new List<RRun> { new RRun { Text = toastMsg, Font = f, Color = Color.White } }, maxW - 36);
        float tw = 0; foreach (RLine l in lines) if (l.Width > tw) tw = l.Width;
        float lh = 20f;
        float bw = Math.Min(W - 32, tw + 40);
        float bh = lines.Count * lh + 20;
        float bx = (W - bw) / 2f, by = H - 118 - bh;
        Ui.FillRound(g, Color.FromArgb(240, 24, 26, 32), new RectangleF(bx, by, bw, bh), bh / 2f);
        Ui.DrawLinesAligned(g, lines, bx + 20, by + 10, lh, StringAlignment.Center, bw - 40);
    }

    // =====================================================================
    //  彩蛋：爱心掉落
    // =====================================================================
    void StartLove()
    {
        CloseSheet();
        loveOn = true;
        hearts.Clear();
        float W = ClientSize.Width / Ui.S, H = ClientSize.Height / Ui.S;
        Color[] colors = { Color.FromArgb(255, 107, 138), Color.FromArgb(255, 158, 181), Color.FromArgb(255, 209, 220), Color.FromArgb(226, 62, 99), Color.FromArgb(255, 196, 107), Color.White };
        for (int i = 0; i < 38; i++)
        {
            LoveHeart h = new LoveHeart();
            h.x = (float)rnd.NextDouble() * W;
            h.y = (float)rnd.NextDouble() * H;
            h.s = 9 + (float)rnd.NextDouble() * 24;
            h.vy = 0.45f + (float)rnd.NextDouble() * 1.7f;
            h.sway = (float)rnd.NextDouble() * (float)Math.PI * 2;
            h.amp = 0.25f + (float)rnd.NextDouble() * 0.9f;
            h.rot = ((float)rnd.NextDouble() - 0.5f) * 0.7f;
            h.vr = ((float)rnd.NextDouble() - 0.5f) * 0.022f;
            h.a = 0.32f + (float)rnd.NextDouble() * 0.62f;
            h.c = colors[rnd.Next(colors.Length)];
            hearts.Add(h);
        }
        Invalidate();
    }

    static readonly Random rnd = new Random();

    void UpdateHearts()
    {
        float W = ClientSize.Width / Ui.S, H = ClientSize.Height / Ui.S;
        foreach (LoveHeart h in hearts)
        {
            h.y += h.vy * 2.2f;
            h.sway += 0.04f;
            h.rot += h.vr * 2.2f;
            if (h.y > H + 60)
            {
                h.x = (float)rnd.NextDouble() * W;
                h.y = -40 - (float)rnd.NextDouble() * 80;
                h.s = 9 + (float)rnd.NextDouble() * 24;
                h.vy = 0.45f + (float)rnd.NextDouble() * 1.7f;
                h.a = 0.32f + (float)rnd.NextDouble() * 0.62f;
            }
        }
    }

    void StopLove() { loveOn = false; hearts.Clear(); Invalidate(); }

    void DrawLove(Graphics g, float W, float H)
    {
        using (LinearGradientBrush br = new LinearGradientBrush(new RectangleF(0, 0, W, H), Color.FromArgb(124, 43, 68), Color.FromArgb(32, 12, 21), 90f))
            g.FillRectangle(br, 0, 0, W, H);
        foreach (LoveHeart h in hearts)
        {
            float x = h.x + (float)Math.Sin(h.sway) * h.amp * 16;
            DrawHeart(g, x, h.y, h.s, h.rot, h.a, h.c);
        }
        Font tf = Ui.Font(46f, true, true);
        using (SolidBrush glow = new SolidBrush(Color.FromArgb(70, 255, 90, 130)))
                g.DrawString("我喜欢你", tf, glow, (W - Ui.Measure(g, "我喜欢你", tf)) / 2f + 1, H / 2f - 46 + 2, StringFormat.GenericTypographic);
        using (SolidBrush white = new SolidBrush(Color.White))
        {
            float tw = Ui.Measure(g, "我喜欢你", tf);
            // 字间距拉开一点
            string spaced = "我 喜 欢 你";
            float sw = Ui.Measure(g, spaced, tf);
            g.DrawString(spaced, tf, white, (W - sw) / 2f, H / 2f - 46, StringFormat.GenericTypographic);
        }
        Ui.Line1(g, "轻 触 任 意 处 关 闭", 11.5f, false, Color.FromArgb(120, 255, 225, 232), 0, H - 70, W, 20, StringAlignment.Center, false);
    }

    static void DrawHeart(Graphics g, float x, float y, float s, float rot, float alpha, Color color)
    {
        GraphicsState st = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform((float)(rot * 180.0 / Math.PI));
        using (GraphicsPath p = new GraphicsPath())
        using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(alpha * 255), color)))
        {
            p.AddBezier(0, -s * 0.32f, 0, -s * 0.62f, -s * 0.54f, -s * 0.62f, -s * 0.54f, -s * 0.22f);
            p.AddBezier(-s * 0.54f, -s * 0.22f, -s * 0.54f, s * 0.12f, 0, s * 0.42f, 0, s * 0.60f);
            p.AddBezier(0, s * 0.60f, s * 0.54f, s * 0.12f, s * 0.54f, -s * 0.22f, s * 0.54f, -s * 0.22f);
            p.AddBezier(s * 0.54f, -s * 0.22f, s * 0.54f, -s * 0.62f, 0, -s * 0.62f, 0, -s * 0.32f);
            p.CloseFigure();
            g.FillPath(b, p);
        }
        g.Restore(st);
    }

    // =====================================================================
    //  绘制入口
    // =====================================================================
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.PageUnit = GraphicsUnit.Pixel;
        g.ScaleTransform(Ui.S, Ui.S);

        float W = ClientSize.Width / Ui.S, H = ClientSize.Height / Ui.S;
        float colW = Math.Min(W, 620f);
        float colX = (W - colW) / 2f;

        DrawBackground(g, W, H);
        hots.Clear();
        inputSpecs.Clear();
        hitTarget = hots;

        if (route == "day")
        {
            DrawDay(g, W, H, colX, colW);
        }
        else
        {
            if (scrollY > maxScroll) scrollY = maxScroll;
            if (scrollY < 0) scrollY = 0;
            GraphicsState vst = g.Save();
            g.TranslateTransform(0, -scrollY);
            htx = 0; hty = -scrollY;
            DrawCurrentView(g, W, -scrollY, colX, colW);
            g.Restore(vst);
            if (contentH > 0)
            {
                maxScroll = Math.Max(0, contentH - H + 6);
                if (scrollY > maxScroll) { scrollY = maxScroll; }
            }
            DrawScrollbar(g, W - 7, 4, H - 8, contentH, H, scrollY, Color.FromArgb(60, 120, 125, 140));
        }

        // FAB
        if ((route == "home" || route == "find") && sheet == null && !drawerOpen && !loveOn)
        {
            float fx = colX + colW - 22 - 60, fy = H - 30 - 60;
            DrawFab(g, fx, fy);
        }

        // 覆盖层
        if (drawerOpen) DrawDrawer(g, W, H);
        if (sheet != null) DrawSheet(g, W, H);
        if (loveOn) DrawLove(g, W, H);
        DrawToast(g, W, H);

        SyncInputs(W, H);
    }


    void DrawFab(Graphics g, float x, float y)
    {
        for (int i = 5; i >= 1; i--)
            Ui.Circle(g, Color.FromArgb(14, pal.Accent), x + 30, y + 30 + i * 1.6f, 30 + i * 1.2f);
        Ui.Circle(g, pal.Accent, x + 30, y + 30, 30);
        Ico.Plus(g, Color.White, x + 30, y + 30, 11, 2.8f);
        Hot(x, y, 60, 60, "new");
    }

    void DrawCurrentView(Graphics g, float W, float translateY, float colX, float colW)
    {
        switch (route)
        {
            case "home": DrawHome(g, W, colX, colW); break;
            case "editor": DrawEditor(g, W, colX, colW); break;
            case "detail": DrawDetail(g, W, colX, colW); break;
            case "find": DrawFind(g, W, colX, colW); break;
            case "stats": DrawStats(g, W, colX, colW); break;
            case "settings": DrawSettings(g, W, colX, colW); break;
            default: DrawHome(g, W, colX, colW); break;
        }
    }

    // ---------- 命中区 ----------
    void Hot(float x, float y, float w, float h, string act, string id, string extra)
    {
        if (hitTarget == null || act == null) return;
        Hit t = new Hit();
        t.R = new RectangleF(x + htx, y + hty, w, h);
        t.Act = act; t.Id = id; t.Extra = extra;
        hitTarget.Add(t);
    }
    void Hot(float x, float y, float w, float h, string act, string id) { Hot(x, y, w, h, act, id, null); }
    void Hot(RectangleF r, string act, string id, string extra) { Hot(r.X, r.Y, r.Width, r.Height, act, id, extra); }
    Control ActiveCtl() { Form f = FindForm(); return f != null ? f.ActiveControl : null; }
    void Hot(float x, float y, float w, float h, string act) { Hot(x, y, w, h, act, null, null); }

    static Hit FindHit(List<Hit> list, float x, float y)
    {
        for (int i = list.Count - 1; i >= 0; i--)
            if (list[i].R.Contains(x, y)) return list[i];
        return null;
    }

    Hit HitAt(float x, float y)
    {
        if (sheet != null) return FindHit(ovHots, x, y);
        if (drawerOpen) return FindHit(ovHots, x, y);
        if (route == "day") return FindHit(hots, x, y);
        return FindHit(hots, x, y + scrollY);
    }

    readonly List<Hit> ovHots = new List<Hit>();

    // =====================================================================
    //  鼠标 / 键盘
    // =====================================================================
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        float x = e.X / Ui.S, y = e.Y / Ui.S;
        if (loveOn) { StopLove(); return; }
        if (e.Button != MouseButtons.Left) return;

        if (sheet != null)
        {
            Hit oh = FindHit(ovHots, x, y);
            if (oh != null) DoAction(oh);
            else CloseSheet();
            return;
        }
        if (drawerOpen)
        {
            Hit dh = FindHit(ovHots, x, y);
            if (dh != null) DoAction(dh);
            else CloseDrawer();
            return;
        }

        Hit hit = HitAt(x, y);
        if (hit != null)
        {
            if (hit.Act.StartsWith("slider:"))
            {
                sliderDrag = hit;
                ApplySlider(hit, x);
                Capture = true;
                return;
            }
            DoAction(hit);
            return;
        }
        if (route == "day")
        {
            dayDragging = true;
            dayDragAxisX = false;
            dayDragStartX = x;
            dayDragStartY = y;
            daySlideDx = 0;
            Capture = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        float x = e.X / Ui.S, y = e.Y / Ui.S;
        if (sliderDrag != null) { ApplySlider(sliderDrag, x); return; }
        if (dayDragging)
        {
            float dx = x - dayDragStartX, dy = y - dayDragStartY;
            if (!dayDragAxisX)
            {
                if (Math.Abs(dx) < 7 && Math.Abs(dy) < 7) return;
                if (Math.Abs(dx) > Math.Abs(dy) * 1.15) dayDragAxisX = true;
                else { dayDragging = false; return; }
            }
            if (cursor == App.TodayKey() && dx < 0) dx *= 0.24f;
            daySlideDx = dx;
            Invalidate();
            return;
        }
        Hit hit = HitAt(x, y);
        Cursor = (hit != null && !(ActiveCtl() is TextBox)) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Capture = false;
        if (sliderDrag != null)
        {
            sliderDrag = null;
            return;
        }
        if (dayDragging)
        {
            dayDragging = false;
            float dx = daySlideDx;
            daySlideDx = 0;
            float w = Math.Max(320f, ClientSize.Width / Ui.S);
            if (dayDragAxisX && dx <= -Math.Max(64f, w * 0.14f))
            {
                if (cursor != App.TodayKey()) MoveDay(1);
                else { Invalidate(); OpenDrawer(); return; }
            }
            else if (dayDragAxisX && dx >= Math.Max(56f, w * 0.14f))
            {
                MoveDay(-1);
            }
            else Invalidate();
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        float d = -e.Delta / 120f * 64f;
        if (sheet != null)
        {
            sheetScroll = Math.Max(0, Math.Min(sheetMax, sheetScroll + d));
        }
        else if (drawerOpen)
        {
            drawerScroll = Math.Max(0, Math.Min(drawerMax, drawerScroll + d));
        }
        else
        {
            scrollY = Math.Max(0, Math.Min(maxScroll, scrollY + d));
        }
        Invalidate();
    }

    public void HandleKey(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            if (loveOn) { StopLove(); e.Handled = true; return; }
            if (sheet != null) { CloseSheet(); e.Handled = true; return; }
            if (drawerOpen) { CloseDrawer(); e.Handled = true; return; }
            if (route == "editor" || route == "detail" || route == "find" || route == "stats" || (route == "settings" && setSub != null))
            {
                GoBack();
                e.Handled = true;
            }
            return;
        }
        if (loveOn) { StopLove(); e.Handled = true; return; }
        if (sheet != null || drawerOpen) return;
        Control ac = ActiveCtl();
        if (ac is TextBox || ac is DateTimePicker) return;
        if (route == "day")
        {
            if (e.KeyCode == Keys.Left) { MoveDay(-1); e.Handled = true; }
            else if (e.KeyCode == Keys.Right) { MoveDay(1); e.Handled = true; }
        }
        else if (e.KeyCode == Keys.PageDown)
        {
            scrollY = Math.Min(maxScroll, scrollY + 300); Invalidate(); e.Handled = true;
        }
        else if (e.KeyCode == Keys.PageUp)
        {
            scrollY = Math.Max(0, scrollY - 300); Invalidate(); e.Handled = true;
        }
    }
}

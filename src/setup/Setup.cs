// 日省 · Windows 图形安装向导
// 仅为当前用户安装（不需要管理员权限）：默认装到 %LOCALAPPDATA%\Programs\Rixing。
// 向导流程：欢迎 → 选择安装位置与选项 → 安装进度 → 完成。
// 命令行：/S 静默安装；/D=目录 指定安装目录；/NODESKTOP、/NOSTART 跳过快捷方式。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class SetupInfo
{
    public const string AppTitle = "日省";
    public const string Version = "@@VERSION@@";
    public const long AppExeSize = @@APP_EXE_SIZE@@L;
    public const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Rixing";
    public const string ManifestFile = ".rixing-files";

    public static string DefaultDir()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Rixing");
    }

    public static string DataDir()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rixing");
    }

    public static string ExistingInstallDir()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Rixing"))
            {
                if (k != null)
                {
                    string d = k.GetValue("InstallDir") as string;
                    if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) return d;
                }
            }
        }
        catch { }
        string def = DefaultDir();
        if (Directory.Exists(def) && (File.Exists(Path.Combine(def, "Rixing.exe")) || File.Exists(Path.Combine(def, ManifestFile)))) return def;
        return null;
    }

    public static bool LooksLikeOurDir(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return false;
            if (string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), DefaultDir().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return true;
            if (File.Exists(Path.Combine(dir, ManifestFile))) return true;
            return File.Exists(Path.Combine(dir, "Rixing.exe")) && File.Exists(Path.Combine(dir, "Uninstall.exe"));
        }
        catch { return false; }
    }

    public static void StopRunning()
    {
        try
        {
            foreach (Process p in Process.GetProcessesByName("Rixing"))
            {
                try { p.Kill(); p.WaitForExit(2000); } catch { }
            }
        }
        catch { }
        Thread.Sleep(200);
    }

    static void ClearDirectory(string dir)
    {
        try
        {
            foreach (string f in Directory.GetFiles(dir))
            {
                try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
                try { File.Delete(f); } catch { }
            }
            foreach (string d in Directory.GetDirectories(dir))
            {
                try { Directory.Delete(d, true); } catch { }
            }
        }
        catch { }
    }

    static void ExtractResource(string resName, string dest)
    {
        Assembly asm = Assembly.GetExecutingAssembly();
        using (Stream s = asm.GetManifestResourceStream(resName))
        {
            if (s == null) throw new Exception("安装包不完整：缺少 " + resName);
            string parent = Path.GetDirectoryName(dest);
            if (!Directory.Exists(parent)) Directory.CreateDirectory(parent);
            using (FileStream fs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] buf = new byte[65536];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) fs.Write(buf, 0, n);
            }
        }
    }

    public static void CreateShortcut(string lnkPath, string exe, string workDir, string args, string desc)
    {
        string parent = Path.GetDirectoryName(lnkPath);
        if (!Directory.Exists(parent)) Directory.CreateDirectory(parent);
        Type t = Type.GetTypeFromProgID("WScript.Shell");
        if (t == null) throw new Exception("系统缺少 WScript.Shell，无法创建快捷方式");
        object shell = Activator.CreateInstance(t);
        try
        {
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            Type st = sc.GetType();
            st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { exe });
            st.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args ?? "" });
            st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
            st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { exe + ",0" });
            st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { desc ?? "" });
            st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, new object[0]);
            Marshal.ReleaseComObject(sc);
        }
        finally
        {
            try { Marshal.ReleaseComObject(shell); } catch { }
        }
    }

    static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    public static void ApplyShortcuts(string dir, bool desktop, bool startMenu)
    {
        string exe = Path.Combine(dir, "Rixing.exe");
        string un = Path.Combine(dir, "Uninstall.exe");
        string deskLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppTitle + ".lnk");
        if (desktop) CreateShortcut(deskLnk, exe, dir, "", "日省 · 每日总结");
        else TryDelete(deskLnk);

        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        string oldLnk = Path.Combine(programs, AppTitle + ".lnk");
        TryDelete(oldLnk);
        string smDir = Path.Combine(programs, AppTitle);
        if (startMenu)
        {
            if (!Directory.Exists(smDir)) Directory.CreateDirectory(smDir);
            CreateShortcut(Path.Combine(smDir, AppTitle + ".lnk"), exe, dir, "", "日省 · 每日总结");
            CreateShortcut(Path.Combine(smDir, "卸载" + AppTitle + ".lnk"), un, dir, "", "卸载 日省");
        }
        else
        {
            try { if (Directory.Exists(smDir)) Directory.Delete(smDir, true); } catch { }
        }
    }

    static int EstimateKb(string dir)
    {
        long total = 0;
        try
        {
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { total += new FileInfo(f).Length; } catch { }
            }
        }
        catch { }
        return (int)(total / 1024);
    }

    public static void WriteRegistry(string dir)
    {
        string exe = Path.Combine(dir, "Rixing.exe");
        string un = Path.Combine(dir, "Uninstall.exe");
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallRegPath))
        {
            k.SetValue("DisplayName", AppTitle + " · 每日总结");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", AppTitle);
            k.SetValue("InstallLocation", dir);
            k.SetValue("DisplayIcon", exe + ",0");
            k.SetValue("UninstallString", "\"" + un + "\"");
            k.SetValue("QuietUninstallString", "\"" + un + "\" /S");
            k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("Comments", "每日总结 · Windows 原生桌面版");
            try { k.SetValue("EstimatedSize", EstimateKb(dir), RegistryValueKind.DWord); } catch { }
        }
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Rixing"))
        {
            k.SetValue("InstallDir", dir);
            k.SetValue("Version", Version);
        }
    }

    /// <summary>执行安装。report(状态文字, 0-100)。失败抛异常。</summary>
    public static void Install(string targetDir, bool desktop, bool startMenu, Action<string, int> report)
    {
        string dir = Path.GetFullPath(targetDir);
        if (string.IsNullOrEmpty(dir) || !Path.IsPathRooted(dir)) throw new Exception("安装目录无效");
        if (string.Equals(dir.TrimEnd('\\'), Path.GetPathRoot(dir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            throw new Exception("不能直接安装到磁盘根目录，请选择一个文件夹");

        report("正在关闭正在运行的程序…", 4);
        StopRunning();

        report("正在准备安装目录…", 10);
        if (Directory.Exists(dir))
        {
            if (LooksLikeOurDir(dir)) ClearDirectory(dir);
            else
            {
                TryDelete(Path.Combine(dir, "Rixing.exe"));
                TryDelete(Path.Combine(dir, "Uninstall.exe"));
            }
        }
        Directory.CreateDirectory(dir);

        report("正在写入程序文件…", 24);
        string exe = Path.Combine(dir, "Rixing.exe");
        string un = Path.Combine(dir, "Uninstall.exe");
        ExtractResource("payload.Rixing.exe", exe);
        FileInfo fi = new FileInfo(exe);
        if (!fi.Exists || fi.Length != AppExeSize) throw new Exception("程序文件写入不完整，请检查磁盘空间或杀毒软件拦截");
        report("正在写入程序文件…", 48);
        ExtractResource("payload.Uninstall.exe", un);
        File.WriteAllText(Path.Combine(dir, ManifestFile), "Rixing.exe\r\nUninstall.exe\r\n" + ManifestFile + "\r\n", Encoding.ASCII);

        report("正在创建快捷方式…", 68);
        ApplyShortcuts(dir, desktop, startMenu);

        report("正在写入卸载信息…", 84);
        WriteRegistry(dir);

        report("正在完成最后的收尾…", 94);
        try
        {
            // 通知资源管理器刷新图标缓存（快捷方式箭头/新图标）
            ProcessStartInfo psi = new ProcessStartInfo("ie4uinit.exe", "-show");
            psi.CreateNoWindow = true; psi.UseShellExecute = false; psi.WindowStyle = ProcessWindowStyle.Hidden;
            Process.Start(psi);
        }
        catch { }
        Thread.Sleep(200);
        report("安装完成", 100);
    }
}

/// <summary>安装向导窗口：自绘界面 + 一个原生路径输入框。</summary>
class SetupForm : Form
{
    const float LW = 580f, LH = 420f;
    const float HEAD = 92f, FOOT = 356f;
    const string FONT = "Microsoft YaHei UI";

    static readonly Color CAccent = Color.FromArgb(59, 108, 246);
    static readonly Color CAccent2 = Color.FromArgb(122, 92, 246);
    static readonly Color CText = Color.FromArgb(24, 34, 54);
    static readonly Color CSub = Color.FromArgb(104, 118, 140);
    static readonly Color CLine = Color.FromArgb(226, 232, 243);
    static readonly Color CSoft = Color.FromArgb(244, 247, 253);

    class Hit { public RectangleF R; public string Act; }

    float S = 1f;
    int page = 0;
    string dir;
    bool optDesktop = true, optStart = true, optLaunch = true;
    bool installing, installDone, installFailed;
    string errorMsg = "";
    int progressTarget = 0;
    float progressShown = 0f;
    readonly List<string> logs = new List<string>();
    string hover = "";
    string dirErr = "";
    bool updatingText;
    bool legacyFound;
    TextBox txtPath;
    System.Windows.Forms.Timer progTimer;
    Icon appIcon;
    readonly List<Hit> hits = new List<Hit>();

    public SetupForm()
    {
        Text = "日省 · 安装向导";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(248, 250, 253);
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font(FONT, 9F);
        DoubleBuffered = true;
        try
        {
            using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
            {
                if (st != null) { appIcon = new Icon(st, 64, 64); Icon = appIcon; }
            }
        }
        catch { }

        using (Graphics g = CreateGraphics()) S = g.DpiX / 96f;

        string prev = SetupInfo.ExistingInstallDir();
        legacyFound = prev != null;
        dir = prev != null ? prev : SetupInfo.DefaultDir();

        txtPath = new TextBox();
        txtPath.Font = new Font(FONT, 9.5f * 96f / 72f * S, GraphicsUnit.Pixel);
        txtPath.BorderStyle = BorderStyle.FixedSingle;
        txtPath.Text = dir;
        txtPath.Visible = false;
        txtPath.TextChanged += delegate { if (!updatingText) { dir = txtPath.Text.Trim(); dirErr = ""; Invalidate(); } };
        Controls.Add(txtPath);

        ClientSize = new Size((int)Math.Round(LW * S), (int)Math.Round(LH * S));

        progTimer = new System.Windows.Forms.Timer();
        progTimer.Interval = 30;
        progTimer.Tick += delegate
        {
            if (progressShown < progressTarget)
            {
                progressShown += Math.Max(0.8f, (progressTarget - progressShown) * 0.16f);
                if (progressShown > progressTarget) progressShown = progressTarget;
                Invalidate();
            }
            else if (progressShown > progressTarget) { progressShown = progressTarget; Invalidate(); }
        };

        MouseMove += OnMove;
        MouseLeave += delegate { if (hover != "") { hover = ""; Cursor = Cursors.Default; Invalidate(); } };
        FormClosing += OnClosing;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        SyncInputs();
    }

    // ---------------- 输入框同步 ----------------
    void SyncInputs()
    {
        bool show = page == 1 && !installing;
        txtPath.Visible = show;
        if (show)
        {
            if (txtPath.Text != dir) { updatingText = true; txtPath.Text = dir; updatingText = false; }
            txtPath.Bounds = new Rectangle((int)Math.Round(28 * S), (int)Math.Round(156 * S), (int)Math.Round(420 * S), (int)Math.Round(28 * S));
        }
    }

    // ---------------- 绘制工具 ----------------
    static GraphicsPath RoundPath(float x, float y, float w, float h, float r)
    {
        GraphicsPath p = new GraphicsPath();
        if (r <= 0.01f) { p.AddRectangle(new RectangleF(x, y, w, h)); return p; }
        r = Math.Min(r, Math.Min(w, h) / 2f);
        float d = r * 2f;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void FillRound(Graphics g, float x, float y, float w, float h, float r, Color c)
    {
        using (GraphicsPath p = RoundPath(x, y, w, h, r))
        using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
    }

    static void StrokeRound(Graphics g, float x, float y, float w, float h, float r, Color c, float width)
    {
        using (GraphicsPath p = RoundPath(x, y, w, h, r))
        using (Pen pen = new Pen(c, width)) g.DrawPath(pen, p);
    }

    static void Txt(Graphics g, string s, float x, float y, float w, float h, Font f, Color c, StringAlignment ha, StringAlignment va, bool wrap, bool ellipsis)
    {
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = ha;
            sf.LineAlignment = va;
            if (!wrap) { sf.FormatFlags = StringFormatFlags.NoWrap; sf.Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None; }
            else { sf.Trimming = StringTrimming.EllipsisWord; }
            using (Brush b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(x, y, w, h), sf);
        }
    }

    static Font F(float pt, FontStyle style = FontStyle.Regular)
    {
        return new Font(FONT, pt * 96f / 72f, style, GraphicsUnit.Pixel);
    }

    void Txt(Graphics g, string s, float x, float y, float w, float h, float pt, Color c, bool bold = false)
    {
        using (Font f = F(pt, bold ? FontStyle.Bold : FontStyle.Regular))
            Txt(g, s, x, y, w, h, f, c, StringAlignment.Near, StringAlignment.Near, false, false);
    }

    static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    void DrawIcon(Graphics g, float x, float y, float size)
    {
        if (appIcon != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawIcon(appIcon, new Rectangle((int)x, (int)y, (int)size, (int)size));
        }
        else
        {
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x, y, size, size), CAccent, CAccent2, 45f))
            using (GraphicsPath p = RoundPath(x, y, size, size, size * 0.26f))
                g.FillPath(b, p);
        }
    }

    void AddHit(float x, float y, float w, float h, string act)
    {
        Hit hit = new Hit();
        hit.R = new RectangleF(x, y, w, h);
        hit.Act = act;
        hits.Add(hit);
    }

    // 按钮：kind = primary | ghost | soft
    void DrawButton(Graphics g, float x, float y, float w, float h, string label, string kind, string act, bool enabled = true)
    {
        bool hv = enabled && hover == act;
        RectangleF r = new RectangleF(x, y, w, h);
        if (kind == "primary")
        {
            Color c1 = enabled ? (hv ? Color.FromArgb(76, 122, 255) : Color.FromArgb(59, 108, 246)) : Color.FromArgb(178, 192, 220);
            Color c2 = enabled ? (hv ? Color.FromArgb(136, 108, 252) : Color.FromArgb(112, 92, 246)) : Color.FromArgb(186, 198, 224);
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x, y - 1, w, h + 2), c1, c2, 0f))
            using (GraphicsPath p = RoundPath(x, y, w, h, 9f))
                g.FillPath(b, p);
            using (Font f = F(9.5f, FontStyle.Bold))
                Txt(g, label, x, y - 0.5f, w, h, f, Color.White, StringAlignment.Center, StringAlignment.Center, false, false);
        }
        else if (kind == "soft")
        {
            FillRound(g, x, y, w, h, 9f, hv ? Color.FromArgb(228, 236, 255) : Color.FromArgb(236, 242, 253));
            StrokeRound(g, x + 0.5f, y + 0.5f, w - 1, h - 1, 9f, Color.FromArgb(210, 222, 246), 1f);
            using (Font f = F(9.5f))
                Txt(g, label, x, y - 0.5f, w, h, f, CAccent, StringAlignment.Center, StringAlignment.Center, false, false);
        }
        else
        {
            if (hv) FillRound(g, x, y, w, h, 9f, Color.FromArgb(236, 241, 250));
            using (Font f = F(9.5f))
                Txt(g, label, x, y - 0.5f, w, h, f, enabled ? CSub : Color.FromArgb(178, 186, 200), StringAlignment.Center, StringAlignment.Center, false, false);
        }
        if (enabled) AddHit(x, y, w, h, act);
    }

    void DrawCheck(Graphics g, float x, float y, string label, bool on, string act)
    {
        float hs = 18f;
        bool hv = hover == act;
        FillRound(g, x, y, hs, hs, 5f, on ? CAccent : Color.White);
        StrokeRound(g, x + 0.5f, y + 0.5f, hs - 1, hs - 1, 5f, on ? CAccent : (hv ? Color.FromArgb(150, 170, 210) : Color.FromArgb(196, 206, 224)), 1.2f);
        if (on)
        {
            using (Pen p = new Pen(Color.White, 2.1f))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                g.DrawLines(p, new PointF[] {
                    new PointF(x + 4.2f, y + 9.2f), new PointF(x + 7.8f, y + 12.8f), new PointF(x + 13.8f, y + 5.6f) });
            }
        }
        using (Font f = F(9.5f))
            Txt(g, label, x + hs + 9f, y - 1f, 380f, hs, f, CText, StringAlignment.Near, StringAlignment.Center, false, false);
        AddHit(x - 2f, y - 3f, hs + 14f + g.MeasureString(label, F(9.5f)).Width, hs + 6f, act);
    }

    void DrawCheckGlyph(Graphics g, float cx, float cy, Color c, float width)
    {
        using (Pen p = new Pen(c, width))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            g.DrawLines(p, new PointF[] { new PointF(cx - 7f, cy + 0.5f), new PointF(cx - 2f, cy + 5.5f), new PointF(cx + 8f, cy - 5.5f) });
        }
    }

    // ---------------- 主绘制 ----------------
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        hits.Clear();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Color.FromArgb(248, 250, 253));
        g.ScaleTransform(S, S);

        DrawHeader(g);
        switch (page)
        {
            case 0: DrawWelcome(g); break;
            case 1: DrawOptions(g); break;
            case 2: DrawProgress(g); break;
            default: DrawFinish(g); break;
        }
        DrawFooter(g);
    }

    void DrawHeader(Graphics g)
    {
        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, LW, HEAD), Color.White, Color.FromArgb(243, 247, 254), 90f))
            g.FillRectangle(b, 0, 0, LW, HEAD);
        using (Pen p = new Pen(CLine, 1f)) g.DrawLine(p, 0, HEAD - 0.5f, LW, HEAD - 0.5f);

        DrawIcon(g, 26, 23, 46);
        using (Font f = F(15f, FontStyle.Bold))
            Txt(g, "日省", 84, 21, 130, 28, f, CText, StringAlignment.Near, StringAlignment.Center, false, false);
        using (Font f = F(8.5f))
            Txt(g, "每日总结 · 安装向导   v" + SetupInfo.Version, 85, 50, 230, 20, f, CSub, StringAlignment.Near, StringAlignment.Center, false, false);

        // 步骤指示
        string[] steps = { "欢迎", "选项", "安装", "完成" };
        float sx = 336f, gap = 62f;
        for (int i = 0; i < 4; i++)
        {
            float cx = sx + i * gap;
            if (i < 3)
            {
                using (Pen p = new Pen(i < page ? Color.FromArgb(170, 190, 245) : Color.FromArgb(218, 226, 240), 1.4f))
                    g.DrawLine(p, cx + 11f, 33f, cx + gap - 11f, 33f);
            }
            bool doneStep = i < page || installDone;
            bool cur = i == page;
            if (doneStep)
            {
                using (SolidBrush b = new SolidBrush(CAccent)) g.FillEllipse(b, cx - 10f, 23f, 20f, 20f);
                DrawCheckGlyph(g, cx, 33f, Color.White, 1.9f);
            }
            else if (cur)
            {
                using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, cx - 10f, 23f, 20f, 20f);
                using (Pen p = new Pen(CAccent, 2f)) g.DrawEllipse(p, cx - 10f, 23f, 20f, 20f);
                using (SolidBrush b = new SolidBrush(CAccent)) g.FillEllipse(b, cx - 4f, 29f, 8f, 8f);
            }
            else
            {
                using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, cx - 10f, 23f, 20f, 20f);
                using (Pen p = new Pen(Color.FromArgb(204, 212, 228), 1.3f)) g.DrawEllipse(p, cx - 10f, 23f, 20f, 20f);
            }
            using (Font f = F(8f, cur || doneStep ? FontStyle.Bold : FontStyle.Regular))
                Txt(g, steps[i], cx - 28f, 47f, 56f, 16f, f, cur || doneStep ? CAccent : Color.FromArgb(150, 160, 178), StringAlignment.Center, StringAlignment.Center, false, false);
        }
    }

    void DrawFooter(Graphics g)
    {
        using (Pen p = new Pen(CLine, 1f)) g.DrawLine(p, 0, FOOT + 0.5f, LW, FOOT + 0.5f);
        using (SolidBrush b = new SolidBrush(Color.White)) g.FillRectangle(b, 0, FOOT + 1f, LW, LH - FOOT);

        float by = FOOT + 14f, bh = 36f;
        if (page == 0)
        {
            DrawButton(g, LW - 28f - 112f, by, 112f, bh, "下一步  >", "primary", "next");
            DrawButton(g, LW - 28f - 112f - 8f - 84f, by, 84f, bh, "取消", "ghost", "cancel");
        }
        else if (page == 1)
        {
            DrawButton(g, LW - 28f - 116f, by, 116f, bh, "立即安装", "primary", "install");
            DrawButton(g, LW - 28f - 116f - 8f - 84f, by, 84f, bh, "取消", "ghost", "cancel");
            DrawButton(g, 28f, by, 92f, bh, "<  上一步", "ghost", "back");
        }
        else if (page == 2)
        {
            if (installFailed)
            {
                DrawButton(g, LW - 28f - 100f, by, 100f, bh, "重试", "primary", "retry");
                DrawButton(g, LW - 28f - 100f - 8f - 84f, by, 84f, bh, "关闭", "ghost", "cancel");
            }
            else
            {
                DrawButton(g, LW - 28f - 100f, by, 100f, bh, "请稍候…", "primary", "", false);
            }
        }
        else
        {
            DrawButton(g, LW - 28f - 108f, by, 108f, bh, "完成", "primary", "finish");
            DrawButton(g, LW - 28f - 108f - 8f - 116f, by, 116f, bh, "打开安装目录", "soft", "openfolder");
        }
    }

    // ---------------- 页面：欢迎 ----------------
    void DrawWelcome(Graphics g)
    {
        Txt(g, "欢迎使用 日省 安装向导", 28, 112, 500, 30, 16f, CText, true);
        using (Font f = F(9.5f))
        {
            Txt(g, "每天两分钟，写下今天完成了什么、卡在哪里、明天做什么。", 28, 147, 520, 20, f, CSub, StringAlignment.Near, StringAlignment.Near, false, false);
            Txt(g, "这是一个纯原生 Windows 桌面应用，不需要浏览器，也不启动任何本地网页服务。", 28, 167, 520, 20, f, CSub, StringAlignment.Near, StringAlignment.Near, false, false);
        }

        string[] items = {
            "原生体验：独立窗口，安装即用，单个 exe 可直接运行",
            "数据在本机：记录保存在 %LOCALAPPDATA%\\Rixing，不需要账号",
            "AI 可选：接入任意 OpenAI 兼容接口；不配置也能本地生成回顾",
            "干净卸载：在「设置 → 应用」或开始菜单里可随时卸载"
        };
        for (int i = 0; i < items.Length; i++)
        {
            float y = 204f + i * 25f;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(232, 240, 255))) g.FillEllipse(b, 28, y + 1, 17, 17);
            DrawCheckGlyph(g, 36.5f, y + 9f, CAccent, 1.7f);
            using (Font f = F(9.2f))
                Txt(g, items[i], 53, y - 1, 500, 20, f, Color.FromArgb(52, 66, 90), StringAlignment.Near, StringAlignment.Center, false, false);
        }

        // 底部提示条
        FillRound(g, 28, 314, 524, 34, 9f, Color.FromArgb(238, 243, 255));
        using (Font f = F(8.5f))
            Txt(g, "仅为当前用户安装，不需要管理员权限 · 安装包版本 v" + SetupInfo.Version + " · 约 " + Math.Max(1, (int)Math.Ceiling((SetupInfo.AppExeSize + 80 * 1024) / 1024.0 / 1024.0)) + " MB",
                40, 314, 500, 34, f, Color.FromArgb(72, 96, 150), StringAlignment.Near, StringAlignment.Center, false, false);
    }

    // ---------------- 页面：选项 ----------------
    void DrawOptions(Graphics g)
    {
        Txt(g, "选择安装位置与选项", 28, 110, 500, 28, 14f, CText, true);
        using (Font f = F(9f)) Txt(g, "安装目录", 28, 138, 200, 18, f, CSub, StringAlignment.Near, StringAlignment.Near, false, false);
        DrawButton(g, 456, 154, 96, 30, "浏览…", "soft", "browse");
        if (dirErr.Length > 0)
        {
            using (Font f = F(8.5f))
                Txt(g, dirErr, 28, 188, 520, 18, f, Color.FromArgb(220, 70, 70), StringAlignment.Near, StringAlignment.Near, false, false);
        }
        else
        {
            string info = "安装包约 " + Math.Max(1, (int)Math.Ceiling((SetupInfo.AppExeSize + 80 * 1024) / 1024.0 / 1024.0)) + " MB";
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(string.IsNullOrEmpty(dir) ? SetupInfo.DefaultDir() : dir));
                if (!string.IsNullOrEmpty(root))
                {
                    DriveInfo di = new DriveInfo(root);
                    if (di.IsReady) info += "  ·  目标磁盘剩余空间 " + (di.AvailableFreeSpace / 1024.0 / 1024.0 / 1024.0).ToString("0.0") + " GB";
                }
            }
            catch { }
            using (Font f = F(8.5f))
                Txt(g, info, 28, 188, 520, 18, f, Color.FromArgb(138, 150, 170), StringAlignment.Near, StringAlignment.Near, false, false);
        }

        float cy = 214f;
        if (legacyFound)
        {
            FillRound(g, 28, 210, 524, 26, 7f, Color.FromArgb(255, 246, 228));
            using (Font f = F(8.3f))
                Txt(g, "检测到已安装的「日省」，将在原位置覆盖升级程序，你的记录和设置会完整保留。", 38, 210, 506, 26, f, Color.FromArgb(150, 106, 28), StringAlignment.Near, StringAlignment.Center, false, false);
            cy = 246f;
        }
        DrawCheck(g, 30, cy, "创建桌面快捷方式", optDesktop, "chk:desktop");
        DrawCheck(g, 30, cy + 28f, "创建开始菜单快捷方式", optStart, "chk:start");

        using (Font f = F(8.3f))
        {
            Txt(g, "卸载入口会自动登记到「设置 → 应用」；程序文件装在上面选择的目录，", 30, cy + 62f, 520, 16, f, Color.FromArgb(140, 152, 172), StringAlignment.Near, StringAlignment.Near, false, false);
            Txt(g, "你的每日记录始终单独保存在 %LOCALAPPDATA%\\Rixing，卸载时默认保留。", 30, cy + 78f, 520, 16, f, Color.FromArgb(140, 152, 172), StringAlignment.Near, StringAlignment.Near, false, false);
        }
    }

    // ---------------- 页面：进度 ----------------
    void DrawProgress(Graphics g)
    {
        if (installFailed)
        {
            Txt(g, "安装未能完成", 28, 112, 500, 30, 16f, CText, true);
            FillRound(g, 28, 154, 524, 168, 12f, Color.FromArgb(255, 243, 242));
            StrokeRound(g, 28.5f, 154.5f, 523, 167, 12f, Color.FromArgb(246, 200, 196), 1f);
            Txt(g, "安装过程中出现错误：", 48, 170, 480, 20, 10f, Color.FromArgb(170, 48, 48), true);
            using (StringFormat sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisWord;
                using (Font f = F(9f))
                using (Brush b = new SolidBrush(Color.FromArgb(120, 58, 58)))
                    g.DrawString(errorMsg, f, b, new RectangleF(48, 198, 484, 104), sf);
            }
            using (Font f = F(8.5f))
                Txt(g, "常见原因：目标目录没有写入权限、磁盘空间不足，或文件正被其他程序占用。", 30, 330, 520, 16, f, Color.FromArgb(140, 152, 172), StringAlignment.Near, StringAlignment.Near, false, false);
            return;
        }

        Txt(g, "正在安装 日省…", 28, 112, 500, 30, 16f, CText, true);
        using (Font f = F(9f))
            Txt(g, "请稍等几秒，安装程序正在把文件复制到你的电脑。", 28, 142, 520, 20, f, CSub, StringAlignment.Near, StringAlignment.Near, false, false);

        // 进度条
        float bx = 28f, by = 172f, bw = 524f, bh = 12f;
        FillRound(g, bx, by, bw, bh, 6f, Color.FromArgb(228, 235, 250));
        float fill = Math.Max(0f, Math.Min(1f, progressShown / 100f));
        if (fill > 0.001f)
        {
            float fw = Math.Max(bh, bw * fill);
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(bx, by, Math.Max(fw, 1f) + 1f, bh), CAccent, CAccent2, 0f))
            using (GraphicsPath p = RoundPath(bx, by, fw, bh, 6f))
                g.FillPath(b, p);
        }
        using (Font f = F(9.5f, FontStyle.Bold))
            Txt(g, ((int)Math.Round(progressShown)) + "%", bx, by + 20f, bw, 20, f, CAccent, StringAlignment.Far, StringAlignment.Center, false, false);
        using (Font f = F(9f))
            Txt(g, logs.Count > 0 ? logs[logs.Count - 1] : "准备中…", bx, by + 20f, bw - 60f, 20, f, Color.FromArgb(62, 78, 104), StringAlignment.Near, StringAlignment.Center, false, false);

        // 日志框
        FillRound(g, 28, 226, 524, 108, 10f, Color.FromArgb(247, 249, 254));
        StrokeRound(g, 28.5f, 226.5f, 523, 107, 10f, CLine, 1f);
        using (Font f = F(8.5f))
        {
            int start = Math.Max(0, logs.Count - 5);
            for (int i = start; i < logs.Count; i++)
            {
                float y = 238f + (i - start) * 18f;
                bool last = i == logs.Count - 1;
                using (SolidBrush b = new SolidBrush(last ? CAccent : Color.FromArgb(120, 132, 152))) g.FillEllipse(b, 42, y + 6.5f, 5, 5);
                Txt(g, logs[i], 56, y - 1, 480, 18, f, last ? Color.FromArgb(46, 68, 118) : Color.FromArgb(120, 132, 152), StringAlignment.Near, StringAlignment.Center, false, false);
            }
        }
    }

    // ---------------- 页面：完成 ----------------
    void DrawFinish(Graphics g)
    {
        // 大对勾
        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(28, 118, 52, 54), CAccent, CAccent2, 45f))
        using (GraphicsPath p = RoundPath(28, 120, 52, 52, 26f))
            g.FillPath(b, p);
        using (Pen p = new Pen(Color.White, 3.2f))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            g.DrawLines(p, new PointF[] { new PointF(41f, 146f), new PointF(51f, 156f), new PointF(68f, 136f) });
        }
        Txt(g, "安装完成！", 96, 116, 420, 32, 17f, CText, true);
        using (Font f = F(9.5f))
            Txt(g, "日省 v" + SetupInfo.Version + " 已经装好了，随时可以开始记录。", 97, 150, 460, 22, f, CSub, StringAlignment.Near, StringAlignment.Near, false, false);

        FillRound(g, 28, 190, 524, 46, 10f, Color.FromArgb(244, 247, 253));
        StrokeRound(g, 28.5f, 190.5f, 523, 45, 10f, CLine, 1f);
        using (Font f = F(8.5f))
            Txt(g, "安装位置", 42, 190, 80, 46, f, Color.FromArgb(138, 150, 170), StringAlignment.Near, StringAlignment.Center, false, false);
        using (Font f = F(9f))
            Txt(g, dir, 104, 190, 434, 46, f, CText, StringAlignment.Near, StringAlignment.Center, false, true);

        DrawCheck(g, 30, 254, "立即启动日省", optLaunch, "chk:launch");

        using (Font f = F(8.3f))
        {
            Txt(g, "以后可以从桌面快捷方式、开始菜单或「设置 → 应用」里找到日省。", 30, 292, 520, 16, f, Color.FromArgb(140, 152, 172), StringAlignment.Near, StringAlignment.Near, false, false);
            Txt(g, "每日记录保存在 %LOCALAPPDATA%\\Rixing，卸载程序默认不会删除它。", 30, 308, 520, 16, f, Color.FromArgb(140, 152, 172), StringAlignment.Near, StringAlignment.Near, false, false);
        }
    }

    // ---------------- 鼠标与键盘 ----------------
    Hit HitAt(float x, float y)
    {
        for (int i = hits.Count - 1; i >= 0; i--)
        {
            Hit h = hits[i];
            if (h.R.Contains(x, y)) return h;
        }
        return null;
    }

    void OnMove(object sender, MouseEventArgs e)
    {
        Hit h = HitAt(e.X / S, e.Y / S);
        string act = h != null ? h.Act : "";
        if (act != hover)
        {
            hover = act;
            Cursor = act.Length > 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    Hit pressHit;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        pressHit = e.Button == MouseButtons.Left ? HitAt(e.X / S, e.Y / S) : null;
        if (page == 1) Focus();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Hit h = e.Button == MouseButtons.Left ? HitAt(e.X / S, e.Y / S) : null;
        Hit pressed = pressHit;
        pressHit = null;
        if (pressed != null && h != null && h.Act == pressed.Act) Do(h.Act);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            Do("cancel");
            return true;
        }
        if (keyData == Keys.Enter)
        {
            if (page == 0) { Do("next"); return true; }
            if (page == 1) { Do("install"); return true; }
            if (page == 3) { Do("finish"); return true; }
            if (page == 2 && installFailed) { Do("retry"); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void Do(string act)
    {
        if (act == null) return;
        if (act == "cancel")
        {
            if (installing) return;
            Close();
            return;
        }
        if (act == "next")
        {
            page = 1; SyncInputs(); Invalidate(); txtPath.Focus(); txtPath.SelectAll();
            return;
        }
        if (act == "back")
        {
            if (installing) return;
            page = 0; SyncInputs(); Invalidate();
            return;
        }
        if (act == "browse")
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择日省的安装目录";
                dlg.ShowNewFolderButton = true;
                try { if (Directory.Exists(dir)) dlg.SelectedPath = dir; } catch { }
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    dir = dlg.SelectedPath;
                    if (!dir.EndsWith("\\Rixing", StringComparison.OrdinalIgnoreCase) && LooksInstalledFolder(dir)) dir = Path.Combine(dir, "Rixing");
                    dirErr = "";
                    SyncInputs(); Invalidate();
                }
            }
            return;
        }
        if (act == "chk:desktop") { optDesktop = !optDesktop; Invalidate(); return; }
        if (act == "chk:start") { optStart = !optStart; Invalidate(); return; }
        if (act == "chk:launch") { optLaunch = !optLaunch; Invalidate(); return; }
        if (act == "install")
        {
            if (installing) return;
            string d = (txtPath.Text ?? "").Trim();
            if (d.Length == 0) { dirErr = "请填写安装目录"; Invalidate(); return; }
            try
            {
                d = Path.GetFullPath(d);
                if (!Path.IsPathRooted(d)) throw new Exception();
                if (string.Equals(d.TrimEnd('\\'), Path.GetPathRoot(d).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    dirErr = "不能直接安装到磁盘根目录，请选择或新建一个文件夹"; Invalidate(); return;
                }
                foreach (char c in Path.GetInvalidPathChars()) { if (d.IndexOf(c) >= 0) throw new Exception(); }
            }
            catch { dirErr = "安装目录无效，请重新选择"; Invalidate(); return; }
            dir = d.TrimEnd('\\');
            dirErr = "";
            StartInstall();
            return;
        }
        if (act == "retry")
        {
            installFailed = false; installDone = false; errorMsg = ""; logs.Clear(); progressTarget = 0; progressShown = 0f;
            page = 1; SyncInputs(); Invalidate();
            return;
        }
        if (act == "finish")
        {
            if (optLaunch)
            {
                try { Process.Start(Path.Combine(dir, "Rixing.exe")); } catch { }
            }
            Close();
            return;
        }
        if (act == "openfolder")
        {
            try { Process.Start("explorer.exe", "\"" + dir + "\""); } catch { }
            return;
        }
    }

    bool LooksInstalledFolder(string d)
    {
        try
        {
            if (!Directory.Exists(d)) return false;
            if (Directory.GetFiles(d, "Rixing.exe", SearchOption.TopDirectoryOnly).Length > 0) return true;
        }
        catch { }
        return false;
    }

    void StartInstall()
    {
        installing = true;
        installFailed = false;
        installDone = false;
        errorMsg = "";
        logs.Clear();
        progressTarget = 0; progressShown = 0f;
        page = 2;
        SyncInputs();
        Invalidate();
        progTimer.Start();

        string target = dir;
        bool desk = optDesktop, start = optStart;
        Thread th = new Thread(delegate()
        {
            try
            {
                SetupInfo.Install(target, desk, start, delegate(string m, int p)
                {
                    try
                    {
                        BeginInvoke((Action)delegate
                        {
                            if (logs.Count == 0 || logs[logs.Count - 1] != m) logs.Add(m);
                            if (p > progressTarget) progressTarget = p;
                            Invalidate();
                        });
                    }
                    catch { }
                });
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        installing = false;
                        installDone = true;
                        progressTarget = 100;
                        progTimer.Stop();
                        page = 3;
                        Invalidate();
                    });
                }
                catch { }
            }
            catch (Exception ex)
            {
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        installing = false;
                        installFailed = true;
                        errorMsg = ex.Message;
                        progTimer.Stop();
                        progressShown = 0f; progressTarget = 0;
                        Invalidate();
                    });
                }
                catch { }
            }
        });
        th.IsBackground = true;
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
    }

    void OnClosing(object sender, FormClosingEventArgs e)
    {
        if (installing && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try { progTimer.Dispose(); } catch { }
            try { if (appIcon != null) appIcon.Dispose(); } catch { }
        }
        base.Dispose(disposing);
    }
}

static class SetupProgram
{
    [STAThread]
    static int Main(string[] args)
    {
        bool silent = false, desk = true, start = true;
        string dir = null;
        foreach (string a in args)
        {
            string s = a == null ? "" : a.Trim();
            if (string.Equals(s, "/S", StringComparison.OrdinalIgnoreCase) || string.Equals(s, "--silent", StringComparison.OrdinalIgnoreCase)) silent = true;
            else if (string.Equals(s, "/NODESKTOP", StringComparison.OrdinalIgnoreCase)) desk = false;
            else if (string.Equals(s, "/NOSTART", StringComparison.OrdinalIgnoreCase)) start = false;
            else if (s.StartsWith("/D=", StringComparison.OrdinalIgnoreCase)) dir = s.Substring(3).Trim('"');
            else if (s.StartsWith("/DIR=", StringComparison.OrdinalIgnoreCase)) dir = s.Substring(5).Trim('"');
        }
        if (string.IsNullOrEmpty(dir)) dir = SetupInfo.DefaultDir();

        if (silent)
        {
            try
            {
                SetupInfo.Install(dir, desk, start, delegate(string m, int p) { });
                return 0;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "Rixing-Setup-error.log"), ex.ToString(), Encoding.UTF8); } catch { }
                return 1;
            }
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new SetupForm());
        return 0;
    }
}

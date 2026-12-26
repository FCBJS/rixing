// 日省 · 卸载程序
// 用法：不带参数弹出确认界面；/S 静默卸载（保留记录）；/PURGE 连同记录数据一起删除。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class UninstallCore
{
    public const string AppTitle = "日省";
    public const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Rixing";
    public const string ManifestFile = ".rixing-files";

    public static string InstallDir()
    {
        return Path.GetFullPath(Path.GetDirectoryName(Application.ExecutablePath));
    }

    public static string DataDir()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rixing");
    }

    public static string InstalledVersion()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(UninstallRegPath))
            {
                if (k != null)
                {
                    string v = k.GetValue("DisplayVersion") as string;
                    if (!string.IsNullOrEmpty(v)) return v;
                }
            }
        }
        catch { }
        return "";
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
        Thread.Sleep(300);
    }

    static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    static void RemoveShortcuts()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        TryDeleteFile(Path.Combine(desktop, AppTitle + ".lnk"));
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        TryDeleteFile(Path.Combine(programs, AppTitle + ".lnk"));
        string smDir = Path.Combine(programs, AppTitle);
        try
        {
            if (Directory.Exists(smDir))
            {
                foreach (string f in Directory.GetFiles(smDir, "*.lnk")) TryDeleteFile(f);
                try { Directory.Delete(smDir, true); } catch { }
            }
        }
        catch { }
    }

    static void RemoveRegistry()
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Rixing", false); } catch { }
    }

    public static void DeleteDataDir()
    {
        string data = DataDir();
        string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rixing");
        if (!string.Equals(data.TrimEnd('\\'), expected.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
        for (int i = 0; i < 12; i++)
        {
            try
            {
                if (!Directory.Exists(data)) return;
                foreach (string f in Directory.GetFiles(data, "*", SearchOption.AllDirectories))
                {
                    try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
                }
                Directory.Delete(data, true);
                return;
            }
            catch { Thread.Sleep(300); }
        }
    }

    /// <summary>执行卸载（不删除程序自身目录，交给退出后的延迟清理）。</summary>
    public static void Run(bool purge, Action<string> report)
    {
        if (report == null) report = delegate(string s) { };
        report("正在关闭正在运行的程序…");
        StopRunning();
        report("正在移除快捷方式…");
        RemoveShortcuts();
        report("正在清理卸载信息…");
        RemoveRegistry();
        if (purge)
        {
            report("正在删除记录与设置…");
            DeleteDataDir();
        }
        report("正在收尾…");
    }

    /// <summary>退出后延迟删除安装目录里的程序文件；目录里若有其他文件则保留目录。</summary>
    public static void ScheduleCleanup()
    {
        try
        {
            string dir = InstallDir();
            if (string.IsNullOrEmpty(dir)) return;
            string trimmed = dir.TrimEnd('\\');
            string root = Path.GetPathRoot(dir);
            if (string.IsNullOrEmpty(trimmed) || trimmed.Length < 4) return;
            if (string.Equals(trimmed, (root ?? "").TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrEmpty(win) && trimmed.StartsWith(win.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return;
            // 只处理确实像日省安装目录的文件夹
            bool ours = File.Exists(Path.Combine(dir, ManifestFile)) || File.Exists(Path.Combine(dir, "Rixing.exe")) || File.Exists(Path.Combine(dir, "Uninstall.exe"));
            if (!ours) return;

            List<string> names = new List<string>();
            names.Add("Rixing.exe");
            names.Add("Uninstall.exe");
            names.Add(ManifestFile);
            try
            {
                string mf = Path.Combine(dir, ManifestFile);
                if (File.Exists(mf))
                {
                    foreach (string line in File.ReadAllLines(mf))
                    {
                        string n = line.Trim();
                        if (n.Length > 0 && n.IndexOf(':') < 0 && n.IndexOf("..") < 0 && !names.Contains(n)) names.Add(n);
                    }
                }
            }
            catch { }

            StringBuilder sb = new StringBuilder();
            sb.Append("/c ping -n 3 127.0.0.1 >nul");
            foreach (string n in names)
            {
                string path = Path.Combine(dir, n);
                sb.Append(" & del /f /q \"").Append(path).Append("\" >nul 2>nul");
            }
            sb.Append(" & rmdir \"").Append(dir).Append("\" >nul 2>nul");
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", sb.ToString());
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            // 工作目录不能留在安装目录里，否则 cmd 无法 rmdir 自己所在的当前目录
            psi.WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Process.Start(psi);
        }
        catch { }
    }
}

class UninstallForm : Form
{
    const float LW = 460f, LH = 312f;
    const string FONT = "Microsoft YaHei UI";
    static readonly Color CAccent = Color.FromArgb(59, 108, 246);
    static readonly Color CAccent2 = Color.FromArgb(122, 92, 246);
    static readonly Color CText = Color.FromArgb(24, 34, 54);
    static readonly Color CSub = Color.FromArgb(104, 118, 140);
    static readonly Color CLine = Color.FromArgb(226, 232, 243);

    float S = 1f;
    bool purge;
    bool hoverChk, hoverOk, hoverCancel;
    int hover = 0; // 1=卸载 2=取消 3=复选
    bool busy, finished;
    bool failed;
    string message = "";
    string status = "";
    Icon appIcon;
    RectangleF chkRect, okRect, cancelRect;

    public UninstallForm()
    {
        Text = "卸载 日省";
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
        ClientSize = new Size((int)Math.Round(LW * S), (int)Math.Round(LH * S));
        MouseMove += delegate(object s, MouseEventArgs e)
        {
            int h = Hit(e.X / S, e.Y / S);
            if (h != hover) { hover = h; Cursor = h != 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        };
        MouseDown += delegate(object s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || busy) return;
            pressed = Hit(e.X / S, e.Y / S);
        };
        MouseUp += delegate(object s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || busy) return;
            int h = Hit(e.X / S, e.Y / S);
            int pr = pressed;
            pressed = 0;
            if (pr == 0 || h != pr) return;
            if (h == 3 && !finished) { purge = !purge; Invalidate(); }
            else if (h == 1) { if (finished) Close(); else StartWork(); }
            else if (h == 2 && !finished) Close();
        };
    }

    int pressed;

    static Font F(float pt, FontStyle style = FontStyle.Regular)
    {
        return new Font(FONT, pt * 96f / 72f, style, GraphicsUnit.Pixel);
    }

    int Hit(float x, float y)
    {
        if (!finished && chkRect.Contains(x, y)) return 3;
        if (okRect.Contains(x, y)) return 1;
        if (!finished && cancelRect.Contains(x, y)) return 2;
        return 0;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && !busy) { Close(); return true; }
        if (keyData == Keys.Enter && !busy)
        {
            if (finished) { Close(); return true; }
            StartWork(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void StartWork()
    {
        busy = true; failed = false; status = "正在卸载…"; Invalidate();
        bool doPurge = purge;
        Thread th = new Thread(delegate()
        {
            string err = null;
            try
            {
                UninstallCore.Run(doPurge, delegate(string m)
                {
                    try { BeginInvoke((Action)delegate { status = m; Invalidate(); }); } catch { }
                });
            }
            catch (Exception ex) { err = ex.Message; }
            try
            {
                BeginInvoke((Action)delegate
                {
                    busy = false; finished = true; failed = err != null;
                    message = err != null ? ("卸载过程中出现问题：" + err) : (doPurge ? "日省已卸载，记录与设置已一并删除。" : "日省已卸载，记录与设置已保留。");
                    Invalidate();
                });
            }
            catch { }
        });
        th.IsBackground = true;
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
    }

    static GraphicsPath RoundPath(float x, float y, float w, float h, float r)
    {
        GraphicsPath p = new GraphicsPath();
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

    static void StrokeRound(Graphics g, float x, float y, float w, float h, float r, Color c, float wd)
    {
        using (GraphicsPath p = RoundPath(x, y, w, h, r))
        using (Pen pen = new Pen(c, wd)) g.DrawPath(pen, p);
    }

    static void Txt(Graphics g, string s, float x, float y, float w, float h, Font f, Color c, StringAlignment ha, StringAlignment va, bool wrap)
    {
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = ha; sf.LineAlignment = va;
            if (!wrap) { sf.FormatFlags = StringFormatFlags.NoWrap; sf.Trimming = StringTrimming.EllipsisCharacter; }
            using (Brush b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(x, y, w, h), sf);
        }
    }

    static void Txt(Graphics g, string s, float x, float y, float w, float h, float pt, Color c, bool bold, StringAlignment ha, bool wrap)
    {
        using (Font f = F(pt, bold ? FontStyle.Bold : FontStyle.Regular))
            Txt(g, s, x, y, w, h, f, c, ha, StringAlignment.Near, wrap);
    }

    void Btn(Graphics g, float x, float y, float w, float h, string label, bool primary, bool hot, bool enabled)
    {
        if (primary)
        {
            Color c1 = enabled ? (hot ? Color.FromArgb(76, 122, 255) : Color.FromArgb(59, 108, 246)) : Color.FromArgb(178, 192, 220);
            Color c2 = enabled ? (hot ? Color.FromArgb(136, 108, 252) : Color.FromArgb(112, 92, 246)) : Color.FromArgb(186, 198, 224);
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x, y - 1, w, h + 2), c1, c2, 0f))
            using (GraphicsPath p = RoundPath(x, y, w, h, 9f)) g.FillPath(b, p);
            using (Font f = F(9.5f, FontStyle.Bold))
                Txt(g, label, x, y - 0.5f, w, h, f, Color.White, StringAlignment.Center, StringAlignment.Center, false);
        }
        else
        {
            if (hot && enabled) FillRound(g, x, y, w, h, 9f, Color.FromArgb(236, 241, 250));
            using (Font f = F(9.5f))
                Txt(g, label, x, y - 0.5f, w, h, f, enabled ? CSub : Color.FromArgb(178, 186, 200), StringAlignment.Center, StringAlignment.Center, false);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Color.FromArgb(248, 250, 253));
        g.ScaleTransform(S, S);

        // 顶栏
        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, LW, 80f), Color.White, Color.FromArgb(243, 247, 254), 90f))
            g.FillRectangle(b, 0, 0, LW, 80f);
        using (Pen p = new Pen(CLine, 1f)) g.DrawLine(p, 0, 79.5f, LW, 79.5f);
        if (appIcon != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawIcon(appIcon, new Rectangle(24, 18, 44, 44));
        }
        Txt(g, "卸载 日省", 82, 17, 320, 26, 14f, CText, true, StringAlignment.Near, false);
        string ver = UninstallCore.InstalledVersion();
        Txt(g, (ver.Length > 0 ? "版本 v" + ver + " · " : "") + "每日总结", 83, 42, 320, 18, 8.5f, CSub, false, StringAlignment.Near, false);

        float okW = 104f, okH = 36f, okX = LW - 24f - okW, cancelX = okX - 8f - 82f, okY = LH - 14f - okH;

        if (!finished)
        {
            float y = 100f;
            using (Font f = F(10f))
                Txt(g, "确定要从这台电脑上卸载「日省」吗？", 28, y, 410, 22, f, CText, StringAlignment.Near, StringAlignment.Near, false);
            using (Font f = F(8.8f))
            {
                Txt(g, "程序文件将从下面的目录移除：", 28, y + 34, 400, 18, f, CSub, StringAlignment.Near, StringAlignment.Near, false);
            }
            FillRound(g, 28, y + 56, LW - 56, 34, 8f, Color.FromArgb(244, 247, 253));
            Txt(g, UninstallCore.InstallDir(), 40, y + 56, LW - 80, 34, 8.8f, CText, false, StringAlignment.Near, false);

            // 复选框
            chkRect = new RectangleF(26, y + 102, 410, 26);
            float hs = 18f;
            FillRound(g, 28, y + 106, hs, hs, 5f, purge ? CAccent : Color.White);
            StrokeRound(g, 28.5f, y + 106.5f, hs - 1, hs - 1, 5f, purge ? CAccent : (hover == 3 ? Color.FromArgb(150, 170, 210) : Color.FromArgb(196, 206, 224)), 1.2f);
            if (purge)
            {
                using (Pen p = new Pen(Color.White, 2.1f))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[] { new PointF(32.2f, y + 115.2f), new PointF(35.8f, y + 118.8f), new PointF(41.8f, y + 111.6f) });
                }
            }
            Txt(g, "同时删除我的记录与设置（" + UninstallCore.DataDir() + "）", 56, y + 104, 390, 24, 8.8f, CText, false, StringAlignment.Near, false);
            using (Font f = F(8.2f))
                Txt(g, purge ? "记录删除后无法恢复。" : "不勾选则只卸载程序，你的每日记录会完整保留，重新安装后还能继续用。", 57, y + 128, 380, 18, f, purge ? Color.FromArgb(190, 90, 40) : Color.FromArgb(140, 152, 172), StringAlignment.Near, StringAlignment.Near, false);

            okRect = new RectangleF(okX, okY, okW, okH);
            cancelRect = new RectangleF(cancelX, okY, 82f, okH);
            Btn(g, okX, okY, okW, okH, busy ? "请稍候…" : "卸载", true, hover == 1, !busy);
            Btn(g, cancelX, okY, 82f, okH, "取消", false, hover == 2, !busy);
            if (busy)
            {
                using (Font f = F(8.5f))
                    Txt(g, string.IsNullOrEmpty(status) ? "正在卸载…" : status, 28, okY, 300, okH, f, CAccent, StringAlignment.Near, StringAlignment.Center, false);
            }
        }
        else
        {
            float y = 104f;
            Color c1 = failed ? Color.FromArgb(230, 110, 90) : CAccent;
            Color c2 = failed ? Color.FromArgb(240, 140, 100) : CAccent2;
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(28, y, 44, 46), c1, c2, 45f))
            using (GraphicsPath p = RoundPath(28, y, 44, 44, 22f)) g.FillPath(b, p);
            if (!failed)
            {
                using (Pen p = new Pen(Color.White, 2.8f))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[] { new PointF(39f, y + 23f), new PointF(47f, y + 31f), new PointF(61f, y + 14f) });
                }
            }
            else
            {
                using (Pen p = new Pen(Color.White, 2.8f))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                    g.DrawLine(p, 41f, y + 13f, 59f, y + 31f);
                    g.DrawLine(p, 59f, y + 13f, 41f, y + 31f);
                }
            }
            Txt(g, failed ? "卸载完成，但有部分项目未能清理" : "卸载完成", 84, y - 2, 350, 28, 14f, CText, true, StringAlignment.Near, false);
            using (StringFormat sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisWord;
                using (Font f = F(9f))
                using (Brush b = new SolidBrush(Color.FromArgb(78, 92, 114)))
                    g.DrawString(message, f, b, new RectangleF(28, y + 62, LW - 56, 70), sf);
            }
            using (Font f = F(8.2f))
                Txt(g, "感谢用过日省，祝你每天都有进度。", 28, y + 138, 380, 18, f, Color.FromArgb(140, 152, 172), StringAlignment.Near, StringAlignment.Near, false);

            okRect = new RectangleF(okX, okY, okW, okH);
            Btn(g, okX, okY, okW, okH, "完成", true, hover == 1, true);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (busy) { e.Cancel = true; return; }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { try { if (appIcon != null) appIcon.Dispose(); } catch { } }
        base.Dispose(disposing);
    }
}

static class UninstallProgram
{
    [STAThread]
    static int Main(string[] args)
    {
        bool silent = false, purge = false;
        foreach (string a in args)
        {
            string s = a == null ? "" : a.Trim();
            if (string.Equals(s, "/S", StringComparison.OrdinalIgnoreCase) || string.Equals(s, "--silent", StringComparison.OrdinalIgnoreCase)) silent = true;
            if (string.Equals(s, "/PURGE", StringComparison.OrdinalIgnoreCase) || string.Equals(s, "--purge", StringComparison.OrdinalIgnoreCase)) purge = true;
        }

        if (silent)
        {
            try
            {
                UninstallCore.Run(purge, delegate(string m) { });
            }
            catch { }
            UninstallCore.ScheduleCleanup();
            return 0;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        UninstallForm f = new UninstallForm();
        Application.Run(f);
        // 界面关闭后再安排延迟清理，确保卸载器自身退出后能删掉安装目录
        UninstallCore.ScheduleCleanup();
        return 0;
    }
}

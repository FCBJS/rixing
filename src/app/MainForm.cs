// 日省 · 主窗口（原生 WinForms，窗口内容全部由 Canvas 自绘）
using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

class MainForm : Form
{
    readonly Canvas canvas;
    readonly Timer remindTimer;

    public MainForm()
    {
        Text = "日省 · 每日总结";
        try
        {
            using (System.IO.Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                if (st != null) Icon = new Icon(st);
        }
        catch { }
        BackColor = Color.FromArgb(238, 243, 251);
        Font = new Font("Microsoft YaHei UI", 9f);
        KeyPreview = true;
        DoubleBuffered = true;

        float s = 1f;
        try { using (Graphics g = CreateGraphics()) s = g.DpiX / 96f; } catch { }
        Ui.S = Math.Max(1f, s);

        canvas = new Canvas();
        canvas.Dock = DockStyle.Fill;
        Controls.Add(canvas);

        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        float logicalH = Math.Min(900f, Math.Max(600f, wa.Height / Ui.S - 50f));
        int cw = (int)Math.Round(504 * Ui.S);
        int ch = (int)Math.Round(logicalH * Ui.S);
        ClientSize = new Size(cw, ch);
        MinimumSize = new Size((int)Math.Round(380 * Ui.S), (int)Math.Round(520 * Ui.S));
        StartPosition = FormStartPosition.CenterScreen;

        KeyDown += delegate(object sender, KeyEventArgs e) { canvas.HandleKey(e); };

        remindTimer = new Timer();
        remindTimer.Interval = 30000;
        remindTimer.Tick += delegate { canvas.ReminderTick(); };
        remindTimer.Start();
        Shown += delegate { canvas.ReminderTick(); canvas.Focus(); };
    }
}

// 日省 · Windows 原生桌面版入口
// 单文件 exe：不启动本地网页服务、不依赖浏览器、不使用 WebView。
using System;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hWnd);

    [STAThread]
    static int Main(string[] args)
    {
        bool created;
        using (Mutex mutex = new Mutex(true, "Local\\Rixing.Native.SingleInstance", out created))
        {
            if (!created)
            {
                IntPtr h = FindWindow(null, "日省 · 每日总结");
                if (h != IntPtr.Zero)
                {
                    ShowWindow(h, 9);
                    SetForegroundWindow(h);
                }
                return 0;
            }

            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch { }

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                try
                {
                    Directory.CreateDirectory(Store.DataDir);
                    File.AppendAllText(Path.Combine(Store.DataDir, "error.log"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + e.Exception + "\r\n", Encoding.UTF8);
                }
                catch { }
                MessageBox.Show("日省遇到了一点问题：\n" + e.Exception.Message + "\n\n记录不受影响，重新打开即可。", "日省", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            App.Init();
            Application.Run(new MainForm());
            return 0;
        }
    }
}

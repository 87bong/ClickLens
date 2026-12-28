using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ClickLens
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            using (var mutex = new Mutex(true, "Local\\" + AppInfo.Name + "_SingleInstance_7F3A", out created))
            {
                if (!created)
                {
                    // 이미 실행 중이면 기존 창을 띄우고 끝냄
                    Native.PostMessage(Native.HWND_BROADCAST, HotkeyManager.WM_SHOWME, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => LogError(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => LogError(e.ExceptionObject as Exception);

                bool startHidden = Array.Exists(args, a => a.Equals("/tray", StringComparison.OrdinalIgnoreCase));
                Application.Run(new TrayApp(startHidden));
                GC.KeepAlive(mutex);
            }
        }

        public static void LogError(Exception ex)
        {
            if (ex == null) return;
            try
            {
                string dir = Settings.DataDir ?? Path.GetTempPath();
                File.AppendAllText(Path.Combine(dir, AppInfo.Name + "_error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  v" + AppInfo.Version + "\r\n" + ex + "\r\n\r\n");
            }
            catch { }
        }
    }
}

using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace FireTabletManager
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            bool first;
            using (var only = new Mutex(true, "FireTabletManager.SingleInstance", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "FireTabletManager.Show"))
            {
                // A second launch just brings the running one to the front.
                if (!first) { show.Set(); return; }
                if (Environment.OSVersion.Platform == PlatformID.Win32NT) SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var form = new MainForm(args.Contains("--tray"));
                ThreadPool.RegisterWaitForSingleObject(show, (s, timedOut) => form.BeginInvoke(new Action(form.Reveal)), null, -1, false);
                Application.Run(form);
            }
        }
    }
}

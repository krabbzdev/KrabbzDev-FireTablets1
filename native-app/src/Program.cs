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
            // Run by the Windows job: sync with no window at all (this program has no console), then leave.
            if (args.Contains("--sync")) { Environment.Exit(Sync.RunScheduled()); return; }
            bool first;
            using (var only = new Mutex(true, "FireTabletManager.SingleInstance", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "FireTabletManager.Show"))
            {
                // A second launch just brings the running one to the front.
                if (!first) { show.Set(); return; }
                if (Environment.OSVersion.Platform == PlatformID.Win32NT) SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var settings = AppSettings.Load();
                Ui.Appearance(settings.Appearance);
                // An update puts the "start with Windows" entry back; take it out again if it was switched off.
                if (settings.NoStartWithWindows) MainForm.SetStartWithWindows(false);
                ToolStripManager.Renderer = new MenuLook();
                var form = new MainForm(args.Contains("--tray") && !(settings.OpenAtSignIn && !args.Contains("--updated")));
                ThreadPool.RegisterWaitForSingleObject(show, (s, timedOut) => form.BeginInvoke(new Action(form.Reveal)), null, -1, false);
                Application.Run(form);
            }
        }
    }
}

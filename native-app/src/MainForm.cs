// The main window and the tray icon. Closing the window only hides it; Exit is on the tray menu.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FireTabletManager
{
    public class MainForm : Form
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "FireTabletManager";

        class CardView { public Tablet Tablet; public Label Head; public Label Detail; public Label Message; public PictureBox Shot; public bool Busy; }

        readonly NotifyIcon tray = new NotifyIcon();
        readonly List<CardView> cards = new List<CardView>();
        readonly FlowLayoutPanel tabletList;
        readonly Label syncHead, syncDetail, syncSetup;
        readonly TextBox log;
        readonly Button syncNow;
        readonly ToolStripMenuItem trayStatus, traySync;
        List<Tablet> tablets = Store.LoadTablets();
        string lastAlert = "";
        bool syncing, checking, exiting, startHidden;

        public MainForm(bool startHidden)
        {
            this.startHidden = startHidden;
            Text = "Fire Tablet Manager";
            ClientSize = new Size(750, 700);
            MinimumSize = new Size(500, 400);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Ui.Back; ForeColor = Ui.Ink; Font = new Font("Segoe UI", 9f);
            Icon = Ui.StatusIcon(Light.Ok);

            syncHead = Ui.Label("Checking...", false, 12f, true);
            syncDetail = Ui.Label("", true);
            syncSetup = Ui.Label("", true);
            syncNow = Ui.Button("Sync now", SyncNow, true);
            log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 660, Height = 90, BackColor = Ui.Back, ForeColor = Ui.Ink };
            var syncCard = Ui.Stack(Ui.Label("Photo sync (this PC)", false, 10f, true), syncHead, syncDetail,
                Ui.Row(syncNow, Ui.Button("Check again", async () => await CheckSync()), Ui.Button("iCloud album link", SetAlbum)),
                Ui.Row(Ui.Button("Set up nightly sync", SetUpNightly), Ui.Button("Turn off nightly sync", RemoveNightly), Ui.Button("Install Node.js", InstallNode)),
                syncSetup, log);

            tabletList = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };

            var boot = new CheckBox { Text = "Start with Windows", AutoSize = true, Checked = StartsWithWindows() };
            boot.CheckedChanged += (s, e) => SetStartWithWindows(boot.Checked);
            var bottom = Ui.Stack(Ui.Row(Ui.Button("Scan for tablets", () => { if (Dialogs.Scan(this, tablets)) TabletsChanged(); }),
                Ui.Button("Add tablet", AddTablet)), boot, Ui.Label("Version " + Application.ProductVersion + ". Closing this window keeps the app in the tray.", true));

            var body = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(14) };
            body.Controls.AddRange(new Control[] { syncCard, tabletList, bottom });
            Controls.Add(body);
            BuildCards();

            trayStatus = new ToolStripMenuItem("Checking...") { Enabled = false };
            traySync = new ToolStripMenuItem("Sync now", null, (s, e) => SyncNow());
            var menu = new ContextMenuStrip();
            menu.Items.AddRange(new ToolStripItem[] { trayStatus, new ToolStripSeparator(), new ToolStripMenuItem("Open", null, (s, e) => Reveal()), traySync,
                new ToolStripMenuItem("Exit", null, (s, e) => { exiting = true; Close(); }) });
            tray.ContextMenuStrip = menu;
            tray.Icon = Ui.StatusIcon(Light.None);
            tray.Text = "Fire Tablet Manager";
            tray.Visible = true;
            tray.DoubleClick += (s, e) => Reveal();
            tray.BalloonTipClicked += (s, e) => Reveal();

            var syncTimer = new Timer { Interval = 5 * 60000 };
            syncTimer.Tick += async (s, e) => await CheckSync();
            var tabletTimer = new Timer { Interval = 60000 };
            tabletTimer.Tick += (s, e) => { if (Visible) RefreshTablets(); };
            syncTimer.Start();
            tabletTimer.Start();

            var manual = Sync.ReadManual();
            if (manual != null) log.Text = manual.Log;
            CreateHandle(); // so background work can report back even while hidden at sign-in
            BeginInvoke(new Action(async () => { await CheckSync(); RefreshTablets(); }));
        }

        // Started by Windows at sign-in: stay in the tray.
        protected override void SetVisibleCore(bool value)
        {
            if (startHidden) { startHidden = false; value = false; }
            base.SetVisibleCore(value);
        }

        public void Reveal()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            RefreshTablets();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            else { tray.Visible = false; }
            base.OnFormClosing(e);
        }

        // ---- sync ----
        async Task CheckSync()
        {
            if (syncing) { Show(new Verdict(Light.Busy, "Syncing now...", "This takes a few minutes.")); return; }
            if (checking) return;
            checking = true;
            var job = await Task.Run(() => Sync.ReadJob());
            checking = false;
            if (syncing) return;
            Show(SyncJudge.Judge(job, Sync.ReadManual(), DateTime.Now));
            syncNow.Enabled = traySync.Enabled = Sync.Ready && job.State != 4;
        }

        void Show(Verdict v)
        {
            syncHead.Text = "\u25CF " + v.Head;
            syncHead.ForeColor = Ui.ColorOf(v.Light);
            syncDetail.Text = v.Detail;
            var missing = new List<string>();
            if (!Sync.HasAlbum) missing.Add("the iCloud album link");
            if (Sync.NodePath() == null) missing.Add("Node.js");
            if (!System.IO.File.Exists(System.IO.Path.Combine(Sync.Folder, "sync.js"))) missing.Add("Set up nightly sync");
            syncSetup.Text = missing.Count == 0 ? "This PC is ready to sync." : "Still needed on this PC: " + string.Join(", ", missing.ToArray()) + ".";
            trayStatus.Text = v.Head;
            tray.Icon = Ui.StatusIcon(v.Light);
            tray.Text = ("Photo sync: " + v.Head).Length > 63 ? ("Photo sync: " + v.Head).Substring(0, 63) : "Photo sync: " + v.Head;
            if (v.Light == Light.Bad && v.Head + v.Detail != lastAlert)
            {
                lastAlert = v.Head + v.Detail;
                tray.ShowBalloonTip(10000, "Photo sync: " + v.Head, v.Detail.Length > 0 ? v.Detail : "Open the app for details.", ToolTipIcon.Warning);
            }
            if (v.Light == Light.Ok) lastAlert = "";
        }

        async void SyncNow()
        {
            if (syncing || !Sync.Ready) return;
            syncing = true;
            syncNow.Enabled = traySync.Enabled = false;
            log.Clear();
            await CheckSync();
            await Task.Run(() => Sync.Run(line => BeginInvoke(new Action(() => log.AppendText(line + "\r\n")))));
            syncing = false;
            await CheckSync();
        }

        async void SetAlbum()
        {
            if (!Dialogs.AlbumLink(this)) return;
            TryWriteSyncFiles();
            await CheckSync();
        }

        bool TryWriteSyncFiles()
        {
            try { Sync.WriteFiles(tablets); return true; }
            catch (Exception e) { MessageBox.Show(this, "Could not update " + Sync.Folder + ": " + e.Message); return false; }
        }

        async void SetUpNightly()
        {
            if (!Ui.Confirm(this, "Run the photo sync from this PC every night at 3 AM?\n\nOnly one PC should do this. Windows will ask for administrator permission.")) return;
            try
            {
                if (!TryWriteSyncFiles()) return;
                bool ok = await Task.Run(() => Sync.SetUpNightly());
                MessageBox.Show(this, ok ? (Sync.HasAlbum ? "Done. Press Sync now to test it." : "Done. Now add the iCloud album link.") : "Windows did not set it up.");
            }
            catch (Exception e) { MessageBox.Show(this, e.Message); }
            await CheckSync();
        }

        async void RemoveNightly()
        {
            if (!Ui.Confirm(this, "Stop the nightly photo sync on this PC?")) return;
            bool ok = await Task.Run(() => Sync.RemoveNightly());
            if (!ok) MessageBox.Show(this, "Windows did not remove it.");
            await CheckSync();
        }

        void InstallNode()
        {
            if (Sync.NodePath() != null) { MessageBox.Show(this, "Node.js is already installed."); return; }
            if (Ui.Confirm(this, "Install Node.js with Windows' installer (winget)? A window opens to show progress.")) Sync.InstallNode();
        }

        // ---- tablets ----
        void BuildCards()
        {
            tabletList.Controls.Clear();
            cards.Clear();
            foreach (var t in tablets)
            {
                var card = new CardView { Tablet = t, Head = Ui.Label("Checking...", false, 11f, true), Detail = Ui.Label("", true), Message = Ui.Label("", true),
                    Shot = new PictureBox { Width = 480, Height = 300, SizeMode = PictureBoxSizeMode.Zoom, Visible = false } };
                string role = t.Role == "photos" ? "photo frame" : t.Role == "tracker" ? "plane tracker" : "tablet";
                var buttons = Ui.Row(
                    Command(card, "Screen dark", "startScreensaver"), Command(card, "Wake", "stopScreensaver"),
                    Command(card, "Reload page", "loadStartUrl"), Command(card, "Restart kiosk", "restartApp"),
                    Ui.Button("Screenshot", async () => await Screenshot(card)),
                    Ui.Button("Admin", () => { using (var f = new AdminForm(card.Tablet)) f.ShowDialog(this); RefreshTablets(); }, true),
                    Ui.Button("Edit", () => { if (Dialogs.EditTablet(this, card.Tablet, tablets)) TabletsChanged(); }),
                    Ui.Button("Remove", () => { if (Ui.Confirm(this, "Remove " + card.Tablet.Name + " from this app? The tablet itself is not changed.")) { tablets.Remove(card.Tablet); TabletsChanged(); } }));
                tabletList.Controls.Add(Ui.Stack(Ui.Label(t.Name + " - " + role + " - " + t.Ip, false, 10f, true), card.Head, card.Detail, buttons, card.Message, card.Shot));
                cards.Add(card);
            }
        }

        void AddTablet()
        {
            var t = new Tablet { Role = "other" };
            if (!Dialogs.EditTablet(this, t, tablets)) return;
            tablets.Add(t);
            TabletsChanged();
        }

        void TabletsChanged()
        {
            try { Store.SaveTablets(tablets); }
            catch (Exception e) { MessageBox.Show(this, "Could not save the tablet list: " + e.Message); }
            // Keep the nightly sync's list of photo frames current, if this PC runs it.
            if (System.IO.File.Exists(System.IO.Path.Combine(Sync.Folder, "sync.js"))) TryWriteSyncFiles();
            BuildCards();
            RefreshTablets();
        }

        Button Command(CardView card, string label, string cmd)
        {
            return Ui.Button(label, async () =>
            {
                card.Message.Text = label + "...";
                try { await Task.Run(() => Fully.Json(card.Tablet, cmd, null)); card.Message.Text = label + ": sent."; await Task.Delay(3000); await Refresh(card); }
                catch (Exception e) { card.Message.Text = e.Message; }
            });
        }

        async Task Screenshot(CardView card)
        {
            card.Message.Text = "Taking screenshot...";
            try
            {
                var bytes = await Task.Run(() => Fully.Bytes(card.Tablet, "getScreenshot", null));
                Image image;
                try { image = Image.FromStream(new System.IO.MemoryStream(bytes)); }
                catch (ArgumentException) { Fully.Parse(System.Text.Encoding.UTF8.GetString(bytes)); throw new Exception("No picture came back."); }
                var old = card.Shot.Image;
                card.Shot.Image = image; card.Shot.Visible = true;
                if (old != null) old.Dispose();
                card.Message.Text = "Taken " + DateTime.Now.ToShortTimeString() + ".";
            }
            catch (Exception e) { card.Message.Text = e.Message; }
        }

        void RefreshTablets()
        {
            foreach (var card in cards.ToList()) {
#pragma warning disable 4014
                Refresh(card);
#pragma warning restore 4014
            }
        }

        async Task Refresh(CardView card)
        {
            if (card.Busy) return;
            card.Busy = true;
            try
            {
                var info = await Task.Run(() => Fully.Json(card.Tablet, "getDeviceInfo", null));
                card.Head.Text = "\u25CF Online"; card.Head.ForeColor = Ui.ColorOf(Light.Ok);
                card.Detail.Text = Fully.Describe(info);
            }
            catch (Exception e)
            {
                card.Head.Text = "\u25CF Not responding"; card.Head.ForeColor = Ui.ColorOf(Light.Bad);
                card.Detail.Text = e.Message;
            }
            card.Busy = false;
        }

        // ---- start with Windows (the installer sets the same value) ----
        static bool StartsWithWindows()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) return key != null && key.GetValue(RunName) != null;
        }

        static void SetStartWithWindows(bool on)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray");
                else key.DeleteValue(RunName, false);
            }
        }
    }
}

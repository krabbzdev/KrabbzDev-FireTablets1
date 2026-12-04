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

        class CardView { public Tablet Tablet; public Label Kind; public Label Head; public Label Detail; public Label Message; public PictureBox Shot; public Button LogIn; public ToolStripMenuItem TrayItem; public bool Busy; }

        readonly NotifyIcon tray = new NotifyIcon();
        readonly List<CardView> cards = new List<CardView>();
        readonly FlowLayoutPanel tabletList;
        readonly Label syncHead, syncDetail, syncSetup;
        readonly TextBox log;
        readonly Button syncNow;
        readonly ToolStripMenuItem trayStatus, traySync;
        List<Tablet> tablets = Store.LoadTablets();
        string lastAlert = "";
        bool syncing, checking, exiting, startHidden, updating;
        AppSettings settings = AppSettings.Load();
        DateTime lastUpdateCheck = DateTime.MinValue;
        ToolStripMenuItem trayVersion;
        ContextMenuStrip trayMenu;

        public MainForm(bool startHidden)
        {
            this.startHidden = startHidden;
            SyncJudge.StaleHours = settings.LongestGapHours() + 2;
            Text = Updater.AppName;
            ClientSize = new Size(760, 820);
            MinimumSize = new Size(500, 400);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Ui.Back; ForeColor = Ui.Ink; Font = new Font("Segoe UI", 9f);
            Icon = Ui.StatusIcon(Light.Ok);
            Ui.TitleBar(this);

            syncHead = Ui.Label("Checking...", false, 12f, true);
            syncDetail = Ui.Label("", true);
            syncSetup = Ui.Label("", true);
            syncNow = Ui.Button("Sync now", "sync", SyncNow, true);
            log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 660, Height = 90, BackColor = Ui.Soft, ForeColor = Ui.Ink, BorderStyle = BorderStyle.None };
            log.TextChanged += (s, e) => log.Visible = log.TextLength > 0;
            log.Visible = false;
            var syncCard = Ui.Stack(Ui.Label("PHOTO SYNC ON THIS PC", true, 8f, true), syncHead, syncDetail, syncSetup,
                Ui.Row(syncNow, Ui.Button("iCloud album link", SetAlbum),
                    Ui.Menu("More \u25BE", Ui.Item("Check again", async () => await CheckSync()), Ui.Item("Set up nightly sync", SetUpNightly), Ui.Item("Sync schedule", () => OpenSettings(2)),
                        Ui.Item("Turn off nightly sync", RemoveNightly), Ui.Item("Install Node.js", InstallNode))),
                log);

            tabletList = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };

            var header = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 10), WrapContents = false };
            var title = Ui.Label(Updater.AppName, false, 15f, true);
            title.Margin = new Padding(2, 2, 14, 0);
            header.Controls.AddRange(new Control[] { title, Ui.Button("Settings", "gear", OpenSettings, true),
                Ui.Button("Add tablet", "plus", AddTablet), Ui.Button("Scan", "search", () => { if (Dialogs.Scan(this, tablets)) TabletsChanged(); }) });
            var coffee = Ui.Button("Buy me a coffee", "coffee", () => SettingsForm.Open(Updater.CoffeeUrl));
            ((RoundButton)coffee).Glyph = Art.Glyph("coffee", Color.Black);
            coffee.BackColor = Color.FromArgb(255, 221, 0); coffee.ForeColor = Color.Black;
            var bottom = Ui.Stack(Ui.Row(Ui.Button("Update now", "update", () => CheckForUpdate(true), true), coffee),
                Ui.Label("Version " + Application.ProductVersion + ". Closing this window keeps the app in the tray.", true));

            var body = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(18, 16, 18, 16) };
            body.Controls.AddRange(new Control[] { header, syncCard, tabletList, bottom });
            Controls.Add(body);
            BuildCards();

            trayStatus = new ToolStripMenuItem("Checking...") { Enabled = false };
            trayVersion = new ToolStripMenuItem("Version " + Application.ProductVersion) { Enabled = false };
            traySync = new ToolStripMenuItem("Sync now", null, (s, e) => SyncNow());
            var menu = new ContextMenuStrip();
            menu.Items.AddRange(new ToolStripItem[] { trayStatus, new ToolStripSeparator(), new ToolStripMenuItem("Open", null, (s, e) => Reveal()), traySync,
                new ToolStripSeparator(),
                new ToolStripMenuItem("All screens dark", null, (s, e) => AllTablets("startScreensaver", "Screens dark")),
                new ToolStripMenuItem("Wake all screens", null, (s, e) => AllTablets("stopScreensaver", "Wake screens")),
                new ToolStripSeparator(),
                new ToolStripMenuItem("Settings...", null, (s, e) => OpenSettings()),
                new ToolStripMenuItem("Update now", null, (s, e) => CheckForUpdate(true)),
                new ToolStripMenuItem("Help", null, (s, e) => SettingsForm.Open(Updater.ProjectPage + "#readme")),
                new ToolStripMenuItem("What's new", null, (s, e) => SettingsForm.Open(Updater.ProjectPage + "/releases")),
                new ToolStripMenuItem("Send feedback", null, (s, e) => SettingsForm.Open(Updater.ProjectPage + "/issues/new")),
                new ToolStripMenuItem("Buy me a coffee", Art.Glyph("coffee", Color.FromArgb(200, 150, 0)), (s, e) => SettingsForm.Open(Updater.CoffeeUrl)),
                new ToolStripSeparator(),
                new ToolStripMenuItem("Exit", null, (s, e) => { exiting = true; Close(); }),
                new ToolStripSeparator(), trayVersion });
            tray.ContextMenuStrip = trayMenu = menu;
            TrayTablets();
            tray.Icon = Ui.StatusIcon(Light.None);
            tray.Text = Updater.AppName;
            tray.Visible = true;
            tray.DoubleClick += (s, e) => Reveal();
            tray.BalloonTipClicked += (s, e) => Reveal();

            var syncTimer = new Timer { Interval = 5 * 60000 };
            syncTimer.Tick += async (s, e) => await CheckSync();
            var tabletTimer = new Timer { Interval = 2 * 60000 };
            tabletTimer.Tick += (s, e) => RefreshTablets(); // also while hidden, so the tray menu stays current
            syncTimer.Start();
            var updateTimer = new Timer { Interval = 10 * 60000 };
            updateTimer.Tick += (s, e) => { if (settings.AutoUpdate && !Visible && DateTime.Now - lastUpdateCheck >= TimeSpan.FromHours(settings.CheckHours)) CheckForUpdate(false); };
            updateTimer.Start();
            tabletTimer.Start();

            var manual = Sync.ReadManual();
            if (manual != null) log.Text = manual.Log;
            CreateHandle(); // so background work can report back even while hidden at sign-in
            BeginInvoke(new Action(async () =>
            {
                // On the PC that runs the nightly job, bring its copy of the sync files up to date with this version.
                var job = await Task.Run(() => Sync.ReadJob());
                if (job.Exists) { try { Sync.WriteFiles(tablets); } catch (Exception) { /* tried again at the next Sync now */ } }
                await CheckSync();
                RefreshTablets();
                if (settings.AutoUpdate && startHidden == false && !Visible) CheckForUpdate(false);
            }));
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
            if (settings.NotifyOnFail && v.Light == Light.Bad && v.Head + v.Detail != lastAlert)
            {
                lastAlert = v.Head + v.Detail;
                tray.ShowBalloonTip(10000, "Photo sync: " + v.Head, v.Detail.Length > 0 ? v.Detail : "Open the app for details.", ToolTipIcon.Warning);
            }
            if (v.Light == Light.Ok) lastAlert = "";
        }

        async void SyncNow()
        {
            if (syncing || !Sync.Ready || !TryWriteSyncFiles()) return;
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
            if (!Ui.Confirm(this, "Run the photo sync from this PC " + settings.ScheduleText() + "?\n\nOnly one PC should do this. Windows will ask for administrator permission.")) return;
            try
            {
                if (!TryWriteSyncFiles()) return;
                bool ok = await Task.Run(() => Sync.SetUpNightly(settings));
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
                card.LogIn = Ui.Button("Log in", "key", () => { if (Dialogs.LogIn(this, card.Tablet)) { var ignored = Refresh(card); } }, true);
                card.LogIn.Visible = false;
                var buttons = Ui.Row(card.LogIn,
                    Command(card, "Screen dark", "moon", "startScreensaver"), Command(card, "Wake", "sun", "stopScreensaver"), Command(card, "Reload page", "reload", "loadStartUrl"),
                    Ui.Button("Screenshot", "camera", async () => await Screenshot(card)),
                    Ui.Button("Admin", "gear", () => { using (var f = new AdminForm(card.Tablet)) f.ShowDialog(this); RefreshTablets(); }),
                    Ui.Menu("More \u25BE",
                        Ui.Item("Log in (password)", () => { if (Dialogs.LogIn(this, card.Tablet)) RefreshTablets(); }),
                        Ui.Item("Open the tablet's own admin page", () => SettingsForm.Open("http://" + card.Tablet.Ip + ":2323/")),
                        Ui.Item("Screen hours", () => OpenSettings(SettingsForm.ScreensPage)),
                        Ui.Item("Restart kiosk", async () => await SendCommand(card, "Restart kiosk", "restartApp")),
                        Ui.Item("Edit", () => { if (Dialogs.EditTablet(this, card.Tablet, tablets)) TabletsChanged(); }),
                        Ui.Item("Remove", () => { if (Ui.Confirm(this, "Remove " + card.Tablet.Name + " from this app? The tablet itself is not changed.")) { tablets.Remove(card.Tablet); TabletsChanged(); } })));
                var name = Ui.Label(t.Name, false, 13f, true);
                card.Kind = Ui.Label(KindText(t), true);
                var badge = new PictureBox { Image = Art.Badge(t.Role), Size = new Size(48, 48), Margin = new Padding(0, 0, 12, 6) };
                var titles = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
                titles.Controls.AddRange(new Control[] { name, card.Kind });
                tabletList.Controls.Add(Ui.Stack(Ui.Row(badge, titles), card.Head, card.Detail, buttons, card.Message, card.Shot));
                cards.Add(card);
            }
            TrayTablets();
        }

        // The tablets and their state, at the top of the right-click menu.
        void TrayTablets()
        {
            if (trayMenu == null) return;
            for (int i = trayMenu.Items.Count - 1; i >= 0; i--) if ("tablet".Equals(trayMenu.Items[i].Tag)) trayMenu.Items.RemoveAt(i);
            int at = 2;
            trayMenu.Items.Insert(at++, new ToolStripMenuItem("Tablets") { Enabled = false, Tag = "tablet", Font = new Font(trayMenu.Font, FontStyle.Bold) });
            foreach (var card in cards)
            {
                card.TrayItem = new ToolStripMenuItem(card.Tablet.Name + " \u00B7 Checking", Art.Dot(Ui.ColorOf(Light.None)), (s, e) => Reveal()) { Tag = "tablet" };
                trayMenu.Items.Insert(at++, card.TrayItem);
            }
            trayMenu.Items.Insert(at, new ToolStripSeparator { Tag = "tablet" });
        }

        static void TrayState(CardView card, Light light, string state)
        {
            if (card.TrayItem == null) return;
            card.TrayItem.Text = card.Tablet.Name + " \u00B7 " + state;
            card.TrayItem.Image = Art.Dot(Ui.ColorOf(light));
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

        static string KindText(Tablet t)
        {
            return (string.IsNullOrEmpty(t.Model) ? "Tablet type shows once it answers" : t.Model) + "  \u00B7  " + TabletOption.All[TabletOption.IndexOf(t.Role)].Name + "  \u00B7  " + t.Ip;
        }

        Button Command(CardView card, string label, string icon, string cmd)
        {
            return Ui.Button(label, icon, async () => await SendCommand(card, label, cmd));
        }

        async Task SendCommand(CardView card, string label, string cmd)
        {
            card.Message.Text = label + "...";
            try { await Task.Run(() => Fully.Json(card.Tablet, cmd, null)); card.Message.Text = label + ": sent."; await Task.Delay(3000); await Refresh(card); }
            catch (Exception e) { card.Message.Text = e.Message; }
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
                string model = Fully.TabletType(info);
                if (model != null && model != card.Tablet.Model)
                {
                    card.Tablet.Model = model;
                    card.Kind.Text = KindText(card.Tablet);
                    try { Store.SaveTablets(tablets); } catch (Exception) { /* asked again next time */ }
                }
                card.LogIn.Visible = false;
                TrayState(card, Light.Ok, "Online");
            }
            catch (Exception e)
            {
                bool login = Fully.NeedsLogin(e.Message);
                card.Head.Text = login ? "\u25CF Needs the password" : "\u25CF Not responding";
                card.Head.ForeColor = Ui.ColorOf(login ? Light.Busy : Light.Bad);
                card.Detail.Text = login ? "Press Log in and type the tablet's Remote Admin password." : e.Message;
                card.LogIn.Visible = login;
                TrayState(card, login ? Light.Busy : Light.Bad, login ? "Needs the password" : "Offline");
            }
            card.Busy = false;
        }

        // ---- settings, all screens, updates ----
        void OpenSettings() { OpenSettings(0); }

        void OpenSettings(int page)
        {
            using (var f = new SettingsForm(settings, tablets))
            {
                f.ShowPage(page);
                f.UpdateNow = () => CheckForUpdate(true);
                f.AlbumLink = SetAlbum;
                f.PhotoSettingsSaved = () => TryWriteSyncFiles();
                f.ScheduleSaved = async () =>
                {
                    SyncJudge.StaleHours = settings.LongestGapHours() + 2;
                    var job = await Task.Run(() => Sync.ReadJob());
                    if (!job.Exists) return "Saved. It is used when you set up the sync job on this PC (More > Set up nightly sync).";
                    bool ok = await Task.Run(() => Sync.SetUpNightly(settings));
                    await CheckSync();
                    return ok ? "Saved. The sync now runs " + settings.ScheduleText() + "." : "Saved here, but Windows did not change the job. The old schedule still runs.";
                };
                f.ShowDialog(Visible ? this : null);
                if (f.RestartWanted) { exiting = true; Updater.Relaunch(); Close(); }
            }
        }

        async void AllTablets(string cmd, string what)
        {
            var failed = new List<string>();
            foreach (var t in tablets.ToList())
            {
                try { await Task.Run(() => Fully.Json(t, cmd, null)); }
                catch (Exception) { failed.Add(t.Name); }
            }
            tray.ShowBalloonTip(5000, what, failed.Count == 0 ? "Sent to " + tablets.Count + " tablet(s)." : "No answer from: " + string.Join(", ", failed.ToArray()), failed.Count == 0 ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }

        // asked = a person pressed the button, so say what happened either way.
        async void CheckForUpdate(bool asked)
        {
            if (updating) return;
            if (syncing) { if (asked) MessageBox.Show("A sync is running. Try again when it finishes."); return; }
            updating = true;
            lastUpdateCheck = DateTime.Now;
            try
            {
                var update = await Task.Run(() => Updater.DownloadIfNewer(Application.ProductVersion));
                trayVersion.Text = "Version " + Application.ProductVersion + (update == null ? " \u00B7 up to date" : " \u00B7 " + update.Version + " is ready");
                if (update == null) { if (asked) MessageBox.Show("You have the newest version (" + Application.ProductVersion + ")."); }
                else if (syncing || (!asked && Visible)) { lastUpdateCheck = DateTime.MinValue; } // not under someone's hands: try again later
                else
                {
                    Updater.Install(update);
                    exiting = true;
                    Close();
                }
            }
            catch (Exception e) { trayVersion.Text = "Version " + Application.ProductVersion + " \u00B7 update check failed"; if (asked) MessageBox.Show("Could not update: " + e.Message); }
            finally { updating = false; }
        }

        // ---- start with Windows (the installer sets the same value) ----
        public static bool StartsWithWindows()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) return key != null && key.GetValue(RunName) != null;
        }

        public static void SetStartWithWindows(bool on)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray");
                else key.DeleteValue(RunName, false);
            }
        }
    }
}

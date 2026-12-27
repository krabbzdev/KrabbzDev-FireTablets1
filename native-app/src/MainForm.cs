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

        class CardView { public Tablet Tablet; public Label Kind; public Label Head; public Label Detail; public Label Message; public PictureBox Shot; public Button LogIn; public ToolStripMenuItem TrayItem; public bool Busy; public FlowLayoutPanel Page; public RoundButton Tab; public Label TileHead, TileDetail; public bool Previewing; public FlowLayoutPanel Stats, TileStats; public StatTile Battery, Screen, Space, Showing, TileBattery, TileScreen, TileSpace; }

        readonly NotifyIcon tray = new NotifyIcon();
        readonly List<CardView> cards = new List<CardView>();
        readonly FlowLayoutPanel tabStrip, pageHost, syncCard, settingsPage, settingsTabs;
        readonly Label syncOverview, syncStep, syncStepMini, pageTitle;
        readonly Bar syncBar = new Bar(), syncBarMini = new Bar();
        readonly RoundButton settingsTab;
        readonly SettingsPages settingsForm;
        readonly FlowLayoutPanel frameOptions;
        readonly Button rename, showLog;
        FlowLayoutPanel overviewPage;
        RoundButton overviewTab;
        string currentTab = ""; // a tablet's Id, or "" for Overview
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
            ClientSize = new Size(1000, 760);
            MinimumSize = new Size(700, 480);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Ui.Back; ForeColor = Ui.Ink; Font = new Font("Segoe UI", 9f);
            Icon = Ui.AppIcon();
            Ui.TitleBar(this);

            syncHead = Ui.Chip("Checking...");
            syncDetail = Ui.Label("", true);
            syncSetup = Ui.Label("", true);
            syncStep = Ui.Label("", true); syncStepMini = Ui.Label("", true);
            syncBar.Visible = syncBarMini.Visible = syncStep.Visible = syncStepMini.Visible = false;
            syncNow = Ui.Button("Sync now", "sync", SyncNow, true);
            log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 660, Height = 110, BackColor = Ui.Soft, ForeColor = Ui.Mute, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 8.5f), Visible = false };
            showLog = Ui.Button("Show details", null);
            showLog.Click += (s, e) => { log.Visible = !log.Visible; showLog.Text = log.Visible ? "Hide details" : "Show details"; };
            syncOverview = Ui.Chip("Checking...");
            syncCard = Ui.Section("Photo sync on this PC", null, syncHead, syncBar, syncStep, syncDetail, syncSetup,
                Ui.Row(syncNow, Ui.Button("iCloud album link", SetAlbum), showLog, FixJobButton(), SyncMenu()),
                log);

            // Left: the list of pages. Right: the page.
            var side = new Panel { Dock = DockStyle.Left, Width = 212, BackColor = Ui.Card };
            tabStrip = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(14, 16, 14, 0), BackColor = Ui.Card };
            var sideBottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(14, 0, 14, 10), BackColor = Ui.Card };
            settingsTab = Ui.Nav("Settings", Art.Glyph("gear", Ui.Ink), () => ShowTab("settings"));
            var coffee = Ui.Nav("Buy me a coffee", Art.Glyph("coffee", Color.Black), () => SettingsPages.Open(Updater.CoffeeUrl));
            coffee.BackColor = Color.FromArgb(255, 221, 0); coffee.ForeColor = Color.Black;
            sideBottom.Controls.AddRange(new Control[] { settingsTab, Ui.Nav("Update now", Art.Glyph("update", Ui.Ink), () => CheckForUpdate(true)), coffee,
                Ui.Label("Version " + Application.ProductVersion, true, 8f) });
            side.Controls.Add(tabStrip);
            side.Controls.Add(sideBottom);

            pageTitle = Ui.Label("Overview", false, 17f, true);
            pageTitle.Margin = new Padding(2, 0, 10, 12);
            rename = Ui.Button("Rename", "pencil", RenameShown);
            rename.Margin = new Padding(0, 6, 0, 0);
            var titleRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            titleRow.Controls.AddRange(new Control[] { pageTitle, rename });
            pageHost = Column();

            settingsForm = new SettingsPages(settings, tablets, this);
            settingsForm.SendFrames = () => SendPages(tablets.Where(t => t.Role == "photos").ToList());
            settingsForm.SendAll = () => SendPages(tablets.Where(t => t.Role == "photos" || t.Role == "tracker").ToList());
            settingsForm.UpdateNow = () => CheckForUpdate(true);
            settingsForm.PhotoSettingsSaved = () => TryWriteSyncFiles();
            settingsForm.ScheduleSaved = ScheduleSaved;
            settingsForm.Restart = () => { exiting = true; Updater.Relaunch(); Close(); };
            frameOptions = settingsForm.PhotoFrame();
            settingsTabs = Ui.Row();
            settingsTabs.Margin = new Padding(0, 0, 0, 6);
            settingsPage = Column();
            settingsPage.Controls.Add(settingsTabs);
            for (int i = 0; i < settingsForm.Titles.Length; i++)
            {
                int index = i;
                settingsTabs.Controls.Add(Ui.Button(settingsForm.Titles[i], () => ShowSettingsPage(index)));
                settingsPage.Controls.Add(settingsForm.Pages[i]);
            }
            ShowSettingsPage(0);

            var body = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(22, 18, 18, 16) };
            body.Controls.AddRange(new Control[] { titleRow, pageHost });
            Controls.Add(body);
            Controls.Add(side);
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
                new ToolStripMenuItem("Help", null, (s, e) => SettingsPages.Open(Updater.ProjectPage + "#readme")),
                new ToolStripMenuItem("What's new", null, (s, e) => SettingsPages.Open(Updater.ProjectPage + "/releases")),
                new ToolStripMenuItem("Send feedback", null, (s, e) => SettingsPages.Open(Updater.ProjectPage + "/issues/new")),
                new ToolStripMenuItem("Buy me a coffee", Art.Glyph("coffee", Color.FromArgb(200, 150, 0)), (s, e) => SettingsPages.Open(Updater.CoffeeUrl)),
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
            var previewTimer = new Timer { Interval = 30000 }; // the open tablet page's preview
            previewTimer.Tick += (s, e) => { var open = cards.FirstOrDefault(c => c.Tablet.Id == currentTab); if (open != null && Visible && WindowState != FormWindowState.Minimized) { var ignored = Screenshot(open, true); } };
            previewTimer.Start();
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
                try { await Task.Run(() => Backup.AutoIfDue()); } catch (Exception) { /* tried again next start */ }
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
        // The sync's More menu, built fresh for each place it is shown (a menu item can only live in one menu), so the pages cannot drift apart.
        Button SyncMenu()
        {
            return Ui.Menu("More \u25BE", Ui.Item("Check again", async () => await CheckSync()), Ui.Item("Full sync (send every photo again)", FullSync), Ui.Item("Set up nightly sync", SetUpNightly),
                Ui.Item("Turn off nightly sync", RemoveNightly), Ui.Item("Install Node.js", InstallNode));
        }

        // Shown only while the Windows job is the old kind (opens a window, never retries): one click runs Set up nightly sync.
        readonly List<Button> fixJobButtons = new List<Button>();
        bool jobNeedsFix;
        Button FixJobButton()
        {
            var b = Ui.Button("Update nightly job", SetUpNightly, true);
            b.Visible = jobNeedsFix;
            fixJobButtons.RemoveAll(x => x.IsDisposed);
            fixJobButtons.Add(b);
            return b;
        }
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
            syncOverview.Text = "\u25CF " + v.Head; syncOverview.ForeColor = Ui.ColorOf(v.Light);
            jobNeedsFix = v.Head == "Nightly job needs updating";
            foreach (var b in fixJobButtons) if (!b.IsDisposed) b.Visible = jobNeedsFix;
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

        bool fullNext;
        void FullSync() { if (Ui.Confirm(this, "Download every photo again and send them all to the tablet? Use this if photos are missing on the tablet.")) { fullNext = true; SyncNow(); } }

        async void SyncNow()
        {
            if (syncing || !Sync.Ready || !TryWriteSyncFiles()) return;
            syncing = true;
            syncNow.Enabled = traySync.Enabled = false;
            log.Clear();
            await CheckSync();
            SetProgress(0, "Starting");
            bool full = fullNext; fullNext = false;
            await Task.Run(() => Sync.Run(line => BeginInvoke(new Action(() =>
            {
                int percent; string step;
                if (Progress.Read(line, out percent, out step)) SetProgress(percent, step);
                else log.AppendText(line + "\r\n");
            })), full));
            syncing = false;
            var done = Sync.ReadManual();
            if (done != null && done.Code == 0)
                foreach (var t in tablets.Where(t => t.Role == "photos").ToList()) { var frame = t; try { await Task.Run(() => Fully.Json(frame, "loadStartUrl", null)); } catch (Exception) { /* it reloads itself at 4 AM */ } }
            syncBar.Visible = syncBarMini.Visible = syncStep.Visible = syncStepMini.Visible = false;
            await CheckSync();
        }

        void SetProgress(int percent, string step)
        {
            syncBar.Visible = syncBarMini.Visible = syncStep.Visible = syncStepMini.Visible = true;
            syncBar.Value = syncBarMini.Value = percent;
            syncStep.Text = syncStepMini.Text = percent + "%  \u00B7  " + step;
            tray.Text = "Photo sync: " + percent + "%";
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
        static FlowLayoutPanel Column() { return new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) }; }

        // Tabs: Overview, then one per tablet. A photo frame's tab also holds the photo sync; a tracker's tab holds its page.
        void BuildCards()
        {
            tabStrip.Controls.Clear();
            pageHost.Controls.Clear();
            cards.Clear();
            var brand = Ui.Label("KrabbzDev", true, 8f, true); brand.Margin = new Padding(4, 0, 0, 0);
            var product = Ui.Label("Alexa Tablet Management", false, 12f, true); product.Margin = new Padding(4, 0, 0, 14);
            overviewTab = Ui.Nav("Overview", Art.Glyph("home", Ui.Ink), () => ShowTab(""));
            var tabletsHead = Ui.Label("TABLETS", true, 8f, true); tabletsHead.Margin = new Padding(4, 12, 0, 6);
            tabStrip.Controls.AddRange(new Control[] { brand, product, overviewTab, tabletsHead });
            var tiles = new FlowLayoutPanel { AutoSize = true, MinimumSize = new Size(720, 0), MaximumSize = new Size(720, 0), WrapContents = true, Margin = new Padding(0) };
            foreach (var t in tablets)
            {
                var card = new CardView { Tablet = t, Head = Ui.Chip("Checking..."), Detail = Ui.Label("", true), Message = new Note(),
                    Shot = new PictureBox { Width = 284, Height = 178, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black, Margin = new Padding(0) } };
                card.LogIn = Ui.Button("Log in", "key", () => { if (Dialogs.LogIn(this, card.Tablet)) RefreshTablets(); }, true);
                card.LogIn.Visible = false;
                var buttons = Ui.Row(card.LogIn,
                    Command(card, "Screen dark", "moon", "startScreensaver"), Command(card, "Wake", "sun", "stopScreensaver"), Command(card, "Reload page", "reload", "loadStartUrl"),
                    Ui.Button("Refresh", "camera", async () => await Screenshot(card)),
                    Ui.Button("Admin", "gear", () => { using (var f = new AdminForm(card.Tablet)) f.ShowDialog(this); RefreshTablets(); }),
                    Ui.Menu("More \u25BE",
                        Ui.Item("Log in (password)", () => { if (Dialogs.LogIn(this, card.Tablet)) RefreshTablets(); }),
                        Ui.Item("Open the tablet's own admin page", () => SettingsPages.Open("http://" + card.Tablet.Ip + ":2323/")),
                        Ui.Item("Screen hours", () => OpenSettings(SettingsPages.ScreensPage)),
                        Ui.Item("Restart kiosk", async () => await SendCommand(card, "Restart kiosk", "restartApp")),
                        Ui.Item("Rename", RenameShown),
                        Ui.Item("Edit", () => { if (Dialogs.EditTablet(this, card.Tablet, tablets)) TabletsChanged(); }),
                        Ui.Item("Remove", () => { if (Ui.Confirm(this, "Remove " + card.Tablet.Name + " from this app? The tablet itself is not changed.")) { tablets.Remove(card.Tablet); TabletsChanged(); } })));
                card.Kind = Ui.Label(KindText(t), true);
                var badge = new PictureBox { Image = Art.Badge(t.Role), Size = new Size(48, 48), Margin = new Padding(0, 0, 12, 6) };
                var titles = Column();
                titles.Controls.AddRange(new Control[] { card.Kind, card.Head });
                card.Page = Column();
                card.Battery = new StatTile("Battery", 158); card.Screen = new StatTile("Screen", 158); card.Space = new StatTile("Free space", 158); card.Showing = new StatTile("Showing", 160);
                card.Battery.Set("\u2013"); card.Screen.Set("\u2013"); card.Space.Set("\u2013"); card.Showing.Set("\u2013");
                card.Stats = Ui.Group(card.Battery, card.Screen, card.Space, card.Showing);
                foreach (Control stat in card.Stats.Controls) stat.Margin = new Padding(0, 0, 10, 10);
                card.Showing.Margin = new Padding(0, 0, 0, 10);
                card.Stats.Margin = new Padding(0, 4, 0, 2);
                card.Kind.MaximumSize = new Size(274, 0);
                card.Detail.MaximumSize = new Size(340, 0);
                // What the tablet is showing, in a tablet-shaped frame. Refreshed while this page is open.
                var bezel = new Bezel { Size = new Size(308, 202), Margin = new Padding(10, 0, 0, 8) };
                card.Shot.Location = new Point(12, 12);
                bezel.Controls.Add(card.Shot);
                card.Shot.Cursor = Cursors.Hand;
                card.Shot.Click += (s, e) => { if (card.Shot.Image != null) Dialogs.BigPicture(this, card.Shot.Image, card.Tablet.Name); };
                var left = Column();
                left.MinimumSize = new Size(344, 0);
                var heading = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                heading.Controls.AddRange(new Control[] { badge, titles });
                left.Controls.AddRange(new Control[] { heading, card.Detail });
                var top = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                top.Controls.AddRange(new Control[] { left, bezel });
                card.Detail.Visible = false;
                card.Page.Controls.Add(Ui.Stack(top, card.Stats, buttons, card.Message));
                if (t.Role == "tracker") card.Page.Controls.Add(TrackerCard(t));
                pageHost.Controls.Add(card.Page);

                string id = t.Id;
                card.Tab = Ui.Nav(t.Name, Art.NavIcon(t.Role, Ui.ColorOf(Light.None), Ui.Soft), () => ShowTab(id));
                card.Tab.GlyphSize = 24; card.Tab.Tag = Light.None;
                card.Tab.Extra = t.Role == "photos" ? "PHOTO" : t.Role == "tracker" ? "PLANE" : "";
                tabStrip.Controls.Add(card.Tab);

                // The tablet's tile on Overview.
                card.TileHead = Ui.Chip("Checking...");
                card.TileDetail = Ui.Label("", true); card.TileDetail.MaximumSize = new Size(300, 0);
                var tileName = Ui.Label(t.Name, false, 12f, true); tileName.MaximumSize = new Size(230, 0);
                var tileKind = Ui.Label(TabletOption.All[TabletOption.IndexOf(t.Role)].Name, true); tileKind.MaximumSize = new Size(230, 0);
                var tileTitles = Column();
                tileTitles.Controls.AddRange(new Control[] { tileName, tileKind });
                var tileBadge = new PictureBox { Image = Art.Badge(t.Role), Size = new Size(48, 48), Margin = new Padding(0, 0, 12, 8) };
                var tileTop = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                tileTop.Controls.AddRange(new Control[] { tileBadge, tileTitles });
                card.TileBattery = new StatTile("Battery", 92); card.TileScreen = new StatTile("Screen", 80); card.TileSpace = new StatTile("Free space", 112);
                foreach (var stat in new[] { card.TileBattery, card.TileScreen, card.TileSpace }) { stat.Margin = new Padding(0, 0, 8, 8); stat.Set("\u2013"); }
                card.TileStats = Ui.Group(card.TileBattery, card.TileScreen, card.TileSpace);
                foreach (Control stat in card.TileStats.Controls) stat.Margin = new Padding(0, 0, 8, 8);
                card.TileDetail.Visible = false;
                var tile = new CardPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Ui.Card, Padding = new Padding(18, 16, 14, 12),
                    Margin = new Padding(0, 0, 14, 14), MinimumSize = new Size(343, 0), MaximumSize = new Size(343, 0) };
                tile.Controls.AddRange(new Control[] { tileTop, card.TileHead, card.TileStats, card.TileDetail, Ui.Button("Open", () => ShowTab(id), true) });
                tiles.Controls.Add(tile);
                cards.Add(card);
            }
            tabStrip.Controls.Add(Ui.Nav("Add tablet", Art.Glyph("plus", Ui.Mute), AddTablet));
            tabStrip.Controls.Add(Ui.Nav("Scan network", Art.Glyph("search", Ui.Mute), () => { if (Dialogs.Scan(this, tablets)) TabletsChanged(); }));

            var firstFrame = tablets.FirstOrDefault(t => t.Role == "photos");
            var syncRow = new List<Control> { Ui.Button("Sync now", "sync", SyncNow) };
            if (firstFrame != null) { syncRow.Add(Ui.Button("Open " + firstFrame.Name, () => ShowTab(firstFrame.Id))); syncRow.Add(FixJobButton()); syncRow.Add(SyncMenu()); }
            overviewPage = Column();
            if (tablets.Count == 0) overviewPage.Controls.Add(Ui.Stack(Ui.Label("No tablets yet", false, 12f, true), Ui.Label("Add your first tablet to get started.", true), Ui.Button("Set up a tablet", "plus", () => { if (Dialogs.Setup(this, tablets, true)) TabletsChanged(); }, true)));
            overviewPage.Controls.Add(tiles);
            if (firstFrame != null) overviewPage.Controls.Add(Ui.Section("Photo sync", null, syncOverview, syncBarMini, syncStepMini, Ui.Row(syncRow.ToArray())));
            else { overviewPage.Controls.Add(syncCard); overviewPage.Controls.Add(frameOptions); } // no photo frame tab to hold them
            pageHost.Controls.Add(overviewPage);
            pageHost.Controls.Add(settingsPage);
            ShowTab(currentTab);
            TrayTablets();
        }

        void ShowTab(string id)
        {
            var shown = cards.FirstOrDefault(c => c.Tablet.Id == id);
            bool inSettings = shown == null && id == "settings";
            currentTab = shown != null ? id : inSettings ? "settings" : "";
            rename.Visible = shown != null;
            pageTitle.Text = shown != null ? shown.Tablet.Name : inSettings ? "Settings" : "Overview";
            overviewPage.Visible = shown == null && !inSettings;
            settingsPage.Visible = inSettings;
            Mark(overviewTab, shown == null && !inSettings);
            Mark(settingsTab, inSettings);
            foreach (var card in cards) { card.Page.Visible = card == shown; Mark(card.Tab, card == shown); card.Tab.Glyph = Art.NavIcon(card.Tablet.Role, Ui.ColorOf((Light)card.Tab.Tag), card.Tab.BackColor); }
            if (shown != null && Visible) { var ignored = Screenshot(shown, true); }
            if (shown != null && shown.Tablet.Role == "photos" && syncCard.Parent != shown.Page) { shown.Page.Controls.Add(syncCard); shown.Page.Controls.Add(frameOptions); }
        }

        void RenameShown()
        {
            var card = cards.FirstOrDefault(c => c.Tablet.Id == currentTab);
            if (card == null) return;
            string name = Dialogs.Rename(this, card.Tablet.Name);
            if (name == null || name == card.Tablet.Name) return;
            card.Tablet.Name = name;
            TabletsChanged();
        }

        void ShowSettingsPage(int index)
        {
            for (int i = 0; i < settingsForm.Pages.Length; i++)
            {
                settingsForm.Pages[i].Visible = i == index;
                Mark((RoundButton)settingsTabs.Controls[i], i == index);
            }
        }

        async Task<string> ScheduleSaved()
        {
            SyncJudge.StaleHours = settings.LongestGapHours() + 2;
            var job = await Task.Run(() => Sync.ReadJob());
            if (!job.Exists) return "Saved. It is used when you set up the sync job on this PC (More > Set up nightly sync).";
            bool ok = await Task.Run(() => Sync.SetUpNightly(settings));
            await CheckSync();
            return ok ? "Saved. The sync now runs " + settings.ScheduleText() + "." : "Saved here, but Windows did not change the job. The old schedule still runs.";
        }

        static void Mark(RoundButton tab, bool selected)
        {
            tab.BackColor = selected ? Ui.Blue : Ui.Soft;
            tab.ForeColor = selected ? Color.White : Ui.Ink;
            tab.Invalidate();
        }

        // On a tracker's tab: put this app's tracker page, with the screen hours, on that tablet.
        Control TrackerCard(Tablet t)
        {
            var result = new Note();
            // A change on this page goes to the tablet by itself a moment later, so there is no second button to remember.
            Action<string> say = text => result.Text = text;
            var later = new Timer { Interval = 1500 };
            bool sending = false, again = false;
            Func<Task> push = null;
            push = async () =>
            {
                if (sending) { again = true; return; }
                sending = true;
                say("Updating " + t.Name + "...");
                try { say(await SendPages(new List<Tablet> { t })); } catch (Exception e) { say(e.Message); }
                sending = false;
                if (again) { again = false; later.Start(); }
            };
            later.Tick += (s, e) => { later.Stop(); var ignored = push(); };
            Action updateSoon = () => { later.Stop(); later.Start(); };
            Button send = null;
            send = Ui.Button("Update this tablet", "update", async () =>
            {
                if (!Ui.Confirm(this, "Put the newest tracker page and your settings on " + t.Name + " (" + t.Ip + ") and reload it?")) return;
                send.Enabled = false; result.Text = "Sending...";
                try { result.Text = await SendPages(new List<Tablet> { t }); }
                catch (Exception e) { result.Text = e.Message; }
                send.Enabled = true;
            }, true);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var whereNote = new Note();
            SettingRow weatherRow = null, mapRow = null;
            Action showWhere = () =>
            {
                if (weatherRow == null) return;
                weatherRow.Detail = settings.WeatherLat == null ? "Tampa, FL (the starting place)" : settings.TrackerPlace;
                mapRow.Detail = settings.MapLat == null ? (settings.WeatherLat == null ? "The City of Tampa (the starting place)" : "Same as the weather town") : (string.IsNullOrEmpty(settings.MapLabel) ? settings.MapLat.Value.ToString(inv) + ", " + settings.MapLon.Value.ToString(inv) : settings.MapLabel);
            };
            Action savedWhere = () => { settings.Clean(); try { settings.Save(); updateSoon(); } catch (Exception e) { whereNote.Text = "Could not save: " + e.Message; } showWhere(); };
            var findTown = Ui.Button("Change", "search", () =>
            {
                var found = Dialogs.PickPlace(this, "Weather: find your city or town", "Type a city or town, like Tampa", Places.Cities);
                if (found == null) return;
                settings.TrackerPlace = found.Name; settings.WeatherLat = found.Lat; settings.WeatherLon = found.Lon; settings.TrackerTz = found.Tz;
                savedWhere();
            });
            var findAddress = Ui.Button("Change", "search", () =>
            {
                var found = Dialogs.PickPlace(this, "Map: find the address to centre on", "Type an address, like 100 Main St, Tampa FL", Places.Addresses);
                if (found == null) return;
                settings.MapLabel = found.Name; settings.MapLat = found.Lat; settings.MapLon = found.Lon;
                savedWhere();
            });
            var sameAsTown = Ui.Button("Use the weather town", () => { settings.MapLabel = ""; settings.MapLat = settings.MapLon = null; savedWhere(); });
            var address = new Field(220);
            var pi = address.Box; pi.Text = settings.PiAddress ?? ""; pi.AccessibleName = "ADS-B receiver address";
            var savePi = Ui.Button("Save", () => { settings.PiAddress = pi.Text.Trim(); savedWhere(); pi.Text = settings.PiAddress; }, true);
            Button findPi = null;
            findPi = Ui.Button("Search my network", "search", async () =>
            {
                string network = Scanner.LocalNetworks().FirstOrDefault();
                if (network == null) { whereNote.Text = "This PC is not on a home network I can search."; return; }
                findPi.Enabled = false; whereNote.Text = "Searching " + network + ".1 to .254 for an ADS-B receiver. This takes a few seconds...";
                try
                {
                    var receivers = await Task.Run(() => Scanner.FindReceivers(network));
                    if (receivers.Count == 0) whereNote.Text = "No receiver found. If you have one, check it is on, or type its address. If you do not, choose adsb.fi under Plane data from: it needs no receiver.";
                    else
                    {
                        pi.Text = receivers[0];
                        settings.PiAddress = receivers[0];
                        savedWhere();
                        whereNote.Text = "Found " + receivers[0] + (receivers.Count > 1 ? " (also: " + string.Join(", ", receivers.Skip(1).ToArray()) + ")" : "") + " and saved it.";
                    }
                }
                catch (Exception e) { whereNote.Text = "The search did not work: " + e.Message; }
                findPi.Enabled = true;
            });
            var openPi = Ui.Button("Open web page", () =>
            {
                string at = pi.Text.Trim();
                if (!System.Text.RegularExpressions.Regex.IsMatch(at, @"^[A-Za-z0-9.-]{1,60}(:\d{1,5})?(/[A-Za-z0-9_-]{1,20})?$")) { whereNote.Text = "Type or search for the receiver's address first."; return; }
                SettingsPages.Open("http://" + at + "/");
            });
            weatherRow = new SettingRow("Weather for", " ", findTown);
            mapRow = new SettingRow("Map centred on", " ", Ui.Group(sameAsTown, findAddress));
            var whereCard = Ui.Section("Location", "'Overhead' is measured from the map centre. An address you search is sent to OpenStreetMap, then kept on this PC and the tablet.",
                weatherRow, mapRow,
                new SettingRow("ADS-B receiver", "Optional. The address of your own receiver, like 192.168.1.20:8080.", Ui.Group(address, savePi, findPi, openPi), true),
                whereNote);
            showWhere();

            // What the tracker screen shows. A choice with finer choices has them indented below it, two to a line.
            var showNote = new Note();
            Func<string, bool, Toggle> shows = (key, on) =>
            {
                var sw = new Toggle { Checked = on, AutoSize = false, Size = new Size(40, 24) };
                sw.CheckedChanged += (s, e) =>
                {
                    var hidden = (settings.TrackerHide ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Where(k => k != key).ToList();
                    if (!sw.Checked) hidden.Add(key);
                    settings.TrackerHide = string.Join(",", hidden.ToArray());
                    settings.Clean();
                    try { settings.Save(); updateSoon(); } catch (Exception ex) { showNote.Text = "Could not save: " + ex.Message; }
                };
                return sw;
            };
            Func<string, string, string, SettingRow> main = (key, name, explain) => new SettingRow(name, explain, shows(key, !settings.Hides(key)));
            Func<string[], Control> finer = parts =>
            {
                var grid = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(660, 0), MinimumSize = new Size(660, 0), WrapContents = true, Margin = new Padding(0, 0, 0, 8), Padding = new Padding(18, 0, 0, 0) };
                for (int i = 0; i < parts.Length; i += 2)
                {
                    var sw = shows(parts[i], !settings.Hides(parts[i]));
                    sw.Text = parts[i + 1]; sw.Size = new Size(312, 28); sw.Margin = new Padding(0, 0, 8, 2);
                    grid.Controls.Add(sw);
                }
                return grid;
            };
            var showCard = Ui.Section("What to show", "The flight number always shows on a plane card.",
                main("weather", "Weather panel", "Down the left side."),
                main("forecast", "5-day forecast", "Along the bottom."),
                main("overhead", "Big flight card", "Appears when a plane is overhead."),
                finer(new[] { "ovAirline", "Airline or owner", "ovRoute", "Route (from \u2192 to)", "ovProgress", "Progress and time to go", "ovType", "Aircraft brand, type and code",
                    "ovReg", "Tail number", "ovStats", "Altitude, speed and age", "ovPhoto", "Photo of the plane" }),
                main("rings", "Distance rings", "On the map."),
                main("airports", "Airport markers", "On the map."),
                main("cards", "Plane cards", "A small card beside each plane on the map."),
                finer(new[] { "airline", "Airline or owner", "type", "Aircraft type", "route", "Route (from \u2192 to)", "altspeed", "Altitude and speed" }),
                showNote);

            var feeds = new Select(new[] { "My own ADS-B receiver (fastest)", "FlyItaly ADSB (free key, every 10 seconds)", "adsb.fi (no key, every 10 seconds)", "OpenSky (no key, every 4 minutes)" },
                Array.IndexOf(AppSettings.AdsbSources, settings.AdsbSource ?? ""), 320);
            feeds.SelectedIndexChanged += (s, e) => { settings.AdsbSource = AppSettings.AdsbSources[feeds.SelectedIndex]; try { settings.Save(); } catch (Exception) { } updateSoon(); };
            var pageCard = Ui.Section("Tracker page", "Changes on this page go to the tablet by themselves a moment after you make them. Needs Node.js on this PC.",
                new SettingRow("Plane data from", "No receiver of your own? adsb.fi needs nothing else.", feeds),
                new SettingRow("Online choices", "New and not yet proven on a tablet. FlyItaly also needs its key in tracker-adsb.js on the tablet. With no receiver address saved, adsb.fi stands in.", null),
                Ui.Footer(send, Ui.Button("Get an online ADS-B key", () => SettingsPages.Open("https://flyitalyadsb.com/data/api/")),
                    Ui.Button("Tracker guide", () => SettingsPages.Open(Updater.ProjectPage + "/tree/main/flight-tracker"))),
                result);

            say = text => { result.Text = whereNote.Text = showNote.Text = text; };
            var all = Column();
            all.Controls.AddRange(new Control[] { whereCard, showCard, pageCard });
            return all;
        }

        // Puts the current page and settings on each tablet and reloads it. Returns what happened, one line per tablet.
        async Task<string> SendPages(List<Tablet> to)
        {
            if (to.Count == 0) return "Saved. There is no tablet of that kind to send to.";
            if (!TryWriteSyncFiles()) return "Could not write the files on this PC.";
            var lines = new List<string>();
            foreach (var t in to)
            {
                try
                {
                    await Task.Run(() => Sync.SendTracker(t));
                    await Task.Run(() => Fully.Json(t, "loadStartUrl", null));
                    lines.Add(t.Name + ": sent and reloaded.");
                }
                catch (Exception e) { lines.Add(t.Name + ": " + e.Message); }
            }
            return string.Join("\r\n", lines.ToArray());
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
                card.TrayItem = new ToolStripMenuItem(card.Tablet.Name + " \u00B7 Checking", Art.Dot(Ui.ColorOf(Light.None)), (s, e) => { Reveal(); ShowTab(card.Tablet.Id); }) { Tag = "tablet" };
                trayMenu.Items.Insert(at++, card.TrayItem);
            }
            trayMenu.Items.Insert(at, new ToolStripSeparator { Tag = "tablet" });
        }

        static void TrayState(CardView card, Light light, string state)
        {
            var dot = Art.Dot(Ui.ColorOf(light));
            card.Tab.Tag = light; card.Tab.Glyph = Art.NavIcon(card.Tablet.Role, Ui.ColorOf(light), card.Tab.BackColor); card.Tab.Invalidate();
            card.TileHead.Text = "\u25CF " + state; card.TileHead.ForeColor = Ui.ColorOf(light);
            if (card.TrayItem == null) return;
            card.TrayItem.Text = card.Tablet.Name + " \u00B7 " + state;
            card.TrayItem.Image = dot;
        }

        void AddTablet() { if (Dialogs.Setup(this, tablets, false)) TabletsChanged(); }

        // A new install has no tablets: offer the setup wizard the first time the window shows.
        bool wizardOffered;
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (wizardOffered || tablets.Count > 0) return;
            wizardOffered = true;
            BeginInvoke(new Action(() => { if (Dialogs.Setup(this, tablets, true)) TabletsChanged(); }));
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

        async Task Screenshot(CardView card, bool quiet = false)
        {
            if (card.Previewing) return;
            card.Previewing = true;
            try { await TakeShot(card, quiet); } finally { card.Previewing = false; }
        }

        async Task TakeShot(CardView card, bool quiet)
        {
            if (!quiet) card.Message.Text = "Taking screenshot...";
            try
            {
                var bytes = await Task.Run(() => Fully.Bytes(card.Tablet, "getScreenshot", null));
                Image image;
                try { image = Image.FromStream(new System.IO.MemoryStream(bytes)); }
                catch (ArgumentException) { Fully.Parse(System.Text.Encoding.UTF8.GetString(bytes)); throw new Exception("No picture came back."); }
                var old = card.Shot.Image;
                card.Shot.Image = image;
                if (old != null) old.Dispose();
                if (!quiet) card.Message.Text = "Preview updated " + DateTime.Now.ToShortTimeString() + ".";
            }
            catch (Exception e) { if (!quiet) card.Message.Text = e.Message; }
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
                card.TileDetail.Visible = false; card.TileStats.Visible = true;
                card.Detail.Visible = false; card.Stats.Visible = true;
                object v, plugged;
                int level = info.TryGetValue("batteryLevel", out v) && v != null ? (int)Convert.ToDouble(v) : -1;
                bool charging = (info.TryGetValue("isPlugged", out plugged) || info.TryGetValue("plugged", out plugged)) && true.Equals(plugged);
                card.Battery.Set(level < 0 ? "\u2013" : level + "%" + (charging ? "  charging" : ""), level, level >= 0 && level < 20 ? Ui.ColorOf(Light.Bad) : Ui.ColorOf(Light.Ok));
                card.TileBattery.Caption = charging ? "Charging" : "Battery";
                card.TileBattery.Set(level < 0 ? "\u2013" : level + "%", level, level >= 0 && level < 20 ? Ui.ColorOf(Light.Bad) : Ui.ColorOf(Light.Ok));
                string screen = info.TryGetValue("isInScreensaver", out v) ? (true.Equals(v) ? "Dark" : "On") : "\u2013";
                card.Screen.Set(screen); card.TileScreen.Set(screen);
                double free, total;
                if (Fully.Storage(info, out free, out total))
                {
                    int left = (int)Math.Round(free * 100 / total);
                    var tint = left < 10 ? Ui.ColorOf(Light.Bad) : Ui.Blue;
                    card.Space.Caption = "Free of " + Fully.Gigabytes(total);
                    card.Space.Set(Fully.Gigabytes(free), left, tint); card.TileSpace.Set(Fully.Gigabytes(free), left, tint);
                }
                else { card.Space.Caption = "Free space"; card.Space.Set("\u2013"); card.TileSpace.Set("\u2013"); }
                string page = (info.TryGetValue("currentPage", out v) || info.TryGetValue("currentPageUrl", out v)) && v != null ? v.ToString().Split('?')[0] : "";
                card.Showing.Set(page.Length == 0 ? "\u2013" : page.Substring(page.TrimEnd('/').LastIndexOf('/') + 1));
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
                card.Detail.Visible = true; card.Stats.Visible = false;
                card.TileDetail.Visible = true; card.TileStats.Visible = false;
                card.Detail.Text = card.TileDetail.Text = login ? "Press Log in and type the tablet's Remote Admin password." : e.Message;
                card.LogIn.Visible = login;
                TrayState(card, login ? Light.Busy : Light.Bad, login ? "Needs the password" : "Offline");
            }
            card.Busy = false;
        }

        // ---- settings, all screens, updates ----
        void OpenSettings() { OpenSettings(0); }

        void OpenSettings(int page)
        {
            Reveal();
            ShowTab("settings");
            ShowSettingsPage(page);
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

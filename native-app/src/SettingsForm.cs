// Settings, laid out like BusyLightz: a page list on the left, the page on the right. Choices are saved as they are made.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace FireTabletManager
{
    public class SettingsForm : Form
    {
        public Action UpdateNow = () => { };
        public Action AlbumLink = () => { };
        public Action PhotoSettingsSaved = () => { };
        public Func<System.Threading.Tasks.Task<string>> ScheduleSaved = null; // re-registers the job; returns what to tell the person
        readonly List<Tablet> tablets;
        public bool RestartWanted;
        public Func<System.Threading.Tasks.Task<string>> SendFrames = null;  // push page and settings to the photo frames now
        public Func<System.Threading.Tasks.Task<string>> SendAll = null;     // the same for every tablet
        public Action Restart = null;   // set when shown inside the main window
        bool embedded;
        public string[] PageTitles { get { return tabs.Select(t => t.Text).ToArray(); } }

        // Hands a page to the main window, to show on a tablet's own page. Take the higher index first.
        public Control TakePage(int index)
        {
            var page = (FlowLayoutPanel)pages[index];
            host.Controls.Remove(page); list.Controls.Remove(tabs[index]);
            pages.RemoveAt(index); tabs.RemoveAt(index);
            page.Controls.RemoveAt(0); // its title: the card it goes on has one
            page.Dock = DockStyle.None; page.AutoScroll = false; page.AutoSize = true; page.Padding = new Padding(0); page.Margin = new Padding(0); page.Visible = true;
            return page;
        }

        // Shown as a page of the main window: no frame, and the main window lists the pages.
        public void Embed()
        {
            embedded = true;
            TopLevel = false; FormBorderStyle = FormBorderStyle.None; list.Visible = false;
            Size = new Size(664, 470);
            foreach (var page in pages) page.Padding = new Padding(2, 6, 0, 0);
        }


        readonly AppSettings settings;
        readonly Panel host = new Panel { Dock = DockStyle.Fill };
        readonly FlowLayoutPanel list = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 170, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(10) };
        readonly List<Control> pages = new List<Control>();
        readonly List<Button> tabs = new List<Button>();

        public static void Open(string address)
        {
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (Exception e) { MessageBox.Show("Could not open " + address + ": " + e.Message); }
        }

        public SettingsForm(AppSettings settings, List<Tablet> tablets)
        {
            this.settings = settings;
            this.tablets = tablets;
            Text = "Settings - " + Updater.AppName;
            ClientSize = new Size(720, 470);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; ShowInTaskbar = false;
            Ui.TitleBar(this);
            BackColor = Ui.Back; ForeColor = Ui.Ink; Font = new Font("Segoe UI", 9f);
            list.BackColor = Ui.Card;
            Controls.Add(host);
            Controls.Add(list);
            General();
            Screens();
            PhotoFrame();
            FlightTracker();
            About();
            ShowPage(0);
        }

        public const int ScreensPage = 1;

        public void ShowPage(int index)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].Visible = i == index;
                tabs[i].BackColor = i == index ? Ui.Blue : Ui.Card;
                tabs[i].ForeColor = i == index ? Color.White : Ui.Ink;
            }
        }

        void Page(string title, string summary, params Control[] items)
        {
            var page = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(18), Visible = false };
            page.Controls.Add(Ui.Label(title, false, 13f, true));
            page.Controls.Add(Wrap(summary));
            page.Controls.AddRange(items);
            int index = pages.Count;
            var tab = Ui.Button(title, () => ShowPage(index));
            tab.AutoSize = false; tab.Size = new Size(148, 36); tab.TextAlign = ContentAlignment.MiddleLeft;
            list.Controls.Add(tab);
            tabs.Add(tab);
            pages.Add(page);
            host.Controls.Add(page);
        }

        static Label Wrap(string text)
        {
            var label = Ui.Label(text, true);
            label.MaximumSize = new Size(500, 0);
            label.Margin = new Padding(0, 0, 0, 10);
            return label;
        }

        CheckBox Switch(string text, bool on, Action<bool> set)
        {
            var box = new Toggle { Text = text, AutoSize = true, Checked = on, Margin = new Padding(0, 0, 0, 8) };
            box.CheckedChanged += (s, e) => { set(box.Checked); Save(); };
            return box;
        }

        static ComboBox Choice(string[] names, int selected, Action<int> set)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, FlatStyle = FlatStyle.Flat, BackColor = Ui.Soft, ForeColor = Ui.Ink, Margin = new Padding(0, 0, 8, 8) };
            box.Items.AddRange(names);
            box.SelectedIndex = Math.Max(0, selected);
            box.SelectedIndexChanged += (s, e) => set(box.SelectedIndex);
            return box;
        }

        void Save()
        {
            try { settings.Save(); }
            catch (Exception e) { MessageBox.Show(this, "Could not save: " + e.Message); }
        }

        void General()
        {
            var backupNote = Wrap("");
            var looks = new[] { "windows", "light", "dark" };
            var look = Choice(new[] { "Follow Windows", "Light", "Dark" }, Array.IndexOf(looks, settings.Appearance), i =>
            {
                settings.Appearance = looks[i]; Save();
                if (Ui.Confirm(this, "Restart the app now to use it?")) { RestartWanted = true; if (Restart != null) Restart(); else Close(); }
            });
            var every = new[] { 1, 24, 168 };
            var often = Choice(new[] { "Hourly check", "Daily check", "Weekly check" }, Array.IndexOf(every, settings.CheckHours), i => { settings.CheckHours = every[i]; Save(); });
            var key = Ui.Box(260); key.UseSystemPasswordChar = true;
            var keyState = Wrap(KeyState());
            var saveKey = Ui.Button("Save key", () =>
            {
                if (key.Text.Trim().Length == 0) return;
                try { Updater.SaveKey(key.Text); key.Text = ""; keyState.Text = KeyState(); }
                catch (Exception e) { MessageBox.Show(this, "Could not save the key: " + e.Message); }
            });
            var removeKey = Ui.Button("Remove key", () => { Updater.SaveKey(null); keyState.Text = KeyState(); });

            Page("General", "How the app looks, starts and updates.",
                Ui.Row(Ui.Label("Appearance"), look),
                Switch("Start with Windows", MainForm.StartsWithWindows(), on => { MainForm.SetStartWithWindows(on); settings.NoStartWithWindows = !on; }),
                Switch("Open the window at sign-in (off: start in the tray only)", settings.OpenAtSignIn, on => settings.OpenAtSignIn = on),
                Switch("Show a notification when the photo sync fails", settings.NotifyOnFail, on => settings.NotifyOnFail = on),
                Switch("Install updates automatically", settings.AutoUpdate, on => settings.AutoUpdate = on),
                Ui.Row(Ui.Label("How often"), often, Ui.Button("Update now", () => { if (!embedded) Close(); UpdateNow(); }, true)),
                Ui.Label("Update key (optional)", false, 9f, true), keyState, Ui.Row(key, saveKey, removeKey),
                Ui.Label("Backup", false, 9f, true),
                Wrap("Your tablets, settings, tablet passwords and album link, in one file. A backup is also saved here automatically once a month. Keep backup files private: they hold your passwords."),
                Ui.Row(Ui.Button("Back up now", () =>
                    {
                        using (var pick = new SaveFileDialog { Filter = "Backup (*.json)|*.json", FileName = "FireTabletMonitor-backup-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json" })
                        {
                            if (pick.ShowDialog(this) != DialogResult.OK) return;
                            try { Backup.SaveTo(pick.FileName); backupNote.Text = "Saved to " + pick.FileName; } catch (Exception e) { backupNote.Text = "Could not save: " + e.Message; }
                        }
                    }),
                    Ui.Button("Restore", () =>
                    {
                        try { System.IO.Directory.CreateDirectory(Backup.Folder); } catch (Exception) { }
                        using (var pick = new OpenFileDialog { Filter = "Backup (*.json)|*.json", InitialDirectory = Backup.Folder, Title = "Choose a backup (the monthly ones are in this folder)" })
                        {
                            if (pick.ShowDialog(this) != DialogResult.OK) return;
                            if (!Ui.Confirm(this, "Replace the tablets, settings, passwords and album link on this PC with the ones in this backup? The app restarts afterwards.")) return;
                            try { string what = Backup.RestoreFrom(pick.FileName); MessageBox.Show(this, "Restored: " + what + ". The app will restart."); RestartWanted = true; if (Restart != null) Restart(); else Close(); }
                            catch (Exception e) { backupNote.Text = e.Message; }
                        }
                    }),
                    Ui.Button("Open backups folder", () => { try { System.IO.Directory.CreateDirectory(Backup.Folder); Open(Backup.Folder); } catch (Exception e) { backupNote.Text = e.Message; } })),
                backupNote);
        }

        static string KeyState()
        {
            return Updater.HasKey ? "A key is saved on this PC." :
                "Not needed while the project is public. If it is made private, updates need a GitHub key that can only read it (fine-grained token, this repository, Contents: read-only).";
        }

        void Screens()
        {
            var hours = Enumerable.Range(0, 24).Select(h => DateTime.Today.AddHours(h).ToString("h tt", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var waits = new[] { 30, 60, 120, 300, 600 };
            var from = Choice(hours, settings.DarkFrom, i => { });
            var until = Choice(hours, settings.DarkUntil, i => { });
            var again = Choice(new[] { "30 seconds", "1 minute", "2 minutes", "5 minutes", "10 minutes" }, Array.IndexOf(waits, settings.DarkAgainSeconds), i => { });
            if (!waits.Contains(settings.DarkAgainSeconds)) again.SelectedIndex = 1;
            var saved = Wrap("");
            Page("Screens", "When the tablet screens go off and come back on. Needs Fully Kiosk PLUS on the tablet.",
                Ui.Row(Ui.Label("Screens off at"), from, Ui.Label("on again at"), until),
                Ui.Row(Ui.Label("After a touch, off again after"), again),
                Wrap("Pick the same hour twice to leave the screens on."),
                Ui.Button("Save and send to tablets", async () =>
                {
                    settings.DarkFrom = from.SelectedIndex; settings.DarkUntil = until.SelectedIndex; settings.DarkAgainSeconds = waits[again.SelectedIndex];
                    Save(); PhotoSettingsSaved();
                    saved.Text = "Saved on this PC.";
                    if (SendAll == null) return;
                    saved.Text = "Saved. Sending...";
                    try { saved.Text = await SendAll(); } catch (Exception e) { saved.Text = e.Message; }
                }, true),
                saved);
        }

        void PhotoFrame()
        {
            var seconds = new NumericUpDown { Minimum = 5, Maximum = 3600, Value = settings.PhotoSeconds, Width = 80, BackColor = Ui.Soft, ForeColor = Ui.Ink, BorderStyle = BorderStyle.FixedSingle };
            var labels = new Toggle { Text = "Show descriptions (place, date and caption)", AutoSize = true, Checked = !settings.HideLabels, Margin = new Padding(0, 0, 0, 6) };
            var timer = new Toggle { Text = "Show the countdown timer", AutoSize = true, Checked = !settings.HideTimer, Margin = new Padding(0, 0, 0, 6) };
            var transitions = new Toggle { Text = "Use transitions (slides, zooms, wipe, spin). Off: a plain fade", AutoSize = true, Checked = !settings.NoTransitions, Margin = new Padding(0, 0, 0, 8) };
            var saved = Wrap("");
            var hourNames = new string[24];
            for (int i = 0; i < 24; i++) hourNames[i] = new DateTime(2000, 1, 1, i, 0, 0).ToString("h tt");
            var hour = Choice(hourNames, settings.SyncHour, i => { });
            var minutes = new[] { 0, 15, 30, 45 };
            hour.Width = 90;
            var minute = Choice(new[] { ":00", ":15", ":30", ":45" }, Math.Max(0, Array.IndexOf(minutes, settings.SyncMinute)), i => { });
            minute.Width = 70;
            var on = settings.Days();
            var days = new CheckBox[7]; // pills
            for (int i = 0; i < 7; i++) days[i] = new Pill { Text = AppSettings.DayNames[i], Checked = on[i], AutoSize = true, Margin = new Padding(0, 2, 6, 10) };
            var repeat = Choice(new[] { "Once a day", "Every 12 hours", "Every 6 hours", "Every 4 hours", "Every 2 hours" }, Array.IndexOf(AppSettings.RepeatChoices, settings.SyncEveryHours), i => { });
            repeat.Width = 140;
            var scheduleNote = Wrap("");
            Button saveSchedule = null;
            saveSchedule = Ui.Button("Save schedule", async () =>
            {
                var picked = new List<string>();
                for (int i = 0; i < 7; i++) if (days[i].Checked) picked.Add(AppSettings.DayNames[i]);
                if (picked.Count == 0) { scheduleNote.Text = "Pick at least one day."; return; }
                settings.SyncEveryHours = AppSettings.RepeatChoices[repeat.SelectedIndex]; settings.SyncHour = hour.SelectedIndex; settings.SyncMinute = minutes[minute.SelectedIndex]; settings.SyncDays = string.Join(",", picked.ToArray());
                Save();
                saveSchedule.Enabled = false;
                scheduleNote.Text = "Saving...";
                try { scheduleNote.Text = ScheduleSaved == null ? "Saved." : await ScheduleSaved(); }
                catch (Exception e) { scheduleNote.Text = e.Message; }
                if (!IsDisposed) saveSchedule.Enabled = true;
            }, true);
            Page("Photo Frame", "Needs this app on a Windows PC to do the sync. Changes reach the tablet at the next sync run from this PC; press Reload page on the tablet card to see them at once.",
                Ui.Label("Sync schedule", false, 10f, true),
                Ui.Row(Ui.Label("Run the sync"), repeat, Ui.Label("starting at"), hour, minute),
                Ui.Row(days),
                Wrap("The tablet shows new photos within 10 minutes of a sync. Changing the schedule asks for administrator permission."),
                saveSchedule, scheduleNote,
                Ui.Label("Slideshow", false, 10f, true),
                Ui.Row(Ui.Label("Seconds per photo"), seconds),
                labels, timer, transitions,
                Ui.Row(Ui.Button("Save and send to tablet", async () =>
                    {
                        settings.PhotoSeconds = (int)seconds.Value; settings.HideLabels = !labels.Checked; settings.HideTimer = !timer.Checked; settings.NoTransitions = !transitions.Checked;
                        Save(); PhotoSettingsSaved();
                        saved.Text = "Saved. It applies at the next sync.";
                        if (SendFrames == null) return;
                        saved.Text = "Saved. Sending...";
                        try { saved.Text = await SendFrames(); } catch (Exception e) { saved.Text = e.Message; }
                    }, true),
                    Ui.Button("iCloud album link", () => AlbumLink())),
                saved);
        }

        void FlightTracker()
        {
            var saved = Wrap("");
            var sends = new List<Control> {
                Wrap("Flight Tracker requires a Raspberry Pi ADS-B receiver on your network, or a free online ADS-B key in tracker-adsb.js on the tablet (see tracker-adsb.example.js)."),
                Wrap("Send to tablet replaces the tracker page on that tablet with this app's copy, with your screen hours. It needs Node.js and Set up nightly sync on this PC.")
            };
            foreach (var t in tablets.Where(t => t.Role == "tracker")) sends.Add(SendButton(t, saved));
            sends.Add(saved);
            sends.Add(Ui.Row(Ui.Button("Get an online ADS-B key", () => Open("https://flyitalyadsb.com/data/api/")), Ui.Button("Tracker guide", () => Open(Updater.ProjectPage + "/tree/main/flight-tracker"))));
            Page("Flight Tracker", "Flight and Weather Tracker.", sends.ToArray());
        }

        Button SendButton(Tablet t, Label result)
        {
            Button button = null;
            button = Ui.Button("Send to " + t.Name, async () =>
            {
                if (!Ui.Confirm(this, "Replace the tracker page on " + t.Name + " (" + t.Ip + ") and reload it?")) return;
                button.Enabled = false;
                result.Text = "Sending...";
                try
                {
                    PhotoSettingsSaved(); // writes the current page and settings to the sync folder
                    await System.Threading.Tasks.Task.Run(() => Sync.SendTracker(t));
                    await System.Threading.Tasks.Task.Run(() => Fully.Json(t, "loadStartUrl", null));
                    result.Text = "Sent to " + t.Name + " and reloaded. Check the tablet screen.";
                }
                catch (Exception e) { result.Text = e.Message; }
                button.Enabled = true;
            });
            return button;
        }

        void About()
        {
            Page("About", Updater.AppName + " " + Application.ProductVersion + " by KrabbzDev.",
                Ui.Row(Ui.Button("Project page", () => Open(Updater.ProjectPage), true), Ui.Button("Help", () => Open(Updater.ProjectPage + "#readme")), Ui.Button("Buy me a coffee", "coffee", () => Open(Updater.CoffeeUrl)),
                    Ui.Button("Wall mount (Fire HD 10)", () => Open("https://makerworld.com/en/models/684985-fire-hd-10-gen-9-2019-tablet-wall-mount"))),
                Wrap("The wall mount is made for the 2019 HD 10; check the fit on other years."),
                Ui.Label("Tip: give each tablet a fixed address", false, 9f, true),
                Wrap("This app finds a tablet by its network address. Routers hand addresses out again from time to time, so a tablet can come back with a different one and show as Offline. In your router, find the tablet in the list of connected devices and choose the option usually called DHCP reservation, static lease or fixed IP. The tablet then keeps the same address for good."));
        }
    }
}

// The app's settings, shown inside the main window, and the photo frame options shown on a frame's page.
// Choices are saved as they are made, except where a Save button says otherwise.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace FireTabletManager
{
    public class SettingsPages
    {
        public Action UpdateNow = () => { };
        public Action PhotoSettingsSaved = () => { };
        public Func<System.Threading.Tasks.Task<string>> ScheduleSaved = null; // re-registers the job; returns what to tell the person
        public Func<System.Threading.Tasks.Task<string>> SendFrames = null;  // push page and settings to the photo frames now
        public Func<System.Threading.Tasks.Task<string>> SendAll = null;     // the same for every tablet
        public Action Restart = () => { };

        public const int ScreensPage = 1;
        public readonly string[] Titles = { "General", "Screens", "About" };
        public readonly Control[] Pages;

        readonly AppSettings settings;
        readonly List<Tablet> tablets;
        readonly Form owner;

        public static void Open(string address)
        {
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (Exception e) { MessageBox.Show("Could not open " + address + ": " + e.Message); }
        }

        public SettingsPages(AppSettings settings, List<Tablet> tablets, Form owner)
        {
            this.settings = settings;
            this.tablets = tablets;
            this.owner = owner;
            Pages = new[] { General(), Screens(), About() };
        }

        static FlowLayoutPanel Page(params Control[] sections)
        {
            var page = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
            page.Controls.AddRange(sections);
            return page;
        }

        Toggle Switch(bool on, Action<bool> set)
        {
            var box = new Toggle { Checked = on, AutoSize = false, Size = new Size(40, 24) };
            box.CheckedChanged += (s, e) => { set(box.Checked); Save(); };
            return box;
        }

        void Save()
        {
            try { settings.Save(); }
            catch (Exception e) { MessageBox.Show(owner, "Could not save: " + e.Message); }
        }

        Control General()
        {
            var looks = new[] { "windows", "light", "dark" };
            var look = new Select(new[] { "Follow Windows", "Light", "Dark" }, Array.IndexOf(looks, settings.Appearance), 170);
            look.SelectedIndexChanged += (s, e) =>
            {
                settings.Appearance = looks[look.SelectedIndex]; Save();
                if (Ui.Confirm(owner, "Restart the app now to use it?")) Restart();
            };

            var every = new[] { 1, 24, 168 };
            var often = new Select(new[] { "Hourly", "Daily", "Weekly" }, Array.IndexOf(every, settings.CheckHours), 170);
            often.SelectedIndexChanged += (s, e) => { settings.CheckHours = every[often.SelectedIndex]; Save(); };

            var key = new Field(300); key.Box.UseSystemPasswordChar = true; key.Box.AccessibleName = "Update key";
            SettingRow keyRow = null;
            var saveKey = Ui.Button("Save key", () =>
            {
                if (key.Text.Trim().Length == 0) return;
                try { Updater.SaveKey(key.Text); key.Text = ""; keyRow.Detail = KeyState(); }
                catch (Exception e) { MessageBox.Show(owner, "Could not save the key: " + e.Message); }
            });
            var removeKey = Ui.Button("Remove key", () => { Updater.SaveKey(null); keyRow.Detail = KeyState(); });
            keyRow = new SettingRow("Update key (optional)", KeyState(), Ui.Group(key, saveKey, removeKey), true);

            var backupNote = new Note();
            var backUp = Ui.Button("Back up now", () =>
            {
                using (var pick = new SaveFileDialog { Filter = "Backup (*.json)|*.json", FileName = "AlexaTabletManagement-backup-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json" })
                {
                    if (pick.ShowDialog(owner) != DialogResult.OK) return;
                    try { Backup.SaveTo(pick.FileName); backupNote.Text = "Saved to " + pick.FileName; } catch (Exception e) { backupNote.Text = "Could not save: " + e.Message; }
                }
            }, true);
            var restore = Ui.Button("Restore", () =>
            {
                try { System.IO.Directory.CreateDirectory(Backup.Folder); } catch (Exception) { }
                using (var pick = new OpenFileDialog { Filter = "Backup (*.json)|*.json", InitialDirectory = Backup.Folder, Title = "Choose a backup (the monthly ones are in this folder)" })
                {
                    if (pick.ShowDialog(owner) != DialogResult.OK) return;
                    if (!Ui.Confirm(owner, "Replace the tablets, settings, passwords and album link on this PC with the ones in this backup? The app restarts afterwards.")) return;
                    try { string what = Backup.RestoreFrom(pick.FileName); MessageBox.Show(owner, "Restored: " + what + ". The app will restart."); Restart(); }
                    catch (Exception e) { backupNote.Text = e.Message; }
                }
            });
            var folder = Ui.Button("Open backups folder", () => { try { System.IO.Directory.CreateDirectory(Backup.Folder); Open(Backup.Folder); } catch (Exception e) { backupNote.Text = e.Message; } });

            return Page(
                Ui.Section("General", null,
                    new SettingRow("Appearance", "Light, dark, or the same as Windows.", look),
                    new SettingRow("Start with Windows", "The app starts when you sign in.", Switch(MainForm.StartsWithWindows(), on => { MainForm.SetStartWithWindows(on); settings.NoStartWithWindows = !on; })),
                    new SettingRow("Open the window at sign-in", "Off: it starts in the tray only.", Switch(settings.OpenAtSignIn, on => settings.OpenAtSignIn = on)),
                    new SettingRow("Sync failure notifications", "Show a pop-up when the photo sync fails.", Switch(settings.NotifyOnFail, on => settings.NotifyOnFail = on))),
                Ui.Section("Updates", "Version " + Application.ProductVersion,
                    new SettingRow("Install updates automatically", null, Switch(settings.AutoUpdate, on => settings.AutoUpdate = on)),
                    new SettingRow("Check for updates", null, often),
                    keyRow,
                    Ui.Footer(Ui.Button("Update now", "update", () => UpdateNow(), true))),
                Ui.Section("Backup", "Your tablets, settings, tablet passwords and album link, in one file. A backup is also saved automatically once a month. Keep backup files private: they hold your passwords.",
                    Ui.Footer(backUp, restore, folder),
                    backupNote));
        }

        static string KeyState()
        {
            return Updater.HasKey ? "A key is saved on this PC." :
                "Not needed while the project is public. If it is made private, updates need a GitHub key that can only read it (fine-grained token, this repository, Contents: read-only).";
        }

        static string[] Hours()
        {
            return Enumerable.Range(0, 24).Select(h => DateTime.Today.AddHours(h).ToString("h tt", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        }

        Control Screens()
        {
            var waits = new[] { 30, 60, 120, 300, 600 };
            var from = new Select(Hours(), settings.DarkFrom, 170);
            var until = new Select(Hours(), settings.DarkUntil, 170);
            int wait = Array.IndexOf(waits, settings.DarkAgainSeconds);
            var again = new Select(new[] { "30 seconds", "1 minute", "2 minutes", "5 minutes", "10 minutes" }, wait < 0 ? 1 : wait, 170);
            var saved = new Note();
            var send = Ui.Button("Save and send to tablets", async () =>
            {
                settings.DarkFrom = from.SelectedIndex; settings.DarkUntil = until.SelectedIndex; settings.DarkAgainSeconds = waits[again.SelectedIndex];
                Save(); PhotoSettingsSaved();
                saved.Text = "Saved on this PC.";
                if (SendAll == null) return;
                saved.Text = "Saved. Sending...";
                try { saved.Text = await SendAll(); } catch (Exception e) { saved.Text = e.Message; }
            }, true);
            return Page(Ui.Section("Screen hours", "When the tablet screens go off and come back on. Needs Fully Kiosk PLUS on the tablet.",
                new SettingRow("Screens off at", null, from),
                new SettingRow("Screens on again at", "Pick the same hour as above to leave the screens on.", until),
                new SettingRow("After a touch, off again after", null, again),
                Ui.Footer(send),
                saved));
        }

        // The sync schedule and slideshow choices, for a photo frame's page.
        public FlowLayoutPanel PhotoFrame()
        {
            var hour = new Select(Hours(), settings.SyncHour, 100);
            var minutes = new[] { 0, 15, 30, 45 };
            var minute = new Select(new[] { ":00", ":15", ":30", ":45" }, Array.IndexOf(minutes, settings.SyncMinute), 76);
            var repeat = new Select(new[] { "Once a day", "Every 12 hours", "Every 6 hours", "Every 4 hours", "Every 2 hours" }, Array.IndexOf(AppSettings.RepeatChoices, settings.SyncEveryHours), 170);
            var on = settings.Days();
            var days = new CheckBox[7]; // pills
            for (int i = 0; i < 7; i++) days[i] = new Pill { Text = AppSettings.DayNames[i], Checked = on[i], AutoSize = true };
            var scheduleNote = new Note();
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
                saveSchedule.Enabled = true;
            }, true);

            var seconds = new Stepper(settings.PhotoSeconds, 5, 3600, 5);
            Func<bool, Toggle> choice = start => new Toggle { Checked = start, AutoSize = false, Size = new Size(40, 24) };
            var labels = choice(!settings.HideLabels);
            var timer = choice(!settings.HideTimer);
            var transitions = choice(!settings.NoTransitions);
            var saved = new Note();
            var update = Ui.Button("Update this tablet", "update", async () =>
            {
                settings.PhotoSeconds = seconds.Value; settings.HideLabels = !labels.Checked; settings.HideTimer = !timer.Checked; settings.NoTransitions = !transitions.Checked;
                Save(); PhotoSettingsSaved();
                saved.Text = "Saved.";
                if (SendFrames == null) return;
                saved.Text = "Saved. Sending...";
                try { saved.Text = await SendFrames(); } catch (Exception e) { saved.Text = e.Message; }
            }, true);

            return (FlowLayoutPanel)Page(
                Ui.Section("Sync schedule", "The tablet shows new photos within 10 minutes of a sync. Changing the schedule asks for administrator permission.",
                    new SettingRow("Run the sync", null, repeat),
                    new SettingRow("Starting at", null, Ui.Group(hour, minute)),
                    new SettingRow("Days", null, Ui.Group(days)),
                    Ui.Footer(saveSchedule),
                    scheduleNote),
                Ui.Section("Slideshow", "Update this tablet puts these choices on the tablet and reloads it.",
                    new SettingRow("Seconds per photo", null, seconds),
                    new SettingRow("Descriptions", "Place, date and caption on each photo.", labels),
                    new SettingRow("Countdown timer", "Seconds until the next photo.", timer),
                    new SettingRow("Transitions", "Slides, zooms, wipe and spin. Off: a plain fade.", transitions),
                    Ui.Footer(update),
                    saved));
        }

        Control About()
        {
            return Page(
                Ui.Section(Updater.AppName, "Version " + Application.ProductVersion + " by KrabbzDev.",
                    Ui.Footer(Ui.Button("Project page", () => Open(Updater.ProjectPage), true), Ui.Button("Help", () => Open(Updater.ProjectPage + "#readme")), Ui.Button("Buy me a coffee", "coffee", () => Open(Updater.CoffeeUrl)),
                        Ui.Button("Wall mount (Fire HD 10)", () => Open("https://makerworld.com/en/models/684985-fire-hd-10-gen-9-2019-tablet-wall-mount"))),
                    new Note { Text = "The wall mount is made for the 2019 HD 10; check the fit on other years." }),
                Ui.Section("Tip: give each tablet a fixed address", null,
                    new SettingRow("Why", "This app finds a tablet by its network address. Routers hand addresses out again from time to time, so a tablet can come back with a different one and show as Offline.", null),
                    new SettingRow("How", "In your router, find the tablet in the list of connected devices and choose the option usually called DHCP reservation, static lease or fixed IP. The tablet then keeps the same address for good.", null)));
        }
    }
}

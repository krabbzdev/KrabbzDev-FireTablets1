// Full Fully Kiosk admin for one tablet.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FireTabletManager
{
    public class AdminForm : Form
    {
        readonly Tablet tablet;
        readonly Label status;
        readonly DataGridView grid;
        readonly TextBox search;
        Dictionary<string, object> settings;

        public AdminForm(Tablet tablet)
        {
            this.tablet = tablet;
            Text = "Admin: " + tablet.Name;
            ClientSize = new Size(740, 640);
            StartPosition = FormStartPosition.CenterParent;
            Ui.TitleBar(this);
            BackColor = Ui.Back; ForeColor = Ui.Ink; Font = new Font("Segoe UI", 9f);

            var url = Ui.Box(400);
            var bright = Ui.Box(60); var volume = Ui.Box(60); var message = Ui.Box(300);
            var password = Ui.Box(200); password.UseSystemPasswordChar = true;
            status = Ui.Label("", true);

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12) };
            top.Controls.Add(Ui.Row(Ui.Label("Start URL"), url,
                Ui.Button("Read current", async () => { if (await Load()) { object v; url.Text = settings.TryGetValue("startURL", out v) ? Convert.ToString(v) : ""; } }),
                Ui.Button("Set and load", async () =>
                {
                    string value = url.Text.Trim();
                    string warning = tablet.Role == "tracker" ? "\n\nThe plane tracker runs from a copy saved on this tablet. Changing the Start URL can stop it." : "";
                    if (value.Length == 0 || !Ui.Confirm(this, "Change the Start URL on " + tablet.Name + "?" + warning)) return;
                    if (await Send("Start URL", "setStringSetting", Args("key", "startURL", "value", value))) await Send("Load Start URL", "loadStartUrl", null);
                })));
            top.Controls.Add(Ui.Row(
                Ui.Label("Brightness (0-255)"), bright, Ui.Button("Set", async () => { if (InRange(bright, 255)) await Send("Brightness", "setStringSetting", Args("key", "screenBrightness", "value", bright.Text.Trim())); }),
                Ui.Label("Volume (0-100)"), volume, Ui.Button("Set", async () => { if (InRange(volume, 100)) await Send("Volume", "setAudioVolume", Args("level", volume.Text.Trim(), "stream", "3")); })));
            top.Controls.Add(Ui.Row(Ui.Label("Message"), message,
                Ui.Button("Show", async () => await Send("Message", "setOverlayMessage", Args("text", message.Text))),
                Ui.Button("Clear", async () => await Send("Clear message", "setOverlayMessage", Args("text", ""))),
                Ui.Button("Speak", async () => await Send("Speak", "textToSpeech", Args("text", message.Text))),
                Ui.Button("Stop", async () => await Send("Stop speaking", "stopTextToSpeech", null))));
            var buttons = Ui.Row(
                Ui.Button("Screen on", async () => await Send("Screen on", "screenOn", null)),
                Ui.Button("Bring to front", async () => await Send("Bring to front", "toForeground", null)),
                Ui.Button("Lock kiosk", async () => { if (Ui.Confirm(this, "Lock the kiosk?")) await Send("Lock kiosk", "lockKiosk", null); }),
                Ui.Button("Unlock kiosk", async () => { if (Ui.Confirm(this, "Unlock the kiosk?")) await Send("Unlock kiosk", "unlockKiosk", null); }));
            // The plane tracker lives in its tablet's browser storage, so it gets no clear-cache button.
            if (tablet.Role != "tracker") buttons.Controls.Add(Ui.Button("Clear cache", async () => { if (Ui.Confirm(this, "Clear the browser cache?")) await Send("Clear cache", "clearCache", null); }));
            top.Controls.Add(buttons);
            top.Controls.Add(Ui.Row(Ui.Button("Open the tablet's own admin page", () => SettingsPages.Open("http://" + tablet.Ip + ":2323/"))));
            top.Controls.Add(Ui.Row(Ui.Label("Remote Admin password"), password, Ui.Button("Save on this PC", () =>
            {
                if (password.Text.Length == 0) return;
                try { Store.SavePassword(tablet.Id, password.Text); password.Clear(); status.Text = "Password saved on this PC."; }
                catch (Exception e) { status.Text = "Could not save: " + e.Message; }
            })));
            search = Ui.Box(260);
            search.TextChanged += (s, e) => Draw();
            top.Controls.Add(Ui.Row(Ui.Button("Load all settings", async () => await Load(), true), Ui.Label("Search"), search, Ui.Button("Apply selected row", Apply)));
            top.Controls.Add(status);

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Ui.Card, EditMode = DataGridViewEditMode.EditOnEnter
            };
            grid.DefaultCellStyle.BackColor = Ui.Card;
            grid.DefaultCellStyle.ForeColor = Ui.Ink;
            grid.Columns.Add("name", "Setting");
            grid.Columns.Add("value", "Value");
            grid.Columns[0].ReadOnly = true;
            Controls.Add(grid);
            Controls.Add(top);
        }

        static Dictionary<string, string> Args(params string[] pairs)
        {
            var d = new Dictionary<string, string>();
            for (int i = 0; i + 1 < pairs.Length; i += 2) d[pairs[i]] = pairs[i + 1];
            return d;
        }

        bool InRange(TextBox box, int max)
        {
            int n;
            if (int.TryParse(box.Text.Trim(), out n) && n >= 0 && n <= max) return true;
            status.Text = "Type a number from 0 to " + max + ".";
            return false;
        }

        async Task<bool> Send(string label, string cmd, Dictionary<string, string> args)
        {
            status.Text = label + "...";
            try { await Task.Run(() => Fully.Json(tablet, cmd, args)); status.Text = label + ": done."; return true; }
            catch (Exception e) { status.Text = e.Message; return false; }
        }

        new async Task<bool> Load()
        {
            status.Text = "Reading settings...";
            try { settings = await Task.Run(() => Fully.Json(tablet, "listSettings", null)); Draw(); status.Text = "Settings loaded."; return true; }
            catch (Exception e) { status.Text = e.Message; return false; }
        }

        void Draw()
        {
            grid.Rows.Clear();
            if (settings == null) return;
            string q = search.Text.Trim();
            foreach (var key in settings.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                object v = settings[key];
                if (Fully.IsSecret(key) || !(v == null || v is string || v is bool || v is int || v is long || v is decimal || v is double)) continue;
                if (key.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                int i = grid.Rows.Add(key, v is bool ? ((bool)v ? "true" : "false") : Convert.ToString(v));
                if (Fully.IsLocked(key)) { grid.Rows[i].Cells[1].ReadOnly = true; grid.Rows[i].DefaultCellStyle.ForeColor = Ui.Mute; }
            }
        }

        async void Apply()
        {
            grid.EndEdit();
            if (grid.CurrentRow == null || settings == null) return;
            string key = (string)grid.CurrentRow.Cells[0].Value;
            string value = Convert.ToString(grid.CurrentRow.Cells[1].Value);
            if (Fully.IsLocked(key)) { status.Text = "Locked, so this app keeps its access."; return; }
            bool isBool = settings[key] is bool;
            if (isBool) { value = value.Trim().ToLowerInvariant(); if (value != "true" && value != "false") { status.Text = "Type true or false."; return; } }
            if (!Ui.Confirm(this, "Set " + key + " to \"" + value + "\" on " + tablet.Name + "?")) return;
            if (await Send(key, isBool ? "setBooleanSetting" : "setStringSetting", Args("key", key, "value", value)))
                settings[key] = isBool ? (object)(value == "true") : value;
        }
    }
}

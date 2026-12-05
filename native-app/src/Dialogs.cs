// Add, edit and scan for tablets; set the iCloud shared album link.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FireTabletManager
{
    public static class Dialogs
    {
        // Returns true when the tablet was filled in and saved.
        public static bool EditTablet(IWin32Window owner, Tablet tablet, List<Tablet> all)
        {
            using (var form = Ui.Dialog(tablet.Id == null ? "Add tablet" : "Edit tablet", 440, 470))
            {
                var nameField = Ui.Input(300); var name = nameField.Box; name.Text = tablet.Name ?? "";
                var ipField = Ui.Input(300); var ip = ipField.Box; ip.Text = tablet.Ip ?? "";
                var role = new Select(TabletOption.All.Select(o => o.Name).ToArray(), TabletOption.IndexOf(tablet.Role), 300);
                role.Margin = new Padding(0, 0, 0, 8);
                var note = Ui.Label(TabletOption.All[role.SelectedIndex].Note, true);
                note.MaximumSize = new System.Drawing.Size(380, 0);
                role.SelectedIndexChanged += (s, e) => note.Text = TabletOption.All[role.SelectedIndex].Note;
                var fixedTip = Ui.Label("Best: reserve this address for the tablet in your router (DHCP reservation or static IP), so it never changes. Otherwise the tablet may show as Offline after the router gives it a new one.", true);
                fixedTip.MaximumSize = new System.Drawing.Size(380, 0);
                var save = Ui.Button("Save", null, true);
                save.Click += (s, e) =>
                {
                    string address = ip.Text.Trim();
                    if (name.Text.Trim().Length == 0) { MessageBox.Show(form, "Give the tablet a name."); return; }
                    if (!Store.IsHomeAddress(address)) { MessageBox.Show(form, "Type a home network address, like 192.168.1.50."); return; }
                    if (all.Any(t => t != tablet && t.Ip == address)) { MessageBox.Show(form, "Another tablet already uses that address."); return; }
                    tablet.Name = name.Text.Trim();
                    tablet.Ip = address;
                    tablet.Role = TabletOption.All[role.SelectedIndex].Key;
                    if (tablet.Id == null) tablet.Id = Store.NewId(tablet.Name, all);
                    form.DialogResult = DialogResult.OK;
                };
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16), WrapContents = false };
                body.Controls.AddRange(new Control[] { Ui.Caption("Name"), nameField, Ui.Caption("Address"), ipField, fixedTip, Ui.Caption("Tablet Options"), role, note, save });
                form.Controls.Add(body);
                form.AcceptButton = save;
                return form.ShowDialog(owner) == DialogResult.OK;
            }
        }

        // Scans for Fully Remote Administration and offers to add what is new.
        public static bool Scan(IWin32Window owner, List<Tablet> tablets)
        {
            bool changed = false;
            using (var form = Ui.Dialog("Scan for tablets", 470, 430))
            {
                var netField = Ui.Input(150); var net = netField.Box; net.Text = Scanner.LocalNetworks().FirstOrDefault() ?? "192.168.1";
                var list = Ui.List(430, 240);
                var status = Ui.Label("Finds tablets with Fully Remote Administration turned on.", true);
                var scan = Ui.Button("Scan", null, true);
                var add = Ui.Button("Add selected", null);
                add.Enabled = false;
                scan.Click += async (s, e) =>
                {
                    string network = net.Text.Trim().TrimEnd('.');
                    if (!Store.IsHomeAddress(network + ".1")) { status.Text = "Type the first three numbers of a home network, like 192.168.1."; return; }
                    scan.Enabled = false; add.Enabled = false; list.Items.Clear(); status.Text = "Scanning " + network + ".1 to .254...";
                    var hits = await Task.Run(() => Scanner.Scan(network, 2323));
                    if (form.IsDisposed) return;
                    foreach (var hit in hits)
                    {
                        var known = tablets.FirstOrDefault(t => t.Ip == hit);
                        list.Items.Add(known == null ? hit : hit + "  (already added: " + known.Name + ")");
                    }
                    status.Text = hits.Count == 0 ? "None found. Check Remote Administration is on, and the network number." : hits.Count + " found. Pick one and add it.";
                    scan.Enabled = true; add.Enabled = hits.Count > 0;
                };
                add.Click += (s, e) =>
                {
                    var item = list.SelectedItem as string;
                    if (item == null || item.Contains("already added")) return;
                    var tablet = new Tablet { Ip = item, Name = "New tablet", Role = "other" };
                    if (EditTablet(form, tablet, tablets))
                    {
                        tablets.Add(tablet); changed = true;
                        list.Items[list.SelectedIndex] = tablet.Ip + "  (already added: " + tablet.Name + ")";
                    }
                };
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16), WrapContents = false };
                body.Controls.AddRange(new Control[] { Ui.Caption("Network"), Ui.Row(netField, scan), list, status, add });
                form.Controls.Add(body);
                form.ShowDialog(owner);
            }
            return changed;
        }

        // First-time setup and Add tablet: find the tablet, name it, choose what it is, log in. Returns true if any were added.
        public static bool Setup(IWin32Window owner, List<Tablet> tablets, bool welcome)
        {
            bool added = false;
            using (var form = Ui.Dialog(welcome ? "Welcome" : "Add a tablet", 570, 560))
            {
                var steps = new List<FlowLayoutPanel>();
                Func<Control[], FlowLayoutPanel> page = items =>
                {
                    var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(22, 18, 22, 14), WrapContents = false, Visible = false };
                    p.Controls.AddRange(items);
                    steps.Add(p); form.Controls.Add(p);
                    return p;
                };
                Action<int> show = index => { for (int i = 0; i < steps.Count; i++) steps[i].Visible = i == index; };
                Func<string, Label> text = t => { var l = Ui.Label(t, true); l.MaximumSize = new System.Drawing.Size(500, 0); l.Margin = new Padding(0, 0, 0, 10); return l; };

                // 0: welcome
                page(new Control[] { Ui.Label("Let's add your first tablet", false, 15f, true),
                    text("This takes about two minutes. Before you start, on the tablet:"),
                    text("1.  Install Fully Kiosk Browser and open it.\n2.  In its settings, open Remote Administration, turn it on and set a password.\n3.  Keep the tablet on and connected to the same Wi-Fi as this PC."),
                    text("Tip: reserve the tablet's address in your router (DHCP reservation or static IP) so it never changes."),
                    Ui.Row(Ui.Button("Start", () => show(1), true), Ui.Button("Not now", () => form.Close())) });

                // 1: find it
                var netField = Ui.Input(150); var net = netField.Box; net.Text = Scanner.LocalNetworks().FirstOrDefault() ?? "192.168.1";
                var found = Ui.List(510, 150);
                var addressField = Ui.Input(220); var address = addressField.Box;
                var findNote = text("Scan finds tablets with Remote Administration turned on. Or type the tablet's address yourself.");
                var scan = Ui.Button("Scan my network", "search", null, true);
                scan.Click += async (s, e) =>
                {
                    string network = net.Text.Trim().TrimEnd('.');
                    if (!Store.IsHomeAddress(network + ".1")) { findNote.Text = "Type the first three numbers of your network, like 192.168.1."; return; }
                    scan.Enabled = false; found.Items.Clear(); findNote.Text = "Scanning " + network + ".1 to .254...";
                    var hits = await Task.Run(() => Scanner.Scan(network, 2323));
                    if (form.IsDisposed) return;
                    foreach (var hit in hits) { var known = tablets.FirstOrDefault(t => t.Ip == hit); found.Items.Add(known == null ? hit : hit + "  (already added: " + known.Name + ")"); }
                    findNote.Text = hits.Count == 0 ? "None found. Check Remote Administration is on, or type the address below." : hits.Count + " found. Pick one.";
                    scan.Enabled = true;
                };
                found.SelectedIndexChanged += (s, e) => { var item = found.SelectedItem as string; if (item != null && !item.Contains("already added")) address.Text = item; };
                var nameField = Ui.Input(300); var name = nameField.Box;
                var passwordField = Ui.Input(300); var password = passwordField.Box; password.UseSystemPasswordChar = true;
                var addNote = text("");
                page(new Control[] { Ui.Label("Find the tablet", false, 15f, true),
                    Ui.Caption("Network"), Ui.Row(netField, scan), found, findNote,
                    Ui.Caption("Tablet address"), addressField,
                    Ui.Row(Ui.Button("Next", () =>
                    {
                        string ip = address.Text.Trim();
                        if (!Store.IsHomeAddress(ip)) { findNote.Text = "Pick a tablet from the list, or type its address, like 192.168.1.50."; return; }
                        if (tablets.Any(t => t.Ip == ip)) { findNote.Text = "That tablet is already added."; return; }
                        name.Text = ""; password.Text = ""; addNote.Text = "";
                        show(2);
                    }, true), Ui.Button("Cancel", () => form.Close())) });

                // 2: what is it
                string role = "photos";
                var kinds = new List<RoundButton>();
                var kindNote = text("");
                Action<string> pick = key =>
                {
                    role = key;
                    for (int i = 0; i < kinds.Count; i++) { bool on = TabletOption.All[i].Key == key; kinds[i].BackColor = on ? Ui.Blue : Ui.Soft; kinds[i].ForeColor = on ? System.Drawing.Color.White : Ui.Ink; kinds[i].Invalidate(); }
                    kindNote.Text = TabletOption.All[TabletOption.IndexOf(key)].Note;
                };
                foreach (var option in TabletOption.All) { string key = option.Key; kinds.Add((RoundButton)Ui.Button(option.Name, () => pick(key))); }
                pick("photos");
                var doneTitle = Ui.Label("", false, 15f, true); var doneText = text("");
                Button add = null;
                add = Ui.Button("Add tablet", null, true);
                add.Click += async (s, e) =>
                {
                    if (name.Text.Trim().Length == 0) { addNote.Text = "Give the tablet a name, like Living Room."; return; }
                    var tablet = new Tablet { Name = name.Text.Trim(), Ip = address.Text.Trim(), Role = role };
                    tablet.Id = Store.NewId(tablet.Name, tablets);
                    add.Enabled = false; addNote.Text = "Checking the tablet...";
                    string problem = null;
                    try
                    {
                        if (password.Text.Length > 0) Store.SavePassword(tablet.Id, password.Text);
                        await Task.Run(() => Fully.Json(tablet, "getDeviceInfo", null));
                    }
                    catch (Exception ex) { problem = Fully.NeedsLogin(ex.Message) ? "The tablet did not accept that password. You can fix it later with Log in on the tablet's page." : "The tablet did not answer (" + ex.Message + "). It was added anyway; check it is on."; }
                    if (form.IsDisposed) return;
                    tablets.Add(tablet); added = true;
                    add.Enabled = true;
                    doneTitle.Text = tablet.Name + " is added";
                    doneText.Text = (problem != null ? problem + "\n\n" : "") + (role == "photos" ? "Next, on its page: paste your iCloud album link, choose Set up nightly sync under More, then press Sync now."
                        : role == "tracker" ? "Next, on its page: set your Location, choose where the plane data comes from, then press Update this tablet." : "Its page has the controls and a live preview.");
                    show(3);
                };
                page(new Control[] { Ui.Label("Name it and choose what it is", false, 15f, true),
                    Ui.Caption("Name"), nameField,
                    Ui.Caption("Tablet Options"), Ui.Row(kinds.ToArray()), kindNote,
                    Ui.Caption("Remote Admin password (the one you set on the tablet)"), passwordField, addNote,
                    Ui.Row(add, Ui.Button("Back", () => show(1))) });

                // 3: done
                page(new Control[] { doneTitle, doneText,
                    Ui.Row(Ui.Button("Finish", () => form.Close(), true), Ui.Button("Add another tablet", () => { address.Text = ""; found.ClearSelected(); show(1); })) });

                show(welcome ? 0 : 1);
                form.ShowDialog(owner);
            }
            return added;
        }

        // Type, search, pick one of the results. Null if the person cancels.
        public static Place PickPlace(IWin32Window owner, string title, string hint, Func<string, List<Place>> search)
        {
            using (var form = Ui.Dialog(title, 520, 400))
            {
                Place picked = null;
                var boxField = Ui.Input(360); var box = boxField.Box;
                var results = Ui.List(480, 190);
                var status = Ui.Label(hint, true);
                status.MaximumSize = new System.Drawing.Size(470, 0);
                var find = Ui.Button("Search", "search", null, true);
                var use = Ui.Button("Use this one", null, true);
                use.Enabled = false;
                find.Click += async (s, e) =>
                {
                    string typed = box.Text.Trim();
                    if (typed.Length < 2) return;
                    find.Enabled = false; status.Text = "Searching...";
                    try
                    {
                        var found = await Task.Run(() => search(typed));
                        if (form.IsDisposed) return;
                        results.Items.Clear();
                        foreach (var place in found) results.Items.Add(place);
                        status.Text = found.Count == 0 ? "Nothing found. Check the spelling, or type less." : "Pick one, then press Use this one.";
                        if (found.Count > 0) results.SelectedIndex = 0;
                    }
                    catch (Exception ex) { if (!form.IsDisposed) status.Text = "The search did not work: " + ex.Message; }
                    if (!form.IsDisposed) find.Enabled = true;
                };
                results.SelectedIndexChanged += (s, e) => use.Enabled = results.SelectedItem != null;
                results.DoubleClick += (s, e) => { if (results.SelectedItem != null) { picked = (Place)results.SelectedItem; form.DialogResult = DialogResult.OK; } };
                use.Click += (s, e) => { picked = (Place)results.SelectedItem; form.DialogResult = DialogResult.OK; };
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(18), WrapContents = false };
                body.Controls.AddRange(new Control[] { Ui.Row(boxField, find), status, results, use });
                form.Controls.Add(body);
                form.AcceptButton = find;
                return form.ShowDialog(owner) == DialogResult.OK ? picked : null;
            }
        }

        // The tablet's preview, large. Click it or press Esc to close.
        public static void BigPicture(IWin32Window owner, System.Drawing.Image image, string title)
        {
            var screen = Screen.FromControl((Control)owner).WorkingArea;
            double scale = Math.Min(Math.Min(screen.Width * 0.85 / image.Width, screen.Height * 0.85 / image.Height), 2.0);
            using (var form = Ui.Dialog(title, Math.Max(480, (int)(image.Width * scale)), Math.Max(300, (int)(image.Height * scale))))
            {
                form.FormBorderStyle = FormBorderStyle.Sizable; form.MaximizeBox = true; form.BackColor = System.Drawing.Color.Black;
                var picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = image, Cursor = Cursors.Hand };
                picture.Click += (s, e) => form.Close();
                form.KeyPreview = true;
                form.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) form.Close(); };
                form.Controls.Add(picture);
                form.ShowDialog(owner);
                picture.Image = null; // the page still shows it
            }
        }

        // A new name for a tablet, or null if the person cancels. Only the name in this app changes.
        public static string Rename(IWin32Window owner, string current)
        {
            using (var form = Ui.Dialog("Rename tablet", 400, 180))
            {
                var nameField = Ui.Input(360); var name = nameField.Box; name.Text = current; name.MaxLength = 40;
                var ok = Ui.Button("Save", null, true);
                ok.Click += (s, e) => { if (name.Text.Trim().Length > 0) form.DialogResult = DialogResult.OK; };
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(18), WrapContents = false };
                body.Controls.AddRange(new Control[] { Ui.Caption("Name shown in this app"), nameField, ok });
                form.Controls.Add(body);
                form.AcceptButton = ok;
                return form.ShowDialog(owner) == DialogResult.OK ? name.Text.Trim() : null;
            }
        }

        // Asks for the tablet's Remote Admin password, tries it, and keeps it on this PC only if the tablet accepts it.
        public static bool LogIn(IWin32Window owner, Tablet tablet)
        {
            using (var form = Ui.Dialog("Log in to " + tablet.Name, 460, 250))
            {
                var passwordField = Ui.Input(420); var password = passwordField.Box; password.UseSystemPasswordChar = true;
                var show = new Toggle { Text = "Show it", AutoSize = true, Margin = new Padding(0, 8, 0, 8) };
                show.CheckedChanged += (s, e) => password.UseSystemPasswordChar = !show.Checked;
                var status = Ui.Label("On the tablet: Fully Kiosk settings > Remote Administration.", true);
                status.MaximumSize = new System.Drawing.Size(420, 0);
                var ok = Ui.Button("Log in", null, true);
                ok.Click += async (s, e) =>
                {
                    if (password.Text.Length == 0) return;
                    ok.Enabled = false; status.Text = "Checking...";
                    string old = Store.Password(tablet.Id), typed = password.Text;
                    try
                    {
                        Store.SavePassword(tablet.Id, typed);
                        await Task.Run(() => Fully.Json(tablet, "getDeviceInfo", null));
                        form.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex)
                    {
                        try { Store.SavePassword(tablet.Id, old ?? ""); } catch (Exception) { }
                        if (form.IsDisposed) return;
                        status.Text = Fully.NeedsLogin(ex.Message) ? "The tablet did not accept that password." : ex.Message;
                        ok.Enabled = true;
                    }
                };
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(18), WrapContents = false };
                body.Controls.AddRange(new Control[] { Ui.Caption("Remote Admin password"), passwordField, show, status, ok });
                form.Controls.Add(body);
                form.AcceptButton = ok;
                return form.ShowDialog(owner) == DialogResult.OK;
            }
        }

        // The saved link is never shown again: pasting a new one replaces it.
        public static bool AlbumLink(IWin32Window owner)
        {
            using (var form = Ui.Dialog("iCloud shared album", 520, 260))
            {
                var linkField = Ui.Input(480); var link = linkField.Box; link.UseSystemPasswordChar = true;
                var show = new Toggle { Text = "Show what I pasted", AutoSize = true, Margin = new Padding(0, 8, 0, 10) };
                show.CheckedChanged += (s, e) => link.UseSystemPasswordChar = !show.Checked;
                var save = Ui.Button("Save", null, true);
                save.Click += (s, e) =>
                {
                    if (!Album.IsValid(link.Text)) { MessageBox.Show(form, Album.Why(link.Text)); return; }
                    try { Sync.SaveAlbum(link.Text); form.DialogResult = DialogResult.OK; }
                    catch (Exception ex) { MessageBox.Show(form, "Could not save: " + ex.Message); }
                };
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16), WrapContents = false };
                body.Controls.AddRange(new Control[] { Ui.Label((Sync.HasAlbum ? "A link is saved. Paste a new one to replace it." : "Paste the shared album link.") + " It stays on this PC."),
                    Ui.Label("The iCloud photo frame needs this app on a Windows PC to do the sync.", true), linkField, show, save });
                form.Controls.Add(body);
                form.AcceptButton = save;
                return form.ShowDialog(owner) == DialogResult.OK;
            }
        }
    }
}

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
            using (var form = Ui.Dialog(tablet.Id == null ? "Add tablet" : "Edit tablet", 420, 380))
            {
                var name = Ui.Box(260); name.Text = tablet.Name ?? "";
                var ip = Ui.Box(260); ip.Text = tablet.Ip ?? "";
                var role = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
                role.Items.AddRange(TabletOption.All);
                role.SelectedIndex = TabletOption.IndexOf(tablet.Role);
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
                    if (!Store.IsHomeAddress(address)) { MessageBox.Show(form, "Type a home network address, like 10.3.40.146."); return; }
                    if (all.Any(t => t != tablet && t.Ip == address)) { MessageBox.Show(form, "Another tablet already uses that address."); return; }
                    tablet.Name = name.Text.Trim();
                    tablet.Ip = address;
                    tablet.Role = TabletOption.All[role.SelectedIndex].Key;
                    if (tablet.Id == null) tablet.Id = Store.NewId(tablet.Name, all);
                    form.DialogResult = DialogResult.OK;
                };
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16), WrapContents = false };
                body.Controls.AddRange(new Control[] { Ui.Label("Name"), name, Ui.Label("Address"), ip, fixedTip, Ui.Label("Tablet Options"), role, note, save });
                form.Controls.Add(body);
                form.AcceptButton = save;
                return form.ShowDialog(owner) == DialogResult.OK;
            }
        }

        // Scans for Fully Remote Administration and offers to add what is new.
        public static bool Scan(IWin32Window owner, List<Tablet> tablets)
        {
            bool changed = false;
            using (var form = Ui.Dialog("Scan for tablets", 460, 380))
            {
                var net = Ui.Box(130); net.Text = Scanner.LocalNetworks().FirstOrDefault() ?? "10.3.40";
                var list = new ListBox { Width = 420, Height = 230, BackColor = Ui.Card, ForeColor = Ui.Ink };
                var status = Ui.Label("Finds tablets with Fully Remote Administration turned on.", true);
                var scan = Ui.Button("Scan", null, true);
                var add = Ui.Button("Add selected", null);
                add.Enabled = false;
                scan.Click += async (s, e) =>
                {
                    string network = net.Text.Trim().TrimEnd('.');
                    if (!Store.IsHomeAddress(network + ".1")) { status.Text = "Type the first three numbers of a home network, like 10.3.40."; return; }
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
                body.Controls.AddRange(new Control[] { Ui.Row(Ui.Label("Network"), net, scan), list, status, add });
                form.Controls.Add(body);
                form.ShowDialog(owner);
            }
            return changed;
        }

        // Type, search, pick one of the results. Null if the person cancels.
        public static Place PickPlace(IWin32Window owner, string title, string hint, Func<string, List<Place>> search)
        {
            using (var form = Ui.Dialog(title, 520, 380))
            {
                Place picked = null;
                var box = Ui.Box(360);
                var results = new ListBox { Width = 470, Height = 170, BackColor = Ui.Soft, ForeColor = Ui.Ink, BorderStyle = BorderStyle.None, IntegralHeight = false, Margin = new Padding(0, 4, 0, 8) };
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
                body.Controls.AddRange(new Control[] { Ui.Row(box, find), status, results, use });
                form.Controls.Add(body);
                form.AcceptButton = find;
                return form.ShowDialog(owner) == DialogResult.OK ? picked : null;
            }
        }

        // A new name for a tablet, or null if the person cancels. Only the name in this app changes.
        public static string Rename(IWin32Window owner, string current)
        {
            using (var form = Ui.Dialog("Rename tablet", 400, 170))
            {
                var name = Ui.Box(340); name.Text = current; name.MaxLength = 40;
                var ok = Ui.Button("Save", null, true);
                ok.Click += (s, e) => { if (name.Text.Trim().Length > 0) form.DialogResult = DialogResult.OK; };
                var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(18), WrapContents = false };
                body.Controls.AddRange(new Control[] { Ui.Label("Name shown in this app"), name, ok });
                form.Controls.Add(body);
                form.AcceptButton = ok;
                return form.ShowDialog(owner) == DialogResult.OK ? name.Text.Trim() : null;
            }
        }

        // Asks for the tablet's Remote Admin password, tries it, and keeps it on this PC only if the tablet accepts it.
        public static bool LogIn(IWin32Window owner, Tablet tablet)
        {
            using (var form = Ui.Dialog("Log in to " + tablet.Name, 460, 220))
            {
                var password = Ui.Box(400); password.UseSystemPasswordChar = true;
                var show = new CheckBox { Text = "Show it", AutoSize = true };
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
                body.Controls.AddRange(new Control[] { Ui.Label("Remote Admin password"), password, show, status, ok });
                form.Controls.Add(body);
                form.AcceptButton = ok;
                return form.ShowDialog(owner) == DialogResult.OK;
            }
        }

        // The saved link is never shown again: pasting a new one replaces it.
        public static bool AlbumLink(IWin32Window owner)
        {
            using (var form = Ui.Dialog("iCloud shared album", 520, 230))
            {
                var link = Ui.Box(480); link.UseSystemPasswordChar = true;
                var show = new CheckBox { Text = "Show what I pasted", AutoSize = true };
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
                    Ui.Label("The iCloud photo frame needs this app on a Windows PC to do the sync.", true), link, show, save });
                form.Controls.Add(body);
                form.AcceptButton = save;
                return form.ShowDialog(owner) == DialogResult.OK;
            }
        }
    }
}

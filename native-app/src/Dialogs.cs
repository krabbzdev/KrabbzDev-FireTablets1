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
            using (var form = Ui.Dialog(tablet.Id == null ? "Add tablet" : "Edit tablet", 420, 300))
            {
                var name = Ui.Box(260); name.Text = tablet.Name ?? "";
                var ip = Ui.Box(260); ip.Text = tablet.Ip ?? "";
                var role = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
                role.Items.AddRange(TabletOption.All);
                role.SelectedIndex = TabletOption.IndexOf(tablet.Role);
                var note = Ui.Label(TabletOption.All[role.SelectedIndex].Note, true);
                note.MaximumSize = new System.Drawing.Size(380, 0);
                role.SelectedIndexChanged += (s, e) => note.Text = TabletOption.All[role.SelectedIndex].Note;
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
                body.Controls.AddRange(new Control[] { Ui.Label("Name"), name, Ui.Label("Address"), ip, Ui.Label("Tablet Options"), role, note, save });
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
                    if (!Album.IsValid(link.Text)) { MessageBox.Show(form, "That is not an iCloud shared album link. It looks like https://www.icloud.com/sharedalbum/#..."); return; }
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

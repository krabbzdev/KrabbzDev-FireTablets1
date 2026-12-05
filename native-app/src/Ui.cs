// Shared look: brand colors, light or dark to match Windows, and small builders.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FireTabletManager
{
    public static class Ui
    {
        public static readonly Color Blue = Color.FromArgb(0, 72, 254);
        public static readonly Color Navy = Color.FromArgb(3, 60, 116);
        public static readonly Color Sky = Color.FromArgb(108, 196, 245);
        public static bool Dark = ReadDark();
        // Settings can force Light or Dark; "windows" follows Windows.
        public static void Appearance(string choice) { Dark = choice == "dark" || (choice != "light" && ReadDark()); }
        public static Color Back { get { return Dark ? Color.FromArgb(7, 18, 31) : Color.FromArgb(244, 247, 252); } }
        public static Color Card { get { return Dark ? Color.FromArgb(14, 29, 49) : Color.White; } }
        public static Color Ink { get { return Dark ? Color.FromArgb(232, 240, 251) : Color.FromArgb(13, 27, 46); } }
        public static Color Soft { get { return Dark ? Color.FromArgb(28, 49, 78) : Color.FromArgb(232, 238, 248); } }
        public static Color Line { get { return Dark ? Color.FromArgb(33, 54, 84) : Color.FromArgb(221, 229, 242); } }
        public static Color InputColor { get { return Dark ? Color.FromArgb(9, 21, 37) : Color.FromArgb(250, 252, 255); } }
        public static Color Edge { get { return Dark ? Color.FromArgb(48, 73, 108) : Color.FromArgb(205, 216, 234); } }
        public static Color Mute { get { return Dark ? Color.FromArgb(147, 166, 192) : Color.FromArgb(90, 107, 130); } }

        static bool ReadDark()
        {
            try { return Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1), 0); }
            catch (Exception) { return false; }
        }

        public static Color ColorOf(Light light)
        {
            if (light == Light.Ok) return Color.FromArgb(34, 160, 80);
            if (light == Light.Busy) return Color.FromArgb(217, 119, 6);
            if (light == Light.Bad) return Color.FromArgb(198, 40, 40);
            return Color.FromArgb(100, 116, 139);
        }

        static readonly System.Collections.Generic.Dictionary<Light, Icon> Icons = new System.Collections.Generic.Dictionary<Light, Icon>();
        public static Icon StatusIcon(Light light)
        {
            Icon cached;
            if (Icons.TryGetValue(light, out cached)) return cached;
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp)) PaintIcon(g, light);
                return Icons[light] = Icon.FromHandle(bmp.GetHicon());
            }
        }

        // The app's picture, a tablet on fire, on a 32 x 32 grid. The status dot shows when something needs attention.
        public static void PaintIcon(Graphics g, Light light)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var flame = new GraphicsPath())
            {
                flame.AddBezier(16, 0, 24, 6, 31, 12, 30, 21);
                flame.AddBezier(30, 21, 29, 28, 23, 32, 16, 32);
                flame.AddBezier(16, 32, 8, 32, 2, 27, 2, 20);
                flame.AddBezier(2, 20, 2, 15, 6, 12, 7, 7);
                flame.AddBezier(7, 7, 10, 10, 11, 12, 12, 13);
                flame.AddBezier(12, 13, 12, 8, 13, 4, 16, 0);
                using (var outer = new SolidBrush(Color.FromArgb(255, 87, 34))) g.FillPath(outer, flame);
                var m = new Matrix(); m.Translate(16, 33); m.Scale(0.62f, 0.62f); m.Translate(-16, -33);
                flame.Transform(m);
                using (var inner = new SolidBrush(Color.FromArgb(255, 204, 51))) g.FillPath(inner, flame);
            }
            using (var body = new SolidBrush(Color.FromArgb(13, 27, 46)))
            using (var edge = new Pen(Color.White, 1.6f))
            using (var screen = new SolidBrush(Sky))
            using (var path = Rounded(new RectangleF(9, 11, 14, 19), 2.5f))
            {
                g.FillPath(body, path); g.DrawPath(edge, path);
                g.FillRectangle(screen, 11.5f, 14, 9, 11);
            }
            if (light != Light.Ok)
                using (var dot = new SolidBrush(ColorOf(light)))
                using (var ring = new Pen(Color.White, 2)) { g.FillEllipse(dot, 19, 19, 12, 12); g.DrawEllipse(ring, 19, 19, 12, 12); }
        }

        // The icon built into the program file (the taskbar uses it); the drawn one if that fails.
        public static Icon AppIcon()
        {
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? StatusIcon(Light.Ok); }
            catch (Exception) { return StatusIcon(Light.Ok); }
        }

        public static Button Button(string text, string icon, Action click, bool primary = false)
        {
            var b = (RoundButton)Button(text, click, primary);
            b.Glyph = Art.Glyph(icon, b.ForeColor);
            return b;
        }

        public static Button Button(string text, Action click, bool primary = false)
        {
            var b = new RoundButton { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(7, 5, 7, 5), MinimumSize = new Size(0, 32), Margin = new Padding(0, 0, 6, 8), Cursor = Cursors.Hand };
            b.BackColor = primary ? Blue : Soft;
            b.ForeColor = primary ? Color.White : Ink;
            if (click != null) b.Click += (s, e) => click();
            return b;
        }

        // A button that opens a short menu, for the less used actions.
        public static Button Menu(string text, params ToolStripItem[] items)
        {
            var menu = new ContextMenuStrip();
            menu.Items.AddRange(items);
            var button = Button(text, null);
            button.Click += (s, e) => menu.Show(button, new Point(0, button.Height));
            button.Disposed += (s, e) => menu.Dispose();
            return button;
        }

        public static ToolStripMenuItem Item(string text, Action click) { return new ToolStripMenuItem(text, null, (s, e) => click()); }

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        // Dark title bar to match a dark window (Windows 10 and later; ignored elsewhere).
        public static void TitleBar(Form form)
        {
            if (!Dark || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            form.HandleCreated += (s, e) => { int on = 1; try { DwmSetWindowAttribute(form.Handle, 20, ref on, 4); } catch (Exception) { } };
        }

        public static Label Label(string text, bool mute = false, float size = 9f, bool bold = false)
        {
            return new Label { Text = text, AutoSize = true, MaximumSize = new Size(660, 0), ForeColor = mute ? Mute : Ink,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), Margin = new Padding(0, 0, 6, 6) };
        }

        // A status pill: colored text on a tint of the same color. Set ForeColor to change it.
        public static Label Chip(string text) { return new Chip { Text = text, AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Padding = new Padding(10, 4, 10, 4), Margin = new Padding(0, 2, 6, 8), ForeColor = ColorOf(Light.None) }; }

        public static RoundButton Nav(string text, Bitmap glyph, Action click)
        {
            var b = (RoundButton)Button(text, click);
            b.Glyph = glyph; b.AutoSize = false; b.MinimumSize = Size.Empty; b.Size = new Size(184, 36); b.TextAlign = ContentAlignment.MiddleLeft; b.Margin = new Padding(0, 0, 0, 4);
            return b;
        }

        // A rounded text field for a dialog, with room below it.
        public static Field Input(int width) { return new Field(width) { Margin = new Padding(0, 0, 8, 8) }; }

        // The name above a field.
        public static Label Caption(string text) { var label = Label(text, false, 9f, true); label.Margin = new Padding(0, 4, 0, 5); return label; }

        // A list to pick from, with roomy rows and the picked one in blue.
        public static ListBox List(int width, int height)
        {
            var list = new ListBox { Width = width, Height = height, BackColor = Ui.InputColor, ForeColor = Ink, BorderStyle = BorderStyle.None, IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 30, Margin = new Padding(0, 2, 0, 8) };
            list.DrawItem += (s, e) =>
            {
                bool picked = (e.State & DrawItemState.Selected) != 0;
                using (var back = new SolidBrush(picked ? Blue : list.BackColor)) e.Graphics.FillRectangle(back, e.Bounds);
                if (e.Index < 0 || e.Index >= list.Items.Count) return;
                TextRenderer.DrawText(e.Graphics, Convert.ToString(list.Items[e.Index]), list.Font, new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height),
                    picked ? Color.White : Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            return list;
        }

        public static FlowLayoutPanel Row(params Control[] items)
        {
            var row = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(690, 0), WrapContents = true, Margin = new Padding(0) };
            row.Controls.AddRange(items);
            return row;
        }

        public static FlowLayoutPanel Stack(params Control[] items)
        {
            var stack = new CardPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Card, Padding = new Padding(18, 16, 18, 14), Margin = new Padding(0, 0, 0, 14), MinimumSize = new Size(700, 0) };
            stack.Controls.AddRange(items);
            return stack;
        }

        // A card with a heading, an optional line under it, then its rows. The first row has no line above it.
        public static FlowLayoutPanel Section(string title, string summary, params Control[] items)
        {
            var heading = new Label { Text = title, AutoSize = true, Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), ForeColor = Ink, Margin = new Padding(0, 0, 0, 2), UseMnemonic = false };
            var all = new System.Collections.Generic.List<Control> { heading };
            if (!string.IsNullOrEmpty(summary))
                all.Add(new Label { Text = summary, AutoSize = true, MaximumSize = new Size(660, 0), Font = new Font("Segoe UI", 8.75f), ForeColor = Mute, Margin = new Padding(0, 0, 0, 6), UseMnemonic = false });
            if (items.Length > 0 && items[0] is SettingRow) ((SettingRow)items[0]).Divider = false;
            all.AddRange(items);
            return Stack(all.ToArray());
        }

        // Buttons and fields side by side, as the control of a row.
        public static FlowLayoutPanel Group(params Control[] items)
        {
            var group = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
            for (int i = 0; i < items.Length; i++) items[i].Margin = new Padding(0, 0, i == items.Length - 1 ? 0 : 8, 0);
            group.Controls.AddRange(items);
            return group;
        }

        // The buttons along the bottom of a section.
        public static FlowLayoutPanel Footer(params Control[] items)
        {
            var row = Row(items);
            row.MaximumSize = new Size(660, 0);
            row.Margin = new Padding(0, 8, 0, 0);
            return row;
        }

        public static bool Confirm(IWin32Window owner, string question)
        {
            return MessageBox.Show(owner, question, Updater.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        public static Form Dialog(string title, int width, int height)
        {
            var form = new Form { Text = title, ClientSize = new Size(width, height), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.Sizable,
                BackColor = Back, ForeColor = Ink, Font = new Font("Segoe UI", 9f), MinimizeBox = false, ShowInTaskbar = false };
            form.Icon = StatusIcon(Light.Ok);
            TitleBar(form);
            return form;
        }
    }

    // A card with rounded corners and a soft shadow.
    public class CardPanel : FlowLayoutPanel
    {
        public CardPanel() { DoubleBuffered = true; ResizeRedraw = true; }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 3; i >= 1; i--)
                using (var shadow = new SolidBrush(Color.FromArgb(Ui.Dark ? 30 : 12, 0, 10, 30)))
                using (var path = Ui.Rounded(new RectangleF(1, i + 1, Width - 3, Height - 5), 12))
                    g.FillPath(shadow, path);
            using (var path = Ui.Rounded(new RectangleF(0.5f, 0.5f, Width - 2, Height - 5), 12))
            using (var fill = new SolidBrush(Ui.Card))
            using (var pen = new Pen(Ui.Line))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }

    public class RoundButton : Button
    {
        bool over;
        public Bitmap Glyph;
        public int GlyphSize = 16;
        public string Extra; // a short note at the right edge, such as the type of tablet
        public override Size GetPreferredSize(Size proposed)
        {
            var size = base.GetPreferredSize(proposed);
            if (Glyph != null) size.Width += 20;
            return size;
        }
        public RoundButton() { FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var color = !Enabled ? Ui.Soft : over ? ControlPaint.Light(BackColor, 0.25f) : BackColor;
            using (var path = Ui.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8))
            using (var fill = new SolidBrush(color))
            {
                g.FillPath(fill, path);
                if (Focused && ShowFocusCues) using (var ring = new Pen(Ui.Sky, 2)) g.DrawPath(ring, path);
            }
            var area = ClientRectangle;
            if (Glyph != null)
            {
                int text = TextRenderer.MeasureText(g, Text, Font).Width;
                int left = TextAlign == ContentAlignment.MiddleLeft ? 8 : Math.Max(6, (Width - text - 20) / 2);
                g.DrawImage(Glyph, left, (Height - GlyphSize) / 2, GlyphSize, GlyphSize);
                area = new Rectangle(left + GlyphSize + 2, 0, Width - left - GlyphSize - 2 - (TextAlign == ContentAlignment.MiddleLeft ? 0 : left), Height);
            }
            if (!string.IsNullOrEmpty(Extra))
                using (var small = new Font(Font.FontFamily, 7.5f, FontStyle.Bold))
                {
                    int w = TextRenderer.MeasureText(g, Extra, small).Width;
                    TextRenderer.DrawText(g, Extra, small, new Rectangle(Width - w - 8, 0, w + 4, Height), BackColor == Ui.Blue ? Color.FromArgb(205, 222, 255) : Ui.Mute, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                    area = new Rectangle(area.X, area.Y, Math.Max(10, Width - w - 10 - area.X), area.Height);
                }
            TextRenderer.DrawText(g, Text, Font, area, Enabled ? ForeColor : Ui.Mute,
                TextAlign == ContentAlignment.MiddleLeft ? TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.LeftAndRightPadding | TextFormatFlags.EndEllipsis : TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    public class Chip : Label
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Ui.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), (Height - 1.5f) / 2))
            using (var fill = new SolidBrush(Color.FromArgb(Ui.Dark ? 48 : 30, ForeColor))) g.FillPath(fill, path);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnForeColorChanged(EventArgs e) { base.OnForeColorChanged(e); Invalidate(); }
    }

    // A slim rounded progress bar, 0 to 100.
    public class Bar : Control
    {
        int value;
        public int Value { get { return value; } set { this.value = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
        public Bar() { Size = new Size(640, 10); Margin = new Padding(0, 2, 0, 8); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var track = new SolidBrush(Ui.Soft)) using (var path = Ui.Rounded(new RectangleF(0, 0, Width - 1, Height - 1), (Height - 1) / 2f)) g.FillPath(track, path);
            float w = Math.Max(Height, (Width - 1) * value / 100f);
            using (var fill = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), Ui.Blue, Ui.Sky, 0f))
            using (var path = Ui.Rounded(new RectangleF(0, 0, w, Height - 1), (Height - 1) / 2f)) g.FillPath(fill, path);
        }
    }

    // An on/off switch with its label to the right.
    public class Toggle : CheckBox
    {
        public Toggle() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Cursor = Cursors.Hand; }
        public override Size GetPreferredSize(Size proposed) { var t = TextRenderer.MeasureText(Text, Font); return new Size(t.Width + 50, Math.Max(24, t.Height + 6)); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float top = (Height - 20) / 2f;
            using (var track = new SolidBrush(Checked ? Ui.Blue : Ui.Dark ? Color.FromArgb(52, 72, 102) : Color.FromArgb(196, 206, 222)))
            using (var path = Ui.Rounded(new RectangleF(0.5f, top, 37, 20), 10)) g.FillPath(track, path);
            g.FillEllipse(Brushes.White, Checked ? 20.5f : 3.5f, top + 3, 14, 14);
            if (Focused && ShowFocusCues) using (var ring = new Pen(Ui.Sky, 1.5f)) using (var path = Ui.Rounded(new RectangleF(0.5f, top, 37, 20), 10)) g.DrawPath(ring, path);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(46, 0, Width - 46, Height), Enabled ? Ui.Ink : Ui.Mute, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }
    }

    // A small pill that is either picked or not, for the days of the week.
    public class Pill : CheckBox
    {
        public Pill() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Cursor = Cursors.Hand; }
        public override Size GetPreferredSize(Size proposed) { return new Size(TextRenderer.MeasureText(Text, Font).Width + 22, 28); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(Checked ? Ui.Blue : Ui.Soft))
            using (var path = Ui.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), (Height - 1.5f) / 2)) g.FillPath(fill, path);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Checked ? Color.White : Ui.Mute, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    // A small box with a caption and a value, and an optional level bar: Battery, Screen, Showing.
    public class StatTile : Control
    {
        string caption = "", value = ""; int level = -1; Color tint = Ui.Blue;
        public StatTile(string caption, int width) { this.caption = caption; Size = new Size(width, 62); Margin = new Padding(0, 0, 10, 10); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        public string Caption { set { caption = value; Invalidate(); } }
        public void Set(string value, int level = -1, Color? tint = null) { this.value = value; this.level = level; this.tint = tint ?? Ui.Blue; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(Ui.Soft)) using (var path = Ui.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 10)) g.FillPath(fill, path);
            using (var small = new Font("Segoe UI", 7.5f, FontStyle.Bold)) TextRenderer.DrawText(g, caption.ToUpperInvariant(), small, new Rectangle(10, 7, Width - 16, 16), Ui.Mute, TextFormatFlags.Left);
            using (var big = new Font("Segoe UI", 11f, FontStyle.Bold)) TextRenderer.DrawText(g, value, big, new Rectangle(9, 23, Width - 16, 24), Ui.Ink, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (level < 0) return;
            using (var track = new SolidBrush(Ui.Dark ? Color.FromArgb(45, 66, 98) : Color.FromArgb(208, 217, 232))) using (var path = Ui.Rounded(new RectangleF(12, Height - 12, Width - 24, 5), 2.5f)) g.FillPath(track, path);
            using (var bar = new SolidBrush(tint)) using (var path = Ui.Rounded(new RectangleF(12, Height - 12, Math.Max(5, (Width - 24) * level / 100f), 5), 2.5f)) g.FillPath(bar, path);
        }
    }

    // A tablet-shaped frame around the live preview.
    public class Bezel : Panel
    {
        public Bezel() { DoubleBuffered = true; }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var body = new SolidBrush(Color.FromArgb(18, 20, 26)))
            using (var edge = new Pen(Ui.Dark ? Color.FromArgb(70, 84, 108) : Color.FromArgb(150, 160, 176), 1.5f))
            using (var path = Ui.Rounded(new RectangleF(1, 1, Width - 3, Height - 3), 14)) { g.FillPath(body, path); g.DrawPath(edge, path); }
            using (var cam = new SolidBrush(Color.FromArgb(60, 66, 80))) g.FillEllipse(cam, Width / 2 - 2, 4, 4, 4);
        }
    }
}

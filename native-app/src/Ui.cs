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
        public static readonly bool Dark = ReadDark();
        public static Color Back { get { return Dark ? Color.FromArgb(7, 18, 31) : Color.FromArgb(244, 247, 252); } }
        public static Color Card { get { return Dark ? Color.FromArgb(14, 29, 49) : Color.White; } }
        public static Color Ink { get { return Dark ? Color.FromArgb(232, 240, 251) : Color.FromArgb(13, 27, 46); } }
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
                using (var g = Graphics.FromImage(bmp))
                using (var fill = new SolidBrush(ColorOf(light)))
                using (var pen = new Pen(Color.White, 3))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillEllipse(fill, 1, 1, 30, 30);
                    g.DrawRectangle(pen, 10, 8, 12, 16);
                }
                return Icons[light] = Icon.FromHandle(bmp.GetHicon());
            }
        }

        public static Button Button(string text, Action click, bool primary = false)
        {
            var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlatStyle = FlatStyle.Flat, Padding = new Padding(6, 2, 6, 2), Margin = new Padding(0, 0, 6, 6) };
            b.BackColor = primary ? Blue : Card;
            b.ForeColor = primary ? Color.White : Ink;
            b.FlatAppearance.BorderColor = primary ? Blue : Mute;
            if (click != null) b.Click += (s, e) => click();
            return b;
        }

        public static Label Label(string text, bool mute = false, float size = 9f, bool bold = false)
        {
            return new Label { Text = text, AutoSize = true, MaximumSize = new Size(660, 0), ForeColor = mute ? Mute : Ink,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), Margin = new Padding(0, 0, 6, 6) };
        }

        public static TextBox Box(int width)
        {
            return new TextBox { Width = width, BackColor = Card, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 6, 6) };
        }

        public static FlowLayoutPanel Row(params Control[] items)
        {
            var row = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(690, 0), WrapContents = true, Margin = new Padding(0) };
            row.Controls.AddRange(items);
            return row;
        }

        public static FlowLayoutPanel Stack(params Control[] items)
        {
            var stack = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Card, Padding = new Padding(14), Margin = new Padding(0, 0, 0, 12), MinimumSize = new Size(700, 0) };
            stack.Controls.AddRange(items);
            return stack;
        }

        public static bool Confirm(IWin32Window owner, string question)
        {
            return MessageBox.Show(owner, question, "Fire Tablet Manager", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        public static Form Dialog(string title, int width, int height)
        {
            return new Form { Text = title, ClientSize = new Size(width, height), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.Sizable,
                BackColor = Back, ForeColor = Ink, Font = new Font("Segoe UI", 9f), MinimizeBox = false, ShowInTaskbar = false };
        }
    }
}

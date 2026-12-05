// The building blocks of the settings screens: sections, rows, input fields, drop-downs and number steppers.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FireTabletManager
{
    // One setting: its name and a short explanation on the left, the control on the right (or underneath when it is wide).
    public class SettingRow : Panel
    {
        const int Pad = 12;
        readonly Label title, detail;
        readonly Control control;
        readonly bool below;
        bool arranging;
        public bool Divider = true;

        public SettingRow(string name, string explain, Control control, bool below = false, int width = 660)
        {
            this.control = control; this.below = below;
            Width = width; Margin = new Padding(0);
            DoubleBuffered = true;
            title = new Label { Text = name, Font = new Font("Segoe UI", 9.75f), ForeColor = Ui.Ink, Margin = new Padding(0), UseMnemonic = false };
            detail = new Label { Text = explain ?? "", Font = new Font("Segoe UI", 8.75f), ForeColor = Ui.Mute, Margin = new Padding(0), UseMnemonic = false };
            Controls.Add(title); Controls.Add(detail);
            if (control != null)
            {
                control.Margin = new Padding(0);
                if (string.IsNullOrEmpty(control.AccessibleName)) control.AccessibleName = name;
                Controls.Add(control);
                control.SizeChanged += (s, e) => Arrange();
            }
            var toggle = control as Toggle;
            if (toggle != null)
            {
                // The whole row flips the switch.
                EventHandler flip = (s, e) => { if (toggle.Enabled) toggle.Checked = !toggle.Checked; };
                foreach (var c in new Control[] { this, title, detail }) { c.Click += flip; c.Cursor = Cursors.Hand; }
            }
            Arrange();
        }

        // The explanation, which some rows change as choices are made.
        public string Detail { get { return detail.Text; } set { detail.Text = value ?? ""; Arrange(); } }

        void Arrange()
        {
            if (arranging) return;
            arranging = true;
            Size size = Size.Empty;
            if (control != null)
            {
                if (control.AutoSize) control.Size = control.GetPreferredSize(Size.Empty);
                size = control.Size;
            }
            bool side = control != null && !below;
            int room = Width - (side ? size.Width + 20 : 0);
            int nameHeight = Measure(title, room);
            int explainHeight = detail.Text.Length == 0 ? 0 : Measure(detail, room) + 2;
            title.Size = new Size(room, nameHeight);
            detail.Size = new Size(room, Math.Max(0, explainHeight - 2));
            int text = nameHeight + explainHeight;
            int height = side ? Math.Max(text, size.Height) + 2 * Pad : text + 2 * Pad + (control != null ? size.Height + 8 : 0);
            int top = side ? (height - text) / 2 : Pad;
            title.Location = new Point(0, top);
            detail.Location = new Point(0, top + nameHeight + 2);
            if (side) control.Location = new Point(Width - size.Width, (height - size.Height) / 2);
            else if (control != null) control.Location = new Point(0, Pad + text + 8);
            Height = height;
            arranging = false;
        }

        // How tall the text is when wrapped to this width, with a little to spare so no line is ever cut off.
        static int Measure(Label label, int width)
        {
            return TextRenderer.MeasureText(label.Text.Length == 0 ? " " : label.Text, label.Font, new Size(width - 8, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Divider) using (var pen = new Pen(Ui.Line)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }
    }

    // A line of feedback ("Saved.", "Updating Office..."). Takes no room until there is something to say.
    public class Note : Label
    {
        public Note(int width = 660)
        {
            AutoSize = true; MaximumSize = new Size(width, 0); ForeColor = Ui.Mute; Font = new Font("Segoe UI", 8.75f);
            Margin = new Padding(0, 8, 0, 2); UseMnemonic = false; Visible = false;
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Visible = Text.Length > 0; }
    }

    // A text box in a rounded frame that lights up while it has the cursor.
    public class Field : Panel
    {
        public readonly TextBox Box;
        public Field(int width)
        {
            Size = new Size(width, 32); Margin = new Padding(0, 0, 8, 0);
            DoubleBuffered = true; ResizeRedraw = true;
            Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Ui.InputColor, ForeColor = Ui.Ink, Font = new Font("Segoe UI", 9.75f) };
            Box.Width = width - 22;
            Controls.Add(Box);
            Box.Location = new Point(11, Math.Max(2, (Height - Box.PreferredHeight) / 2));
            Box.GotFocus += (s, e) => Invalidate();
            Box.LostFocus += (s, e) => Invalidate();
            Click += (s, e) => Box.Focus();
            Cursor = Cursors.IBeam;
        }
        public override string Text { get { return Box.Text; } set { Box.Text = value; } }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Ui.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8))
            using (var fill = new SolidBrush(Ui.InputColor))
            using (var pen = new Pen(Box.Focused ? Ui.Blue : Ui.Edge, Box.Focused ? 1.8f : 1f)) { g.FillPath(fill, path); g.DrawPath(pen, path); }
        }
    }

    // A rounded drop-down. Click, Enter or Space opens the list; the up and down arrows step through it.
    public class Select : Button
    {
        readonly List<string> items = new List<string>();
        readonly ContextMenuStrip menu = new ContextMenuStrip { ShowImageMargin = false };
        int index = -1;
        bool over;
        public event EventHandler SelectedIndexChanged;

        public Select(string[] names, int selected, int width)
        {
            items.AddRange(names);
            index = names.Length == 0 ? -1 : Math.Max(0, Math.Min(names.Length - 1, selected));
            Size = new Size(width, 32); Margin = new Padding(0, 0, 8, 0); Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
            Text = index < 0 ? "" : items[index];
            Font = new Font("Segoe UI", 9.25f);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        public int SelectedIndex
        {
            get { return index; }
            set
            {
                if (value < 0 || value >= items.Count || value == index) return;
                index = value; Text = items[index]; Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            menu.Items.Clear();
            menu.Font = Font;
            for (int i = 0; i < items.Count; i++)
            {
                int pick = i;
                var item = new ToolStripMenuItem(items[i], null, (s, a) => SelectedIndex = pick) { Checked = i == index };
                if (i == index) item.Font = new Font(Font, FontStyle.Bold);
                item.AutoSize = false; item.Size = new Size(Math.Max(Width - 2, TextRenderer.MeasureText(items[i], Font).Width + 40), 28);
                menu.Items.Add(item);
            }
            menu.Show(this, new Point(0, Height + 2));
        }

        protected override bool IsInputKey(Keys key) { return key == Keys.Up || key == Keys.Down || base.IsInputKey(key); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) { SelectedIndex = index - 1; e.Handled = true; }
            if (e.KeyCode == Keys.Down) { SelectedIndex = index + 1; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void Dispose(bool disposing) { if (disposing) menu.Dispose(); base.Dispose(disposing); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Ui.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8))
            using (var fill = new SolidBrush(Ui.InputColor))
            using (var pen = new Pen(Focused && ShowFocusCues ? Ui.Blue : over ? Ui.Sky : Ui.Edge)) { g.FillPath(fill, path); g.DrawPath(pen, path); }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(9, 0, Width - 34, Height), Ui.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            float x = Width - 19, y = Height / 2f - 2;
            using (var chevron = new Pen(Ui.Mute, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLines(chevron, new[] { new PointF(x, y), new PointF(x + 4, y + 4), new PointF(x + 8, y) });
        }
    }

    // A number with minus and plus buttons. It can also be typed.
    public class Stepper : FlowLayoutPanel
    {
        readonly int min, max;
        readonly Field field = new Field(64);
        int value;

        public Stepper(int value, int min, int max, int step)
        {
            this.min = min; this.max = max;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; WrapContents = false; Margin = new Padding(0);
            field.Box.TextAlign = HorizontalAlignment.Center; field.Box.MaxLength = 4; field.Margin = new Padding(0, 0, 6, 0);
            field.Box.Leave += (s, e) => Value = Value;
            Controls.AddRange(new Control[] { Step("−", "Less", () => Value -= step), field, Step("+", "More", () => Value += step) });
            Value = value;
        }

        static Button Step(string sign, string name, Action click)
        {
            var b = Ui.Button(sign, click);
            b.AutoSize = false; b.Size = new Size(32, 32); b.Margin = new Padding(0, 0, 6, 0); b.Padding = new Padding(0);
            b.Font = new Font("Segoe UI", 11f); b.AccessibleName = name;
            return b;
        }

        public int Value
        {
            get { int typed; return Math.Max(min, Math.Min(max, int.TryParse(field.Box.Text.Trim(), out typed) ? typed : value)); }
            set { this.value = Math.Max(min, Math.Min(max, value)); field.Box.Text = this.value.ToString(); }
        }
    }

    // Menus (the tray, More, drop-downs) in the app's colors, light or dark.
    public class MenuLook : ToolStripProfessionalRenderer
    {
        class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Ui.Card; } }
            public override Color MenuBorder { get { return Ui.Edge; } }
            public override Color MenuItemBorder { get { return Ui.Soft; } }
            public override Color MenuItemSelected { get { return Ui.Soft; } }
            public override Color ImageMarginGradientBegin { get { return Ui.Card; } }
            public override Color ImageMarginGradientMiddle { get { return Ui.Card; } }
            public override Color ImageMarginGradientEnd { get { return Ui.Card; } }
            public override Color SeparatorDark { get { return Ui.Line; } }
            public override Color SeparatorLight { get { return Ui.Card; } }
            public override Color CheckBackground { get { return Ui.Soft; } }
            public override Color CheckSelectedBackground { get { return Ui.Soft; } }
            public override Color CheckPressedBackground { get { return Ui.Soft; } }
        }
        public MenuLook() : base(new Colors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Ui.Ink : Ui.Mute; base.OnRenderItemText(e); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Ui.Mute; base.OnRenderArrow(e); }
    }
}

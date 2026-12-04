// Small colorful pictures drawn in code, so there are no image files to ship.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace FireTabletManager
{
    public static class Art
    {
        static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>();
        static readonly Color Yellow = Color.FromArgb(255, 204, 51);

        // The round-cornered badge on a tablet card: photo frame, plane, or plain tablet.
        public static Bitmap Badge(string role)
        {
            var back = role == "photos" ? Color.FromArgb(124, 77, 255) : role == "tracker" ? Ui.Blue : Color.FromArgb(71, 85, 105);
            return Make("badge-" + role, 48, 48, g =>
            {
                using (var fill = new SolidBrush(back))
                using (var path = Ui.Rounded(new RectangleF(0, 0, 47, 47), 13)) g.FillPath(fill, path);
                g.ScaleTransform(2, 2); // the shapes below are drawn on a 24 x 24 grid
                if (role == "photos")
                {
                    using (var pen = new Pen(Color.White, 1.5f)) g.DrawRectangle(pen, 4.5f, 6, 15, 12);
                    using (var sun = new SolidBrush(Yellow)) g.FillEllipse(sun, 13.5f, 8, 3.6f, 3.6f);
                    g.FillPolygon(Brushes.White, new[] { new PointF(5.5f, 17), new PointF(9.5f, 11), new PointF(12.5f, 15), new PointF(14.5f, 13), new PointF(18.5f, 17) });
                }
                else if (role == "tracker")
                {
                    g.TranslateTransform(12, 12);
                    g.RotateTransform(45);
                    g.FillPolygon(Brushes.White, new[] { P(0, -8), P(1.4f, -6), P(1.4f, -2), P(8, 2), P(8, 4), P(1.4f, 2), P(1.2f, 5), P(3.4f, 7), P(3.4f, 8.4f), P(0, 7.4f),
                        P(-3.4f, 8.4f), P(-3.4f, 7), P(-1.2f, 5), P(-1.4f, 2), P(-8, 4), P(-8, 2), P(-1.4f, -2), P(-1.4f, -6) });
                }
                else
                {
                    using (var pen = new Pen(Color.White, 1.5f))
                    using (var path = Ui.Rounded(new RectangleF(7, 4, 10, 16), 2)) g.DrawPath(pen, path);
                    g.FillEllipse(Brushes.White, 11.2f, 16.8f, 1.6f, 1.6f);
                }
            });
        }

        // The little picture on a button, 16 x 16, in the button's text color.
        public static Bitmap Glyph(string name, Color ink)
        {
            return Make(name + ink.ToArgb(), 16, 16, g =>
            {
                using (var pen = new Pen(ink, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                using (var fill = new SolidBrush(ink))
                using (var yellow = new SolidBrush(Yellow))
                {
                    if (name == "moon")
                    {
                        using (var path = new GraphicsPath())
                        {
                            path.AddArc(2, 2, 12, 12, -65, -250);
                            path.AddBezier(path.GetLastPoint(), P(6, 11), P(5, 5), P(10.5f, 2.6f));
                            g.FillPath(yellow, path);
                        }
                    }
                    else if (name == "sun")
                    {
                        g.FillEllipse(yellow, 5, 5, 6, 6);
                        using (var ray = new Pen(Yellow, 1.5f))
                            for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; g.DrawLine(ray, 8 + (float)Math.Cos(a) * 5, 8 + (float)Math.Sin(a) * 5, 8 + (float)Math.Cos(a) * 7, 8 + (float)Math.Sin(a) * 7); }
                    }
                    else if (name == "reload" || name == "sync")
                    {
                        g.DrawArc(pen, 3, 3, 10, 10, -30, 290);
                        g.FillPolygon(fill, new[] { P(9, 1), P(14.5f, 3.5f), P(9.5f, 7) });
                    }
                    else if (name == "camera")
                    {
                        g.DrawRectangle(pen, 1.5f, 4.5f, 13, 9);
                        g.DrawLine(pen, 5.5f, 2.5f, 10.5f, 2.5f);
                        g.DrawEllipse(pen, 5.5f, 6.5f, 5, 5);
                    }
                    else if (name == "gear")
                    {
                        g.DrawEllipse(pen, 4.5f, 4.5f, 7, 7);
                        for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; g.DrawLine(pen, 8 + (float)Math.Cos(a) * 4.5f, 8 + (float)Math.Sin(a) * 4.5f, 8 + (float)Math.Cos(a) * 6.5f, 8 + (float)Math.Sin(a) * 6.5f); }
                    }
                    else if (name == "key")
                    {
                        g.DrawEllipse(pen, 1.5f, 5.5f, 5, 5);
                        g.DrawLines(pen, new[] { P(6.5f, 8), P(14.5f, 8), P(14.5f, 11) });
                        g.DrawLine(pen, 11.5f, 8, 11.5f, 10.5f);
                    }
                    else if (name == "home") { g.DrawLines(pen, new[] { P(2, 8), P(8, 2.5f), P(14, 8) }); g.DrawLines(pen, new[] { P(4, 7.5f), P(4, 13.5f), P(12, 13.5f), P(12, 7.5f) }); }
                    else if (name == "pencil") { g.DrawLine(pen, 3, 13, 4, 10); g.DrawLine(pen, 4, 10, 11, 3); g.DrawLine(pen, 11, 3, 13, 5); g.DrawLine(pen, 13, 5, 6, 12); g.DrawLine(pen, 6, 12, 3, 13); }
                    else if (name == "plus") { g.DrawLine(pen, 8, 3, 8, 13); g.DrawLine(pen, 3, 8, 13, 8); }
                    else if (name == "search") { g.DrawEllipse(pen, 2, 2, 8, 8); g.DrawLine(pen, 9.5f, 9.5f, 14, 14); }
                    else if (name == "update") { g.DrawLine(pen, 8, 2, 8, 10); g.DrawLines(pen, new[] { P(4.5f, 7), P(8, 10.5f), P(11.5f, 7) }); g.DrawLine(pen, 3, 14, 13, 14); }
                    else if (name == "coffee")
                    {
                        g.FillRectangle(fill, 3, 7, 8, 7);
                        g.DrawArc(pen, 9, 8, 5, 4, -90, 180);
                        g.DrawBezier(pen, P(5.5f, 5.5f), P(4, 4), P(7, 3), P(5.5f, 1.5f));
                        g.DrawBezier(pen, P(8.5f, 5.5f), P(7, 4), P(10, 3), P(8.5f, 1.5f));
                    }
                }
            });
        }

        // For the sidebar: the tablet's badge, small, with its status dot in the corner.
        public static Bitmap NavIcon(string role, Color status, Color behind)
        {
            return Make("nav-" + role + status.ToArgb() + behind.ToArgb(), 24, 24, g =>
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Badge(role), 0, 1, 21, 21);
                using (var ring = new SolidBrush(behind)) g.FillEllipse(ring, 13, 13, 11, 11);
                using (var dot = new SolidBrush(status)) g.FillEllipse(dot, 15, 15, 7, 7);
            });
        }

        public static Bitmap Dot(Color color)
        {
            return Make("dot" + color.ToArgb(), 16, 16, g => { using (var fill = new SolidBrush(color)) g.FillEllipse(fill, 3, 3, 10, 10); });
        }

        static PointF P(float x, float y) { return new PointF(x, y); }

        static Bitmap Make(string key, int width, int height, Action<Graphics> draw)
        {
            Bitmap bmp;
            if (Cache.TryGetValue(key, out bmp)) return bmp;
            bmp = new Bitmap(width, height);
            using (var g = Graphics.FromImage(bmp)) { g.SmoothingMode = SmoothingMode.AntiAlias; draw(g); }
            return Cache[key] = bmp;
        }
    }
}

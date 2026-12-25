using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LightsOut
{
    internal static class Theme
    {
        public static readonly Color Back = Color.FromArgb(17, 20, 31);
        public static readonly Color Card = Color.FromArgb(27, 32, 48);
        public static readonly Color Raised = Color.FromArgb(43, 50, 72);
        public static readonly Color Ink = Color.FromArgb(236, 239, 248);
        public static readonly Color Muted = Color.FromArgb(155, 164, 190);
        public static readonly Color Moon = Color.FromArgb(255, 205, 112);
        public static readonly Color Green = Color.FromArgb(112, 214, 158);
        public static readonly Color Blue = Color.FromArgb(125, 176, 255);
        public static readonly Color Red = Color.FromArgb(255, 138, 128);

        public static Font Font(float points, bool bold = false)
        {
            return new Font("Segoe UI", points, bold ? FontStyle.Bold : FontStyle.Regular);
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Label Label(string text, float points, Color color, bool bold = false)
        {
            return new Label { Text = text, Font = Font(points, bold), ForeColor = color, BackColor = Color.Transparent, AutoSize = false, UseMnemonic = false };
        }
    }

    /// <summary>A rounded panel.</summary>
    internal class Card : Panel
    {
        public Card() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Theme.Back; }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), 12 * DeviceScale(this)))
            using (var brush = new SolidBrush(Theme.Card)) e.Graphics.FillPath(brush, path);
        }

        public static float DeviceScale(Control c)
        {
            using (var g = c.CreateGraphics()) return g.DpiX / 96f;
        }
    }

    /// <summary>A flat rounded button that still behaves like a normal one for the keyboard.</summary>
    internal sealed class RoundButton : Button
    {
        public Color Fill = Theme.Raised;
        private bool _hover;

        public RoundButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            ForeColor = Theme.Ink;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var scale = g.DpiX / 96f;
            g.Clear(Parent is Card ? Theme.Card : Theme.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var area = new RectangleF(1, 1, Width - 3, Height - 3);
            using (var path = Theme.Round(area, Math.Min(10 * scale, area.Height / 2)))
            {
                using (var brush = new SolidBrush(_hover ? ControlPaint.Light(Fill, 0.2f) : Fill)) g.FillPath(brush, path);
                if (Focused && ShowFocusCues)
                    using (var pen = new Pen(Theme.Ink, 2 * scale)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>A dark drop-down list.</summary>
    internal sealed class Choice : ComboBox
    {
        public Choice()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            DrawMode = DrawMode.OwnerDrawFixed;
            BackColor = Theme.Raised;
            ForeColor = Theme.Ink;
            Font = Theme.Font(10);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var brush = new SolidBrush(hot ? Color.FromArgb(66, 77, 112) : Theme.Raised)) e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, e.Bounds, Theme.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }
}

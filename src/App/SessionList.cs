using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LightsOut
{
    /// <summary>Shows what every agent is doing. An unfinished one can be skipped with a click.</summary>
    internal sealed class SessionList : Card
    {
        private const int Rows = 4;
        private List<Session> _sessions = new List<Session>();
        private readonly List<KeyValuePair<Rectangle, Session>> _links = new List<KeyValuePair<Rectangle, Session>>();

        public string EmptyText = "";
        public event Action<Session> Skip;

        public SessionList() { Font = Theme.Font(10); }

        public void Show(List<Session> sessions) { _sessions = sessions; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            var k = g.DpiX / 96f;
            _links.Clear();
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (_sessions.Count == 0)
            {
                var area = Rectangle.Inflate(ClientRectangle, (int)(-16 * k), (int)(-8 * k));
                TextRenderer.DrawText(g, EmptyText, Font, area, Theme.Muted, flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
                return;
            }

            var height = (int)(27 * k);
            var top = (int)(8 * k);
            var shown = _sessions.Count > Rows ? Rows - 1 : _sessions.Count;
            for (var i = 0; i < shown; i++, top += height)
            {
                var s = _sessions[i];
                var dot = 8 * k;
                using (var brush = new SolidBrush(ColorOf(s.Status))) g.FillEllipse(brush, 16 * k, top + (height - dot) / 2, dot, dot);

                var right = Width - (int)(14 * k);
                if (s.Status != Status.Done)
                {
                    var link = Lang.T("skip", "не ждать");
                    var w = TextRenderer.MeasureText(link, Font).Width;
                    var area = new Rectangle(right - w, top, w, height);
                    TextRenderer.DrawText(g, link, Font, area, Theme.Blue, flags | TextFormatFlags.Right);
                    _links.Add(new KeyValuePair<Rectangle, Session>(area, s));
                    right -= w + (int)(8 * k);
                }
                var state = StateOf(s);
                var stateWidth = TextRenderer.MeasureText(state, Font).Width;
                TextRenderer.DrawText(g, state, Font, new Rectangle(right - stateWidth, top, stateWidth, height), ColorOf(s.Status), flags | TextFormatFlags.Right);
                var left = (int)(32 * k);
                var name = s.Agent == "codex" ? "Codex" : "Claude";
                if (!string.IsNullOrEmpty(s.Project)) name += "  ·  " + s.Project;
                TextRenderer.DrawText(g, name, Font, new Rectangle(left, top, right - stateWidth - left - (int)(6 * k), height), Theme.Ink, flags);
            }
            if (shown < _sessions.Count)
                TextRenderer.DrawText(g, Lang.T("and more: ", "и ещё: ") + (_sessions.Count - shown), Font,
                    new Rectangle((int)(32 * k), top, Width / 2, height), Theme.Muted, flags);
        }

        private static Color ColorOf(Status s)
        {
            return s == Status.Done ? Theme.Green : s == Status.Waiting ? Theme.Red : Theme.Moon;
        }

        private static string StateOf(Session s)
        {
            switch (s.Status)
            {
                case Status.Done: return Lang.T("finished", "закончил");
                case Status.Waiting: return Lang.T("needs approval", "ждёт разрешения");
                case Status.Background: return Lang.T("background task", "фоновая задача");
                default: return Lang.T("working", "работает");
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = _links.Exists(l => l.Key.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var hit = _links.Find(l => l.Key.Contains(e.Location));
            if (hit.Value != null && Skip != null) Skip(hit.Value);
        }
    }
}

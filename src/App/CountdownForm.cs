using System;
using System.Drawing;
using System.Windows.Forms;

namespace LightsOut
{
    /// <summary>The last chance to cancel: stays on top of everything for a minute.</summary>
    internal sealed class CountdownForm : Form
    {
        private readonly Timer _timer = new Timer { Interval = 200 };
        private readonly DateTime _end;
        private readonly Label _number;

        public CountdownForm(string title, string reason, int seconds, Func<bool> resumed)
        {
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Lights Out";
            ClientSize = new Size(400, 270);
            BackColor = Theme.Back;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ShowInTaskbar = true;

            var head = Theme.Label(title, 13, Theme.Ink, true);
            head.SetBounds(20, 18, 360, 28);
            _number = Theme.Label(seconds.ToString(), 48, Theme.Moon, true);
            _number.SetBounds(20, 48, 360, 92);
            var why = Theme.Label(reason, 10, Theme.Muted);
            why.SetBounds(20, 144, 360, 42);
            head.TextAlign = _number.TextAlign = why.TextAlign = ContentAlignment.MiddleCenter;

            var cancel = new RoundButton { Text = Lang.T("Cancel", "Отмена"), Font = Theme.Font(12, true), Fill = Theme.Moon, ForeColor = Theme.Back, DialogResult = DialogResult.Cancel };
            cancel.SetBounds(20, 200, 236, 50);
            var now = new RoundButton { Text = Lang.T("Do it now", "Сразу"), Font = Theme.Font(11), DialogResult = DialogResult.OK };
            now.SetBounds(268, 200, 112, 50);
            Controls.AddRange(new Control[] { head, _number, why, cancel, now });
            CancelButton = cancel;
            ActiveControl = cancel;

            _end = DateTime.UtcNow.AddSeconds(seconds);
            _timer.Tick += delegate
            {
                var left = (_end - DateTime.UtcNow).TotalSeconds;
                _number.Text = Math.Max(0, (int)Math.Ceiling(left)).ToString();
                if (resumed()) DialogResult = DialogResult.Retry;
                else if (left <= 0) DialogResult = DialogResult.OK;
            };
            Shown += delegate { _timer.Start(); Activate(); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace LightsOut
{
    internal sealed class MainForm : Form
    {
        private static readonly int[] QuietChoices = { 1, 3, 5, 10, 15, 30 };
        private static readonly int[] DeadlineChoices = { 1, 2, 3, 4, 6, 8, 10, 12, 0 };

        private readonly Settings _settings = Settings.Load();
        private readonly SessionStore _store = new SessionStore(Paths.State);
        private readonly Timer _timer = new Timer { Interval = 1000 };
        private readonly NotifyIcon _tray = new NotifyIcon();
        private readonly ToolStripMenuItem _trayToggle = new ToolStripMenuItem();

        private readonly Label _title = Theme.Label("", 15, Theme.Ink, true);
        private readonly Label _detail = Theme.Label("", 10, Theme.Muted);
        private readonly SessionList _list = new SessionList();
        private readonly Choice _action = new Choice(), _quiet = new Choice(), _deadline = new Choice();
        private readonly CheckBox _force = Check(), _test = Check();
        private readonly RoundButton _main = new RoundButton { Font = Theme.Font(13, true) };
        private readonly List<AgentRow> _agents = new List<AgentRow>();

        private Watch _watch; // null when not armed
        private bool _firing, _quitting, _trayHintShown;
        private string _notice;

        private sealed class AgentRow
        {
            public HookInstaller Hooks;
            public Label State;
            public RoundButton Button;
        }

        private static string T(string en, string ru) { return Lang.T(en, ru); }

        private static CheckBox Check()
        {
            return new CheckBox { Font = Theme.Font(10), ForeColor = Theme.Ink, BackColor = Theme.Card, UseMnemonic = false };
        }

        public MainForm(Icon icon)
        {
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Lights Out";
            Icon = icon;
            ClientSize = new Size(460, 666);
            BackColor = Theme.Back;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            var moon = new PictureBox { Image = new Icon(icon, 64, 64).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Back };
            moon.SetBounds(20, 20, 56, 56);
            _title.SetBounds(90, 14, 354, 32);
            _detail.SetBounds(91, 46, 353, 40);
            _list.SetBounds(16, 96, 428, 124);
            _list.EmptyText = T("Agents will appear here after the first prompt.", "Агенты появятся здесь после первого промпта.");
            _list.Skip += s => { _store.MarkDone(s); Tick(); };

            var options = new Card();
            options.SetBounds(16, 232, 428, 206);
            AddOption(options, 14, T("When they finish", "Когда закончат"), _action);
            AddOption(options, 52, T("Wait after the last reply", "Подождать после ответа"), _quiet);
            AddOption(options, 90, T("In any case after", "В любом случае через"), _deadline);
            _force.Text = T("Close programs without asking to save", "Закрывать программы, не спрашивая о сохранении");
            _force.SetBounds(16, 132, 400, 28);
            _test.Text = T("Test run: do everything except the shutdown", "Проверка: всё как ночью, но без выключения");
            _test.SetBounds(16, 164, 400, 28);
            options.Controls.Add(_force);
            options.Controls.Add(_test);

            var agents = new Card();
            agents.SetBounds(16, 450, 428, 116);
            AddAgent(agents, 14, HookInstaller.Claude);
            AddAgent(agents, 62, HookInstaller.Codex);

            _main.SetBounds(16, 584, 428, 62);
            _main.Click += delegate { Toggle(); };
            Controls.AddRange(new Control[] { moon, _title, _detail, _list, options, agents, _main });
            ActiveControl = _main;

            FillOptions();
            BuildTray(icon);
            _store.Forget(Power.BootTimeUtc());
            RefreshAgents();
            Tick();
            _timer.Tick += delegate { Tick(); };
            _timer.Start();
        }

        // ---------- layout ----------

        private static void AddOption(Card card, int y, string text, Choice choice)
        {
            var label = Theme.Label(text, 10, Theme.Ink);
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.SetBounds(16, y, 200, 28);
            choice.SetBounds(222, y, 190, 28);
            choice.AccessibleName = text;
            card.Controls.Add(label);
            card.Controls.Add(choice);
        }

        private void AddAgent(Card card, int y, HookInstaller hooks)
        {
            var name = Theme.Label(hooks.Title, 10, Theme.Ink, true);
            name.SetBounds(16, y, 250, 20);
            var row = new AgentRow { Hooks = hooks, State = Theme.Label("", 9, Theme.Muted), Button = new RoundButton { Font = Theme.Font(10) } };
            row.State.SetBounds(16, y + 20, 272, 20);
            row.Button.SetBounds(292, y + 3, 120, 34);
            row.Button.Click += delegate { Connect(row); };
            card.Controls.Add(name);
            card.Controls.Add(row.State);
            card.Controls.Add(row.Button);
            _agents.Add(row);
        }

        private void FillOptions()
        {
            _action.Items.AddRange(new object[] { T("Shut down", "Выключить"), T("Hibernate", "Гибернация"), T("Sleep", "Сон") });
            _quiet.Items.AddRange(QuietChoices.Select(m => (object)(m + T(" min", " мин"))).ToArray());
            _deadline.Items.AddRange(DeadlineChoices.Select(h => (object)(h == 0 ? T("no limit", "без ограничения") : h + T(" h", " ч"))).ToArray());
            _action.SelectedIndex = (int)_settings.Action;
            _quiet.SelectedIndex = Math.Max(0, Array.IndexOf(QuietChoices, _settings.QuietMinutes));
            _deadline.SelectedIndex = Math.Max(0, Array.IndexOf(DeadlineChoices, _settings.DeadlineHours));
            _force.Checked = _settings.Force;
            EventHandler save = delegate
            {
                _settings.Action = (PowerAction)_action.SelectedIndex;
                _settings.QuietMinutes = QuietChoices[_quiet.SelectedIndex];
                _settings.DeadlineHours = DeadlineChoices[_deadline.SelectedIndex];
                _settings.Force = _force.Checked;
                _settings.Save();
                _force.Visible = _settings.Action == PowerAction.ShutDown;
                if (_watch != null) ApplySettings();
                Tick();
            };
            _force.Visible = _settings.Action == PowerAction.ShutDown;
            _action.SelectedIndexChanged += save;
            _quiet.SelectedIndexChanged += save;
            _deadline.SelectedIndexChanged += save;
            _force.CheckedChanged += save;
        }

        private void BuildTray(Icon icon)
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add(T("Open", "Открыть"), null, delegate { ShowWindow(); });
            _trayToggle.Click += delegate { Toggle(); };
            menu.Items.Add(_trayToggle);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(T("Exit", "Выход"), null, delegate { _quitting = true; Close(); });
            _tray.Icon = icon;
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += delegate { ShowWindow(); };
            _tray.Visible = true;
        }

        public void ShowWindow()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        // ---------- agents ----------

        private void Connect(AgentRow row)
        {
            try
            {
                if (row.Hooks.IsInstalled) row.Hooks.Uninstall();
                else
                {
                    HookFile.Extract();
                    row.Hooks.Install(HookFile.CommandPath());
                    RefreshAgents(); // the window behind the message must already show the new state
                    Tick();
                    MessageBox.Show(this, row.Hooks.Agent == "codex"
                        ? T("Codex is connected. Now allow the hooks, or Codex will skip them:\n\n1. Restart Codex.\n2. In the Codex app: Settings > Hooks, trust every lights-out-hook entry.\n    In the terminal: run codex, then type /hooks.\n3. Give Codex a task. An ordinary ChatGPT chat does not count.",
                            "Codex подключён. Теперь разреши хуки, иначе Codex будет их пропускать:\n\n1. Перезапусти Codex.\n2. В приложении Codex: Settings > Hooks, доверяй всем записям lights-out-hook.\n    В терминале: запусти codex и набери /hooks.\n3. Дай Codex задачу. Обычный чат ChatGPT не считается.")
                        : T("Claude Code is connected. If it is open, restart it.", "Claude Code подключён. Если он открыт, перезапусти его."),
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, T("The settings file was not changed:\n", "Файл настроек не изменён:\n") + row.Hooks.ConfigFile + "\n\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            RefreshAgents();
            Tick();
        }

        private void RefreshAgents()
        {
            if (_agents.Any(a => a.Hooks.IsInstalled))
                try { HookFile.Extract(); } catch (Exception) { } // keeps the hook program up to date
            foreach (var row in _agents)
            {
                var on = row.Hooks.IsInstalled;
                row.Button.Text = on ? T("Disconnect", "Отключить") : T("Connect", "Подключить");
                row.Button.Fill = on ? Theme.Raised : Theme.Blue;
                row.Button.ForeColor = on ? Theme.Ink : Theme.Back;
                row.Button.Invalidate();
            }
        }

        private void ShowAgentStates(List<Session> sessions)
        {
            foreach (var row in _agents)
            {
                var on = row.Hooks.IsInstalled;
                var seen = sessions.Any(s => s.Agent == row.Hooks.Agent);
                SetText(row.State, !on ? T("not connected", "не подключён")
                    : seen ? T("connected and working", "подключён, сигналы приходят")
                    : row.Hooks.NeedsTrust ? T("allow hooks: Codex, Settings > Hooks", "разреши хуки: Codex, Settings > Hooks")
                    : T("connected, waiting for the first task", "подключён, жду первую задачу"));
                row.State.ForeColor = !on ? Theme.Muted : seen ? Theme.Green : Theme.Moon;
            }
        }

        // ---------- the timer ----------

        public void Toggle()
        {
            _notice = null;
            if (_watch != null) Disarm();
            else
            {
                if (!_agents.Any(a => a.Hooks.IsInstalled))
                {
                    ShowWindow();
                    MessageBox.Show(this, T("Connect Claude Code or Codex first.", "Сначала подключи Claude Code или Codex."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                _watch = new Watch { Start = DateTime.UtcNow };
                ApplySettings();
                Power.KeepAwake(true);
            }
            Tick();
        }

        private void ApplySettings()
        {
            _watch.QuietTime = TimeSpan.FromMinutes(_settings.QuietMinutes);
            _watch.Deadline = _settings.DeadlineHours == 0 ? (DateTime?)null : _watch.Start.AddHours(_settings.DeadlineHours);
        }

        private void Disarm()
        {
            _watch = null;
            Power.KeepAwake(false);
        }

        private void Tick()
        {
            if (_firing) return;
            var now = DateTime.UtcNow;
            var sessions = _store.List(now);
            _list.Show(sessions);
            ShowAgentStates(sessions);

            var armed = _watch != null;
            _main.Text = armed ? T("Cancel", "Отменить") : T("Good night", "Спокойной ночи");
            _main.Fill = armed ? Theme.Raised : Theme.Moon;
            _main.ForeColor = armed ? Theme.Ink : Theme.Back;
            _trayToggle.Text = armed ? T("Cancel", "Отменить") : T("Start waiting", "Начать ждать");

            if (!armed)
            {
                SetText(_title, _notice ?? T("Timer is off", "Таймер выключен"));
                SetText(_detail, T("Send your prompt and press Good night.", "Отправь промпт и нажми «Спокойной ночи»."));
            }
            else
            {
                var phase = _watch.Evaluate(now, sessions);
                if (phase == Phase.Finished || phase == Phase.DeadlineReached) { Fire(phase); return; }
                var limit = _watch.Deadline.HasValue
                    ? T("At the latest at ", "Самое позднее в ") + _watch.Deadline.Value.ToLocalTime().ToString("HH:mm") + "."
                    : T("No time limit.", "Без ограничения по времени.");
                var active = sessions.Count(s => s.Status != Status.Done);
                if (phase == Phase.NotStarted)
                {
                    SetText(_title, T("Waiting for a prompt", "Жду новый промпт"));
                    SetText(_detail, T("Nothing is running right now. ", "Сейчас никто не работает. ") + limit);
                }
                else if (phase == Phase.Quiet)
                {
                    SetText(_title, T("Everyone has finished", "Все закончили"));
                    SetText(_detail, T("Time left: ", "Осталось: ") + _watch.QuietLeft.ToString(@"m\:ss"));
                }
                else if (sessions.All(s => s.Status == Status.Done || s.Status == Status.Waiting))
                {
                    SetText(_title, T("An agent needs you", "Агент ждёт тебя"));
                    SetText(_detail, T("It is asking for approval. ", "Он просит разрешения. ") + limit);
                }
                else
                {
                    SetText(_title, T("Agents at work: ", "Агентов в работе: ") + active);
                    SetText(_detail, sessions.Any(s => s.Status == Status.Waiting)
                        ? T("One of them is asking for approval. ", "Кто-то из них просит разрешения. ") + limit : limit);
                }
            }
            var tip = "Lights Out: " + _title.Text;
            _tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        private void Fire(Phase phase)
        {
            _firing = true;
            try
            {
                var test = _test.Checked;
                var action = _settings.Action;
                var title = action == PowerAction.ShutDown ? T("Shutting down", "Выключаю компьютер")
                    : action == PowerAction.Hibernate ? T("Hibernating", "Перевожу в гибернацию") : T("Going to sleep", "Перевожу в сон");
                if (test) title = T("Test: ", "Проверка: ") + char.ToLower(title[0]) + title.Substring(1);
                var reason = phase == Phase.Finished ? T("All agents have finished.", "Все агенты закончили.")
                    : T("The time limit has been reached.", "Наступило крайнее время.");
                if (test) reason += " " + T("The PC will stay on.", "Компьютер останется включённым.");

                DialogResult result;
                Func<bool> resumed = () => phase == Phase.Finished && _store.List(DateTime.UtcNow).Any(s => s.Status != Status.Done);
                using (var dialog = new CountdownForm(title, reason, 60, resumed) { Icon = Icon }) result = dialog.ShowDialog();
                if (result == DialogResult.Retry) return; // an agent went back to work: keep waiting
                Disarm();
                if (result != DialogResult.OK) _notice = T("Cancelled", "Отменено");
                else if (test) _notice = T("Test passed", "Проверка пройдена");
                else
                {
                    Power.Run(action, _settings.Force);
                    _notice = T("Timer is off", "Таймер выключен");
                }
            }
            catch (Exception ex)
            {
                _notice = T("It did not work", "Не получилось");
                ShowWindow();
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { _firing = false; Tick(); }
        }

        private static void SetText(Label label, string text) { if (label.Text != text) label.Text = text; }

        // ---------- window ----------

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // While waiting, the close button only hides the window. Windows itself may always close us.
            if (_watch != null && !_quitting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!_trayHintShown)
                    _tray.ShowBalloonTip(4000, Text, T("Still waiting. Open or cancel it here.", "Я продолжаю ждать. Открыть или отменить можно здесь."), ToolTipIcon.Info);
                _trayHintShown = true;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _timer.Dispose(); _tray.Visible = false; _tray.Dispose(); }
            base.Dispose(disposing);
        }
    }
}

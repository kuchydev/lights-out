using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace LightsOut
{
    public enum Status { Busy, Background, Waiting, Done }

    public sealed class Session
    {
        public string Agent;
        public string Id;
        public string Folder;
        public Status Status;
        public DateTime Updated; // UTC

        public string Project
        {
            get
            {
                var name = (Folder ?? "").TrimEnd('\\', '/');
                var cut = name.LastIndexOfAny(new[] { '\\', '/' });
                return cut >= 0 ? name.Substring(cut + 1) : name;
            }
        }
    }

    /// <summary>One small text file per agent session: status on line 1, working folder on line 2.</summary>
    public sealed class SessionStore
    {
        /// <summary>A session that has been silent this long is assumed to have crashed.</summary>
        public static readonly TimeSpan MaxAge = TimeSpan.FromHours(12);

        private readonly string _dir;

        public SessionStore(string dir) { _dir = dir; }

        /// <summary>Handles one hook event. Stores the status only, never prompts or replies.</summary>
        public void Record(string agent, IDictionary<string, object> input)
        {
            object value;
            var status = StatusOf(input);
            if (status == null) return;

            var id = input.TryGetValue("session_id", out value) ? Convert.ToString(value) : "";
            id = Regex.Replace(id ?? "", @"[^\w-]", "");
            if (id.Length == 0) id = "unknown";
            var folder = input.TryGetValue("cwd", out value) ? Convert.ToString(value) : "";

            // Closing a session that never did anything must not count as finished work.
            if (EventOf(input) == "SessionEnd" && !File.Exists(FileOf(agent, id))) return;
            Write(agent, id, status.Value, folder);
        }

        public static string EventOf(IDictionary<string, object> input)
        {
            object value;
            return input.TryGetValue("hook_event_name", out value) ? Convert.ToString(value) : "";
        }

        public static Status? StatusOf(IDictionary<string, object> input)
        {
            switch (EventOf(input))
            {
                case "UserPromptSubmit":
                case "PostToolUse":
                case "PostToolUseFailure":
                    return Status.Busy;
                case "PermissionRequest":
                    return Status.Waiting;
                case "Stop":
                    return HasBackgroundWork(input) ? Status.Background : Status.Done;
                case "StopFailure":
                case "Interrupt":
                case "SessionEnd":
                    return Status.Done;
                default:
                    return null;
            }
        }

        /// <summary>Claude Code reports work that will wake the session up again after it has replied.</summary>
        private static bool HasBackgroundWork(IDictionary<string, object> input)
        {
            object value;
            if (input.TryGetValue("background_tasks", out value) && Items(value).Any()) return true;
            if (!input.TryGetValue("session_crons", out value)) return false;
            // Repeating schedules never end, so only one-shot wake-ups are worth waiting for.
            return Items(value).OfType<IDictionary<string, object>>().Any(cron =>
            {
                object recurring;
                return cron.TryGetValue("recurring", out recurring) && recurring is bool && !(bool)recurring;
            });
        }

        private static IEnumerable<object> Items(object value)
        {
            return value is string || !(value is IEnumerable)
                ? Enumerable.Empty<object>()
                : ((IEnumerable)value).Cast<object>().Where(item => item != null);
        }

        public void Write(string agent, string id, Status status, string folder)
        {
            Directory.CreateDirectory(_dir);
            var text = status + "\n" + (folder ?? "").Replace("\n", " ") + "\n";
            for (var attempt = 0; ; attempt++)
            {
                try { File.WriteAllText(FileOf(agent, id), text, new UTF8Encoding(false)); return; }
                catch (IOException) { if (attempt == 20) throw; Thread.Sleep(15); }
            }
        }

        public void MarkDone(Session s) { Write(s.Agent, s.Id, Status.Done, s.Folder); }

        public List<Session> List(DateTime nowUtc)
        {
            var result = new List<Session>();
            if (!Directory.Exists(_dir)) return result;
            foreach (var file in new DirectoryInfo(_dir).GetFiles("*.txt"))
            {
                if (nowUtc - file.LastWriteTimeUtc > MaxAge) continue;
                var name = Path.GetFileNameWithoutExtension(file.Name);
                var dash = name.IndexOf('-');
                if (dash < 0) continue;
                var session = new Session
                {
                    Agent = name.Substring(0, dash),
                    Id = name.Substring(dash + 1),
                    Updated = file.LastWriteTimeUtc,
                    Status = Status.Busy // a file caught in the middle of a write is an active session
                };
                try
                {
                    using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream))
                    {
                        Status status;
                        if (Enum.TryParse(reader.ReadLine(), out status)) session.Status = status;
                        session.Folder = reader.ReadLine();
                    }
                }
                catch (IOException) { }
                result.Add(session);
            }
            return result.OrderBy(s => s.Status == Status.Done).ThenByDescending(s => s.Updated).ToList();
        }

        /// <summary>Drops sessions last heard from before the given moment.</summary>
        public void Forget(DateTime beforeUtc)
        {
            if (!Directory.Exists(_dir)) return;
            foreach (var file in new DirectoryInfo(_dir).GetFiles("*.txt"))
                if (file.LastWriteTimeUtc < beforeUtc)
                    try { file.Delete(); } catch (IOException) { }
        }

        private string FileOf(string agent, string id) { return Path.Combine(_dir, agent + "-" + id + ".txt"); }
    }
}

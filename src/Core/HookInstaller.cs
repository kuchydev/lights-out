using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LightsOut
{
    /// <summary>Adds and removes this app's hooks in an agent's settings. Everything else in the file is kept.</summary>
    public sealed class HookInstaller
    {
        public static readonly HookInstaller Claude = new HookInstaller("claude", "Claude Code", new[]
        {
            "UserPromptSubmit", "PostToolUse", "PostToolUseFailure", "PermissionRequest",
            "Stop", "StopFailure", "Interrupt", "SessionEnd"
        });

        public static readonly HookInstaller Codex = new HookInstaller("codex", "Codex", new[]
        {
            "UserPromptSubmit", "PostToolUse", "PermissionRequest", "Stop", "Interrupt", "SessionEnd"
        });

        private const string Marker = "lights-out-hook";
        private const string OldMarker = ".night/night.ps1"; // the script this app grew out of

        public readonly string Agent;
        public readonly string Title;
        private readonly string[] _events;

        private HookInstaller(string agent, string title, string[] events)
        {
            Agent = agent;
            Title = title;
            _events = events;
        }

        public string ConfigFile
        {
            get
            {
                return Agent == "claude"
                    ? Path.Combine(Paths.ClaudeDir, "settings.json")
                    : Path.Combine(Paths.CodexDir, "hooks.json");
            }
        }

        public bool IsInstalled
        {
            get
            {
                try { return File.Exists(ConfigFile) && File.ReadAllText(ConfigFile).Contains(Marker); }
                catch (IOException) { return false; }
            }
        }

        /// <summary>
        /// Codex runs a hook only after the user has trusted it, and notes that in config.toml.
        /// This only looks for the note: whether it matches the current hook is for Codex to decide.
        /// </summary>
        public bool NeedsTrust
        {
            get
            {
                if (Agent != "codex" || !IsInstalled) return false;
                try
                {
                    var config = Path.Combine(Paths.CodexDir, "config.toml");
                    return !File.Exists(config) || !Regex.IsMatch(File.ReadAllText(config),
                        @"hooks\.json:stop:[^\]]*\]\s*(?:[^\[]*\n)?\s*trusted_hash\s*=");
                }
                catch (IOException) { return false; }
            }
        }

        public void Install(string hookExe) { Apply(hookExe); }
        public void Uninstall() { if (File.Exists(ConfigFile)) Apply(null); }

        private void Apply(string hookExe)
        {
            var before = File.Exists(ConfigFile) ? File.ReadAllText(ConfigFile) : "";
            // A file that does not parse throws here, before anything is written.
            var config = before.Trim().Length > 0 ? Json.ParseObject(before) : new Dictionary<string, object>();

            object value;
            if (config.TryGetValue("hooks", out value) && value != null && !(value is Dictionary<string, object>))
                throw new FormatException("\"hooks\" is not an object.");
            var old = value as Dictionary<string, object> ?? new Dictionary<string, object>();

            var hooks = new Dictionary<string, object>();
            foreach (var pair in old)
            {
                var groups = pair.Value as IEnumerable;
                if (groups == null || pair.Value is string || pair.Value is IDictionary) { hooks[pair.Key] = pair.Value; continue; }
                var all = groups.Cast<object>().ToList();
                var kept = all.Select(WithoutOurs).Where(g => g != null).ToList();
                if (kept.Count > 0 || all.Count == 0) hooks[pair.Key] = kept;
            }

            if (hookExe != null)
                foreach (var name in _events)
                {
                    if (!hooks.TryGetValue(name, out value)) hooks[name] = value = new List<object>();
                    var list = value as List<object>;
                    if (list == null) throw new FormatException("\"hooks." + name + "\" is not a list.");
                    list.Add(new Dictionary<string, object> { { "hooks", new List<object> { Handler(hookExe) } } });
                }

            if (hooks.Count > 0) config["hooks"] = hooks;
            else config.Remove("hooks");

            var after = Json.Write(config);
            if (after == before) return;

            Directory.CreateDirectory(Path.GetDirectoryName(ConfigFile));
            if (before.Length > 0)
            {
                var backup = ConfigFile + ".lights-out.bak";
                if (!File.Exists(backup)) File.Copy(ConfigFile, backup);
            }
            var temp = ConfigFile + ".tmp";
            File.WriteAllText(temp, after, new UTF8Encoding(false));
            if (File.Exists(ConfigFile)) File.Replace(temp, ConfigFile, null);
            else File.Move(temp, ConfigFile);
        }

        private Dictionary<string, object> Handler(string hookExe)
        {
            var handler = new Dictionary<string, object> { { "type", "command" } };
            if (Agent == "claude")
            {
                // With "args" Claude Code starts the program directly, so no shell quoting is involved.
                handler["command"] = hookExe;
                handler["args"] = new List<object> { Agent };
            }
            else handler["command"] = hookExe + " " + Agent;
            handler["timeout"] = 10;
            return handler;
        }

        /// <summary>Returns the matcher group without our handlers, or null if nothing else was in it.</summary>
        private static object WithoutOurs(object group)
        {
            var map = group as Dictionary<string, object>;
            object value;
            if (map == null || !map.TryGetValue("hooks", out value) || !(value is IEnumerable) || value is string) return group;
            var all = ((IEnumerable)value).Cast<object>().ToList();
            var kept = all.Where(h => !IsOurs(h)).ToList();
            if (kept.Count == all.Count) return group;
            if (kept.Count == 0) return null;
            var copy = new Dictionary<string, object>(map);
            copy["hooks"] = kept;
            return copy;
        }

        private static bool IsOurs(object handler)
        {
            var map = handler as Dictionary<string, object>;
            object value;
            if (map == null || !map.TryGetValue("command", out value)) return false;
            var command = Convert.ToString(value).Replace('\\', '/');
            return command.Contains(Marker) || command.Contains(OldMarker);
        }
    }
}

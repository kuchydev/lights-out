using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace LightsOut
{
    /// <summary>Dependency-free tests. Pass the path of lights-out-hook.exe to also test the real process.</summary>
    internal static class Tests
    {
        private static int _failed;

        private static void Check(bool ok, string name)
        {
            Console.WriteLine((ok ? "ok    " : "FAIL  ") + name);
            if (!ok) _failed++;
        }

        private static Dictionary<string, object> Ev(string name, string extra = "")
        {
            return Json.ParseObject("{\"session_id\":\"s1\",\"cwd\":\"C:\\\\work\\\\shop\",\"hook_event_name\":\"" + name + "\"" + extra + "}");
        }

        private static int Main(string[] args)
        {
            var root = Path.Combine(Path.GetTempPath(), "lights-out-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            Environment.SetEnvironmentVariable("LIGHTS_OUT_HOME", Path.Combine(root, "home"));
            Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", Path.Combine(root, "claude"));
            Environment.SetEnvironmentVariable("CODEX_HOME", Path.Combine(root, "codex"));
            try
            {
                Events();
                Timing();
                Installer();
                if (args.Length > 0) RealHook(Path.GetFullPath(args[0]), root);
            }
            finally { Directory.Delete(root, true); }
            Console.WriteLine(_failed == 0 ? "All tests passed" : _failed + " failed");
            return _failed == 0 ? 0 : 1;
        }

        private static void Events()
        {
            Check(SessionStore.StatusOf(Ev("UserPromptSubmit")) == Status.Busy, "a prompt makes the session busy");
            Check(SessionStore.StatusOf(Ev("Stop")) == Status.Done, "Stop finishes it");
            Check(SessionStore.StatusOf(Ev("Stop", ",\"background_tasks\":[]")) == Status.Done, "an empty task list is finished");
            Check(SessionStore.StatusOf(Ev("Stop", ",\"background_tasks\":[{\"id\":\"1\"}]")) == Status.Background, "background tasks keep it alive");
            Check(SessionStore.StatusOf(Ev("Stop", ",\"session_crons\":[{\"recurring\":false}]")) == Status.Background, "a one-shot wake-up keeps it alive");
            Check(SessionStore.StatusOf(Ev("Stop", ",\"session_crons\":[{\"recurring\":true}]")) == Status.Done, "a repeating schedule does not");
            Check(SessionStore.StatusOf(Ev("StopFailure")) == Status.Done, "an API error finishes it");
            Check(SessionStore.StatusOf(Ev("PermissionRequest")) == Status.Waiting, "a permission request is waiting");
            Check(SessionStore.StatusOf(Ev("Whatever")) == null, "unknown events are ignored");

            var store = new SessionStore(Paths.State);
            store.Record("claude", Ev("SessionEnd"));
            Check(store.List(DateTime.UtcNow).Count == 0, "closing an unused session is not finished work");
            store.Record("claude", Ev("UserPromptSubmit"));
            var one = store.List(DateTime.UtcNow).Single();
            Check(one.Agent == "claude" && one.Id == "s1" && one.Project == "shop" && one.Status == Status.Busy, "a session is saved and read back");
            store.Record("claude", Ev("SessionEnd"));
            Check(store.List(DateTime.UtcNow).Single().Status == Status.Done, "closing a busy session finishes it");
            Check(store.List(DateTime.UtcNow.AddHours(13)).Count == 0, "silent sessions expire");
            store.Forget(DateTime.UtcNow.AddMinutes(1));
            Check(store.List(DateTime.UtcNow).Count == 0, "old sessions are forgotten");
        }

        private static void Timing()
        {
            var t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var watch = new Watch { Start = t, Deadline = t.AddHours(6), QuietTime = TimeSpan.FromMinutes(3) };
            Func<Status, int, Session> at = (status, minute) => new Session { Status = status, Updated = t.AddMinutes(minute) };

            Check(watch.Evaluate(t.AddMinutes(1), new Session[0]) == Phase.NotStarted, "nothing happens before the first prompt");
            Check(watch.Evaluate(t.AddMinutes(9), new[] { at(Status.Done, -5) }) == Phase.NotStarted, "work finished before arming does not count");
            Check(watch.Evaluate(t.AddMinutes(9), new[] { at(Status.Busy, -5) }) == Phase.Working, "work started before arming does count");
            Check(watch.Evaluate(t.AddMinutes(12), new[] { at(Status.Done, 10) }) == Phase.Quiet, "quiet time is respected");
            Check(watch.Evaluate(t.AddMinutes(13), new[] { at(Status.Done, 10) }) == Phase.Finished, "then it fires");
            Check(watch.Evaluate(t.AddMinutes(60), new[] { at(Status.Done, 10), at(Status.Busy, 20) }) == Phase.Working, "one busy agent holds everything");
            Check(watch.Evaluate(t.AddMinutes(60), new[] { at(Status.Waiting, 10) }) == Phase.Working, "a waiting agent is not finished");
            Check(watch.Evaluate(t.AddHours(6), new[] { at(Status.Busy, 10) }) == Phase.DeadlineReached, "the deadline always fires");
            watch.Deadline = null;
            Check(watch.Evaluate(t.AddHours(60), new[] { at(Status.Busy, 10) }) == Phase.Working, "no deadline means no deadline");
        }

        private static void Installer()
        {
            var claude = HookInstaller.Claude;
            const string original = "{\"model\":\"opus\",\"note\":\"привет\",\"hooks\":{\"Stop\":[{\"hooks\":[{\"type\":\"command\",\"command\":\"echo mine\"}," +
                "{\"type\":\"command\",\"command\":\"powershell -File \\\"C:/Users/me/.night/night.ps1\\\" done\"}]}],\"PreToolUse\":[{\"matcher\":\"Bash\",\"hooks\":[]}]}}";
            Directory.CreateDirectory(Path.GetDirectoryName(claude.ConfigFile));
            File.WriteAllText(claude.ConfigFile, original);

            claude.Install(@"C:\x\lights-out-hook.exe");
            var first = File.ReadAllText(claude.ConfigFile);
            Check(claude.IsInstalled && first.Contains("echo mine") && first.Contains("привет") && first.Contains("\"matcher\": \"Bash\""), "installing keeps other settings");
            Check(!first.Contains("night.ps1"), "the old script's hooks are removed");
            claude.Install(@"C:\x\lights-out-hook.exe");
            Check(File.ReadAllText(claude.ConfigFile) == first, "installing twice changes nothing");
            Check(File.ReadAllText(claude.ConfigFile + ".lights-out.bak") == original, "the original file is backed up");
            claude.Uninstall();
            var last = File.ReadAllText(claude.ConfigFile);
            Check(!claude.IsInstalled && last.Contains("echo mine") && !last.Contains("StopFailure"), "uninstalling removes only our hooks");

            File.WriteAllText(claude.ConfigFile, "{ broken");
            var threw = false;
            try { claude.Install("x"); } catch (Exception) { threw = true; }
            Check(threw && File.ReadAllText(claude.ConfigFile) == "{ broken", "a broken file is left alone");

            HookInstaller.Codex.Install(@"C:\x\lights-out-hook.exe");
            Check(HookInstaller.Codex.IsInstalled, "a missing file is created");
            Check(HookInstaller.Codex.NeedsTrust && !claude.NeedsTrust, "new Codex hooks need trust");
            var toml = Path.Combine(Paths.CodexDir, "config.toml");
            File.WriteAllText(toml, "model = \"x\"\n\n[hooks.state.'C:\\Users\\me\\.codex\\hooks.json:interrupt:0:0']\ntrusted_hash = \"sha256:1\"\n");
            Check(HookInstaller.Codex.NeedsTrust, "trusting another hook is not enough");
            File.AppendAllText(toml, "\n[hooks.state.'C:\\Users\\me\\.codex\\hooks.json:stop:0:0']\ntrusted_hash = \"sha256:2\"\n");
            Check(!HookInstaller.Codex.NeedsTrust, "trusted Codex hooks are recognised");
        }

        private static void RealHook(string exe, string root)
        {
            var windows = Path.DirectorySeparatorChar == '\\';
            Run(windows ? exe : "mono", (windows ? "" : exe + " ") + "claude", "Stop");
            Expect("claude", "the hook program runs directly");
            if (!windows) return;

            // Codex passes one command line to a shell, so check both Windows shells.
            Run("cmd.exe", "/d /c " + exe + " codex", "Stop");
            Expect("codex", "the hook program runs through cmd");
            Run("powershell.exe", "-NoProfile -Command " + exe + " codex", "Stop");
            Expect("codex", "the hook program runs through PowerShell");
        }

        private static void Expect(string agent, string name)
        {
            var store = new SessionStore(Paths.State);
            var found = store.List(DateTime.UtcNow);
            Check(found.Count == 1 && found[0].Agent == agent && found[0].Status == Status.Done, name);
            store.Forget(DateTime.UtcNow.AddMinutes(1));
        }

        private static void Run(string file, string arguments, string name)
        {
            var process = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true });
            var bytes = Encoding.UTF8.GetBytes(Json.Write(Ev(name)));
            process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0 || output.Length > 0) Check(false, "hook must be silent, got " + process.ExitCode + ": " + output);
        }
    }
}

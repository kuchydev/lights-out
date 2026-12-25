using System;
using System.IO;

namespace LightsOut
{
    public static class Paths
    {
        /// <summary>Data folder. LIGHTS_OUT_HOME overrides it (used by the tests).</summary>
        public static string Home
        {
            get
            {
                var custom = Environment.GetEnvironmentVariable("LIGHTS_OUT_HOME");
                if (!string.IsNullOrEmpty(custom)) return custom;
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LightsOut");
            }
        }

        public static string State { get { return Path.Combine(Home, "state"); } }
        public static string Settings { get { return Path.Combine(Home, "settings.json"); } }
        public static string HookExe { get { return Path.Combine(Home, "lights-out-hook.exe"); } }

        public static string ClaudeDir { get { return AgentDir("CLAUDE_CONFIG_DIR", ".claude"); } }
        public static string CodexDir { get { return AgentDir("CODEX_HOME", ".codex"); } }

        private static string AgentDir(string variable, string fallback)
        {
            var custom = Environment.GetEnvironmentVariable(variable);
            if (!string.IsNullOrEmpty(custom)) return custom;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), fallback);
        }
    }
}

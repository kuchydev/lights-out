using System;
using System.IO;
using System.Text;

namespace LightsOut
{
    /// <summary>
    /// Started by the agent on every hook event: reads the event from stdin and saves the session status.
    /// It must never disturb the agent, so it prints nothing and always exits with 0.
    /// </summary>
    internal static class HookProgram
    {
        private static int Main(string[] args)
        {
            try
            {
                string text;
                using (var reader = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8)) text = reader.ReadToEnd();
                var agent = args.Length > 0 && args[0] == "codex" ? "codex" : "claude";
                new SessionStore(Paths.State).Record(agent, Json.ParseObject(text));
            }
            catch (Exception) { }
            return 0;
        }
    }
}

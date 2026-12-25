using System;
using System.Collections.Generic;
using System.IO;

namespace LightsOut
{
    internal enum PowerAction { ShutDown, Hibernate, Sleep }

    internal sealed class Settings
    {
        public PowerAction Action = PowerAction.ShutDown;
        public int QuietMinutes = 3;
        public int DeadlineHours = 6; // 0 = no deadline
        public bool Force = true;

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                var map = Json.ParseObject(File.ReadAllText(Paths.Settings));
                Enum.TryParse(Convert.ToString(map["action"]), out s.Action);
                s.QuietMinutes = Convert.ToInt32(map["quietMinutes"]);
                s.DeadlineHours = Convert.ToInt32(map["deadlineHours"]);
                s.Force = Convert.ToBoolean(map["force"]);
            }
            catch (Exception) { } // missing or damaged settings: use the defaults
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Paths.Home);
                File.WriteAllText(Paths.Settings, Json.Write(new Dictionary<string, object>
                {
                    { "action", Action.ToString() }, { "quietMinutes", QuietMinutes },
                    { "deadlineHours", DeadlineHours }, { "force", Force }
                }));
            }
            catch (IOException) { }
        }
    }
}

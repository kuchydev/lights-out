using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace LightsOut
{
    /// <summary>The small hook program travels inside this exe and is unpacked to the data folder.</summary>
    internal static class HookFile
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern uint GetShortPathName(string path, StringBuilder buffer, uint size);

        public static void Extract()
        {
            byte[] data;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("hook.exe"))
            using (var copy = new MemoryStream()) { stream.CopyTo(copy); data = copy.ToArray(); }
            if (File.Exists(Paths.HookExe) && File.ReadAllBytes(Paths.HookExe).SequenceEqual(data)) return;
            Directory.CreateDirectory(Paths.Home);
            File.WriteAllBytes(Paths.HookExe, data);
        }

        /// <summary>Codex runs one unquoted command line, so a path with spaces is replaced by its short form.</summary>
        public static string CommandPath()
        {
            var path = Paths.HookExe;
            if (path.IndexOf(' ') < 0) return path;
            var buffer = new StringBuilder(1024);
            // Shorten the folder only: the file name must stay recognisable.
            var length = GetShortPathName(Paths.Home, buffer, (uint)buffer.Capacity);
            if (length == 0 || length > buffer.Capacity || buffer.ToString().IndexOf(' ') >= 0)
                throw new InvalidOperationException(Lang.T("The profile folder has a space in its name and Windows has no short name for it: ",
                    "В имени папки профиля есть пробел, и у неё нет короткого имени: ") + Paths.Home);
            return Path.Combine(buffer.ToString(), Path.GetFileName(path));
        }
    }
}

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LightsOut
{
    internal static class Power
    {
        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

        private const uint Continuous = 0x80000000, SystemRequired = 0x00000001;

        /// <summary>Stops Windows from going to sleep on its own while we are waiting. The screen may still turn off.</summary>
        public static void KeepAwake(bool on)
        {
            try { SetThreadExecutionState(on ? Continuous | SystemRequired : Continuous); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        public static DateTime BootTimeUtc()
        {
            try { return DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()); }
            catch (Exception) { return DateTime.MinValue; }
        }

        public static void Run(PowerAction action, bool force)
        {
            if (action == PowerAction.ShutDown)
            {
                var exe = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
                var info = new ProcessStartInfo(exe, force ? "/s /f /t 0" : "/s /t 0") { UseShellExecute = false, CreateNoWindow = true };
                using (var process = Process.Start(info))
                {
                    process.WaitForExit(10000);
                    if (process.HasExited && process.ExitCode != 0) throw new Win32Exception(process.ExitCode);
                }
                return;
            }
            var state = action == PowerAction.Hibernate ? PowerState.Hibernate : PowerState.Suspend;
            if (!Application.SetSuspendState(state, false, false))
                throw new InvalidOperationException(Lang.T("Windows refused. This mode may be turned off on this PC.",
                    "Windows отказала. Возможно, этот режим отключён на компьютере."));
        }
    }
}

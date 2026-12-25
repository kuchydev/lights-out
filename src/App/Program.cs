using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace LightsOut
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            var options = new List<string>(args);
            if (options.Contains("--en")) Lang.Russian = false;
            if (options.Contains("--ru")) Lang.Russian = true;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
            using (var icon = new Icon(stream))
            {
                var shot = options.IndexOf("--screenshot");
                if (shot >= 0) { Screenshot(icon, options[shot + 1]); return; }

                bool first;
                using (new Mutex(true, "LightsOut.SingleInstance", out first))
                using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, "LightsOut.Show"))
                {
                    if (!first) { wake.Set(); return; } // a second start just brings the window back
                    using (var form = new MainForm(icon))
                    {
                        form.Load += delegate
                        {
                            ThreadPool.RegisterWaitForSingleObject(wake,
                                delegate { try { form.BeginInvoke(new Action(form.ShowWindow)); } catch (InvalidOperationException) { } }, null, -1, false);
                        };
                        Application.Run(form);
                    }
                }
            }
        }

        /// <summary>Saves pictures of the windows for the README. Uses whatever data LIGHTS_OUT_HOME holds.</summary>
        private static void Screenshot(Icon icon, string folder)
        {
            Directory.CreateDirectory(folder);
            using (var form = new MainForm(icon))
            {
                form.Show();
                form.Toggle();
                Save(form, Path.Combine(folder, "main.png"));
                form.Toggle();
                Save(form, Path.Combine(folder, "idle.png"));
            }
            using (var form = new CountdownForm(Lang.T("Shutting down", "Выключаю компьютер"), Lang.T("All agents have finished.", "Все агенты закончили."), 60, () => false) { Icon = icon })
            {
                form.Show();
                Save(form, Path.Combine(folder, "countdown.png"));
            }
        }

        private static void Save(Form form, string file)
        {
            form.Refresh();
            Application.DoEvents();
            using (var image = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
                image.Save(file, ImageFormat.Png);
            }
        }
    }
}

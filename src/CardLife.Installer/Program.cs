using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CardLife.Installer
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string mode = null, path = null, log = null; bool noShortcut = false;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i].ToLowerInvariant())
                {
                    case "/install": mode = "install"; break;
                    case "/uninstall": mode = "uninstall"; break;
                    case "/path": if (i + 1 < args.Length) path = args[++i]; break;
                    case "/log": if (i + 1 < args.Length) log = args[++i]; break;
                    case "/noshortcut": noShortcut = true; break;
                }
            }

            if (mode != null) return RunQuiet(mode, path, log, noShortcut);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(path));
            return 0;
        }

        private static int RunQuiet(string mode, string path, string logFile, bool noShortcut)
        {
            path = path ?? SteamLocator.FindGame();
            void Log(string s)
            {
                Console.WriteLine(s);
                if (logFile != null) File.AppendAllText(logFile, s + Environment.NewLine);
            }
            if (path == null) { Log("ERROR: CardLife не найдена, укажите /path"); return 2; }
            try
            {
                var installer = new Installer(path, Log) { CreateShortcut = !noShortcut };
                if (mode == "install") installer.Install(); else installer.Uninstall();
                Log("OK");
                return 0;
            }
            catch (Exception e) { Log("ERROR: " + e.Message); return 1; }
        }

        public static bool RestartElevated(string path)
        {
            try
            {
                var psi = new ProcessStartInfo(Application.ExecutablePath, "/gui /path \"" + path + "\"") { Verb = "runas", UseShellExecute = true };
                Process.Start(psi);
                return true;
            }
            catch { return false; }
        }
    }
}

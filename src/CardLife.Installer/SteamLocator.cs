using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CardLife.Installer
{
    internal static class SteamLocator
    {
        public const string AppId = "920690";

        public static string LaunchOptionsFor(string gameDir) => "\"" + System.IO.Path.Combine(gameDir, "Cardlife.exe") + "\" %command%";

        public static string FindGame()
        {
            foreach (var library in Libraries())
            {
                string manifest = Path.Combine(library, "steamapps", "appmanifest_" + AppId + ".acf");
                string dir = null;
                if (File.Exists(manifest))
                {
                    var m = Regex.Match(File.ReadAllText(manifest), "\"installdir\"\\s+\"([^\"]+)\"");
                    if (m.Success) dir = Path.Combine(library, "steamapps", "common", m.Groups[1].Value);
                }
                if (dir == null) dir = Path.Combine(library, "steamapps", "common", "CardLife");
                if (Installer.IsGameFolder(dir)) return dir;
            }
            return null;
        }

        private static IEnumerable<string> Libraries()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var steam in SteamRoots())
            {
                if (seen.Add(steam)) yield return steam;
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;
                string text;
                try { text = File.ReadAllText(vdf); } catch { continue; }
                foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
                {
                    string p = m.Groups[1].Value.Replace(@"\\", @"\");
                    if (seen.Add(p)) yield return p;
                }
            }
        }

        private static IEnumerable<string> SteamRoots()
        {
            foreach (var (hive, key, value) in new[]
            {
                (Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath"),
                (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
                (Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath"),
            })
            {
                string path = null;
                try { path = hive.OpenSubKey(key)?.GetValue(value) as string; } catch { }
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path)) yield return Path.GetFullPath(path.Replace('/', '\\'));
            }
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(pf) && Directory.Exists(Path.Combine(pf, "Steam"))) yield return Path.Combine(pf, "Steam");
        }
    }
}

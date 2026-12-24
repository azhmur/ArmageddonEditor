using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Armageddon
{
    internal static class GamePaths
    {
        public static string SaveFolder(bool community) =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games",
                community ? "Warhammer 40,000 Armageddon Community" : "Warhammer 40,000 Armageddon", "SAVE");

        public static string FindMegaMod()
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed)
                    continue;
                var root = Path.Combine(drive.Name, "Games", "Warhammer 40000 Armageddon MegaMod");
                if (File.Exists(Path.Combine(root, "data", "unittypes.whdat")))
                    return root;
            }
            return null;
        }

        static readonly string SettingsFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ArmageddonEditor", "game-root.txt");

        public static string FindGame()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    var path = File.ReadAllText(SettingsFile).Trim();
                    if (path.Length > 0)
                        return path;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return FindSteamGame();
        }

        public static void Remember(string root)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));
            File.WriteAllText(SettingsFile, root ?? "");
        }

        public static string FindSteamGame()
        {
            var roots = new List<string>
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam")
            };
            try
            {
                string custom = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", "") as string;
                if (!string.IsNullOrEmpty(custom))
                    roots.Add(custom);
            }
            catch (Exception)
            {
            }

            foreach (string root in roots.ToArray())
                try
                {
                    foreach (string line in File.ReadLines(Path.Combine(root, "steamapps", "libraryfolders.vdf")))
                    {
                        var m = Regex.Match(line, "\"path\"\\s+\"([^\"]+)\"");
                        if (m.Success)
                            roots.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }

            foreach (string root in roots)
            {
                string game = Path.Combine(root, "steamapps", "common", "Warhammer 40000 Armageddon");
                if (File.Exists(Path.Combine(game, "data", "unittypes.whdat")))
                    return game;
            }

            return null;
        }
    }
}

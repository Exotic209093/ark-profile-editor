using System;
using System.IO;

namespace ArkProfileEditor
{
    static class Paths
    {
        // ARKPE_APPDATA redirects all app data (settings, presets, snapshot, backups) - used by tests.
        static readonly string Override = Environment.GetEnvironmentVariable("ARKPE_APPDATA");

        public static readonly string AppDir = !string.IsNullOrEmpty(Override)
            ? Override
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ArkProfileEditor");
        public static readonly string SettingsFile = Path.Combine(AppDir, "settings.txt");
        public static readonly string PresetDir = Path.Combine(AppDir, "presets");
        // Copy of the game file as this app last wrote it; used to spot Steam verify / game updates resetting it.
        public static readonly string SnapshotFile = Path.Combine(AppDir, "last-saved.ini");
        public static readonly string BackupDir = !string.IsNullOrEmpty(Override)
            ? Path.Combine(Override, "backups")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ARK Profile Editor Backups");
    }

    class AppSettings
    {
        public string FilePath;
        public string LastSavedPath;
        public string Theme = "auto";
        public bool AutoUpdate = true;

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(Paths.SettingsFile)) return s;
                foreach (string raw in File.ReadAllLines(Paths.SettingsFile))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    int eq = line.IndexOf('=');
                    if (eq < 0)
                    {
                        // v1.0/1.1 stored only the game file path.
                        if (s.FilePath == null) s.FilePath = line;
                        continue;
                    }
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string value = line.Substring(eq + 1).Trim();
                    if (key == "path") s.FilePath = value;
                    else if (key == "lastsavedpath") s.LastSavedPath = value;
                    else if (key == "theme") s.Theme = value;
                    else if (key == "autoupdate") s.AutoUpdate = value != "false";
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Paths.AppDir);
                File.WriteAllLines(Paths.SettingsFile, new[]
                {
                    "path=" + (FilePath ?? ""),
                    "lastSavedPath=" + (LastSavedPath ?? ""),
                    "theme=" + (Theme ?? "auto"),
                    "autoUpdate=" + (AutoUpdate ? "true" : "false"),
                });
            }
            catch { }
        }
    }
}

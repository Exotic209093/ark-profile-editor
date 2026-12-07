using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ArkProfileEditor
{
    // Finds ARK: Survival Evolved's BaseDeviceProfiles.ini via Steam libraries, Epic manifests, then common folders.
    static class GameLocator
    {
        const string SteamAppId = "346110";
        static readonly string RelPath = Path.Combine("Engine", "Config", "BaseDeviceProfiles.ini");

        public static string Find(out string source)
        {
            foreach (string lib in SteamLibraries())
            {
                string installDir = "ARK";
                string manifest = Path.Combine(lib, "steamapps", "appmanifest_" + SteamAppId + ".acf");
                try
                {
                    if (File.Exists(manifest))
                    {
                        Match m = Regex.Match(File.ReadAllText(manifest), "\"installdir\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                        if (m.Success) installDir = m.Groups[1].Value;
                    }
                }
                catch { }
                string p = Path.Combine(Path.Combine(lib, "steamapps", "common", installDir), RelPath);
                if (File.Exists(p)) { source = "Steam"; return p; }
            }

            foreach (string dir in EpicInstallDirs())
            {
                string p = Path.Combine(dir, RelPath);
                if (File.Exists(p)) { source = "Epic Games"; return p; }
            }

            string[] common =
            {
                @"Program Files (x86)\Steam\steamapps\common\ARK",
                @"Program Files\Steam\steamapps\common\ARK",
                @"SteamLibrary\steamapps\common\ARK",
                @"Steam\steamapps\common\ARK",
                @"Games\Steam\steamapps\common\ARK",
                @"Program Files\Epic Games\ARKSurvivalEvolved",
                @"Epic Games\ARKSurvivalEvolved",
            };
            foreach (DriveInfo d in SafeDrives())
            {
                foreach (string rel in common)
                {
                    string p = Path.Combine(Path.Combine(d.RootDirectory.FullName, rel), RelPath);
                    if (File.Exists(p)) { source = "folder search"; return p; }
                }
            }

            source = null;
            return null;
        }

        static IEnumerable<string> SteamLibraries()
        {
            var roots = new List<string>();
            AddRegistryPath(roots, @"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath");
            AddRegistryPath(roots, @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            AddRegistryPath(roots, @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath");

            var libs = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                AddUnique(libs, seen, root);
                foreach (string vdf in new[]
                {
                    Path.Combine(root, "steamapps", "libraryfolders.vdf"),
                    Path.Combine(root, "config", "libraryfolders.vdf"),
                })
                {
                    try
                    {
                        if (!File.Exists(vdf)) continue;
                        string text = File.ReadAllText(vdf);
                        foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase))
                            AddUnique(libs, seen, m.Groups[1].Value.Replace(@"\\", @"\"));
                        // Old format: "1"  "D:\\SteamLibrary"
                        foreach (Match m in Regex.Matches(text, "\"\\d+\"\\s+\"([A-Za-z]:[^\"]+)\""))
                            AddUnique(libs, seen, m.Groups[1].Value.Replace(@"\\", @"\"));
                    }
                    catch { }
                }
            }
            return libs;
        }

        static IEnumerable<string> EpicInstallDirs()
        {
            var dirs = new List<string>();
            try
            {
                string manifests = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    @"Epic\EpicGamesLauncher\Data\Manifests");
                if (!Directory.Exists(manifests)) return dirs;
                foreach (string f in Directory.GetFiles(manifests, "*.item"))
                {
                    string text = File.ReadAllText(f);
                    if (text.IndexOf("Survival Evolved", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    Match m = Regex.Match(text, "\"InstallLocation\"\\s*:\\s*\"([^\"]+)\"");
                    if (m.Success) dirs.Add(m.Groups[1].Value.Replace(@"\\", @"\").Replace('/', '\\'));
                }
            }
            catch { }
            return dirs;
        }

        static void AddRegistryPath(List<string> list, string key, string value)
        {
            try
            {
                string p = Registry.GetValue(key, value, null) as string;
                if (!string.IsNullOrEmpty(p)) list.Add(p.Replace('/', '\\'));
            }
            catch { }
        }

        static void AddUnique(List<string> list, HashSet<string> seen, string path)
        {
            string norm = path.TrimEnd('\\', '/');
            if (norm.Length > 0 && seen.Add(norm)) list.Add(norm);
        }

        static IEnumerable<DriveInfo> SafeDrives()
        {
            var list = new List<DriveInfo>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try { if (d.DriveType == DriveType.Fixed && d.IsReady) list.Add(d); } catch { }
                }
            }
            catch { }
            return list;
        }
    }

    // Reads the primary monitor's current refresh rate.
    static class Display
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        public static int RefreshRate()
        {
            try
            {
                var dm = new DEVMODE();
                dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(Screen.PrimaryScreen.DeviceName, -1, ref dm) && dm.dmDisplayFrequency > 1)
                    return dm.dmDisplayFrequency;
            }
            catch { }
            return 0;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArkProfileEditor
{
    class Preset
    {
        public const string Vanilla = "vanilla";
        public const string PvpSafe = "safe";
        public const string Max = "max";
        public const string User = "user";

        public string Name;
        public string Kind = User;
        public string Description;
        public List<CVarEntry> Entries = new List<CVarEntry>();

        public bool BuiltIn { get { return Kind != User; } }

        public override string ToString()
        {
            return BuiltIn ? Name + "  (built-in)" : Name;
        }
    }

    // User presets are plain text files of +CVars lines (";" = turned off) in %APPDATA%\ArkProfileEditor\presets.
    static class PresetStore
    {
        public const string Extension = ".arkpreset";

        public static List<Preset> BuiltIns()
        {
            return new List<Preset>
            {
                new Preset
                {
                    Name = "Vanilla look", Kind = Preset.Vanilla,
                    Description = "ARK's normal graphics: every tweak off. Keeps your FPS cap.",
                },
                new Preset
                {
                    Name = "PvP-safe performance", Kind = Preset.PvpSafe,
                    Description = "FPS and clarity tweaks that don't change what you can see. Fog, lighting, shadow and smoke tweaks are off.",
                },
                new Preset
                {
                    Name = "Everything on (max FPS)", Kind = Preset.Max,
                    Description = "Every quick toggle on: the most FPS and the clearest view. Includes PvP-flagged tweaks.",
                },
            };
        }

        public static List<Preset> LoadUser()
        {
            var list = new List<Preset>();
            if (!Directory.Exists(Paths.PresetDir)) return list;
            foreach (string f in Directory.GetFiles(Paths.PresetDir, "*" + Extension).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                try { list.Add(Read(f)); } catch { }
            }
            return list;
        }

        public static Preset Read(string path)
        {
            var p = new Preset { Name = Path.GetFileNameWithoutExtension(path) };
            foreach (string line in File.ReadAllLines(path))
            {
                string t = line.Trim();
                if (t.StartsWith("; Name:", StringComparison.OrdinalIgnoreCase))
                {
                    string n = t.Substring(7).Trim();
                    if (n.Length > 0) p.Name = n;
                    continue;
                }
                CVarEntry e = ProfileFile.ParseLine(line);
                if (e != null) p.Entries.Add(e);
            }
            if (p.Entries.Count == 0) throw new InvalidDataException("No +CVars lines found in " + Path.GetFileName(path) + ".");
            p.Description = "Your preset (" + p.Entries.Count(x => x.Enabled) + " of " + p.Entries.Count + " lines on).";
            return p;
        }

        // Accepts a .arkpreset, or a full BaseDeviceProfiles.ini / pasted config (.ini/.txt).
        public static Preset Import(string path)
        {
            if (path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) return Read(path);
            var p = new Preset { Name = Path.GetFileNameWithoutExtension(path) };
            p.Entries = ProfileFile.Load(path).ReadCVars();
            if (p.Entries.Count == 0)
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    CVarEntry e = ProfileFile.ParseLine(line);
                    if (e != null) p.Entries.Add(e);
                }
            }
            if (p.Entries.Count == 0) throw new InvalidDataException("No +CVars lines found in " + Path.GetFileName(path) + ".");
            return p;
        }

        public static void Write(string path, string name, List<CVarEntry> entries)
        {
            var lines = new List<string>
            {
                "; ARK Profile Editor preset",
                "; Name: " + name,
                "; Lines starting with ; are turned off.",
            };
            lines.AddRange(entries.Select(ProfileFile.FormatLine));
            File.WriteAllLines(path, lines, new UTF8Encoding(false));
        }

        public static string PathFor(string name)
        {
            string safe = Regex.Replace(name ?? "", @"[\\/:*?""<>|]", "_").Trim().TrimEnd('.');
            if (safe.Length == 0) safe = "preset";
            return Path.Combine(Paths.PresetDir, safe + Extension);
        }
    }
}

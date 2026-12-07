using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArkProfileEditor
{
    class CVarEntry
    {
        public bool Enabled;
        public string Key;
        public string Value;
        public bool HasEquals = true;
    }

    // Reads and rewrites only the +CVars lines of [Windows DeviceProfile]; everything else is kept byte-for-byte.
    class ProfileFile
    {
        public const string SectionName = "[Windows DeviceProfile]";
        static readonly Regex CVarRe = new Regex(@"^\s*(;+\s*)?\+CVars=(.*)$");

        public List<string> Lines = new List<string>();
        public string NewLine = "\r\n";
        public bool HadBom;

        public static ProfileFile Load(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var pf = new ProfileFile();
            pf.HadBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            int skip = pf.HadBom ? 3 : 0;
            string text = new UTF8Encoding(false).GetString(bytes, skip, bytes.Length - skip);
            pf.NewLine = text.Contains("\r\n") ? "\r\n" : "\n";
            pf.Lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            return pf;
        }

        public void Save(string path)
        {
            File.WriteAllText(path, string.Join(NewLine, Lines), new UTF8Encoding(HadBom));
        }

        // start = header line index (-1 if missing), end = exclusive end of the section.
        void FindSection(out int start, out int end)
        {
            start = -1;
            end = Lines.Count;
            for (int i = 0; i < Lines.Count; i++)
            {
                string t = Lines[i].Trim();
                if (start < 0)
                {
                    if (string.Equals(t, SectionName, StringComparison.OrdinalIgnoreCase)) start = i;
                }
                else if (t.StartsWith("["))
                {
                    end = i;
                    break;
                }
            }
        }

        public List<CVarEntry> ReadCVars()
        {
            var list = new List<CVarEntry>();
            int s, e;
            FindSection(out s, out e);
            if (s < 0) return list;
            for (int i = s + 1; i < e; i++)
            {
                CVarEntry entry = ParseLine(Lines[i]);
                if (entry != null) list.Add(entry);
            }
            return list;
        }

        // Parses "+CVars=Key=Value" or ";+CVars=Key=Value" (turned off). Returns null for any other line.
        public static CVarEntry ParseLine(string line)
        {
            Match m = CVarRe.Match(line ?? "");
            if (!m.Success) return null;
            string body = m.Groups[2].Value;
            int eq = body.IndexOf('=');
            var entry = new CVarEntry();
            entry.Enabled = !m.Groups[1].Success;
            entry.HasEquals = eq >= 0;
            entry.Key = eq >= 0 ? body.Substring(0, eq) : body;
            entry.Value = eq >= 0 ? body.Substring(eq + 1) : "";
            return entry;
        }

        public static string FormatLine(CVarEntry x)
        {
            string line = (x.Enabled ? "" : ";") + "+CVars=" + x.Key;
            if (x.HasEquals || x.Value.Length > 0) line += "=" + x.Value;
            return line;
        }

        public void WriteCVars(List<CVarEntry> entries)
        {
            int s, e;
            FindSection(out s, out e);
            if (s < 0)
            {
                if (Lines.Count > 0 && Lines[Lines.Count - 1].Trim() != "") Lines.Add("");
                Lines.Add(SectionName);
                Lines.Add("DeviceType=Windows");
                Lines.Add("BaseProfileName=");
                Lines.Add("");
                FindSection(out s, out e);
            }

            var kept = new List<string>();
            int insertAt = -1;
            for (int i = s + 1; i < e; i++)
            {
                if (CVarRe.IsMatch(Lines[i]))
                {
                    if (insertAt < 0) insertAt = kept.Count;
                }
                else kept.Add(Lines[i]);
            }
            if (insertAt < 0)
            {
                insertAt = kept.Count;
                while (insertAt > 0 && kept[insertAt - 1].Trim() == "") insertAt--;
            }

            kept.InsertRange(insertAt, entries.Select(FormatLine));
            Lines.RemoveRange(s + 1, e - s - 1);
            Lines.InsertRange(s + 1, kept);
        }
    }
}

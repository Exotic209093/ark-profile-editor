// ARK Profile Editor - edits the [Windows DeviceProfile] CVars in ARK: Survival Evolved's BaseDeviceProfiles.ini.
// Unticking a setting comments the line out with ';' so the game falls back to its default.
// Build: powershell -File build.ps1 (uses the .NET Framework csc.exe that ships with Windows).
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("ARK Profile Editor")]
[assembly: System.Reflection.AssemblyProduct("ARK Profile Editor")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]

namespace ArkProfileEditor
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // --selftest <in.ini> <out.ini>: parser round-trip check, exit code 0 = pass.
            if (args.Length == 3 && args[0] == "--selftest")
                return SelfTest.Run(args[1], args[2]);

            // --find <out.txt>: write "path|source|refreshHz" for the auto-detection check.
            if (args.Length == 2 && args[0] == "--find")
            {
                string source;
                string path = GameLocator.Find(out source);
                File.WriteAllText(args[1], (path ?? "") + "|" + (source ?? "") + "|" + Display.RefreshRate());
                return path != null ? 0 : 1;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var form = new MainForm();
            // --screenshot <out.png> [tab]: render off-screen without taking focus, save, exit.
            if (args.Length >= 2 && args[0] == "--screenshot")
                form.PrepareScreenshot(args[1], args.Length >= 3 ? args[2] : null);
            Application.Run(form);
            return 0;
        }
    }

    static class SelfTest
    {
        public static int Run(string input, string output)
        {
            var pf = ProfileFile.Load(input);
            var entries = pf.ReadCVars();
            pf.WriteCVars(entries);
            pf.Save(output);
            bool same = File.ReadAllBytes(input).SequenceEqual(File.ReadAllBytes(output));

            entries[0].Enabled = false;
            entries[1].Value = "999";
            pf.WriteCVars(entries);
            var again = pf.ReadCVars();
            bool toggled = again.Count == entries.Count && !again[0].Enabled && again[1].Value == "999";

            bool togglesKnown = QuickToggles.All.All(t => t.Settings.Count > 0);
            return same && toggled && togglesKnown ? 0 : 1;
        }
    }
}

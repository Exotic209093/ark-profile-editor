// ARK Profile Editor - edits the [Windows DeviceProfile] CVars in ARK: Survival Evolved's BaseDeviceProfiles.ini.
// Unticking a setting comments the line out with ';' so the game falls back to its default.
// Build: powershell -File build.ps1 (uses the .NET Framework csc.exe that ships with Windows).
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("ARK Profile Editor")]
[assembly: System.Reflection.AssemblyProduct("ARK Profile Editor")]
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]

namespace ArkProfileEditor
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // --selftest <in.ini> <out.ini>: parser and preset round-trip checks, exit code 0 = pass.
            if (args.Length == 3 && args[0] == "--selftest")
                return SelfTest.Run(args[1], args[2]);

            // --find <out.txt>: write "path|source|refreshHz|launchTarget" for the auto-detection check.
            if (args.Length == 2 && args[0] == "--find")
            {
                string source;
                string path = GameLocator.Find(out source);
                File.WriteAllText(args[1], (path ?? "") + "|" + (source ?? "") + "|" + Display.RefreshRate()
                    + "|" + (path != null ? GameLocator.LaunchTarget(path) : ""));
                return path != null ? 0 : 1;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // --autotest <copy.ini> <log.txt>: integration test of the window logic (see MainForm.AutoTest.cs).
            if (args.Length == 3 && args[0] == "--autotest")
            {
                var test = new MainForm("light");
                test.PrepareAutoTest(args[1], args[2]);
                Application.Run(test);
                return test.AutoTestExitCode;
            }

            // --screenshot <out.png> [quick|advanced] [light|dark]: render off-screen without taking focus, save, exit.
            bool shot = args.Length >= 2 && args[0] == "--screenshot";
            var form = new MainForm(shot && args.Length >= 4 ? args[3] : null);
            if (shot) form.PrepareScreenshot(args[1], args.Length >= 3 ? args[2] : null);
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

            // Preset round-trip keeps every line, value and on/off state.
            string presetPath = output + PresetStore.Extension;
            entries[0].Enabled = false;
            PresetStore.Write(presetPath, "Self test", entries);
            Preset back = PresetStore.Read(presetPath);
            bool presetOk = back.Name == "Self test" && back.Entries.Count == entries.Count
                && back.Entries.Zip(entries, (a, b) => a.Key == b.Key && a.Value == b.Value && a.Enabled == b.Enabled).All(x => x);
            File.Delete(presetPath);

            // Toggle one off and edit a value, then check the file parses back.
            entries[1].Value = "999";
            pf.WriteCVars(entries);
            var again = pf.ReadCVars();
            bool toggled = again.Count == entries.Count && !again[0].Enabled && again[1].Value == "999";

            Theme.Set("dark");
            Theme.Set("light");
            bool togglesKnown = QuickToggles.All.All(t => t.Settings.Count > 0);
            return same && presetOk && toggled && togglesKnown ? 0 : 1;
        }
    }
}
